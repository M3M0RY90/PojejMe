using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Statistika;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Statistika;

// UZ-1.5 Nadzorna plošča: živila pred iztekom, recept dneva in hiter povzetek shrambe
[ApiController]
[Authorize]
[Route("api/nadzorna-plosca")]
public class NadzornaPloscaController(PojejMeDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<NadzornaPloscaOdgovor>> Pridobi()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        var uporabnik = await db.Uporabniki.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (uporabnik is null) return Unauthorized();

        var gospodinjstvoId = uporabnik.GospodinjstvoId;
        var danes = Svezost.Danes();
        var meja = danes.AddDays(Svezost.MejaKmaluPotece);

        var zaloge = db.ZalogeShrambe.Where(z => z.GospodinjstvoId == gospodinjstvoId);
        var steviloZalog = await zaloge.CountAsync();
        var poteklo = await zaloge.CountAsync(z => z.RokUporabnosti != null && z.RokUporabnosti < danes);

        // danes in naslednji 3 dnevi; pretečena živila so v povzetku posebej
        var kmalu = await zaloge.AsNoTracking()
            .Include(z => z.Zivilo)
            .Where(z => z.RokUporabnosti != null && z.RokUporabnosti >= danes && z.RokUporabnosti <= meja)
            .OrderBy(z => z.RokUporabnosti).ThenBy(z => z.Id)
            .ToListAsync();

        var kmaluPotecena = kmalu
            .Select(z => new KmaluPotecenoZivilo(z.Id, z.Zivilo.Ime, z.Kolicina, z.Enota, z.Lokacija,
                z.RokUporabnosti!.Value, z.RokUporabnosti!.Value.DayNumber - danes.DayNumber))
            .ToList();

        var steviloClanov = await db.Uporabniki.CountAsync(u => u.GospodinjstvoId == gospodinjstvoId);

        var sporocilo = steviloZalog == 0
            ? "Shramba je prazna. Dodaj prvo živilo."
            : kmaluPotecena.Count == 0 ? $"Nobeno živilo ne poteče v naslednjih {Svezost.MejaKmaluPotece} dneh." : null;

        return new NadzornaPloscaOdgovor(
            kmaluPotecena,
            await IzberiReceptDneva(uporabnik, kmalu.Select(z => z.ZiviloId).ToHashSet(), danes),
            new PovzetekShrambe(steviloZalog, kmaluPotecena.Count, poteklo, steviloClanov, sporocilo));
    }

    // recept dneva: iz uporabnikovih in javnih receptov, brez receptov z uporabnikovimi alergeni (UZ-1.2);
    // prednost imajo recepti, ki porabijo največ živil, ki kmalu potečejo; med enakovrednimi izbere dan v letu
    // (isti dan vedno isti recept)
    private async Task<ReceptDneva?> IzberiReceptDneva(Uporabnik uporabnik, HashSet<int> kriticnaZivila, DateOnly danes)
    {
        var recepti = await db.Recepti.AsNoTracking()
            .Where(r => r.AvtorId == uporabnik.Id || r.Javen)
            .Select(r => new { r.Id, r.Ime })
            .ToListAsync();
        if (recepti.Count == 0) return null;

        var sestavine = await db.SestavineReceptov.AsNoTracking()
            .Where(s => s.Recept.AvtorId == uporabnik.Id || s.Recept.Javen)
            .Select(s => new { s.ReceptId, s.ZiviloId })
            .ToListAsync();

        // živila, ki vsebujejo vsaj enega od uporabnikovih alergenov
        var alergenIds = await db.Uporabniki.AsNoTracking()
            .Where(u => u.Id == uporabnik.Id)
            .SelectMany(u => u.Alergeni.Select(a => a.Id))
            .ToListAsync();
        var prepovedana = alergenIds.Count == 0
            ? new HashSet<int>()
            : (await db.Zivila.AsNoTracking()
                .Where(z => z.Alergeni.Any(a => alergenIds.Contains(a.Id)))
                .Select(z => z.Id)
                .ToListAsync()).ToHashSet();

        var poReceptih = sestavine.GroupBy(s => s.ReceptId)
            .ToDictionary(g => g.Key, g => g.Select(s => s.ZiviloId).Distinct().ToList());

        var kandidati = recepti
            .Select(r =>
            {
                var zivila = poReceptih.TryGetValue(r.Id, out var z) ? z : new List<int>();
                return new { r.Id, r.Ime, Zivila = zivila, Tocke = zivila.Count(kriticnaZivila.Contains) };
            })
            .Where(k => !k.Zivila.Any(prepovedana.Contains))
            .OrderByDescending(k => k.Tocke).ThenBy(k => k.Id)
            .ToList();
        if (kandidati.Count == 0) return null;

        var najboljsi = kandidati.Where(k => k.Tocke == kandidati[0].Tocke).ToList();
        var izbran = najboljsi[danes.DayNumber % najboljsi.Count];

        return new ReceptDneva(izbran.Id, izbran.Ime,
            izbran.Tocke > 0 ? "Porabi živila, ki kmalu potečejo." : "Predlog za danes.");
    }
}
