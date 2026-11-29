using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Statistika;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Statistika;

// UZ-1.7 Uravnoteženost shrambe (samo podatki lastnega gospodinjstva)
[ApiController]
[Authorize]
[Route("api/statistika")]
public class UravnotezenostController(PojejMeDbContext db) : ControllerBase
{
    // ---------- UZ-1.7 uravnoteženost shrambe ----------

    // delež štejemo po številu zapisov v shrambi (en zapis = ena zaloga); preslikava skupin je v KategorijeHrane
    [HttpGet("uravnotezenost")]
    public async Task<ActionResult<UravnotezenostOdgovor>> Uravnotezenost()
    {
        var uporabnik = await NaloziUporabnika();
        if (uporabnik is null) return Unauthorized();

        var poSkupinah = await db.ZalogeShrambe.AsNoTracking()
            .Where(z => z.GospodinjstvoId == uporabnik.GospodinjstvoId)
            .GroupBy(z => z.Zivilo.SkupinaId)
            .Select(g => new { SkupinaId = g.Key, Stevilo = g.Count() })
            .ToListAsync();

        var kategorije = Enum.GetValues<KategorijaHrane>();
        var stevila = kategorije
            .Select(k => poSkupinah.Where(s => KategorijeHrane.Iz(s.SkupinaId) == k).Sum(s => s.Stevilo))
            .ToArray();
        var odstotki = KategorijeHrane.Odstotki(stevila);
        var skupaj = stevila.Sum();

        int Delez(KategorijaHrane k) => odstotki[Array.IndexOf(kategorije, k)];

        return new UravnotezenostOdgovor(
            skupaj,
            Delez(KategorijaHrane.Sadje), Delez(KategorijaHrane.Zelenjava),
            Delez(KategorijaHrane.Beljakovine), Delez(KategorijaHrane.Predelana), Delez(KategorijaHrane.Drugo),
            skupaj == 0 ? "Shramba je prazna, zato ni deležev." : null);
    }


    private Task<Uporabnik?> NaloziUporabnika()
    {
        var id = int.Parse(User.FindFirstValue("sub")!);
        return db.Uporabniki.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
    }
}
