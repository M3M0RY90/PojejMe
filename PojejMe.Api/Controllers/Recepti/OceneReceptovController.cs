using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Recepti;

namespace PojejMe.Api.Controllers.Recepti;

// UZ-3.9 Ocene in komentarji
// oceniti in komentirati je mogoče svoj recept ali javen recept drugega uporabnika (Recept.Javen)
[ApiController]
[Authorize]
[Route("api/recepti/{receptId:int}/ocene")]
public class OceneReceptovController(PojejMeDbContext db) : ControllerBase
{
    private int TrenutniUporabnikId() => int.Parse(User.FindFirstValue("sub")!);

    // recept, ki ga uporabnik sme videti; zasebnih tujih receptov ne izdamo (404)
    private Task<Recept?> VidenRecept(int receptId, int uporabnikId) =>
        db.Recepti.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == receptId && (r.AvtorId == uporabnikId || r.Javen));

    // GET api/recepti/5/ocene -> vse ocene in komentarji (najnovejši najprej) ter povprečna ocena
    [HttpGet]
    public async Task<ActionResult<OceneReceptaOdgovor>> Seznam(int receptId)
    {
        var recept = await VidenRecept(receptId, TrenutniUporabnikId());
        if (recept is null) return NotFound();

        var mnenja = await db.OceneReceptov.AsNoTracking()
            .Include(o => o.Uporabnik)
            .Where(o => o.ReceptId == receptId)
            .OrderByDescending(o => o.UstvarjenoOb).ThenByDescending(o => o.Id)
            .ToListAsync();

        // vsak uporabnik šteje enkrat: upoštevamo njegovo zadnjo oceno
        var zadnjeOcene = mnenja
            .Where(o => o.Ocena is not null)
            .GroupBy(o => o.UporabnikId)
            .Select(g => g.First().Ocena!.Value)
            .ToList();

        decimal? povprecje = zadnjeOcene.Count == 0
            ? null
            : Math.Round((decimal)zadnjeOcene.Sum() / zadnjeOcene.Count, 1, MidpointRounding.AwayFromZero);

        return new OceneReceptaOdgovor(recept.Id, recept.Ime, povprecje, zadnjeOcene.Count,
            mnenja.Select(OcenaOdgovor.Iz).ToList());
    }

    // POST api/recepti/5/ocene -> { "ocena": 5, "komentar": "..." }; ocena ali komentar sta lahko tudi sama
    [HttpPost]
    public async Task<ActionResult<OcenaOdgovor>> Dodaj(int receptId, OcenaVnos vnos)
    {
        var uporabnikId = TrenutniUporabnikId();
        var recept = await VidenRecept(receptId, uporabnikId);
        if (recept is null) return NotFound();

        var komentar = string.IsNullOrWhiteSpace(vnos.Komentar) ? null : vnos.Komentar.Trim();
        if (vnos.Ocena is null && komentar is null)
        {
            ModelState.AddModelError(nameof(vnos.Ocena), "Oddaj oceno od 1 do 5, komentar ali oboje.");
            return ValidationProblem(ModelState);
        }

        var uporabnik = await db.Uporabniki.FindAsync(uporabnikId);
        if (uporabnik is null) return Unauthorized();

        var ocena = new OcenaRecepta
        {
            ReceptId = recept.Id,
            Uporabnik = uporabnik,
            Ocena = vnos.Ocena,
            Komentar = komentar,
            UstvarjenoOb = DateTime.UtcNow
        };
        db.OceneReceptov.Add(ocena);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(Seznam), new { receptId = recept.Id }, OcenaOdgovor.Iz(ocena));
    }
}
