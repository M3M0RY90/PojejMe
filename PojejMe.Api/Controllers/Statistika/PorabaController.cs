using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Statistika;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Statistika;

// UZ-1.8 Poraba in zavržki skozi čas (samo podatki lastnega gospodinjstva)
[ApiController]
[Authorize]
[Route("api/statistika")]
public class PorabaController(PojejMeDbContext db) : ControllerBase
{
    private static readonly Dictionary<string, int> Obdobja = new() { ["7d"] = 7, ["30d"] = 30, ["1l"] = 365 };

    // ---------- UZ-1.8 poraba in zavržki skozi čas ----------

    [HttpGet("poraba")]
    public async Task<ActionResult<PorabaPoDnevihOdgovor>> Poraba([FromQuery] string obdobje = "30d")
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        if (!Obdobja.TryGetValue(obdobje, out var dni))
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(obdobje)] = ["Obdobje mora biti 7d, 30d ali 1l."]
            }));

        var danes = Svezost.Danes();
        var prvi = danes.AddDays(-(dni - 1));

        // razpon v UTC je malo širši, dejanski dan pa določimo po slovenskem času
        var od = prvi.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(-1);
        var @do = danes.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddDays(2);

        var dogodki = (await db.DogodkiZaloge.AsNoTracking()
                .Where(d => d.GospodinjstvoId == uporabnik.GospodinjstvoId && d.Cas >= od && d.Cas < @do)
                .Select(d => new { d.Cas, d.Kolicina, d.Enota, d.Vrsta })
                .ToListAsync())
            .Select(d => new Zapis(Svezost.Datum(d.Cas), d.Kolicina, d.Enota, d.Vrsta))
            .Where(d => d.Datum >= prvi && d.Datum <= danes)
            .ToList();

        var poDnevih = dogodki.GroupBy(d => d.Datum).ToDictionary(g => g.Key, g => g.ToList());

        var dnevi = new List<PorabaDan>();
        for (var datum = prvi; datum <= danes; datum = datum.AddDays(1))
        {
            var delezi = poDnevih.TryGetValue(datum, out var seznam) ? seznam : new List<Zapis>();
            dnevi.Add(new PorabaDan(datum,
                Kg(delezi.Where(d => d.Vrsta == VrstaDogodka.Porabljeno).Select(d => (d.Kolicina, d.Enota))),
                Kg(delezi.Where(d => d.Vrsta == VrstaDogodka.Zavrzeno).Select(d => (d.Kolicina, d.Enota))),
                Kos(delezi.Where(d => d.Vrsta == VrstaDogodka.Porabljeno).Select(d => (d.Kolicina, d.Enota))),
                Kos(delezi.Where(d => d.Vrsta == VrstaDogodka.Zavrzeno).Select(d => (d.Kolicina, d.Enota)))));
        }

        var skupaj = new PorabaSkupaj(
            dnevi.Sum(d => d.PorabljenoKg), dnevi.Sum(d => d.ZavrzenoKg),
            dnevi.Sum(d => d.PorabljenoKos), dnevi.Sum(d => d.ZavrzenoKos));

        return new PorabaPoDnevihOdgovor(obdobje, prvi, danes, dnevi, skupaj,
            dogodki.Count == 0 ? "Ni podatkov za izbrano obdobje." : null);
    }

    private record Zapis(DateOnly Datum, decimal Kolicina, Enota Enota, VrstaDogodka Vrsta);

    // g/kg/ml/l v kilograme (ml in l štejemo kot g in kg, kot drugje v projektu), kose posebej
    private static decimal Kg(IEnumerable<(decimal Kolicina, Enota Enota)> vnosi) =>
        Math.Round(vnosi.Sum(v => (Enote.VGrame(v.Kolicina, v.Enota) ?? 0) / 1000), 3);

    private static decimal Kos(IEnumerable<(decimal Kolicina, Enota Enota)> vnosi) =>
        vnosi.Where(v => v.Enota == Enota.kos).Sum(v => v.Kolicina);


    private Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return db.Uporabniki.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
    }
}
