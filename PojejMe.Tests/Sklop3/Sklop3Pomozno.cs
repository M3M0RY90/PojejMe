using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Shramba;
using PojejMe.Tests.Sklop2;

namespace PojejMe.Tests.Sklop3;

// sklop 3: pomožne metode za teste kontrolerjev receptov (testna baza SQLite iz sklopa 2)
// testni uporabniki iz PojejMeDbContext: Ana = 1 in Bor = 2 (gospodinjstvo 1), Cene = 3 (gospodinjstvo 2);
// uporabnik 999 ne obstaja (za primere "neznan uporabnik")
internal static class Sklop3Pomozno
{
    public static SestavinaVnos S(int ziviloId, decimal kolicina, Enota enota) =>
        new() { ZiviloId = ziviloId, Kolicina = kolicina, Enota = enota };

    public static ReceptVnos Vnos(string ime, params SestavinaVnos[] sestavine) => new()
    {
        Ime = ime,
        Opis = "Testni recept",
        SteviloPorcij = 2,
        CasPripraveMin = 30,
        Sestavine = [.. sestavine],
        Koraki = ["Zmešaj.", "Speci."]
    };

    // recept zapiše neposredno v bazo (brez kontrolerja), npr. za teste ocen in priljubljenih
    public static Recept DodajRecept(this TestnaBaza baza, string ime, int avtorId = 1, bool javen = false)
    {
        using var db = baza.Nova();
        var recept = new Recept
        {
            Ime = ime,
            AvtorId = avtorId,
            SteviloPorcij = 1,
            Javen = javen,
            UstvarjenOb = DateTime.UtcNow
        };
        db.Recepti.Add(recept);
        db.SaveChanges();
        return recept;
    }

    // napake validacije iz odgovora 400 (ValidationProblem)
    public static IDictionary<string, string[]> Napake<T>(ActionResult<T> r) =>
        ((ValidationProblemDetails)((ObjectResult)r.Result!).Value!).Errors;

    public static DateOnly Danes(int zamikDni = 0) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(zamikDni);
}

// okolje za kontroler receptov: kam se shranjujejo slike (WebRootPath ali ContentRootPath/wwwroot)
internal sealed class TestnoOkolje(string contentRoot, string? webRoot) : IWebHostEnvironment
{
    public string WebRootPath { get; set; } = webRoot!;
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string ApplicationName { get; set; } = "PojejMe.Tests";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string ContentRootPath { get; set; } = contentRoot;
    public string EnvironmentName { get; set; } = "Test";
}
