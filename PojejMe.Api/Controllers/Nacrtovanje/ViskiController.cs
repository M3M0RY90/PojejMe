using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Nacrtovanje;

// UZ-4.8 Deljenje viškov: gospodinjstvo objavi višek iz shrambe, drug uporabnik ga rezervira in prevzame
// potek: Objavljen -> Rezerviran -> Prevzet (ali Preklican); ob prevzemu se živilo preseli v shrambo prejemnika
[ApiController]
[Authorize]
[Route("api/viski")]
public class ViskiController(PojejMeDbContext db) : ControllerBase
{
    // GET api/viski?isci=kruh&skupinaId=3 -> viški drugih gospodinjstev, ki jih je še mogoče rezervirati
    // (najprej tisti, ki jim rok poteče najprej)
    [HttpGet]
    public async Task<ActionResult<List<VisekOdgovor>>> NaVoljo([FromQuery] string? isci, [FromQuery] int? skupinaId)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var danes = Svezost.Danes();
        var poizvedba = Viski().Where(v =>
            v.Stanje == StanjeViska.Objavljen
            && v.GospodinjstvoId != uporabnik.GospodinjstvoId
            && (v.RokUporabnosti == null || v.RokUporabnosti >= danes)
            // zaloga je lahko medtem porabljena (UZ-2.7) ali skuhana (UZ-3.7)
            && v.Zaloga != null && v.Zaloga.Kolicina >= v.Kolicina);

        var iskanje = isci?.Trim();
        if (!string.IsNullOrEmpty(iskanje)) poizvedba = poizvedba.Where(v => v.Zivilo.Ime.Contains(iskanje));
        if (skupinaId is not null) poizvedba = poizvedba.Where(v => v.Zivilo.SkupinaId == skupinaId);

