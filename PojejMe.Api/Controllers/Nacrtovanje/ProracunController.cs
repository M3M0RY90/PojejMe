using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Nacrtovanje;

// UZ-4.5 Prilagoditev receptov proračunu: ocena cene receptov glede na shrambo in cene živil,
// cenejše alternative receptov in cenejši nadomestki sestavin (UZ-4.6)
[ApiController]
[Authorize]
[Route("api/recepti")]
public class ProracunController(PojejMeDbContext db) : ControllerBase
{
    // GET api/recepti/proracun?znesek=10&porcije=4 -> recepti, za katere je treba dokupiti za največ "znesek" EUR
    // brez zneska vrne vse recepte, razvrščene po ceni nakupa; recepti z neznano ceno so na koncu
    [HttpGet("proracun")]
    public async Task<ActionResult<ProracunOdgovor>> Proracun([FromQuery] decimal? znesek, [FromQuery] int? porcije)
    {
        if (znesek is < 0)
            ModelState.AddModelError(nameof(znesek), "Znesek ne sme biti negativen.");
        if (porcije is < 1 or > 50)
            ModelState.AddModelError(nameof(porcije), "Število porcij mora biti med 1 in 50.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var recepti = await Recepti(uporabnik).ToListAsync();
        var (cene, zaloge) = await CeneInShramba(uporabnik, recepti);

        var ocene = recepti
            .Select(r => Cene.OceniRecept(r, porcije ?? r.SteviloPorcij, cene, zaloge))
            .Where(o => znesek is null || o.ZaNakup <= znesek)
            .OrderBy(o => o.ZaNakup is null).ThenBy(o => o.ZaNakup).ThenBy(o => o.Skupaj).ThenBy(o => o.Recept)
            .ToList();

        string? sporocilo = null;
        if (ocene.Count == 0)
            sporocilo = znesek is null
                ? "Ni receptov. Dodaj recept ali shrani javnega med priljubljene."
                : $"Noben recept ne ustreza proračunu {znesek:0.00} EUR. Vpiši cene nakupov (POST /api/stroski), da bo ocena natančnejša.";

        return new ProracunOdgovor(znesek, porcije, ocene, sporocilo);
    }

    // GET api/recepti/5/cena?porcije=4 -> ocena cene enega recepta po sestavinah
    [HttpGet("{id:int}/cena")]
    public async Task<ActionResult<CenaRecepta>> Cena(int id, [FromQuery] int? porcije)
    {
        if (porcije is < 1 or > 50)
        {
            ModelState.AddModelError(nameof(porcije), "Število porcij mora biti med 1 in 50.");
            return ValidationProblem(ModelState);
        }

        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var recept = await Recepti(uporabnik).FirstOrDefaultAsync(r => r.Id == id);
        if (recept is null) return NotFound();

        var (cene, zaloge) = await CeneInShramba(uporabnik, [recept]);
        return Cene.OceniRecept(recept, porcije ?? recept.SteviloPorcij, cene, zaloge);
    }

    // GET api/recepti/5/cenejse -> cenejši recepti z enakimi prehranskimi omejitvami (npr. vegansko ostane vegansko)
    // in cenejši nadomestki za sestavine, ki jih je treba kupiti
    [HttpGet("{id:int}/cenejse")]
    public async Task<ActionResult<CenejseOdgovor>> Cenejse(int id, [FromQuery] int? porcije)
    {
        if (porcije is < 1 or > 50)
        {
            ModelState.AddModelError(nameof(porcije), "Število porcij mora biti med 1 in 50.");
            return ValidationProblem(ModelState);
        }

        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var recepti = await Recepti(uporabnik).ToListAsync();
        var izbran = recepti.FirstOrDefault(r => r.Id == id);
        if (izbran is null) return NotFound();

        var steviloPorcij = porcije ?? izbran.SteviloPorcij;
        var ziviloIdji = izbran.Sestavine.Select(s => s.ZiviloId).Distinct().ToList();
        var pari = await db.NadomestkiZivil.AsNoTracking()
            .Include(n => n.Nadomestek).ThenInclude(z => z.Alergeni)
            .Where(n => ziviloIdji.Contains(n.ZiviloId))
            .ToListAsync();

        var (cene, zaloge) = await CeneInShramba(uporabnik, recepti, pari.Select(p => p.Nadomestek));
        var ocena = Cene.OceniRecept(izbran, steviloPorcij, cene, zaloge);

        var omejitve = izbran.PrehranskeOmejitve.Select(o => o.Id).ToHashSet();
        var sestavine = izbran.Sestavine.Select(s => s.ZiviloId).ToHashSet();

        var alternative = ocena.ZaNakup is null or 0
            ? []
            : recepti
                .Where(r => r.Id != izbran.Id && omejitve.All(o => r.PrehranskeOmejitve.Any(x => x.Id == o)))
                .Select(r => (Recept: r, Ocena: Cene.OceniRecept(r, steviloPorcij, cene, zaloge)))
                .Where(x => x.Ocena.ZaNakup < ocena.ZaNakup)
                .Select(x => new CenejsaAlternativa(
                    x.Ocena,
                    ocena.ZaNakup!.Value - x.Ocena.ZaNakup!.Value,
                    x.Recept.Sestavine.Select(s => s.ZiviloId).Distinct().Count(sestavine.Contains),
                    x.Recept.PrehranskeOmejitve.OrderBy(o => o.Id).Select(o => o.Ime).ToList()))
                .OrderByDescending(a => a.Prihranek).ThenByDescending(a => a.SkupnihSestavin)
                .Take(10)
                .ToList();

        var alergeni = await AlergeniUporabnika(uporabnik.Id);
        var nadomestki = Cene.CenejsiNadomestki(ocena, pari, cene, zaloge, alergeni);

        var sporocilo = ocena.ZaNakup switch
        {
            null => $"Cene ni mogoče oceniti, ker ni podatka o ceni za: {string.Join(", ", ocena.BrezCene)}.",
            0 => "Za ta recept imaš v shrambi vse sestavine, dodatni stroški niso potrebni.",
            _ when alternative.Count == 0 && nadomestki.Count == 0 => "Cenejše alternative nismo našli.",
            _ => $"Cenejših receptov: {alternative.Count}, cenejših nadomestkov sestavin: {nadomestki.Count}."
        };

        return new CenejseOdgovor(ocena, alternative, nadomestki, sporocilo);
    }

    // ---------- pomožne metode ----------

    private async Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return await db.Uporabniki.FindAsync(id);
    }

