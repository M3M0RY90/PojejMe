using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Controllers.Uporabniki;

// UZ-1.3 Gospodinjstvo: skupna shramba za več oseb, povabilo članov s kodo
// uporabnik je naenkrat član samo enega gospodinjstva (Uporabnik.GospodinjstvoId je obvezen),
// zato ustvarjanje in pridružitev uporabnika PREMAKNETA v drugo gospodinjstvo
[ApiController]
[Authorize]
[Route("api/gospodinjstvo")]
public class GospodinjstvoController(PojejMeDbContext db) : ControllerBase
{
    private static readonly TimeSpan VeljavnostKode = TimeSpan.FromDays(7);

    // brez zamenljivih znakov (0/O, 1/I), da se koda lažje prepiše
    private const string ZnakiKode = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    // ---------- branje ----------

    [HttpGet]
    public async Task<ActionResult<GospodinjstvoOdgovor>> Pridobi()
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        return await SestaviOdgovor(uporabnik.GospodinjstvoId);
    }

    // ---------- ustvarjanje in povabilo ----------

    [HttpPost]
    public async Task<ActionResult<GospodinjstvoOdgovor>> Ustvari(GospodinjstvoVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var staroId = uporabnik.GospodinjstvoId;
        var novo = new Gospodinjstvo
        {
            Ime = vnos.Ime.Trim(),
            Koda = await NovaKoda(),
            KodaPoteceOb = DateTime.UtcNow.Add(VeljavnostKode)
        };

        // uporabnika preselimo v novo gospodinjstvo; EF ga ustvari in nastavi tuji ključ v enem shranjevanju
        uporabnik.Gospodinjstvo = novo;
        await db.SaveChangesAsync();
        await OdstraniPraznoGospodinjstvo(staroId);

        return Created("/api/gospodinjstvo", await SestaviOdgovor(novo.Id));
    }

    // nova koda za povabilo; prejšnja preneha veljati
    // (kdo sme ustvariti kodo, bomo omejili z vlogami v UZ-1.4)
    [HttpPost("koda")]
    public async Task<ActionResult<GospodinjstvoOdgovor>> NovaKodaZaPovabilo()
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var gospodinjstvo = await db.Gospodinjstva.FindAsync(uporabnik.GospodinjstvoId);
        if (gospodinjstvo is null) return Unauthorized();

        gospodinjstvo.Koda = await NovaKoda();
        gospodinjstvo.KodaPoteceOb = DateTime.UtcNow.Add(VeljavnostKode);
        await db.SaveChangesAsync();

        return await SestaviOdgovor(gospodinjstvo.Id);
    }

    [HttpPost("pridruzi")]
    public async Task<ActionResult<GospodinjstvoOdgovor>> Pridruzi(PridruzitevVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var koda = vnos.Koda.Trim().ToUpperInvariant();
        var gospodinjstvo = await db.Gospodinjstva.FirstOrDefaultAsync(g => g.Koda == koda);

        // vrstni red preverjanj: neznana koda (404), potekla koda (410), že član (409)
        if (gospodinjstvo is null)
            return Problem(
                title: "Koda ne obstaja",
                detail: "Preveri, ali si kodo prepisal pravilno.",
                statusCode: StatusCodes.Status404NotFound);

        if (gospodinjstvo.KodaPoteceOb is null || gospodinjstvo.KodaPoteceOb <= DateTime.UtcNow)
            return Problem(
                title: "Koda je potekla",
                detail: "Prosi člana gospodinjstva, naj ustvari novo kodo.",
                statusCode: StatusCodes.Status410Gone);

        if (gospodinjstvo.Id == uporabnik.GospodinjstvoId)
            return Problem(
                title: "Že si član tega gospodinjstva",
                statusCode: StatusCodes.Status409Conflict);

        var staroId = uporabnik.GospodinjstvoId;
        uporabnik.GospodinjstvoId = gospodinjstvo.Id;
        await db.SaveChangesAsync();
        await OdstraniPraznoGospodinjstvo(staroId);

        return await SestaviOdgovor(gospodinjstvo.Id);
    }

    // ---------- pomožne metode ----------

    private Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return db.Uporabniki.FirstOrDefaultAsync(u => u.Id == id);
    }

    // koda je 8 znakov iz omejenega nabora; iščemo, dokler ne najdemo proste (enoličnost zagotavlja še indeks v bazi)
    private async Task<string> NovaKoda()
    {
        while (true)
        {
            var koda = new string(Enumerable.Range(0, 8)
                .Select(_ => ZnakiKode[RandomNumberGenerator.GetInt32(ZnakiKode.Length)])
                .ToArray());

            if (!await db.Gospodinjstva.AnyAsync(g => g.Koda == koda)) return koda;
        }
    }

    // staro gospodinjstvo izbrišemo samo, če je prazno in v njem ni nobene zaloge; sicer bi izgubili podatke
    private async Task OdstraniPraznoGospodinjstvo(int gospodinjstvoId)
    {
        var imaClane = await db.Uporabniki.AnyAsync(u => u.GospodinjstvoId == gospodinjstvoId);
        var imaZaloge = await db.ZalogeShrambe.AnyAsync(z => z.GospodinjstvoId == gospodinjstvoId);
        if (imaClane || imaZaloge) return;

        var staro = await db.Gospodinjstva.FindAsync(gospodinjstvoId);
        if (staro is null) return;

        db.Gospodinjstva.Remove(staro);
        await db.SaveChangesAsync();
    }

    // kodo pokažemo samo, če je še veljavna
    private async Task<GospodinjstvoOdgovor> SestaviOdgovor(int gospodinjstvoId)
    {
        var g = await db.Gospodinjstva.Include(x => x.Clani).FirstAsync(x => x.Id == gospodinjstvoId);
        var veljavna = g.KodaPoteceOb > DateTime.UtcNow;

        return new GospodinjstvoOdgovor(
            g.Id,
            g.Ime,
            g.Clani.OrderBy(c => c.Id).Select(c => new ClanOdgovor(c.Id, c.Ime)).ToList(),
            veljavna ? g.Koda : null,
            veljavna ? g.KodaPoteceOb : null);
    }
}
