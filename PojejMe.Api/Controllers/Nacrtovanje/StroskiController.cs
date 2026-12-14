using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Nacrtovanje;

// UZ-4.4 Delitev stroškov hrane: nakupi gospodinjstva, mesečni pregled in delitev med člane
[ApiController]
[Authorize]
[Route("api/stroski")]
public class StroskiController(PojejMeDbContext db) : ControllerBase
{
    // GET api/stroski?mesec=2026-11 -> nakupi meseca (privzeto tekočega), najnovejši najprej
    [HttpGet]
    public async Task<ActionResult<List<NakupOdgovor>>> Seznam([FromQuery] string? mesec)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();
        if (!PreberiMesec(mesec, out var od)) return NeveljavenMesec();

        var nakupi = await NakupiMeseca(uporabnik.GospodinjstvoId, od)
            .OrderByDescending(n => n.Datum).ThenByDescending(n => n.Id)
            .ToListAsync();
        return nakupi.Select(NakupOdgovor.Iz).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<NakupOdgovor>> Podrobno(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var nakup = await db.Nakupi.AsNoTracking().Include(n => n.Zivilo).Include(n => n.Placnik)
            .FirstOrDefaultAsync(n => n.Id == id && n.GospodinjstvoId == uporabnik.GospodinjstvoId);
        return nakup is null ? NotFound() : NakupOdgovor.Iz(nakup);
    }

    // POST api/stroski -> zabeleži nakup, ki ga je plačal prijavljeni član
    [HttpPost]
    public async Task<ActionResult<NakupOdgovor>> Dodaj(NakupVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var opis = vnos.Opis?.Trim();
        var zivilo = vnos.ZiviloId is null ? null : await db.Zivila.FindAsync(vnos.ZiviloId);
        if (vnos.ZiviloId is not null && zivilo is null)
            ModelState.AddModelError(nameof(vnos.ZiviloId), "Živilo ne obstaja v bazi živil.");
        if (string.IsNullOrEmpty(opis) && vnos.ZiviloId is null)
            ModelState.AddModelError(nameof(vnos.Opis), "Vpiši opis nakupa ali izberi živilo.");
        if ((vnos.Kolicina is null) != (vnos.Enota is null))
            ModelState.AddModelError(nameof(vnos.Kolicina), "Količino in enoto vpiši skupaj.");
        if (vnos.Datum > Svezost.Danes())
            ModelState.AddModelError(nameof(vnos.Datum), "Datum nakupa ne sme biti v prihodnosti.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var nakup = new Nakup
        {
            GospodinjstvoId = uporabnik.GospodinjstvoId,
            Placnik = uporabnik,
            Opis = string.IsNullOrEmpty(opis) ? zivilo!.Ime : opis,
            Zivilo = zivilo,
            Kolicina = vnos.Kolicina,
            Enota = vnos.Enota,
            Cena = Math.Round(vnos.Cena!.Value, 2),
            Datum = vnos.Datum ?? Svezost.Danes(),
            Skupen = vnos.Skupen,
            DodanoOb = DateTime.UtcNow
        };
        db.Nakupi.Add(nakup);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(Podrobno), new { id = nakup.Id }, NakupOdgovor.Iz(nakup));
    }

    // DELETE api/stroski/5 -> nakup lahko izbriše samo tisti, ki ga je plačal
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Izbrisi(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var nakup = await db.Nakupi.FirstOrDefaultAsync(n => n.Id == id && n.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (nakup is null) return NotFound();
        if (nakup.PlacnikId != uporabnik.Id)
            return Problem(title: "Tuj nakup", detail: "Nakup lahko izbriše samo član, ki ga je plačal.",
                statusCode: StatusCodes.Status403Forbidden);

        db.Nakupi.Remove(nakup);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // GET api/stroski/mesecno?mesec=2026-11 -> skupni in osebni stroški, delež vsakega člana in poravnava
    [HttpGet("mesecno")]
    public async Task<ActionResult<MesecniStroskiOdgovor>> Mesecno([FromQuery] string? mesec)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();
        if (!PreberiMesec(mesec, out var od)) return NeveljavenMesec();

        var gospodinjstvoId = uporabnik.GospodinjstvoId;
        var nakupi = await NakupiMeseca(gospodinjstvoId, od).Include(n => n.Zivilo!.Skupina).ToListAsync();
        var clani = await db.Uporabniki.AsNoTracking()
            .Where(u => u.GospodinjstvoId == gospodinjstvoId)
            .Select(u => new DelitevStroskov.Clan(u.Id, u.Ime))
            .ToListAsync();

        var prejsnji = od.AddMonths(-1);
        var skupajPrej = await db.Nakupi
            .Where(n => n.GospodinjstvoId == gospodinjstvoId && n.Datum >= prejsnji && n.Datum < od)
            .SumAsync(n => (decimal?)n.Cena) ?? 0;

        var (poClanih, poravnave) = DelitevStroskov.Razdeli(nakupi, clani);
        var poSkupinah = nakupi
            .GroupBy(n => n.Zivilo?.Skupina.Ime ?? "Brez živila")
            .Select(g => new StrosekSkupine(g.Key, g.Sum(n => n.Cena)))
            .OrderByDescending(s => s.Znesek).ThenBy(s => s.Skupina)
            .ToList();

        return new MesecniStroskiOdgovor(
            od.ToString("yyyy-MM"),
            nakupi.Sum(n => n.Cena),
            nakupi.Where(n => n.Skupen).Sum(n => n.Cena),
            nakupi.Where(n => !n.Skupen).Sum(n => n.Cena),
            nakupi.Count,
            skupajPrej,
            poClanih,
            poravnave,
            poSkupinah);
    }

    // ---------- pomožne metode ----------

    private async Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return await db.Uporabniki.FindAsync(id);
    }

    private IQueryable<Nakup> NakupiMeseca(int gospodinjstvoId, DateOnly od)
    {
        var @do = od.AddMonths(1);
        return db.Nakupi.AsNoTracking()
            .Include(n => n.Zivilo).Include(n => n.Placnik)
            .Where(n => n.GospodinjstvoId == gospodinjstvoId && n.Datum >= od && n.Datum < @do);
    }

    // mesec v obliki LLLL-MM (npr. 2026-11); brez vrednosti tekoči mesec
    private static bool PreberiMesec(string? mesec, out DateOnly prviDan)
    {
        var danes = Svezost.Danes();
        prviDan = new DateOnly(danes.Year, danes.Month, 1);
        if (string.IsNullOrWhiteSpace(mesec)) return true;

        if (!DateOnly.TryParseExact(mesec.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return false;
        prviDan = d;
        return true;
    }

    private ActionResult NeveljavenMesec()
    {
        ModelState.AddModelError("mesec", "Mesec mora biti v obliki LLLL-MM, npr. 2026-11.");
        return ValidationProblem(ModelState);
    }
}
