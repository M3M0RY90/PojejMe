using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Services;

// skupno za shrambo in nakupovalni seznam: najprej prijavljeni uporabnik iz žetona,
// sicer testni uporabnik (Ana, Bor, Cene) iz glave X-Uporabnik-Id
public static class TrenutniUporabnik
{
    public const string NeznanDetail =
        "Prijavi se (Authorize) ali v glavi X-Uporabnik-Id pošlji Id testnega uporabnika (1, 2 ali 3).";

    public static Task<Uporabnik?> Nalozi(PojejMeDbContext db, ClaimsPrincipal user, int? glavaId)
    {
        var id = int.TryParse(user.FindFirstValue("sub"), out var izZetona) ? izZetona : glavaId;
        return id is null ? Task.FromResult<Uporabnik?>(null) : db.Uporabniki.FirstOrDefaultAsync(u => u.Id == id);
    }
}
