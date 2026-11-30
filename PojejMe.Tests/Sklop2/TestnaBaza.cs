using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Shramba;

namespace PojejMe.Tests.Sklop2;

// sklop 2: baza SQLite v pomnilniku za teste kontrolerjev
// za razliko od ponudnika InMemory upošteva tuje ključe in enolične indekse (npr. brisanje živila v uporabi)
// testni podatki iz PojejMeDbContext (HasData): gospodinjstvo 1 (Ana = 1, Bor = 2), gospodinjstvo 2 (Cene = 3),
// skupine živil 1–14 in alergeni 1–14
internal sealed class TestnaBaza : IDisposable
{
    private readonly SqliteConnection povezava = new("DataSource=:memory:");

    // storitve, ki jih kontroler potrebuje za Problem() in ValidationProblem()
    private static readonly IServiceProvider Storitve =
        new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider();

    public TestnaBaza()
    {
        povezava.Open();
        using var db = Nova();
        db.Database.EnsureCreated();
    }

    // vsak klic vrne nov kontekst (kot vsak zahtevek v aplikaciji), baza pa ostane ista
    public PojejMeDbContext Nova() =>
        new(new DbContextOptionsBuilder<PojejMeDbContext>().UseSqlite(povezava).Options);

    public void Dispose() => povezava.Dispose();

    // kontrolerju nastavi HttpContext; sub = Id prijavljenega uporabnika iz žetona (null = brez prijave)
    public static T Z<T>(T kontroler, int? sub = null) where T : ControllerBase
    {
        var identiteta = sub is null ? new ClaimsIdentity() : new ClaimsIdentity([new Claim("sub", sub.Value.ToString())], "test");
        kontroler.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { RequestServices = Storitve, User = new ClaimsPrincipal(identiteta) }
        };
        return kontroler;
    }

    public Zivilo DodajZivilo(string ime, int skupinaId, decimal kcal = 0, params int[] alergenIds)
    {
        using var db = Nova();
        var zivilo = new Zivilo { Ime = ime, SkupinaId = skupinaId, EnergijaKcal = kcal };
        zivilo.Alergeni.AddRange(db.Alergeni.Where(a => alergenIds.Contains(a.Id)));
        db.Zivila.Add(zivilo);
        db.SaveChanges();
        return zivilo;
    }

    public ZalogaShrambe DodajZalogo(int ziviloId, decimal kolicina, Enota enota, int gospodinjstvoId = 1,
        int dodalId = 1, Lokacija lokacija = Lokacija.Hladilnik, DateOnly? rok = null)
    {
        using var db = Nova();
        var zaloga = new ZalogaShrambe
        {
            GospodinjstvoId = gospodinjstvoId, ZiviloId = ziviloId, Kolicina = kolicina, Enota = enota,
            Lokacija = lokacija, RokUporabnosti = rok, DodalId = dodalId, DodanoOb = DateTime.UtcNow
        };
        db.ZalogeShrambe.Add(zaloga);
        db.SaveChanges();
        return zaloga;
    }

    public PostavkaNakupovalnegaSeznama DodajPostavko(int? ziviloId, decimal kolicina, Enota enota,
        int gospodinjstvoId = 1, string? ime = null)
    {
        using var db = Nova();
        var postavka = new PostavkaNakupovalnegaSeznama
        {
            GospodinjstvoId = gospodinjstvoId, ZiviloId = ziviloId, Ime = ime, Kolicina = kolicina, Enota = enota,
            DodanoOb = DateTime.UtcNow
        };
        db.PostavkeNakupovalnegaSeznama.Add(postavka);
        db.SaveChanges();
        return postavka;
    }

    public DogodekZaloge DodajZavrzek(int ziviloId, int gospodinjstvoId = 1, int dniNazaj = 1)
    {
        using var db = Nova();
        var dogodek = new DogodekZaloge
        {
            GospodinjstvoId = gospodinjstvoId, ZiviloId = ziviloId, Kolicina = 1, Enota = Enota.kos,
            Vrsta = VrstaDogodka.Zavrzeno, UporabnikId = 1, Cas = DateTime.UtcNow.AddDays(-dniNazaj)
        };
        db.DogodkiZaloge.Add(dogodek);
        db.SaveChanges();
        return dogodek;
    }
}

// pomožne metode za branje rezultatov kontrolerjev
internal static class Rezultat
{
    // vrednost iz ActionResult<T> (neposredna vrednost, Ok ali CreatedAtAction)
    public static T Vrednost<T>(ActionResult<T> r) =>
        r.Value ?? (T)((ObjectResult)r.Result!).Value!;

    // statusna koda (200, če je vrnjena neposredna vrednost)
    public static int Status<T>(ActionResult<T> r) => r.Result switch
    {
        null => 200,
        ObjectResult o => o.StatusCode ?? 200,
        StatusCodeResult s => s.StatusCode,
        _ => throw new InvalidOperationException()
    };

    public static int Status(IActionResult r) => r switch
    {
        ObjectResult o => o.StatusCode ?? 200,
        StatusCodeResult s => s.StatusCode,
        _ => throw new InvalidOperationException()
    };

    public static string? Podrobnosti<T>(ActionResult<T> r) =>
        ((r.Result as ObjectResult)?.Value as ProblemDetails)?.Detail;
}
