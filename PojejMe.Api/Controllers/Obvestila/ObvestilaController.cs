using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Obvestila;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Obvestila;

// UZ-1.9 Obvestila o izteku roka: obvestila v aplikaciji in povzetek po e-pošti
// ob branju seznama se manjkajoča obvestila ustvarijo sproti; ista logika teče tudi v opravilu v ozadju
[ApiController]
[Authorize]
[Route("api/obvestila")]
public class ObvestilaController(PojejMeDbContext db, ObvestilaStoritev storitev) : ControllerBase
{
    private int TrenutniId => int.Parse(User.FindFirstValue("sub")!);

    // ?neprebrana=true vrne samo neprebrana obvestila
    [HttpGet]
    public async Task<ActionResult<List<ObvestiloOdgovor>>> Seznam([FromQuery] bool neprebrana = false)
    {
        var uporabnik = await db.Uporabniki.FirstOrDefaultAsync(u => u.Id == TrenutniId);
        if (uporabnik is null) return Unauthorized();

        await storitev.UstvariManjkajoca(uporabnik);

        var poizvedba = db.Obvestila.AsNoTracking().Where(o => o.UporabnikId == uporabnik.Id);
        if (neprebrana) poizvedba = poizvedba.Where(o => !o.Prebrano);

        var obvestila = await poizvedba
            .OrderBy(o => o.Prebrano).ThenBy(o => o.RokUporabnosti).ThenBy(o => o.Id)
            .ToListAsync();
        return obvestila.Select(ObvestiloOdgovor.Iz).ToList();
    }

    [HttpPut("{id:int}/prebrano")]
    public async Task<IActionResult> OznaciKotPrebrano(int id)
    {
        // tuje obvestilo se ne vidi, zato zanj vrnemo 404
        var obvestilo = await db.Obvestila.FirstOrDefaultAsync(o => o.Id == id && o.UporabnikId == TrenutniId);
        if (obvestilo is null) return NotFound();

        obvestilo.Prebrano = true;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("nastavitve")]
    public async Task<ActionResult<NastavitveOdgovor>> Nastavitve()
    {
        var uporabnik = await db.Uporabniki.FirstOrDefaultAsync(u => u.Id == TrenutniId);
        return uporabnik is null
            ? Unauthorized()
            : new NastavitveOdgovor(uporabnik.ObvestilaDniVnaprej, uporabnik.ObvestilaEPosta);
    }

    [HttpPut("nastavitve")]
    public async Task<ActionResult<NastavitveOdgovor>> NastaviNastavitve(NastavitveVnos vnos)
    {
        var uporabnik = await db.Uporabniki.FirstOrDefaultAsync(u => u.Id == TrenutniId);
        if (uporabnik is null) return Unauthorized();

        uporabnik.ObvestilaDniVnaprej = vnos.DniVnaprej;
        uporabnik.ObvestilaEPosta = vnos.EPosta;
        await db.SaveChangesAsync();

        return new NastavitveOdgovor(uporabnik.ObvestilaDniVnaprej, uporabnik.ObvestilaEPosta);
    }

    // za demonstracijo: požene isto logiko kot opravilo v ozadju, vendar samo za prijavljenega uporabnika
    // e-pošta se pošlje samo, če je vklopljena in je ponudnik (Smtp:*) nastavljen
    [HttpPost("e-posta/poslji-zdaj")]
    public async Task<IActionResult> PosljiZdaj()
    {
        var uporabnik = await db.Uporabniki.FirstOrDefaultAsync(u => u.Id == TrenutniId);
        if (uporabnik is null) return Unauthorized();

        await storitev.UstvariManjkajoca(uporabnik);
        await storitev.PosljiPovzetek(uporabnik);
        return NoContent();
    }
}
