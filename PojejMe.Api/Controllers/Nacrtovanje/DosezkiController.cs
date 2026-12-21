using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Nacrtovanje;

// UZ-4.9 Točke, dnevi brez zavržkov in značke: osebni dosežki in dosežki gospodinjstva z lestvico članov
[ApiController]
[Authorize]
[Route("api/dosezki")]
public class DosezkiController(PojejMeDbContext db) : ControllerBase
{
    // GET api/dosezki
    [HttpGet]
    public async Task<ActionResult<DosezkiOdgovor>> Pridobi()
    {
        var uporabnikId = int.Parse(User.FindFirstValue("sub")!);
        var uporabnik = await db.Uporabniki.AsNoTracking().Include(u => u.Gospodinjstvo)
            .FirstOrDefaultAsync(u => u.Id == uporabnikId);
        if (uporabnik is null) return Unauthorized();

        var gospodinjstvoId = uporabnik.GospodinjstvoId;
        var danes = Svezost.Danes();

        var clani = await db.Uporabniki.AsNoTracking()
            .Where(u => u.GospodinjstvoId == gospodinjstvoId).OrderBy(u => u.Id).ToListAsync();
        var idji = clani.Select(c => c.Id).ToList();

        // ---- podatki za vse člane naenkrat ----
        var priprave = await db.PripraveReceptov.AsNoTracking()
            .Where(p => idji.Contains(p.Recept.AvtorId))
            .Select(p => new { p.Recept.AvtorId, p.SkuhanoOb })
            .ToListAsync();
        var dogodki = await db.DogodkiZaloge.AsNoTracking()
            .Where(d => idji.Contains(d.UporabnikId))
            .Select(d => new { d.UporabnikId, d.GospodinjstvoId, d.Vrsta, d.Cas })
            .ToListAsync();
        var viski = await db.Viski.AsNoTracking()
            .Where(v => v.Stanje == StanjeViska.Prevzet
                        && (idji.Contains(v.ObjavilId) || (v.RezerviralId != null && idji.Contains(v.RezerviralId.Value))))
            .Select(v => new { v.ObjavilId, v.RezerviralId, v.GospodinjstvoId })
            .ToListAsync();
        var kuhanja = await db.DezurstvaKuhanja.AsNoTracking()
            .Where(d => d.GospodinjstvoId == gospodinjstvoId)
            .Select(d => new { d.KuharId, d.Datum })
            .ToListAsync();
        var priljubljeni = await db.PriljubljeniRecepti.AsNoTracking()
            .Where(p => idji.Contains(p.UporabnikId) || idji.Contains(p.Recept.AvtorId))
            .Select(p => new { p.UporabnikId, p.Recept.AvtorId })
            .ToListAsync();
        var prviRecepti = await db.Recepti.AsNoTracking()
            .Where(r => idji.Contains(r.AvtorId))
            .GroupBy(r => r.AvtorId)
            .Select(g => new { AvtorId = g.Key, Prvi = g.Min(r => r.UstvarjenOb) })
            .ToListAsync();
        var prveZaloge = await db.ZalogeShrambe.AsNoTracking()
            .Where(z => idji.Contains(z.DodalId))
            .GroupBy(z => z.DodalId)
            .Select(g => new { DodalId = g.Key, Prvi = g.Min(z => z.DodanoOb) })
            .ToListAsync();

        // ---- osebni dosežki vsakega člana ----
        var osebni = clani.Select(c =>
        {
            var mojiDogodki = dogodki.Where(d => d.UporabnikId == c.Id).ToList();
            var zacetki = new List<DateTime>();
            zacetki.AddRange(mojiDogodki.Select(d => d.Cas));
            zacetki.AddRange(priprave.Where(p => p.AvtorId == c.Id).Select(p => p.SkuhanoOb));
            zacetki.AddRange(prviRecepti.Where(r => r.AvtorId == c.Id).Select(r => r.Prvi));
            zacetki.AddRange(prveZaloge.Where(z => z.DodalId == c.Id).Select(z => z.Prvi));

            var aktivnost = new Dosezki.Aktivnost(
                Skuhanih: priprave.Count(p => p.AvtorId == c.Id),
                Porabljenih: mojiDogodki.Count(d => d.Vrsta == VrstaDogodka.Porabljeno),
                Zavrzenih: mojiDogodki.Count(d => d.Vrsta == VrstaDogodka.Zavrzeno),
                Podarjenih: viski.Count(v => v.ObjavilId == c.Id),
                Prevzetih: viski.Count(v => v.RezerviralId == c.Id),
                OpravljenihKuhanj: kuhanja.Count(k => k.KuharId == c.Id && k.Datum < danes),
                PriljubljenoPriDrugih: priljubljeni.Count(p => p.AvtorId == c.Id && p.UporabnikId != c.Id),
                Priljubljenih: priljubljeni.Count(p => p.UporabnikId == c.Id),
                Zacetek: zacetki.Count == 0 ? null : Svezost.Datum(zacetki.Min()),
                DneviZavrzkov: mojiDogodki.Where(d => d.Vrsta == VrstaDogodka.Zavrzeno).Select(d => Svezost.Datum(d.Cas)).ToList());

            return Dosezki.Osebni(c.Id, c.Ime, aktivnost, danes);
        }).ToList();

        // ---- gospodinjstvo ----
        // začetek: prva aktivnost katerega koli člana ali prvi zapis v shrambi/jedilniku/stroških gospodinjstva
        var zacetkiGospodinjstva = new List<DateTime>();
        zacetkiGospodinjstva.AddRange(dogodki.Where(d => d.GospodinjstvoId == gospodinjstvoId).Select(d => d.Cas));
        var prvaZaloga = await db.ZalogeShrambe.Where(z => z.GospodinjstvoId == gospodinjstvoId).MinAsync(z => (DateTime?)z.DodanoOb);
        var prviObrok = await db.ObrokiJedilnika.Where(o => o.GospodinjstvoId == gospodinjstvoId).MinAsync(o => (DateTime?)o.DodanoOb);
        var prviNakup = await db.Nakupi.Where(n => n.GospodinjstvoId == gospodinjstvoId).MinAsync(n => (DateTime?)n.DodanoOb);
        foreach (var cas in new[] { prvaZaloga, prviObrok, prviNakup }.Where(c => c is not null))
            zacetkiGospodinjstva.Add(cas!.Value);

        // zavržki gospodinjstva: vsi dogodki v tem gospodinjstvu (tudi tistih, ki so medtem odšli)
        var zavrzkiGospodinjstva = await db.DogodkiZaloge.AsNoTracking()
            .Where(d => d.GospodinjstvoId == gospodinjstvoId && d.Vrsta == VrstaDogodka.Zavrzeno)
            .Select(d => d.Cas)
            .ToListAsync();

        var (nizG, najdaljsiG) = Dosezki.NizBrezZavrzkov(danes,
            zacetkiGospodinjstva.Count == 0 ? null : Svezost.Datum(zacetkiGospodinjstva.Min()),
            zavrzkiGospodinjstva.Select(Svezost.Datum));

        var datumiObrokov = await db.ObrokiJedilnika.AsNoTracking()
            .Where(o => o.GospodinjstvoId == gospodinjstvoId).Select(o => o.Datum).ToListAsync();
        var najvecVTednu = datumiObrokov.GroupBy(Jedilnik.ZacetekTedna).Select(g => g.Count()).DefaultIfEmpty(0).Max();
        var nakupov = await db.Nakupi.CountAsync(n => n.GospodinjstvoId == gospodinjstvoId);
        var podarjenih = viski.Count(v => v.GospodinjstvoId == gospodinjstvoId);
        var clanovSKuhanjem = idji.Count(id => kuhanja.Any(k => k.KuharId == id));

        var znackeG = Dosezki.ZnackeGospodinjstva(najdaljsiG, najvecVTednu, clanovSKuhanjem, clani.Count, podarjenih, nakupov);

        var lestvica = osebni
            .OrderByDescending(o => o.Tocke).ThenByDescending(o => o.DniBrezZavrzkov).ThenBy(o => o.UporabnikId)
            .Select((o, i) => new ClanLestvice(i + 1, o.UporabnikId, o.Ime, o.Tocke, o.DniBrezZavrzkov,
                o.Znacke.Count(z => z.Pridobljena)))
            .ToList();

        var gospodinjstvo = new DosezkiGospodinjstva(gospodinjstvoId, uporabnik.Gospodinjstvo.Ime,
            osebni.Sum(o => o.Tocke), nizG, najdaljsiG, znackeG, lestvica);

        return new DosezkiOdgovor(osebni.Single(o => o.UporabnikId == uporabnik.Id), gospodinjstvo);
    }
}
