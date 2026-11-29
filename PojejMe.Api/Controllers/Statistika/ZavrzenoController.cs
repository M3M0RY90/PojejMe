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

// UZ-1.6 Zavržena hrana po mesecih (samo podatki lastnega gospodinjstva)
[ApiController]
[Authorize]
[Route("api/statistika")]
public class ZavrzenoController(PojejMeDbContext db) : ControllerBase
{
    // ---------- UZ-1.6 zavržena hrana po mesecih ----------

    // vrednost = količina, pretvorjena v enoto cene živila, krat cena; živilo brez cene ali z neprimerljivo enoto
    // (npr. cena za kg, zavrženi kosi) se v vrednost ne všteje in se pokaže v "brezCene"
    [HttpGet("zavrzeno")]
    public async Task<ActionResult<ZavrzenoOdgovor>> Zavrzeno([FromQuery] int? leto)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var l = leto ?? Svezost.Danes().Year;
        if (l < 2000 || l > 2100)
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(leto)] = ["Leto mora biti med 2000 in 2100."]
            }));

        // čas hranimo v UTC, mesec pa štejemo po slovenskem času, zato vzamemo malo širši razpon in filtriramo v pomnilniku
        var od = new DateTime(l, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(-1);
        var @do = new DateTime(l + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(1);

        var dogodki = (await db.DogodkiZaloge.AsNoTracking()
                .Include(d => d.Zivilo)
                .Where(d => d.GospodinjstvoId == uporabnik.GospodinjstvoId
                            && d.Vrsta == VrstaDogodka.Zavrzeno && d.Cas >= od && d.Cas < @do)
                .ToListAsync())
            .Select(d => new { Datum = Svezost.Datum(d.Cas), Dogodek = d })
            .Where(x => x.Datum.Year == l)
            .ToList();

        var meseci = new List<ZavrzenoMesec>();
        for (var m = 1; m <= 12; m++)
        {
            var delezi = dogodki.Where(x => x.Datum.Month == m).Select(x => x.Dogodek).ToList();
            meseci.Add(SestaviMesec(m, delezi));
        }

        var skupaj = new ZavrzenoMesec(0,
            meseci.Sum(m => m.SteviloZavrzenih), meseci.Sum(m => m.KolicinaKg), meseci.Sum(m => m.KolicinaKos),
            Math.Round(meseci.Sum(m => m.VrednostEur), 2, MidpointRounding.AwayFromZero), meseci.Sum(m => m.BrezCene));

        return new ZavrzenoOdgovor(l, meseci, skupaj);
    }

    private static ZavrzenoMesec SestaviMesec(int mesec, List<DogodekZaloge> dogodki)
    {
        decimal kg = 0, kos = 0, vrednost = 0;
        var brezCene = 0;

        foreach (var d in dogodki)
        {
            var grami = Enote.VGrame(d.Kolicina, d.Enota);
            if (grami is null) kos += d.Kolicina;
            else kg += grami.Value / 1000;

            var pretvorjeno = d.Zivilo.CenaEnota is null ? null : Enote.Pretvori(d.Kolicina, d.Enota, d.Zivilo.CenaEnota.Value);
            if (d.Zivilo.Cena is null || pretvorjeno is null) brezCene++;
            else vrednost += pretvorjeno.Value * d.Zivilo.Cena.Value;
        }

        return new ZavrzenoMesec(mesec, dogodki.Count, Math.Round(kg, 3), kos,
            Math.Round(vrednost, 2, MidpointRounding.AwayFromZero), brezCene);
    }


    private Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return db.Uporabniki.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
    }
}
