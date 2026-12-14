using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Recepti;

namespace PojejMe.Api.Controllers.Recepti;

// UZ-3.10 Priljubljeni recepti: osebna zbirka vsakega uporabnika
// med priljubljene lahko shraniš svoj recept ali javen recept drugega uporabnika (UZ-3.9)
[ApiController]
[Authorize]
[Route("api/priljubljeni")]
public class PriljubljeniController(PojejMeDbContext db) : ControllerBase
{
    private int TrenutniUporabnikId() => int.Parse(User.FindFirstValue("sub")!);

    // GET api/priljubljeni -> moji priljubljeni recepti, nazadnje dodani najprej
    // recept, ki ga avtor medtem spremeni v zasebnega, se ne prikaže več
    [HttpGet]
    public async Task<ActionResult<List<ReceptOdgovor>>> Seznam()
    {
        var uporabnikId = TrenutniUporabnikId();

        var priljubljeni = await db.PriljubljeniRecepti.AsNoTracking()
            .Include(p => p.Recept).ThenInclude(r => r.Sestavine).ThenInclude(s => s.Zivilo)
            .Include(p => p.Recept).ThenInclude(r => r.Koraki)
            .Include(p => p.Recept).ThenInclude(r => r.PrehranskeOmejitve)
            .Where(p => p.UporabnikId == uporabnikId
                        && (p.Recept.AvtorId == uporabnikId || p.Recept.Javen))
            .OrderByDescending(p => p.DodanoOb).ThenByDescending(p => p.ReceptId)
            .AsSplitQuery()
            .ToListAsync();

        var recepti = priljubljeni.Select(p => p.Recept);
        return recepti.Select(ReceptOdgovor.Iz).ToList();
    }

    // GET api/priljubljeni/gospodinjstvo -> UZ-4.9 priljubljeni recepti vseh članov gospodinjstva,
    // najprej tisti, ki jih ima rad največ članov (dobra izhodišča za tedenski jedilnik, UZ-4.1)
    [HttpGet("gospodinjstvo")]
    public async Task<ActionResult<List<PriljubljenVGospodinjstvu>>> Gospodinjstvo()
    {
        var uporabnikId = TrenutniUporabnikId();
        var gospodinjstvoId = await db.Uporabniki.Where(u => u.Id == uporabnikId)
            .Select(u => u.GospodinjstvoId).FirstAsync();

        // tujih zasebnih receptov ne pokažemo, recepte članov gospodinjstva pa (skupen jedilnik)
        var zapisi = await db.PriljubljeniRecepti.AsNoTracking()
            .Where(p => p.Uporabnik.GospodinjstvoId == gospodinjstvoId
                        && (p.Recept.Javen || p.Recept.Avtor.GospodinjstvoId == gospodinjstvoId))
            .Select(p => new { p.ReceptId, p.Recept.Ime, p.Recept.CasPripraveMin, Clan = p.Uporabnik.Ime })
            .ToListAsync();

        return zapisi
            .GroupBy(z => new { z.ReceptId, z.Ime, z.CasPripraveMin })
            .Select(g => new PriljubljenVGospodinjstvu(g.Key.ReceptId, g.Key.Ime, g.Count(),
                g.Select(z => z.Clan).OrderBy(i => i).ToList(), g.Key.CasPripraveMin))
            .OrderByDescending(p => p.SteviloClanov).ThenBy(p => p.Recept)
            .ToList();
    }

    // POST api/priljubljeni/5 -> doda recept med priljubljene; če je že tam, ga ne doda še enkrat (200)
    [HttpPost("{receptId:int}")]
    public async Task<ActionResult<PriljubljenOdgovor>> Dodaj(int receptId)
    {
        var uporabnikId = TrenutniUporabnikId();
        var recept = await db.Recepti.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == receptId && (r.AvtorId == uporabnikId || r.Javen));
        if (recept is null) return NotFound();

        var obstojec = await db.PriljubljeniRecepti.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UporabnikId == uporabnikId && p.ReceptId == receptId);
        if (obstojec is not null)
            return Ok(new PriljubljenOdgovor(recept.Id, recept.Ime, true, obstojec.DodanoOb));

        var priljubljen = new PriljubljenRecept
        {
            UporabnikId = uporabnikId,
            ReceptId = recept.Id,
            DodanoOb = DateTime.UtcNow
        };
        db.PriljubljeniRecepti.Add(priljubljen);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // dva hkratna zahtevka: primarni ključ v bazi prepreči podvojen zapis
            return Ok(new PriljubljenOdgovor(recept.Id, recept.Ime, true, priljubljen.DodanoOb));
        }

        return CreatedAtAction(nameof(Seznam), null,
            new PriljubljenOdgovor(recept.Id, recept.Ime, false, priljubljen.DodanoOb));
    }

    // DELETE api/priljubljeni/5 -> odstrani recept iz priljubljenih (204), če ga tam ni -> 404
    [HttpDelete("{receptId:int}")]
    public async Task<IActionResult> Odstrani(int receptId)
    {
        var uporabnikId = TrenutniUporabnikId();
        var priljubljen = await db.PriljubljeniRecepti
            .FirstOrDefaultAsync(p => p.UporabnikId == uporabnikId && p.ReceptId == receptId);
        if (priljubljen is null) return NotFound();

        db.PriljubljeniRecepti.Remove(priljubljen);
        await db.SaveChangesAsync();
        return NoContent();
    }
}
