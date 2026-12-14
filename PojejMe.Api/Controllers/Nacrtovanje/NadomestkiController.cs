using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Api.Controllers.Nacrtovanje;

// UZ-4.6 Nadomestki sestavin: predlogi za sestavine recepta, ki manjkajo v shrambi ali vsebujejo alergen
// pare nadomestkov ureja administrator (POST /api/zivila/{id}/nadomestki)
[ApiController]
[Authorize]
[Route("api/recepti/{receptId:int}/nadomestki")]
public class NadomestkiController(PojejMeDbContext db) : ControllerBase
{
    // GET api/recepti/5/nadomestki?gospodinjstvo=true&vse=false
    // gospodinjstvo=true: upošteva alergene vseh članov gospodinjstva (skupen obrok), sicer samo moje
    // vse=true: predlogi za vse sestavine, ne samo za manjkajoče in tiste z alergeni
    [HttpGet]
    public async Task<ActionResult<NadomestkiReceptaOdgovor>> Predlogi(
        int receptId, [FromQuery] bool gospodinjstvo = false, [FromQuery] bool vse = false)
    {
        var uporabnikId = int.Parse(User.FindFirstValue("sub")!);
        var uporabnik = await db.Uporabniki.FindAsync(uporabnikId);
        if (uporabnik is null) return Unauthorized();

        var recept = await db.Recepti.AsNoTracking()
            .VidniZa(uporabnik)
            .Include(r => r.Sestavine).ThenInclude(s => s.Zivilo).ThenInclude(z => z.Alergeni)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.Id == receptId);
        if (recept is null) return NotFound();

        var alergeni = await db.Uporabniki.AsNoTracking()
            .Where(u => gospodinjstvo ? u.GospodinjstvoId == uporabnik.GospodinjstvoId : u.Id == uporabnik.Id)
            .SelectMany(u => u.Alergeni)
            .Distinct()
            .OrderBy(a => a.Id)
            .ToListAsync();

        var ziviloIdji = recept.Sestavine.Select(s => s.ZiviloId).ToList();
        var pari = await db.NadomestkiZivil.AsNoTracking()
            .Include(n => n.Nadomestek).ThenInclude(z => z.Alergeni)
            .Where(n => ziviloIdji.Contains(n.ZiviloId))
            .ToListAsync();

        var danes = Svezost.Danes();
        var zaloge = await db.ZalogeShrambe.AsNoTracking()
            .DostopneZa(uporabnik)
            .Where(z => z.RokUporabnosti == null || z.RokUporabnosti >= danes)
            .Include(z => z.Zivilo).ThenInclude(z => z.Alergeni)
            .ToListAsync();

        var sestavine = NadomestkiSestavin.Predlagaj(recept, alergeni.Select(a => a.Id).ToHashSet(), pari, zaloge, vse);

        var sporocilo = sestavine.Count == 0
            ? "Vse sestavine imaš v shrambi in nobena ne vsebuje tvojih alergenov."
            : sestavine.Any(s => s.Predlogi.Count == 0)
                ? "Za nekatere sestavine nismo našli nadomestka; administrator lahko doda pare v bazo nadomestkov."
                : $"Predlogi nadomestkov za {sestavine.Count} sestavin.";

        return new NadomestkiReceptaOdgovor(recept.Id, recept.Ime, alergeni.Select(a => a.Ime).ToList(), sestavine, sporocilo);
    }
}
