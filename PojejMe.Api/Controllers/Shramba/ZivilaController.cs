using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Shramba;

// UZ-2.1 Urejanje živil: baza živil, ki jo ureja administrator
// branje je dovoljeno vsem, dodajanje/urejanje/brisanje samo administratorju
[ApiController]
[Route("api/zivila")]
public class ZivilaController(PojejMeDbContext db, IConfiguration config) : ControllerBase
{
    // ---------- branje ----------

    [HttpGet]
    public async Task<List<ZiviloOdgovor>> Seznam([FromQuery] string? isci, [FromQuery] int? skupinaId)
    {
        var poizvedba = db.Zivila.Include(z => z.Skupina).Include(z => z.Alergeni).AsQueryable();

        if (!string.IsNullOrWhiteSpace(isci))
            poizvedba = poizvedba.Where(z => z.Ime.Contains(isci));
        if (skupinaId is not null)
            poizvedba = poizvedba.Where(z => z.SkupinaId == skupinaId);

        var zivila = await poizvedba.OrderBy(z => z.Ime).ToListAsync();
        return zivila.Select(ZiviloOdgovor.Iz).ToList();
    }

    // UZ-2.8 Hranilna vrednost živila in opozorilo za alergene iz profila
    // uporabnik ni obvezen: brez njega vrnemo hranilne vrednosti, alergenov pa ne preverjamo
    [HttpGet("{id:int}/hranilna-vrednost")]
    public async Task<ActionResult<HranilnaVrednostZivilaOdgovor>> HranilnaVrednost(
        int id, [FromHeader(Name = "X-Uporabnik-Id")] int? uporabnikId)
    {
        var zivilo = await NaloziZivilo(id);
        if (zivilo is null) return NotFound();

        var uid = int.TryParse(User.FindFirst("sub")?.Value, out var izZetona) ? izZetona : uporabnikId;
        var uporabnik = uid is null ? null
            : await db.Uporabniki.Include(u => u.Alergeni).FirstOrDefaultAsync(u => u.Id == uid);
        if (uid is not null && uporabnik is null)
            return Problem(title: "Neznan uporabnik", detail: TrenutniUporabnik.NeznanDetail,
                statusCode: StatusCodes.Status401Unauthorized);

        return HranilnaVrednostZivila.Izracunaj(zivilo, uporabnik?.Alergeni);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ZiviloOdgovor>> Podrobno(int id)
    {
        var zivilo = await NaloziZivilo(id);
        return zivilo is null ? NotFound() : ZiviloOdgovor.Iz(zivilo);
    }

    // šifranta, iz katerih izbiramo pri vnosu živila
    [HttpGet("skupine")]
    public Task<List<SkupinaZivil>> Skupine() => db.SkupineZivil.OrderBy(s => s.Id).ToListAsync();

    [HttpGet("alergeni")]
    public Task<List<AlergenOdgovor>> Alergeni() =>
        db.Alergeni.OrderBy(a => a.Id).Select(a => new AlergenOdgovor(a.Id, a.Ime)).ToListAsync();

    // ---------- urejanje (samo administrator) ----------

    [HttpPost]
    public async Task<ActionResult<ZiviloOdgovor>> Dodaj(
        ZiviloVnos vnos, [FromHeader(Name = "X-Admin-Kljuc")] string? adminKljuc)
    {
        if (!await SmeUrejati(adminKljuc)) return Zavrnjeno();

        var zivilo = new Zivilo();
        var napaka = await Prepisi(vnos, zivilo);
        if (napaka is not null) return napaka;

        db.Zivila.Add(zivilo);
        await db.SaveChangesAsync();

        // 201 Created + glava Location s potjo do novega živila
        return CreatedAtAction(nameof(Podrobno), new { id = zivilo.Id }, ZiviloOdgovor.Iz(zivilo));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ZiviloOdgovor>> Uredi(
        int id, ZiviloVnos vnos, [FromHeader(Name = "X-Admin-Kljuc")] string? adminKljuc)
    {
        if (!await SmeUrejati(adminKljuc)) return Zavrnjeno();

        var zivilo = await NaloziZivilo(id);
        if (zivilo is null) return NotFound();

        var napaka = await Prepisi(vnos, zivilo);
        if (napaka is not null) return napaka;

        await db.SaveChangesAsync();
        return ZiviloOdgovor.Iz(zivilo);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Izbrisi(int id, [FromHeader(Name = "X-Admin-Kljuc")] string? adminKljuc)
    {
        if (!await SmeUrejati(adminKljuc)) return Zavrnjeno();

        var zivilo = await db.Zivila.FindAsync(id);
        if (zivilo is null) return NotFound();

        db.Zivila.Remove(zivilo);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // baza brisanje zavrne, če živilo še kdo uporablja (npr. v shrambi gospodinjstva, UZ-2.2)
            return Conflict(new ProblemDetails
            {
                Title = "Živila ni mogoče izbrisati",
                Detail = "Živilo je v uporabi (npr. v shrambi kakšnega gospodinjstva).",
                Status = StatusCodes.Status409Conflict
            });
        }

        return NoContent();
    }

    // ---------- UZ-4.6 nadomestki (branje vsem, urejanje samo administratorju) ----------

    // GET api/zivila/5/nadomestki -> s čim lahko živilo nadomestiš
    [HttpGet("{id:int}/nadomestki")]
    public async Task<ActionResult<List<NadomestekOdgovor>>> Nadomestki(int id)
    {
        if (!await db.Zivila.AnyAsync(z => z.Id == id)) return NotFound();

        var nadomestki = await db.NadomestkiZivil.AsNoTracking()
            .Include(n => n.Nadomestek).ThenInclude(z => z.Alergeni)
            .Where(n => n.ZiviloId == id)
            .OrderBy(n => n.Nadomestek.Ime)
            .ToListAsync();
        return nadomestki.Select(NadomestekOdgovor.Iz).ToList();
    }

    // POST api/zivila/5/nadomestki -> nov par (z Obojestransko še obratni par)
    [HttpPost("{id:int}/nadomestki")]
    public async Task<ActionResult<NadomestekOdgovor>> DodajNadomestek(
        int id, NadomestekVnos vnos, [FromHeader(Name = "X-Admin-Kljuc")] string? adminKljuc)
    {
        if (!JeAdministrator(adminKljuc)) return Zavrnjeno();
        if (!await db.Zivila.AnyAsync(z => z.Id == id)) return NotFound();

        if (vnos.NadomestekId == id)
            return ValidationProblem(Napaka(nameof(vnos.NadomestekId), "Živilo ne more biti nadomestek samega sebe."));
        if (!await db.Zivila.AnyAsync(z => z.Id == vnos.NadomestekId))
            return ValidationProblem(Napaka(nameof(vnos.NadomestekId), "Nadomestek ne obstaja v bazi živil."));
        if (await db.NadomestkiZivil.AnyAsync(n => n.ZiviloId == id && n.NadomestekId == vnos.NadomestekId))
            return Conflict(new ProblemDetails
            {
                Title = "Nadomestek že obstaja",
                Detail = "Ta par je že v bazi nadomestkov.",
                Status = StatusCodes.Status409Conflict
            });

        var opomba = string.IsNullOrWhiteSpace(vnos.Opomba) ? null : vnos.Opomba.Trim();
        var par = new NadomestekZivila { ZiviloId = id, NadomestekId = vnos.NadomestekId, Razmerje = vnos.Razmerje, Opomba = opomba };
        db.NadomestkiZivil.Add(par);

        if (vnos.Obojestransko
            && !await db.NadomestkiZivil.AnyAsync(n => n.ZiviloId == vnos.NadomestekId && n.NadomestekId == id))
            db.NadomestkiZivil.Add(new NadomestekZivila
            {
                ZiviloId = vnos.NadomestekId,
                NadomestekId = id,
                Razmerje = Math.Round(1 / vnos.Razmerje, 2),
                Opomba = opomba
            });

        await db.SaveChangesAsync();

        var odgovor = await db.NadomestkiZivil.AsNoTracking()
            .Include(n => n.Nadomestek).ThenInclude(z => z.Alergeni)
            .FirstAsync(n => n.Id == par.Id);
        return CreatedAtAction(nameof(Nadomestki), new { id }, NadomestekOdgovor.Iz(odgovor));
    }

    // DELETE api/zivila/5/nadomestki/7 -> odstrani par (5 -> 7)
    [HttpDelete("{id:int}/nadomestki/{nadomestekId:int}")]
    public async Task<IActionResult> IzbrisiNadomestek(
        int id, int nadomestekId, [FromHeader(Name = "X-Admin-Kljuc")] string? adminKljuc)
    {
        if (!JeAdministrator(adminKljuc)) return Zavrnjeno();

        var par = await db.NadomestkiZivil.FirstOrDefaultAsync(n => n.ZiviloId == id && n.NadomestekId == nadomestekId);
        if (par is null) return NotFound();

        db.NadomestkiZivil.Remove(par);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- pomožne metode ----------

    private Task<Zivilo?> NaloziZivilo(int id) =>
        db.Zivila.Include(z => z.Skupina).Include(z => z.Alergeni).FirstOrDefaultAsync(z => z.Id == id);

    // podatke iz vnosa prepiše v entiteto; vrne napako, če vnos ni veljaven, sicer null
    private async Task<ActionResult?> Prepisi(ZiviloVnos vnos, Zivilo zivilo)
    {
        var ime = vnos.Ime.Trim();

        // enako ime že obstaja (MySQL privzeto ne loči velikih in malih črk, zato "Jabolko" == "jabolko")
        if (await db.Zivila.AnyAsync(z => z.Ime == ime && z.Id != zivilo.Id))
            return Conflict(new ProblemDetails
            {
                Title = "Živilo že obstaja",
                Detail = $"Živilo z imenom \"{ime}\" je že v bazi.",
                Status = StatusCodes.Status409Conflict
            });

        var skupina = await db.SkupineZivil.FindAsync(vnos.SkupinaId);
        if (skupina is null)
            return ValidationProblem(Napaka(nameof(vnos.SkupinaId), "Skupina ne obstaja."));

        if ((vnos.SezonaOd is null) != (vnos.SezonaDo is null))
            return ValidationProblem(Napaka(nameof(vnos.SezonaOd), "Vpiši začetek in konec sezone ali pusti oboje prazno."));
        if (vnos.Cena is not null && vnos.CenaEnota is null)
            return ValidationProblem(Napaka(nameof(vnos.CenaEnota), "Ob ceni izberi še enoto, za katero velja."));

        var ids = vnos.AlergenIds.Distinct().ToList();
        var alergeni = await db.Alergeni.Where(a => ids.Contains(a.Id)).ToListAsync();
        if (alergeni.Count != ids.Count)
            return ValidationProblem(Napaka(nameof(vnos.AlergenIds), "Neznan alergen."));

        zivilo.Ime = ime;
        zivilo.Skupina = skupina;
        zivilo.EnergijaKcal = vnos.EnergijaKcal;
        zivilo.Beljakovine = vnos.Beljakovine;
        zivilo.OgljikoviHidrati = vnos.OgljikoviHidrati;
        zivilo.Sladkorji = vnos.Sladkorji;
        zivilo.Mascobe = vnos.Mascobe;
        zivilo.NasiceneMascobe = vnos.NasiceneMascobe;
        zivilo.Vlaknine = vnos.Vlaknine;
        zivilo.Sol = vnos.Sol;
        zivilo.Cena = vnos.Cena;
        zivilo.CenaEnota = vnos.Cena is null ? null : vnos.CenaEnota;
        zivilo.Alergeni.Clear();
        zivilo.Alergeni.AddRange(alergeni);
        zivilo.CenaNaKg = vnos.CenaNaKg;
        zivilo.CenaNaKos = vnos.CenaNaKos;
        zivilo.SezonaOd = vnos.SezonaOd;
        zivilo.SezonaDo = vnos.SezonaDo;
        return null;
    }

    private static ValidationProblemDetails Napaka(string polje, string sporocilo) =>
        new(new Dictionary<string, string[]> { [polje] = [sporocilo] });

    // UZ-1.10: urejati sme prijavljen administrator (vloga v bazi, račun ni blokiran);
    // ključ X-Admin-Kljuc ostaja kot rezerva za skripte in funkcionalne teste (na Azuru skrivnost ADMIN_KLJUC)
    private async Task<bool> SmeUrejati(string? kljuc)
    {
        if (JeAdministrator(kljuc)) return true;

        if (!int.TryParse(User.FindFirst("sub")?.Value, out var id)) return false;
        return await db.Uporabniki.AnyAsync(u =>
            u.Id == id && u.Vloga == SistemskaVloga.Administrator && !u.Blokiran);
    }

    private bool JeAdministrator(string? kljuc)
    {
        var pravi = config["Admin:Kljuc"];
        if (string.IsNullOrEmpty(pravi) || string.IsNullOrEmpty(kljuc)) return false;

        // primerjava v konstantnem času, da se ključa ne da uganiti po hitrosti odgovora
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(kljuc), Encoding.UTF8.GetBytes(pravi));
    }

    private ObjectResult Zavrnjeno() => Problem(
        title: "Dostop zavrnjen",
        detail: "Urejanje baze živil je dovoljeno samo administratorju (prijavljen račun z vlogo Administrator).",
        statusCode: StatusCodes.Status403Forbidden);
}

public record AlergenOdgovor(int Id, string Ime);
