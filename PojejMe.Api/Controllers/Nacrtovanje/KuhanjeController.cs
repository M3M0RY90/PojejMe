using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Nacrtovanje;

// UZ-4.2 Razpored kuhanja: kdo kuha kateri obrok, opomniki in zamenjave med člani gospodinjstva
// termin je dan + obrok, enak kot v tedenskem jedilniku (UZ-4.1)
[ApiController]
[Authorize]
[Route("api/kuhanje")]
public class KuhanjeController(PojejMeDbContext db) : ControllerBase
{
    // ---------- razpored ----------

    // GET api/kuhanje?teden=2026-11-30 -> razpored kuhanja tedna
    [HttpGet]
    public async Task<ActionResult<List<DezurstvoOdgovor>>> Seznam([FromQuery] DateOnly? teden)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var (od, @do) = Jedilnik.Teden(teden);
        var dezurstva = await DezurstvaGospodinjstva(uporabnik).AsNoTracking()
            .Where(d => d.Datum >= od && d.Datum <= @do)
            .OrderBy(d => d.Datum).ThenBy(d => d.Obrok)
            .ToListAsync();

        return dezurstva.Select(DezurstvoOdgovor.Iz).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DezurstvoOdgovor>> Podrobno(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var dezurstvo = await DezurstvaGospodinjstva(uporabnik).AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
        return dezurstvo is null ? NotFound() : DezurstvoOdgovor.Iz(dezurstvo);
    }

