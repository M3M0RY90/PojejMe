using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Controllers.Uporabniki;

// UZ-1.10 Administracija: sistemske vloge in blokada računov
// prvega administratorja določa nastavitev Admin:Email (ob registraciji ali prijavi s to e-pošto račun postane administrator)
[ApiController]
[Authorize]
[Route("api/admin/uporabniki")]
public class AdminController(PojejMeDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AdminUporabnikOdgovor>>> Seznam()
    {
        if (!await JeAdmin()) return NiAdmin();

        var uporabniki = await db.Uporabniki.AsNoTracking().OrderBy(u => u.Id).ToListAsync();
        return uporabniki.Select(AdminUporabnikOdgovor.Iz).ToList();
    }

    [HttpPut("{id:int}/vloga")]
    public async Task<IActionResult> NastaviVlogo(int id, VlogaVnos vnos)
    {
        if (!await JeAdmin()) return NiAdmin();

        var uporabnik = await db.Uporabniki.FirstOrDefaultAsync(u => u.Id == id);
        if (uporabnik is null) return NotFound();

        var nova = vnos.Vloga!.Value;
        // zadnjemu administratorju ne smemo vzeti vloge, sicer sistem ostane brez upravljavca
        if (uporabnik.Vloga == SistemskaVloga.Administrator && nova != SistemskaVloga.Administrator
            && await SteviloAktivnihAdminov() <= 1)
            return ZadnjiAdmin();

        uporabnik.Vloga = nova;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("{id:int}/blokiran")]
    public async Task<IActionResult> NastaviBlokado(int id, BlokadaVnos vnos)
    {
        if (!await JeAdmin()) return NiAdmin();

        var uporabnik = await db.Uporabniki.FirstOrDefaultAsync(u => u.Id == id);
        if (uporabnik is null) return NotFound();

        var blokiran = vnos.Blokiran!.Value;
        if (blokiran)
        {
            if (uporabnik.Id == TrenutniId)
                return Problem(
                    title: "Sebe ne moreš blokirati",
                    statusCode: StatusCodes.Status409Conflict);

            if (uporabnik.Vloga == SistemskaVloga.Administrator && !uporabnik.Blokiran
                && await SteviloAktivnihAdminov() <= 1)
                return ZadnjiAdmin();

            // povečamo verzijo žetona, da blokiranemu uporabniku takoj prenehajo veljati vsi izdani žetoni
            if (!uporabnik.Blokiran) uporabnik.ZetonVerzija++;
        }

        uporabnik.Blokiran = blokiran;
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- pomožne metode ----------

    private int TrenutniId => int.Parse(User.FindFirstValue("sub")!);

    private Task<bool> JeAdmin() => db.Uporabniki.AnyAsync(u =>
        u.Id == TrenutniId && u.Vloga == SistemskaVloga.Administrator && !u.Blokiran);

    private Task<int> SteviloAktivnihAdminov() => db.Uporabniki.CountAsync(u =>
        u.Vloga == SistemskaVloga.Administrator && !u.Blokiran);

    private ObjectResult NiAdmin() => Problem(
        title: "Dovoljeno samo administratorju",
        statusCode: StatusCodes.Status403Forbidden);

    private ObjectResult ZadnjiAdmin() => Problem(
        title: "To je zadnji administrator",
        detail: "Najprej dodeli vlogo administratorja drugemu računu.",
        statusCode: StatusCodes.Status409Conflict);
}
