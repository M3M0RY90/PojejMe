using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Nacrtovanje;

// UZ-4.7 Sezonska živila: sadje in zelenjava v sezoni ter recepti, ki jih uporabijo
[ApiController]
[Authorize]
[Route("api/sezonska-zivila")]
public class SezonskaZivilaController(PojejMeDbContext db) : ControllerBase
{
    // GET api/sezonska-zivila?mesec=11&najvec=20 -> privzeto tekoči mesec
    [HttpGet]
    public async Task<ActionResult<SezonskaZivilaOdgovor>> Pridobi([FromQuery] int? mesec, [FromQuery] int najvec = 20)
    {
        if (mesec is < 1 or > 12)
            ModelState.AddModelError(nameof(mesec), "Mesec mora biti med 1 in 12.");
        if (najvec is < 1 or > 100)
            ModelState.AddModelError(nameof(najvec), "Število receptov mora biti med 1 in 100.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var uporabnikId = int.Parse(User.FindFirstValue("sub")!);
        var uporabnik = await db.Uporabniki.FindAsync(uporabnikId);
        if (uporabnik is null) return Unauthorized();

        var m = mesec ?? Svezost.Danes().Month;

        var zivila = await db.Zivila.AsNoTracking().Include(z => z.Skupina).ToListAsync();
        var vShrambi = (await db.ZalogeShrambe.AsNoTracking()
            .DostopneZa(uporabnik)
            .Select(z => z.ZiviloId)
            .Distinct()
            .ToListAsync()).ToHashSet();

        var sezonska = zivila
            .Select(z => (Zivilo: z, Vir: Sezona.VSezoni(z, m)))
            .Where(x => x.Vir is not null)
            .Select(x => new SezonskoZivilo(x.Zivilo.Id, x.Zivilo.Ime, x.Zivilo.Skupina.Ime, x.Vir!, vShrambi.Contains(x.Zivilo.Id)))
            .OrderByDescending(z => z.VShrambi).ThenBy(z => z.Skupina).ThenBy(z => z.Ime)
            .ToList();

        // pridelki iz koledarja, ki jih v bazi ni pod nobenim imenom
        var vBazi = zivila.Select(z => Sezona.IzKoledarja(z.Ime)?.Ime).Where(i => i is not null).ToHashSet();
        var izKoledarja = Sezona.ImenaVMesecu(m).Where(i => !vBazi.Contains(i)).ToList();

        var sezonskiIdji = sezonska.Select(z => z.ZiviloId).ToList();
        var recepti = await db.Recepti.AsNoTracking()
            .VidniZa(uporabnik)
            .Include(r => r.Sestavine).ThenInclude(s => s.Zivilo)
            .Where(r => r.Sestavine.Any(s => sezonskiIdji.Contains(s.ZiviloId)))
            .AsSplitQuery()
            .ToListAsync();

        var predlogi = recepti
            .Select(r =>
            {
                var vsa = r.Sestavine.Select(s => s.Zivilo).DistinctBy(z => z.Id).ToList();
                var sez = vsa.Where(z => sezonskiIdji.Contains(z.Id)).Select(z => z.Ime).OrderBy(i => i).ToList();
                var odstotek = (int)Math.Round(100m * sez.Count / Math.Max(vsa.Count, 1), MidpointRounding.AwayFromZero);
                return new SezonskiRecept(r.Id, r.Ime, sez.Count, vsa.Count, odstotek, sez);
            })
            .OrderByDescending(r => r.SezonskihSestavin).ThenByDescending(r => r.Odstotek).ThenBy(r => r.Ime)
            .Take(najvec)
            .ToList();

        return new SezonskaZivilaOdgovor(m, Sezona.ImeMeseca(m), sezonska, izKoledarja, predlogi);
    }
}