    // POST api/kuhanje -> dodeli kuhanje članu; če je termin že dodeljen, ga prerazporedi (200)
    [HttpPost]
    public async Task<ActionResult<DezurstvoOdgovor>> Dodeli(DezurstvoVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var kuhar = await db.Uporabniki
            .FirstOrDefaultAsync(u => u.Id == vnos.KuharId && u.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (kuhar is null)
        {
            ModelState.AddModelError(nameof(vnos.KuharId), "Kuhar mora biti član tvojega gospodinjstva.");
            return ValidationProblem(ModelState);
        }

        var datum = vnos.Datum!.Value;
        var obrok = vnos.Obrok!.Value;
        var dezurstvo = await DezurstvaGospodinjstva(uporabnik)
            .FirstOrDefaultAsync(d => d.Datum == datum && d.Obrok == obrok);
        var novo = dezurstvo is null;

        if (dezurstvo is null)
        {
            dezurstvo = new DezurstvoKuhanja
            {
                GospodinjstvoId = uporabnik.GospodinjstvoId,
                Datum = datum,
                Obrok = obrok
            };
            db.DezurstvaKuhanja.Add(dezurstvo);
        }
        else if (dezurstvo.KuharId != kuhar.Id)
        {
            // prerazporeditev: odprte prošnje za zamenjavo tega termina niso več smiselne
            await PrekliciCakajoce([dezurstvo.Id]);
        }

        dezurstvo.Kuhar = kuhar;
        dezurstvo.Dodelil = uporabnik;
        dezurstvo.DodeljenoOb = DateTime.UtcNow;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // hkratna dodelitev istega termina: enolični indeks v bazi prepreči drugega kuharja
            return Problem(title: "Termin je že dodeljen", detail: "Osveži razpored in poskusi znova.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var odgovor = DezurstvoOdgovor.Iz(dezurstvo);
        return novo ? CreatedAtAction(nameof(Podrobno), new { id = dezurstvo.Id }, odgovor) : odgovor;
    }

    // DELETE api/kuhanje/5 -> termin nima več kuharja
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Odstrani(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var dezurstvo = await db.DezurstvaKuhanja
            .FirstOrDefaultAsync(d => d.Id == id && d.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (dezurstvo is null) return NotFound();

        db.DezurstvaKuhanja.Remove(dezurstvo);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // POST api/kuhanje/samodejno -> obroke iz jedilnika, ki še nimajo kuharja, enakomerno razdeli med člane
    // najprej dobi termin tisti, ki ima v tem tednu najmanj kuhanj
    [HttpPost("samodejno")]
    public async Task<ActionResult<SamodejniRazporedOdgovor>> Samodejno(SamodejniRazporedVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var gospodinjstvoId = uporabnik.GospodinjstvoId;
        var (od, @do) = Jedilnik.Teden(vnos.Teden);

        var clani = await db.Uporabniki.Where(u => u.GospodinjstvoId == gospodinjstvoId).OrderBy(u => u.Id).ToListAsync();
        var obstojeca = await db.DezurstvaKuhanja
            .Where(d => d.GospodinjstvoId == gospodinjstvoId && d.Datum >= od && d.Datum <= @do)
            .ToListAsync();
        var termini = await db.ObrokiJedilnika
            .Where(o => o.GospodinjstvoId == gospodinjstvoId && o.Datum >= od && o.Datum <= @do)
            .Select(o => new { o.Datum, o.Obrok })
            .Distinct()
            .ToListAsync();

        var prosti = termini
            .Where(t => !obstojeca.Any(d => d.Datum == t.Datum && d.Obrok == t.Obrok))
            .OrderBy(t => t.Datum).ThenBy(t => t.Obrok)
            .ToList();

        var stevilo = clani.ToDictionary(c => c.Id, c => obstojeca.Count(d => d.KuharId == c.Id));
        var dodeljena = new List<DezurstvoKuhanja>();
        foreach (var t in prosti)
        {
            var kuhar = clani.OrderBy(c => stevilo[c.Id]).ThenBy(c => c.Id).First();
            stevilo[kuhar.Id]++;

            var d = new DezurstvoKuhanja
            {
                GospodinjstvoId = gospodinjstvoId,
                Datum = t.Datum,
                Obrok = t.Obrok,
                Kuhar = kuhar,
                Dodelil = uporabnik,
                DodeljenoOb = DateTime.UtcNow
            };
            db.DezurstvaKuhanja.Add(d);
            dodeljena.Add(d);
        }
        await db.SaveChangesAsync();

        var sporocilo = termini.Count == 0
            ? "V jedilniku tega tedna ni obrokov. Najprej dodaj obroke (POST /api/jedilnik)."
            : $"Dodeljenih terminov: {dodeljena.Count}, že dodeljenih: {termini.Count - prosti.Count}.";
        return new SamodejniRazporedOdgovor(od, @do, dodeljena.Select(DezurstvoOdgovor.Iz).ToList(), sporocilo);
    }

    // ---------- opomniki ----------

    // GET api/kuhanje/opomniki?dni=2 -> moja kuhanja od danes do čez "dni" dni, z manjkajočimi sestavinami
    // (UZ-3.8) za načrtovane recepte, in prošnje za zamenjavo, ki čakajo na moj odgovor
    [HttpGet("opomniki")]
    public async Task<ActionResult<OpomnikiOdgovor>> Opomniki([FromQuery] int dni = 2)
    {
        if (dni is < 0 or > 14)
        {
            ModelState.AddModelError(nameof(dni), "Število dni mora biti med 0 in 14.");
            return ValidationProblem(ModelState);
        }

        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var danes = Svezost.Danes();
        var meja = danes.AddDays(dni);
        var moja = await db.DezurstvaKuhanja.AsNoTracking()
            .Where(d => d.KuharId == uporabnik.Id && d.GospodinjstvoId == uporabnik.GospodinjstvoId
                        && d.Datum >= danes && d.Datum <= meja)
            .OrderBy(d => d.Datum).ThenBy(d => d.Obrok)
            .ToListAsync();

        var datumi = moja.Select(d => d.Datum).Distinct().ToList();
        var obroki = await db.ObrokiJedilnika.AsNoTracking()
            .Include(o => o.Recept).ThenInclude(r => r.Sestavine).ThenInclude(s => s.Zivilo)
            .Where(o => o.GospodinjstvoId == uporabnik.GospodinjstvoId && datumi.Contains(o.Datum))
            .AsSplitQuery()
            .ToListAsync();

        // kuhar lahko porabi skupna živila in svoja osebna živila (UZ-4.3)
        var zaloge = await db.ZalogeShrambe.AsNoTracking()
            .DostopneZa(uporabnik)
            .Where(z => z.RokUporabnosti == null || z.RokUporabnosti >= danes)
            .ToListAsync();

        var opomniki = new List<OpomnikKuhanja>();
        foreach (var d in moja)
        {
            var vTerminu = obroki.Where(o => o.Datum == d.Datum && o.Obrok == d.Obrok).OrderBy(o => o.Id).ToList();
            var zdruzen = Jedilnik.Zdruzi("termin", vTerminu.Select(o => (o.Recept, o.SteviloPorcij)));
            var manjka = ManjkajoceSestavine.Izracunaj(zdruzen, zaloge);
            var dniDo = d.Datum.DayNumber - danes.DayNumber;

            opomniki.Add(new OpomnikKuhanja(d.Id, d.Datum, Jedilnik.ImeDneva(d.Datum), d.Obrok, dniDo,
                vTerminu.Select(o => o.Recept.Ime).ToList(), manjka,
                Sporocilo(d.Obrok, dniDo, vTerminu.Count, manjka.Count)));
        }

        var cakajoce = await Zamenjave()
            .Where(z => z.PrejemnikId == uporabnik.Id && z.Stanje == StanjeZamenjave.Caka)
            .OrderBy(z => z.UstvarjenoOb)
            .ToListAsync();

        return new OpomnikiOdgovor(opomniki, cakajoce.Select(ZamenjavaOdgovor.Iz).ToList());
    }

    // ---------- zamenjave ----------

    // POST api/kuhanje/5/zamenjava -> kuhar prosi drugega člana, da prevzame termin (ali da si termina zamenjata)
    [HttpPost("{id:int}/zamenjava")]
    public async Task<ActionResult<ZamenjavaOdgovor>> PredlagajZamenjavo(int id, ZamenjavaVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var danes = Svezost.Danes();
        var dezurstvo = await db.DezurstvaKuhanja
            .FirstOrDefaultAsync(d => d.Id == id && d.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (dezurstvo is null) return NotFound();

        if (dezurstvo.KuharId != uporabnik.Id)
            return Problem(title: "To ni tvoje kuhanje", detail: "Zamenjavo lahko predlaga samo dodeljeni kuhar.",
                statusCode: StatusCodes.Status403Forbidden);
        if (dezurstvo.Datum < danes)
            ModelState.AddModelError(nameof(id), "Preteklega kuhanja ni mogoče zamenjati.");

        var prejemnik = await db.Uporabniki
            .FirstOrDefaultAsync(u => u.Id == vnos.PrejemnikId && u.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (prejemnik is null || prejemnik.Id == uporabnik.Id)
            ModelState.AddModelError(nameof(vnos.PrejemnikId), "Prejemnik mora biti drug član tvojega gospodinjstva.");

        DezurstvoKuhanja? proti = null;
        if (vnos.ProtiDezurstvoId is not null)
        {
            proti = await db.DezurstvaKuhanja.FirstOrDefaultAsync(d =>
                d.Id == vnos.ProtiDezurstvoId && d.GospodinjstvoId == uporabnik.GospodinjstvoId);
            if (proti is null || proti.KuharId != vnos.PrejemnikId || proti.Datum < danes)
                ModelState.AddModelError(nameof(vnos.ProtiDezurstvoId),
                    "Termin v zameno mora biti prihodnje kuhanje prejemnika.");
        }
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        if (await db.ZamenjaveKuhanja.AnyAsync(z => z.DezurstvoId == id && z.Stanje == StanjeZamenjave.Caka))
            return Problem(title: "Prošnja za zamenjavo že čaka",
                detail: "Za ta termin že obstaja odprta prošnja. Prekliči jo, preden pošlješ novo.",
                statusCode: StatusCodes.Status409Conflict);

        var zamenjava = new ZamenjavaKuhanja
        {
            Dezurstvo = dezurstvo,
            ProtiDezurstvo = proti,
            Predlagal = uporabnik,
            Prejemnik = prejemnik!,
            Sporocilo = string.IsNullOrWhiteSpace(vnos.Sporocilo) ? null : vnos.Sporocilo.Trim(),
            Stanje = StanjeZamenjave.Caka,
            UstvarjenoOb = DateTime.UtcNow
        };
        db.ZamenjaveKuhanja.Add(zamenjava);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(SeznamZamenjav), null, await NaloziZamenjavo(zamenjava.Id));
    }

    // GET api/kuhanje/zamenjave -> prošnje, ki sem jih prejel in poslal (najnovejše najprej)
    [HttpGet("zamenjave")]
    public async Task<ActionResult<ZamenjaveOdgovor>> SeznamZamenjav()
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var vse = await Zamenjave()
            .Where(z => z.PrejemnikId == uporabnik.Id || z.PredlagalId == uporabnik.Id)
            .OrderByDescending(z => z.UstvarjenoOb).ThenByDescending(z => z.Id)
            .ToListAsync();

        return new ZamenjaveOdgovor(
            vse.Where(z => z.PrejemnikId == uporabnik.Id).Select(ZamenjavaOdgovor.Iz).ToList(),
            vse.Where(z => z.PredlagalId == uporabnik.Id).Select(ZamenjavaOdgovor.Iz).ToList());
    }

    // POST api/kuhanje/zamenjave/5/sprejmi -> prejemnik prevzame termin (in predlagatelj njegov termin)
    [HttpPost("zamenjave/{id:int}/sprejmi")]
    public async Task<ActionResult<ZamenjavaOdgovor>> Sprejmi(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var zamenjava = await db.ZamenjaveKuhanja
            .Include(z => z.Dezurstvo).Include(z => z.ProtiDezurstvo)
            .FirstOrDefaultAsync(z => z.Id == id && z.PrejemnikId == uporabnik.Id);
        if (zamenjava is null) return NotFound();
        if (zamenjava.Stanje != StanjeZamenjave.Caka) return ZeOdgovorjeno(zamenjava);

        // razpored se je medtem lahko spremenil (prerazporeditev, druga zamenjava)
        var veljavna = zamenjava.Dezurstvo.KuharId == zamenjava.PredlagalId
                       && (zamenjava.ProtiDezurstvo is null || zamenjava.ProtiDezurstvo.KuharId == uporabnik.Id);
        if (!veljavna)
        {
            zamenjava.Stanje = StanjeZamenjave.Preklicana;
            zamenjava.OdgovorjenoOb = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return Problem(title: "Razpored se je medtem spremenil", detail: "Prošnja je bila samodejno preklicana.",
                statusCode: StatusCodes.Status409Conflict);
        }

        zamenjava.Dezurstvo.KuharId = uporabnik.Id;
        if (zamenjava.ProtiDezurstvo is not null) zamenjava.ProtiDezurstvo.KuharId = zamenjava.PredlagalId;
        zamenjava.Stanje = StanjeZamenjave.Sprejeta;
        zamenjava.OdgovorjenoOb = DateTime.UtcNow;

        // druge odprte prošnje za ista termina niso več veljavne
        var termina = new List<int> { zamenjava.DezurstvoId };
        if (zamenjava.ProtiDezurstvoId is not null) termina.Add(zamenjava.ProtiDezurstvoId.Value);
        await PrekliciCakajoce(termina, zamenjava.Id);

        await db.SaveChangesAsync();
        return await NaloziZamenjavo(zamenjava.Id);
    }

    // POST api/kuhanje/zamenjave/5/zavrni -> prejemnik prošnjo zavrne, razpored ostane enak
    [HttpPost("zamenjave/{id:int}/zavrni")]
    public Task<ActionResult<ZamenjavaOdgovor>> Zavrni(int id) =>
        Zakljuci(id, z => z.PrejemnikId, StanjeZamenjave.Zavrnjena);

    // POST api/kuhanje/zamenjave/5/preklici -> predlagatelj prošnjo umakne
    [HttpPost("zamenjave/{id:int}/preklici")]
    public Task<ActionResult<ZamenjavaOdgovor>> Preklici(int id) =>
        Zakljuci(id, z => z.PredlagalId, StanjeZamenjave.Preklicana);

    // ---------- pomožne metode ----------

    private async Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return await db.Uporabniki.FindAsync(id);
    }

    private IQueryable<DezurstvoKuhanja> DezurstvaGospodinjstva(Uporabnik uporabnik) => db.DezurstvaKuhanja
        .Include(d => d.Kuhar).Include(d => d.Dodelil)
        .Where(d => d.GospodinjstvoId == uporabnik.GospodinjstvoId);

    private IQueryable<ZamenjavaKuhanja> Zamenjave() => db.ZamenjaveKuhanja.AsNoTracking()
        .Include(z => z.Dezurstvo).ThenInclude(d => d.Kuhar)
        .Include(z => z.Dezurstvo).ThenInclude(d => d.Dodelil)
        .Include(z => z.ProtiDezurstvo).ThenInclude(d => d!.Kuhar)
        .Include(z => z.ProtiDezurstvo).ThenInclude(d => d!.Dodelil)
        .Include(z => z.Predlagal).Include(z => z.Prejemnik);

    private async Task<ZamenjavaOdgovor> NaloziZamenjavo(int id) =>
        ZamenjavaOdgovor.Iz(await Zamenjave().FirstAsync(z => z.Id == id));

    private async Task<ActionResult<ZamenjavaOdgovor>> Zakljuci(
        int id, Func<ZamenjavaKuhanja, int> kdoSme, StanjeZamenjave novoStanje)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var zamenjava = await db.ZamenjaveKuhanja.FirstOrDefaultAsync(z => z.Id == id);
        if (zamenjava is null || kdoSme(zamenjava) != uporabnik.Id) return NotFound();
        if (zamenjava.Stanje != StanjeZamenjave.Caka) return ZeOdgovorjeno(zamenjava);

        zamenjava.Stanje = novoStanje;
        zamenjava.OdgovorjenoOb = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return await NaloziZamenjavo(zamenjava.Id);
    }

    // odprte prošnje, ki se nanašajo na katerega od terminov (razen izbrane), prekliče
    private async Task PrekliciCakajoce(List<int> dezurstva, int? razen = null)
    {
        var odprte = await db.ZamenjaveKuhanja
            .Where(z => z.Stanje == StanjeZamenjave.Caka && z.Id != razen
                        && (dezurstva.Contains(z.DezurstvoId)
                            || (z.ProtiDezurstvoId != null && dezurstva.Contains(z.ProtiDezurstvoId.Value))))
            .ToListAsync();
        foreach (var z in odprte)
        {
            z.Stanje = StanjeZamenjave.Preklicana;
            z.OdgovorjenoOb = DateTime.UtcNow;
        }
    }

    private ObjectResult ZeOdgovorjeno(ZamenjavaKuhanja z) => Problem(
        title: "Prošnja je že zaključena",
        detail: $"Stanje prošnje: {z.Stanje}.",
        statusCode: StatusCodes.Status409Conflict);

    private static string Sporocilo(VrstaObroka obrok, int dniDo, int receptov, int manjka)
    {
        var kdaj = dniDo switch { 0 => "Danes", 1 => "Jutri", _ => $"Čez {dniDo} dni" };
        var besedilo = $"{kdaj} kuhaš: {Jedilnik.ImeObroka(obrok).ToLowerInvariant()}.";
        if (receptov == 0) return besedilo + " Recept še ni izbran v jedilniku.";
        return manjka == 0
            ? besedilo + " V shrambi imaš vse sestavine."
            : besedilo + $" Manjka sestavin: {manjka} (POST /api/recepti/{{id}}/manjkajoce-na-seznam).";
    }
}
