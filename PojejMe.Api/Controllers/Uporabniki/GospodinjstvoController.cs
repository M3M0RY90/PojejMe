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

        if (await LastnikBiPustilClane(uporabnik)) return LastnikNeMoreOditi();

        var staroId = uporabnik.GospodinjstvoId;
        var novo = new Gospodinjstvo
        {
            Ime = vnos.Ime.Trim(),
            Koda = await NovaKoda(),
            KodaPoteceOb = DateTime.UtcNow.Add(VeljavnostKode)
        };

        // uporabnika preselimo v novo gospodinjstvo; EF ga ustvari in nastavi tuji ključ v enem shranjevanju
        uporabnik.Gospodinjstvo = novo;
        uporabnik.JeLastnik = true; // ustanovitelj je lastnik novega gospodinjstva
        await SprostiOsebnaZivila(uporabnik.Id, staroId);
        await db.SaveChangesAsync();
        await OdstraniPraznoGospodinjstvo(staroId);

        return Created("/api/gospodinjstvo", await SestaviOdgovor(novo.Id));
    }

    // nova koda za povabilo; prejšnja preneha veljati
    // UZ-1.4: kodo lahko ustvari samo lastnik, da ima nadzor nad tem, kdo vstopa
    [HttpPost("koda")]
    public async Task<ActionResult<GospodinjstvoOdgovor>> NovaKodaZaPovabilo()
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();
        if (!uporabnik.JeLastnik) return SamoLastnik();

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

        if (await LastnikBiPustilClane(uporabnik)) return LastnikNeMoreOditi();

        var staroId = uporabnik.GospodinjstvoId;
        uporabnik.GospodinjstvoId = gospodinjstvo.Id;
        uporabnik.JeLastnik = false; // v tujem gospodinjstvu je navaden član
        await SprostiOsebnaZivila(uporabnik.Id, staroId);
        await db.SaveChangesAsync();
        await OdstraniPraznoGospodinjstvo(staroId);

        return await SestaviOdgovor(gospodinjstvo.Id);
    }

    // ---------- UZ-1.4 člani in vloge ----------

    [HttpGet("clani")]
    public async Task<ActionResult<List<ClanOdgovor>>> Clani()
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        return await db.Uporabniki
            .Where(u => u.GospodinjstvoId == uporabnik.GospodinjstvoId)
            .OrderBy(u => u.Id)
            .Select(u => new ClanOdgovor(u.Id, u.Ime, u.JeLastnik))
            .ToListAsync();
    }

    // lastnik odstrani člana; ta dobi novo osebno gospodinjstvo (vsak uporabnik mora imeti gospodinjstvo),
    // zato ne vidi več skupne shrambe
    [HttpDelete("clani/{id:int}")]
    public async Task<IActionResult> OdstraniClana(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();
        if (!uporabnik.JeLastnik) return SamoLastnik();

        if (id == uporabnik.Id)
            return Problem(
                title: "Sebe ne moreš odstraniti",
                detail: "Prenesi lastništvo na drugega člana ali pokliči POST /api/gospodinjstvo/zapusti.",
                statusCode: StatusCodes.Status409Conflict);

        // član drugega gospodinjstva za lastnika ne obstaja (404, ne 403, da ne razkrijemo tujih uporabnikov)
        var clan = await db.Uporabniki.FirstOrDefaultAsync(
            u => u.Id == id && u.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (clan is null)
            return Problem(title: "Član ne obstaja", statusCode: StatusCodes.Status404NotFound);

        clan.Gospodinjstvo = new Gospodinjstvo { Ime = $"Gospodinjstvo {clan.Ime}" };
        clan.JeLastnik = true;
        await db.SaveChangesAsync();

        return NoContent();
    }

    // lastnik preda vlogo drugemu članu in sam postane navaden član
    [HttpPost("prenos-lastnistva")]
    public async Task<IActionResult> PrenesiLastnistvo(PrenosVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();
        if (!uporabnik.JeLastnik) return SamoLastnik();

        if (vnos.UporabnikId == uporabnik.Id)
            return Problem(title: "Si že lastnik", statusCode: StatusCodes.Status409Conflict);

        var novi = await db.Uporabniki.FirstOrDefaultAsync(
            u => u.Id == vnos.UporabnikId && u.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (novi is null)
            return Problem(
                title: "Član ne obstaja",
                detail: "Lastništvo lahko preneseš samo na člana svojega gospodinjstva.",
                statusCode: StatusCodes.Status404NotFound);

        uporabnik.JeLastnik = false;
        novi.JeLastnik = true;
        await db.SaveChangesAsync();

        return NoContent();
    }

    // član (ali lastnik, ki je sam) zapusti gospodinjstvo in dobi novo osebno
    [HttpPost("zapusti")]
    public async Task<ActionResult<GospodinjstvoOdgovor>> Zapusti()
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        if (await LastnikBiPustilClane(uporabnik)) return LastnikNeMoreOditi();

        var staroId = uporabnik.GospodinjstvoId;
        var novo = new Gospodinjstvo { Ime = $"Gospodinjstvo {uporabnik.Ime}" };
        uporabnik.Gospodinjstvo = novo;
        uporabnik.JeLastnik = true;
        await db.SaveChangesAsync();
        await OdstraniPraznoGospodinjstvo(staroId);

        return Created("/api/gospodinjstvo", await SestaviOdgovor(novo.Id));
    }

    // ---------- pomožne metode ----------

    // lastnik, ki ima v gospodinjstvu še druge člane, ga ne sme zapustiti, dokler ne prenese lastništva
    private Task<bool> LastnikBiPustilClane(Uporabnik uporabnik) =>
        uporabnik.JeLastnik
            ? db.Uporabniki.AnyAsync(u => u.GospodinjstvoId == uporabnik.GospodinjstvoId && u.Id != uporabnik.Id)
            : Task.FromResult(false);

    private ObjectResult LastnikNeMoreOditi() => Problem(
        title: "Lastnik ne more zapustiti gospodinjstva",
        detail: "Najprej prenesi lastništvo z POST /api/gospodinjstvo/prenos-lastnistva.",
        statusCode: StatusCodes.Status409Conflict);

    private ObjectResult SamoLastnik() => Problem(
        title: "Dovoljeno samo lastniku gospodinjstva",
        statusCode: StatusCodes.Status403Forbidden);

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

    // UZ-4.3: osebna živila, ki jih uporabnik pusti v starem gospodinjstvu, postanejo skupna,
    // sicer jih nihče več ne bi mogel porabiti
    private async Task SprostiOsebnaZivila(int uporabnikId, int gospodinjstvoId)
    {
        var osebna = await db.ZalogeShrambe
            .Where(z => z.GospodinjstvoId == gospodinjstvoId && z.LastnikId == uporabnikId)
            .ToListAsync();
        foreach (var z in osebna) z.LastnikId = null;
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
            g.Clani.OrderBy(c => c.Id).Select(c => new ClanOdgovor(c.Id, c.Ime, c.JeLastnik)).ToList(),
            veljavna ? g.Koda : null,
            veljavna ? g.KodaPoteceOb : null);
    }
}