    private IQueryable<Recept> Recepti(Uporabnik uporabnik) => db.Recepti.AsNoTracking()
        .VidniZa(uporabnik)
        .Include(r => r.Sestavine).ThenInclude(s => s.Zivilo)
        .Include(r => r.PrehranskeOmejitve)
        .AsSplitQuery();

    // cene živil iz receptov (in nadomestkov) ter zaloge, ki jih uporabnik sme porabiti (UZ-4.3)
    private async Task<(Dictionary<int, Cene.CenaZivila> Cene, List<ZalogaShrambe> Zaloge)> CeneInShramba(
        Uporabnik uporabnik, List<Recept> recepti, IEnumerable<Zivilo>? dodatna = null)
    {
        var zivila = recepti.SelectMany(r => r.Sestavine).Select(s => s.Zivilo).Concat(dodatna ?? []).ToList();
        var idji = zivila.Select(z => z.Id).Distinct().ToList();

        var nakupi = await db.Nakupi.AsNoTracking()
            .Where(n => n.GospodinjstvoId == uporabnik.GospodinjstvoId && n.ZiviloId != null && idji.Contains(n.ZiviloId.Value))
            .ToListAsync();

        var danes = Svezost.Danes();
        var zaloge = await db.ZalogeShrambe.AsNoTracking()
            .DostopneZa(uporabnik)
            .Where(z => z.RokUporabnosti == null || z.RokUporabnosti >= danes)
            .ToListAsync();

        return (Cene.Oceni(zivila, nakupi), zaloge);
    }

    private async Task<HashSet<int>> AlergeniUporabnika(int uporabnikId) =>
        (await db.Uporabniki.AsNoTracking().Where(u => u.Id == uporabnikId)
            .SelectMany(u => u.Alergeni).Select(a => a.Id).ToListAsync()).ToHashSet();
}
