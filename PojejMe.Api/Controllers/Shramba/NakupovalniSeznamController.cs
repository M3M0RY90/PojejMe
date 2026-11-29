using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Shramba;

// UZ-2.9 Nakupovalni seznam (osnovni pregled je nastal pri UZ-3.8)
// seznam pripada gospodinjstvu: vsi člani vidijo in urejajo isti seznam
[ApiController]
[Route("api/nakupovalni-seznam")]
public class NakupovalniSeznamController(PojejMeDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<PostavkaSeznamaOdgovor>>> Seznam(
        [FromHeader(Name = "X-Uporabnik-Id")] int? uporabnikId)
    {
        var uporabnik = await TrenutniUporabnik.Nalozi(db, User, uporabnikId);
        if (uporabnik is null) return NeznanUporabnik();

        var postavke = await db.PostavkeNakupovalnegaSeznama.AsNoTracking()
            .Include(p => p.Zivilo)
            .Where(p => p.GospodinjstvoId == uporabnik.GospodinjstvoId)
            .OrderBy(p => p.Id)
            .ToListAsync();

        return postavke.Select(PostavkaSeznamaOdgovor.Iz).ToList();
    }

    // ročni vnos izdelka s količino (pogoj 1)
    [HttpPost]
    public async Task<ActionResult<PostavkaSeznamaOdgovor>> Dodaj(
        PostavkaSeznamaVnos vnos, [FromHeader(Name = "X-Uporabnik-Id")] int? uporabnikId)
    {
        var uporabnik = await TrenutniUporabnik.Nalozi(db, User, uporabnikId);
        if (uporabnik is null) return NeznanUporabnik();

        var zivilo = await db.Zivila.FindAsync(vnos.ZiviloId);
        if (zivilo is null)
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(vnos.ZiviloId)] = ["Živilo ne obstaja v bazi živil."]
            }));

        // isto živilo je na seznamu lahko samo enkrat (pogoj 3)
        var obstojeca = await db.PostavkeNakupovalnegaSeznama
            .FirstOrDefaultAsync(p => p.GospodinjstvoId == uporabnik.GospodinjstvoId && p.ZiviloId == vnos.ZiviloId);
        if (obstojeca is not null)
            return Problem(
                title: "Že na seznamu",
                detail: $"{zivilo.Ime} je že na nakupovalnem seznamu (postavka {obstojeca.Id}).",
                statusCode: StatusCodes.Status409Conflict);

        var postavka = new PostavkaNakupovalnegaSeznama
        {
            GospodinjstvoId = uporabnik.GospodinjstvoId,
            Zivilo = zivilo,
            Kolicina = vnos.Kolicina,
            Enota = vnos.Enota!.Value,
            DodanoOb = DateTime.UtcNow
        };
        db.PostavkeNakupovalnegaSeznama.Add(postavka);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(Seznam), null, PostavkaSeznamaOdgovor.Iz(postavka));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Odstrani(int id, [FromHeader(Name = "X-Uporabnik-Id")] int? uporabnikId)
    {
        var uporabnik = await TrenutniUporabnik.Nalozi(db, User, uporabnikId);
        if (uporabnik is null) return NeznanUporabnik();

        // postavke drugega gospodinjstva se ne vidi, zato zanjo vrnemo 404
        var postavka = await db.PostavkeNakupovalnegaSeznama
            .FirstOrDefaultAsync(p => p.Id == id && p.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (postavka is null) return NotFound();

        db.PostavkeNakupovalnegaSeznama.Remove(postavka);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private ObjectResult NeznanUporabnik() => Problem(
        title: "Neznan uporabnik", detail: TrenutniUporabnik.NeznanDetail, statusCode: StatusCodes.Status401Unauthorized);
}