        var viski = await poizvedba
            .OrderBy(v => v.RokUporabnosti == null).ThenBy(v => v.RokUporabnosti).ThenByDescending(v => v.ObjavljenoOb)
            .ToListAsync();
        return viski.Select(v => VisekOdgovor.Iz(v, uporabnik.GospodinjstvoId)).ToList();
    }

    // GET api/viski/moji -> objave mojega gospodinjstva in moje rezervacije (najnovejše najprej)
    [HttpGet("moji")]
    public async Task<ActionResult<MojiViskiOdgovor>> Moji()
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var viski = await Viski()
            .Where(v => v.GospodinjstvoId == uporabnik.GospodinjstvoId || v.RezerviralId == uporabnik.Id)
            .OrderByDescending(v => v.ObjavljenoOb).ThenByDescending(v => v.Id)
            .ToListAsync();

        return new MojiViskiOdgovor(
            viski.Where(v => v.GospodinjstvoId == uporabnik.GospodinjstvoId)
                .Select(v => VisekOdgovor.Iz(v, uporabnik.GospodinjstvoId)).ToList(),
            viski.Where(v => v.RezerviralId == uporabnik.Id && v.GospodinjstvoId != uporabnik.GospodinjstvoId)
                .Select(v => VisekOdgovor.Iz(v, uporabnik.GospodinjstvoId)).ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<VisekOdgovor>> Podrobno(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var visek = await Viski().FirstOrDefaultAsync(v => v.Id == id);
        if (visek is null || !SmeVideti(visek, uporabnik)) return NotFound();
        return VisekOdgovor.Iz(visek, uporabnik.GospodinjstvoId);
    }

    // POST api/viski -> objavi višek iz shrambe svojega gospodinjstva
    [HttpPost]
    public async Task<ActionResult<VisekOdgovor>> Objavi(VisekVnos vnos)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var zaloga = await db.ZalogeShrambe.Include(z => z.Zivilo).Include(z => z.Lastnik)
            .FirstOrDefaultAsync(z => z.Id == vnos.ZalogaId && z.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (zaloga is null)
        {
            ModelState.AddModelError(nameof(vnos.ZalogaId), "Zaloga ne obstaja v shrambi tvojega gospodinjstva.");
            return ValidationProblem(ModelState);
        }

        // UZ-4.3: osebno živilo drugega člana lahko deli samo lastnik
        if (zaloga.LastnikId is not null && zaloga.LastnikId != uporabnik.Id)
            return Problem(title: "Osebno živilo drugega člana",
                detail: $"{zaloga.Zivilo.Ime} je osebno živilo uporabnika {zaloga.Lastnik?.Ime}.",
                statusCode: StatusCodes.Status403Forbidden);

        if (zaloga.RokUporabnosti < Svezost.Danes())
            ModelState.AddModelError(nameof(vnos.ZalogaId), "Živila s preteklim rokom uporabnosti ni mogoče deliti.");

        // iste zaloge ne moreš ponuditi večkrat, kot je je v shrambi
        var zeObjavljeno = await db.Viski
            .Where(v => v.ZalogaId == zaloga.Id && (v.Stanje == StanjeViska.Objavljen || v.Stanje == StanjeViska.Rezerviran))
            .SumAsync(v => (decimal?)v.Kolicina) ?? 0;
        var prosto = zaloga.Kolicina - zeObjavljeno;
        var kolicina = vnos.Kolicina ?? prosto;
        if (kolicina <= 0 || kolicina > prosto)
            ModelState.AddModelError(nameof(vnos.Kolicina),
                $"Za deljenje je prostih samo {Math.Max(prosto, 0):0.##} {zaloga.Enota} (že objavljeno: {zeObjavljeno:0.##} {zaloga.Enota}).");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var visek = new Visek
        {
            GospodinjstvoId = uporabnik.GospodinjstvoId,
            Objavil = uporabnik,
            Zaloga = zaloga,
            ZiviloId = zaloga.ZiviloId,
            Kolicina = kolicina,
            Enota = zaloga.Enota,
            RokUporabnosti = zaloga.RokUporabnosti,
            Opis = Ocisti(vnos.Opis),
            KrajPrevzema = Ocisti(vnos.KrajPrevzema),
            Stanje = StanjeViska.Objavljen,
            ObjavljenoOb = DateTime.UtcNow
        };
        db.Viski.Add(visek);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(Podrobno), new { id = visek.Id }, await NaloziZaOdgovor(visek.Id, uporabnik));
    }

    // POST api/viski/5/rezerviraj -> višek drugega gospodinjstva rezerviram zase
    [HttpPost("{id:int}/rezerviraj")]
    public async Task<ActionResult<VisekSporocilo>> Rezerviraj(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var visek = await db.Viski.Include(v => v.Zaloga).FirstOrDefaultAsync(v => v.Id == id);
        if (visek is null || !SmeVideti(visek, uporabnik)) return NotFound();

        if (visek.GospodinjstvoId == uporabnik.GospodinjstvoId)
            return Problem(title: "Svojega viška ne moreš rezervirati", statusCode: StatusCodes.Status400BadRequest);
        if (visek.Stanje != StanjeViska.Objavljen) return NiNaVoljo(visek);
        if (visek.RokUporabnosti < Svezost.Danes() || visek.Zaloga is null || visek.Zaloga.Kolicina < visek.Kolicina)
            return Problem(title: "Višek ni več na voljo", detail: "Živilo je medtem poteklo ali je bilo porabljeno.",
                statusCode: StatusCodes.Status409Conflict);

        visek.Stanje = StanjeViska.Rezerviran;
        visek.RezerviralId = uporabnik.Id;
        visek.RezerviranoOb = DateTime.UtcNow;

        // Stanje je žeton sočasnosti: če ga je medtem rezerviral nekdo drug, shranjevanje ne uspe
        if (!await ShraniSocasno()) return NiNaVoljo(visek);

        var odgovor = await NaloziZaOdgovor(id, uporabnik);
        var kje = odgovor.KrajPrevzema is null ? "" : $" Prevzem: {odgovor.KrajPrevzema}.";
        return new VisekSporocilo(odgovor, $"Rezervirano: {odgovor.Zivilo} ({odgovor.Kolicina:0.##} {odgovor.Enota}).{kje}");
    }

    // POST api/viski/5/preklici-rezervacijo -> rezervacijo prekliče tisti, ki je rezerviral,
    // ali darovalec (npr. če prejemnika ni); višek je spet na voljo drugim
    [HttpPost("{id:int}/preklici-rezervacijo")]
    public async Task<ActionResult<VisekOdgovor>> PrekliciRezervacijo(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var visek = await db.Viski.FirstOrDefaultAsync(v => v.Id == id);
        if (visek is null || !SmeVideti(visek, uporabnik)) return NotFound();

        var smem = visek.RezerviralId == uporabnik.Id || visek.GospodinjstvoId == uporabnik.GospodinjstvoId;
        if (!smem || visek.Stanje != StanjeViska.Rezerviran)
            return Problem(title: "Rezervacije ni mogoče preklicati", detail: $"Stanje viška: {visek.Stanje}.",
                statusCode: StatusCodes.Status409Conflict);

        visek.Stanje = StanjeViska.Objavljen;
        visek.RezerviralId = null;
        visek.RezerviranoOb = null;
        if (!await ShraniSocasno()) return NiNaVoljo(visek);

        return await NaloziZaOdgovor(id, uporabnik);
    }

    // POST api/viski/5/prevzeto -> darovalec potrdi, da je prejemnik višek prevzel:
    // količina se odšteje iz shrambe darovalca (dogodek Podarjeno) in doda v shrambo prejemnika
    [HttpPost("{id:int}/prevzeto")]
    public async Task<ActionResult<VisekSporocilo>> Prevzeto(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var visek = await db.Viski.Include(v => v.Zaloga).Include(v => v.Rezerviral).Include(v => v.Zivilo)
            .FirstOrDefaultAsync(v => v.Id == id && v.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (visek is null) return NotFound();
        if (visek.Stanje != StanjeViska.Rezerviran || visek.Rezerviral is null)
            return Problem(title: "Višek ni rezerviran", detail: $"Stanje viška: {visek.Stanje}.",
                statusCode: StatusCodes.Status409Conflict);

        var zaloga = visek.Zaloga;
        if (zaloga is null || zaloga.Kolicina < visek.Kolicina)
            return Problem(title: "V shrambi ni več dovolj živila",
                detail: "Zaloga je bila medtem porabljena. Prekliči objavo (DELETE /api/viski/{id}).",
                statusCode: StatusCodes.Status409Conflict);

        // 1) shramba darovalca
        db.DogodkiZaloge.Add(new DogodekZaloge
        {
            GospodinjstvoId = visek.GospodinjstvoId,
            ZiviloId = visek.ZiviloId,
            Kolicina = visek.Kolicina,
            Enota = visek.Enota,
            Vrsta = VrstaDogodka.Podarjeno,
            Razlog = $"Višek prevzel {visek.Rezerviral.Ime}",
            Uporabnik = uporabnik,
            Cas = DateTime.UtcNow
        });
        var vse = zaloga.Kolicina == visek.Kolicina;
        if (vse) db.ZalogeShrambe.Remove(zaloga);
        else zaloga.Kolicina -= visek.Kolicina;

        // 2) shramba prejemnika (skupno živilo njegovega gospodinjstva)
        db.ZalogeShrambe.Add(new ZalogaShrambe
        {
            GospodinjstvoId = visek.Rezerviral.GospodinjstvoId,
            ZiviloId = visek.ZiviloId,
            Kolicina = visek.Kolicina,
            Enota = visek.Enota,
            Lokacija = zaloga.Lokacija,
            RokUporabnosti = visek.RokUporabnosti,
            DodalId = visek.Rezerviral.Id,
            DodanoOb = DateTime.UtcNow
        });

        visek.Stanje = StanjeViska.Prevzet;
        visek.PrevzetoOb = DateTime.UtcNow;
        if (!await ShraniSocasno()) return NiNaVoljo(visek); // vse spremembe v eni transakciji

        var odgovor = await NaloziZaOdgovor(id, uporabnik);
        return new VisekSporocilo(odgovor,
            $"Prevzeto: {odgovor.Zivilo} je zdaj v shrambi uporabnika {odgovor.Rezerviral}. Hvala, ker ne zavržeš hrane!");
    }

    // DELETE api/viski/5 -> gospodinjstvo prekliče objavo (prevzetega viška ni mogoče preklicati)
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Preklici(int id)
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var visek = await db.Viski.FirstOrDefaultAsync(v => v.Id == id && v.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (visek is null) return NotFound();
        if (visek.Stanje is StanjeViska.Prevzet or StanjeViska.Preklican)
            return Problem(title: "Objave ni mogoče preklicati", detail: $"Stanje viška: {visek.Stanje}.",
                statusCode: StatusCodes.Status409Conflict);

        visek.Stanje = StanjeViska.Preklican;
        if (!await ShraniSocasno()) return NiNaVoljo(visek);
        return NoContent();
    }

    // ---------- pomožne metode ----------

    private async Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return await db.Uporabniki.FindAsync(id);
    }

    private IQueryable<Visek> Viski() => db.Viski.AsNoTracking()
        .Include(v => v.Zivilo).Include(v => v.Objavil).Include(v => v.Gospodinjstvo)
        .Include(v => v.Rezerviral).Include(v => v.Zaloga);

    private async Task<VisekOdgovor> NaloziZaOdgovor(int id, Uporabnik uporabnik) =>
        VisekOdgovor.Iz(await Viski().FirstAsync(v => v.Id == id), uporabnik.GospodinjstvoId);

    // objavljen višek vidijo vsi, rezerviranega in zaključenega samo darovalci in tisti, ki ga je rezerviral
    private static bool SmeVideti(Visek v, Uporabnik u) =>
        v.Stanje == StanjeViska.Objavljen || v.GospodinjstvoId == u.GospodinjstvoId || v.RezerviralId == u.Id;

    private async Task<bool> ShraniSocasno()
    {
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private ObjectResult NiNaVoljo(Visek v) => Problem(
        title: "Višek ni več na voljo",
        detail: "Višek je medtem rezerviral ali prevzel nekdo drug ali pa je bil preklican.",
        statusCode: StatusCodes.Status409Conflict);

    private static string? Ocisti(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
