using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Shramba;

// UZ-2.9 Nakupovalni seznam (osnovni pregled je nastal pri UZ-3.8), UZ-2.10 prenos v shrambo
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

    // UZ-2.3 Ocena nakupovalnega seznama glede na pretekle zavržke in trenutne zaloge
    [HttpGet("ocena")]
    public async Task<ActionResult<OcenaSeznamaOdgovor>> Ocena([FromHeader(Name = "X-Uporabnik-Id")] int? uporabnikId)
    {
        var uporabnik = await TrenutniUporabnik.Nalozi(db, User, uporabnikId);
        if (uporabnik is null) return NeznanUporabnik();
        var gid = uporabnik.GospodinjstvoId;

        var postavke = await db.PostavkeNakupovalnegaSeznama.AsNoTracking()
            .Include(p => p.Zivilo).Where(p => p.GospodinjstvoId == gid).OrderBy(p => p.Id).ToListAsync();
        var zaloge = await db.ZalogeShrambe.AsNoTracking().Where(z => z.GospodinjstvoId == gid).ToListAsync();
        // vsi zavržki gospodinjstva: prazen seznam pomeni, da zgodovine še ni (obdobje 30 dni upošteva storitev)
        var zavrzki = await db.DogodkiZaloge.AsNoTracking()
            .Where(d => d.GospodinjstvoId == gid && d.Vrsta == VrstaDogodka.Zavrzeno).ToListAsync();

        return OcenaSeznama.Izracunaj(postavke, zaloge, zavrzki, Svezost.Danes());
    }

    // ročni vnos izdelka s količino: živilo iz baze (ziviloId) ali prosto besedilo (ime)
    [HttpPost]
    public async Task<ActionResult<PostavkaSeznamaOdgovor>> Dodaj(
        PostavkaSeznamaVnos vnos, [FromHeader(Name = "X-Uporabnik-Id")] int? uporabnikId)
    {
        var uporabnik = await TrenutniUporabnik.Nalozi(db, User, uporabnikId);
        if (uporabnik is null) return NeznanUporabnik();

        var ime = vnos.Ime?.Trim();
        if (vnos.ZiviloId is null == string.IsNullOrEmpty(ime))
            return ValidationProblem(Napaka(nameof(vnos.ZiviloId), "Izberi živilo iz baze (ziviloId) ali vpiši ime izdelka (ime), ne obojega."));

        Zivilo? zivilo;
        if (vnos.ZiviloId is not null)
        {
            zivilo = await db.Zivila.FindAsync(vnos.ZiviloId);
            if (zivilo is null) return ValidationProblem(Napaka(nameof(vnos.ZiviloId), "Živilo ne obstaja v bazi živil."));
        }
        else
        {
            // ime, ki se ujema z živilom iz baze, povežemo samo (MySQL ne loči velikih in malih črk)
            zivilo = await db.Zivila.FirstOrDefaultAsync(z => z.Ime == ime);
        }

        // isto živilo (ali isto ime) je na seznamu lahko samo enkrat (pogoj 3 pri UZ-2.9)
        var obstojeca = await db.PostavkeNakupovalnegaSeznama.FirstOrDefaultAsync(p =>
            p.GospodinjstvoId == uporabnik.GospodinjstvoId &&
            (zivilo != null ? p.ZiviloId == zivilo.Id : p.ZiviloId == null && p.Ime == ime));
        if (obstojeca is not null)
            return Problem(
                title: "Že na seznamu",
                detail: $"{zivilo?.Ime ?? ime} je že na nakupovalnem seznamu (postavka {obstojeca.Id}).",
                statusCode: StatusCodes.Status409Conflict);

        var postavka = new PostavkaNakupovalnegaSeznama
        {
            GospodinjstvoId = uporabnik.GospodinjstvoId,
            Zivilo = zivilo,
            Ime = zivilo is null ? ime : null,
            Kolicina = vnos.Kolicina,
            Enota = vnos.Enota!.Value,
            DodanoOb = DateTime.UtcNow
        };
        db.PostavkeNakupovalnegaSeznama.Add(postavka);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(Seznam), null, PostavkaSeznamaOdgovor.Iz(postavka));
    }

    // UZ-2.10 dopolnitev postavke: izdelku brez živila izberemo živilo iz baze, lahko tudi spremenimo količino
    [HttpPut("{id:int}")]
    public async Task<ActionResult<PostavkaSeznamaOdgovor>> Dopolni(
        int id, PostavkaSeznamaDopolnitev vnos, [FromHeader(Name = "X-Uporabnik-Id")] int? uporabnikId)
    {
        var uporabnik = await TrenutniUporabnik.Nalozi(db, User, uporabnikId);
        if (uporabnik is null) return NeznanUporabnik();

        var postavka = await db.PostavkeNakupovalnegaSeznama.Include(p => p.Zivilo)
            .FirstOrDefaultAsync(p => p.Id == id && p.GospodinjstvoId == uporabnik.GospodinjstvoId);
        if (postavka is null) return NotFound();

        if (vnos.ZiviloId is not null && vnos.ZiviloId != postavka.ZiviloId)
        {
            var zivilo = await db.Zivila.FindAsync(vnos.ZiviloId);
            if (zivilo is null) return ValidationProblem(Napaka(nameof(vnos.ZiviloId), "Živilo ne obstaja v bazi živil."));

            var podvojena = await db.PostavkeNakupovalnegaSeznama.AnyAsync(p =>
                p.GospodinjstvoId == uporabnik.GospodinjstvoId && p.ZiviloId == zivilo.Id && p.Id != id);
            if (podvojena)
                return Problem(title: "Že na seznamu", detail: $"{zivilo.Ime} je že na nakupovalnem seznamu.",
                    statusCode: StatusCodes.Status409Conflict);

            postavka.Zivilo = zivilo;
            postavka.Ime = null;
        }
        if (vnos.Kolicina is not null) postavka.Kolicina = vnos.Kolicina.Value;
        if (vnos.Enota is not null) postavka.Enota = vnos.Enota.Value;

        await db.SaveChangesAsync();
        return PostavkaSeznamaOdgovor.Iz(postavka);
    }

    // UZ-2.10 Iz seznama v shrambo: označene postavke z enim klicem prenesemo v shrambo
    [HttpPost("v-shrambo")]
    public async Task<ActionResult<PrenosVShramboOdgovor>> VShrambo(
        PrenosVShramboVnos vnos, [FromHeader(Name = "X-Uporabnik-Id")] int? uporabnikId)
    {
        var uporabnik = await TrenutniUporabnik.Nalozi(db, User, uporabnikId);
        if (uporabnik is null) return NeznanUporabnik();

        var ids = vnos.PostavkaIds.Distinct().ToList();
        var postavke = await db.PostavkeNakupovalnegaSeznama
            .Include(p => p.Zivilo).ThenInclude(z => z!.Skupina)
            .Where(p => ids.Contains(p.Id) && p.GospodinjstvoId == uporabnik.GospodinjstvoId)
            .OrderBy(p => p.Id)
            .ToListAsync();

        // vse označene postavke morajo biti na seznamu tega gospodinjstva, sicer ne prenesemo ničesar
        var manjka = ids.Except(postavke.Select(p => p.Id)).ToList();
        if (manjka.Count > 0)
            return Problem(title: "Postavka ne obstaja",
                detail: $"Na seznamu ni postavk: {string.Join(", ", manjka)}.", statusCode: StatusCodes.Status404NotFound);

        var danes = Svezost.Danes();
        var nove = new List<ZalogaShrambe>();
        var dopolnitev = new List<PostavkaZaDopolnitev>();

        foreach (var p in postavke)
        {
            // izdelka, ki ga ni v bazi živil, ne moremo dati v shrambo: zahtevamo dopolnitev (pogoj 4), ostane na seznamu
            if (p.Zivilo is null)
            {
                dopolnitev.Add(new PostavkaZaDopolnitev(p.Id, p.Ime ?? "",
                    $"Izdelka »{p.Ime}« ni v bazi živil. Izberi živilo s PUT /api/nakupovalni-seznam/{p.Id} {{ \"ziviloId\": … }}."));
                continue;
            }

            var lokacija = vnos.Lokacija ?? PredlogRoka.PrivzetaLokacija(p.Zivilo.SkupinaId);
            var zaloga = new ZalogaShrambe
            {
                GospodinjstvoId = uporabnik.GospodinjstvoId,
                Zivilo = p.Zivilo,
                Kolicina = p.Kolicina,
                Enota = p.Enota,
                Lokacija = lokacija,
                // rok iz predloga UZ-2.4 (pogoj 3); brez pravila ostane prazen
                RokUporabnosti = PredlogRoka.Datum(p.Zivilo.SkupinaId, lokacija, danes),
                Dodal = uporabnik,
                DodanoOb = DateTime.UtcNow
            };
            db.ZalogeShrambe.Add(zaloga);
            db.PostavkeNakupovalnegaSeznama.Remove(p);
            nove.Add(zaloga);
        }

        // vse dodane zaloge in odstranjene postavke se shranijo skupaj (ena transakcija)
        await db.SaveChangesAsync();

        var sporocilo = (nove.Count, dopolnitev.Count) switch
        {
            (_, 0) => $"V shrambo prenesenih {nove.Count} izdelkov.",
            (0, _) => "Nič ni bilo preneseno: označene izdelke je treba najprej dopolniti z živilom iz baze.",
            _ => $"V shrambo prenesenih {nove.Count} izdelkov, {dopolnitev.Count} jih je treba dopolniti."
        };

        return new PrenosVShramboOdgovor(nove.Select(z => ZalogaOdgovor.Iz(z)).ToList(), dopolnitev, sporocilo);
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

    private static ValidationProblemDetails Napaka(string polje, string sporocilo) =>
        new(new Dictionary<string, string[]> { [polje] = [sporocilo] });

    private ObjectResult NeznanUporabnik() => Problem(
        title: "Neznan uporabnik", detail: TrenutniUporabnik.NeznanDetail, statusCode: StatusCodes.Status401Unauthorized);
}
