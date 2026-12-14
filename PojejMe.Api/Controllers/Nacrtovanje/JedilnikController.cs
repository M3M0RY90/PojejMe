using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Nacrtovanje;

// UZ-4.1 Tedenski jedilnik: načrt obrokov gospodinjstva po dnevih, kopiranje prejšnjih tednov
// UZ-4.10 Izvoz jedilnika: PDF in koledar (.ics)
// jedilnik pripada gospodinjstvu: vsi člani vidijo in urejajo istega
[ApiController]
[Authorize]
[Route("api/jedilnik")]
public class JedilnikController(PojejMeDbContext db) : ControllerBase
{
    // GET api/jedilnik?teden=2026-11-30 -> jedilnik tedna, v katerem je datum (privzeto tekoči teden)
    [HttpGet]
    public async Task<ActionResult<JedilnikOdgovor>> Pridobi([FromQuery] DateOnly? teden)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        return await SestaviJedilnik(uporabnik.GospodinjstvoId, teden);
    }

    // GET api/jedilnik/5 -> en obrok
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ObrokOdgovor>> Podrobno(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var obrok = await ObrokiGospodinjstva(uporabnik).AsNoTracking().FirstOrDefaultAsync(o => o.Id == id);
        return obrok is null ? NotFound() : ObrokOdgovor.Iz(obrok);
    }

    // POST api/jedilnik -> doda recept na dan in obrok
    [HttpPost]
    public async Task<ActionResult<ObrokOdgovor>> Dodaj(ObrokVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var recept = await db.Recepti.VidniZa(uporabnik).FirstOrDefaultAsync(r => r.Id == vnos.ReceptId);
        if (recept is null) return NeznanRecept();

        var obrok = new ObrokJedilnika
        {
            GospodinjstvoId = uporabnik.GospodinjstvoId,
            Datum = vnos.Datum!.Value,
            Obrok = vnos.Obrok!.Value,
            Recept = recept,
            SteviloPorcij = vnos.SteviloPorcij ?? recept.SteviloPorcij,
            Opomba = Ocisti(vnos.Opomba),
            Dodal = uporabnik,
            DodanoOb = DateTime.UtcNow
        };
        db.ObrokiJedilnika.Add(obrok);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(Podrobno), new { id = obrok.Id }, ObrokOdgovor.Iz(obrok));
    }

    // PUT api/jedilnik/5 -> premakne obrok na drug dan/obrok ali zamenja recept
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ObrokOdgovor>> Uredi(int id, ObrokVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var obrok = await ObrokiGospodinjstva(uporabnik).FirstOrDefaultAsync(o => o.Id == id);
        if (obrok is null) return NotFound();

        var recept = await db.Recepti.VidniZa(uporabnik).FirstOrDefaultAsync(r => r.Id == vnos.ReceptId);
        if (recept is null) return NeznanRecept();

        obrok.Datum = vnos.Datum!.Value;
        obrok.Obrok = vnos.Obrok!.Value;
        obrok.Recept = recept;
        obrok.SteviloPorcij = vnos.SteviloPorcij ?? recept.SteviloPorcij;
        obrok.Opomba = Ocisti(vnos.Opomba);
        await db.SaveChangesAsync();

        return ObrokOdgovor.Iz(obrok);
    }

    // DELETE api/jedilnik/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Izbrisi(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var obrok = await db.ObrokiJedilnika
            .FirstOrDefaultAsync(o => o.Id == id && o.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (obrok is null) return NotFound();

        db.ObrokiJedilnika.Remove(obrok);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // POST api/jedilnik/kopiraj -> obroke (in po želji razpored kuhanja) iz enega tedna prepiše v drugega
    // ponedeljek se prepiše na ponedeljek, torek na torek ...
    [HttpPost("kopiraj")]
    public async Task<ActionResult<KopiranjeOdgovor>> Kopiraj(KopiranjeVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var (izOd, izDo) = Jedilnik.Teden(vnos.IzTedna);
        var (vOd, vDo) = Jedilnik.Teden(vnos.VTeden);
        if (izOd == vOd)
        {
            ModelState.AddModelError(nameof(vnos.VTeden), "Ciljni teden mora biti drugačen od izvornega.");
            return ValidationProblem(ModelState);
        }

        var gospodinjstvoId = uporabnik.GospodinjstvoId;
        var zamik = vOd.DayNumber - izOd.DayNumber;

        var izvorni = await db.ObrokiJedilnika.AsNoTracking()
            .Where(o => o.GospodinjstvoId == gospodinjstvoId && o.Datum >= izOd && o.Datum <= izDo)
            .OrderBy(o => o.Datum).ThenBy(o => o.Obrok).ThenBy(o => o.Id)
            .ToListAsync();
        var ciljni = await db.ObrokiJedilnika
            .Where(o => o.GospodinjstvoId == gospodinjstvoId && o.Datum >= vOd && o.Datum <= vDo)
            .ToListAsync();

        if (vnos.Zamenjaj)
        {
            db.ObrokiJedilnika.RemoveRange(ciljni);
            ciljni = [];
        }

        int kopirano = 0, preskoceno = 0;
        foreach (var o in izvorni)
        {
            var datum = o.Datum.AddDays(zamik);
            // isti recept v istem terminu ne podvajamo
            if (ciljni.Any(c => c.Datum == datum && c.Obrok == o.Obrok && c.ReceptId == o.ReceptId))
            {
                preskoceno++;
                continue;
            }

            var kopija = new ObrokJedilnika
            {
                GospodinjstvoId = gospodinjstvoId,
                Datum = datum,
                Obrok = o.Obrok,
                ReceptId = o.ReceptId,
                SteviloPorcij = o.SteviloPorcij,
                Opomba = o.Opomba,
                DodalId = uporabnik.Id,
                DodanoOb = DateTime.UtcNow
            };
            db.ObrokiJedilnika.Add(kopija);
            ciljni.Add(kopija);
            kopirano++;
        }

        var kopiranoKuhanj = vnos.SKuhanjem
            ? await KopirajKuhanje(uporabnik, izOd, izDo, vOd, vDo, zamik, vnos.Zamenjaj)
            : 0;

        await db.SaveChangesAsync();

        var sporocilo = izvorni.Count == 0
            ? $"V tednu od {izOd:d. M. yyyy} ni obrokov, ničesar ni bilo kopirano."
            : $"Kopiranih obrokov: {kopirano}, preskočenih (že v jedilniku): {preskoceno}.";
        return new KopiranjeOdgovor(vOd, vDo, kopirano, preskoceno, kopiranoKuhanj, sporocilo);
    }

    // GET api/jedilnik/izvoz.pdf?teden=2026-11-30 -> UZ-4.10 jedilnik za tisk
    [HttpGet("izvoz.pdf")]
    [Produces("application/pdf")]
    public async Task<IActionResult> IzvozPdf([FromQuery] DateOnly? teden)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var jedilnik = await SestaviJedilnik(uporabnik.GospodinjstvoId, teden);
        var gospodinjstvo = await db.Gospodinjstva.AsNoTracking()
            .Where(g => g.Id == uporabnik.GospodinjstvoId).Select(g => g.Ime).FirstAsync();

        var pdf = IzvozJedilnika.Pdf(jedilnik, gospodinjstvo);
        return File(pdf, "application/pdf", $"jedilnik-{jedilnik.Od:yyyy-MM-dd}.pdf");
    }

    // GET api/jedilnik/izvoz.ics?teden=2026-11-30 -> UZ-4.10 obroki kot dogodki za koledar
    // (Google Koledar, Outlook, Apple Koledar); kdor kuha, dobi opomnik eno uro prej
    [HttpGet("izvoz.ics")]
    [Produces("text/calendar")]
    public async Task<IActionResult> IzvozIcs([FromQuery] DateOnly? teden)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var jedilnik = await SestaviJedilnik(uporabnik.GospodinjstvoId, teden);

        // sestavine receptov za opis dogodka
        var receptIdji = jedilnik.Dnevi.SelectMany(d => d.Obroki).Select(o => o.ReceptId).Distinct().ToList();
        var sestavine = (await db.SestavineReceptov.AsNoTracking()
                .Include(s => s.Zivilo)
                .Where(s => receptIdji.Contains(s.ReceptId))
                .OrderBy(s => s.Id)
                .ToListAsync())
            .GroupBy(s => s.ReceptId)
            .ToDictionary(g => g.Key, g => g.Select(s => $"{s.Kolicina:0.##} {s.Enota} {s.Zivilo.Ime}").ToList());

        var ics = IzvozJedilnika.Ics(jedilnik, sestavine, uporabnik.GospodinjstvoId, uporabnik.Id, DateTime.UtcNow);
        return File(ics, "text/calendar; charset=utf-8", $"jedilnik-{jedilnik.Od:yyyy-MM-dd}.ics");
    }

    // ---------- pomožne metode ----------

    private async Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return await db.Uporabniki.FindAsync(id);
    }

    private IQueryable<ObrokJedilnika> ObrokiGospodinjstva(Uporabnik uporabnik) => db.ObrokiJedilnika
        .Include(o => o.Recept).Include(o => o.Dodal)
        .Where(o => o.GospodinjstvoId == uporabnik.GospodinjstvoId);

    private async Task<JedilnikOdgovor> SestaviJedilnik(int gospodinjstvoId, DateOnly? teden)
    {
        var (od, @do) = Jedilnik.Teden(teden);

        var obroki = await db.ObrokiJedilnika.AsNoTracking()
            .Include(o => o.Recept).Include(o => o.Dodal)
            .Where(o => o.GospodinjstvoId == gospodinjstvoId && o.Datum >= od && o.Datum <= @do)
            .ToListAsync();
        var kuhanja = await db.DezurstvaKuhanja.AsNoTracking()
            .Include(d => d.Kuhar).Include(d => d.Dodelil)
            .Where(d => d.GospodinjstvoId == gospodinjstvoId && d.Datum >= od && d.Datum <= @do)
            .ToListAsync();

        var dnevi = Enumerable.Range(0, 7)
            .Select(i => od.AddDays(i))
            .Select(datum => new DanJedilnika(
                datum,
                Jedilnik.ImeDneva(datum),
                obroki.Where(o => o.Datum == datum).OrderBy(o => o.Obrok).ThenBy(o => o.Id)
                    .Select(ObrokOdgovor.Iz).ToList(),
                kuhanja.Where(d => d.Datum == datum).OrderBy(d => d.Obrok)
                    .Select(DezurstvoOdgovor.Iz).ToList()))
            .ToList();

        return new JedilnikOdgovor(od, @do, obroki.Count, dnevi);
    }

    // UZ-4.2: razpored kuhanja se kopira samo v proste termine in samo za člane, ki so še v gospodinjstvu
    private async Task<int> KopirajKuhanje(Uporabnik uporabnik, DateOnly izOd, DateOnly izDo,
        DateOnly vOd, DateOnly vDo, int zamik, bool zamenjaj)
    {
        var gospodinjstvoId = uporabnik.GospodinjstvoId;
        var clani = await db.Uporabniki.Where(u => u.GospodinjstvoId == gospodinjstvoId).Select(u => u.Id).ToListAsync();

        var izvorna = await db.DezurstvaKuhanja.AsNoTracking()
            .Where(d => d.GospodinjstvoId == gospodinjstvoId && d.Datum >= izOd && d.Datum <= izDo)
            .ToListAsync();
        var ciljna = await db.DezurstvaKuhanja
            .Where(d => d.GospodinjstvoId == gospodinjstvoId && d.Datum >= vOd && d.Datum <= vDo)
            .ToListAsync();

        if (zamenjaj)
        {
            db.DezurstvaKuhanja.RemoveRange(ciljna);
            ciljna = [];
        }

        var kopirano = 0;
        foreach (var d in izvorna.Where(d => clani.Contains(d.KuharId)))
        {
            var datum = d.Datum.AddDays(zamik);
            if (ciljna.Any(c => c.Datum == datum && c.Obrok == d.Obrok)) continue;

            var kopija = new DezurstvoKuhanja
            {
                GospodinjstvoId = gospodinjstvoId,
                Datum = datum,
                Obrok = d.Obrok,
                KuharId = d.KuharId,
                DodelilId = uporabnik.Id,
                DodeljenoOb = DateTime.UtcNow
            };
            db.DezurstvaKuhanja.Add(kopija);
            ciljna.Add(kopija);
            kopirano++;
        }

        return kopirano;
    }

    private static string? Ocisti(string? besedilo) => string.IsNullOrWhiteSpace(besedilo) ? null : besedilo.Trim();

    private ActionResult NeznanRecept()
    {
        ModelState.AddModelError(nameof(ObrokVnos.ReceptId), "Recept ne obstaja ali ga ne moreš videti.");
        return ValidationProblem(ModelState);
    }
}
