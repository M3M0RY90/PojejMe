using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;
using PojejMe.Tests.Sklop2;

namespace PojejMe.Tests.Sklop1;

// sklop 1: pomožne metode za pripravo podatkov v testni bazi (TestnaBaza iz sklopa 2)
// testni uporabniki iz PojejMeDbContext: Ana = 1 (lastnica, gospodinjstvo 1), Bor = 2 (član, gospodinjstvo 1),
// Cene = 3 (lastnik, gospodinjstvo 2)
internal static class Pomozno
{
    // spremeni uporabnika neposredno v bazi
    public static void Spremeni(this TestnaBaza baza, int uporabnikId, Action<Uporabnik> spremembe)
    {
        using var db = baza.Nova();
        var uporabnik = db.Uporabniki.Find(uporabnikId)!;
        spremembe(uporabnik);
        db.SaveChanges();
    }

    // prebere svež zapis uporabnika iz baze
    public static Uporabnik Preberi(this TestnaBaza baza, int uporabnikId)
    {
        using var db = baza.Nova();
        return db.Uporabniki.First(u => u.Id == uporabnikId);
    }

    public static void NastaviKodo(this TestnaBaza baza, int gospodinjstvoId, string? koda, DateTime? poteceOb)
    {
        using var db = baza.Nova();
        var gospodinjstvo = db.Gospodinjstva.Find(gospodinjstvoId)!;
        gospodinjstvo.Koda = koda;
        gospodinjstvo.KodaPoteceOb = poteceOb;
        db.SaveChanges();
    }

    public static Zivilo DodajZiviloSCeno(this TestnaBaza baza, string ime, int skupinaId, decimal cena, Enota cenaEnota)
    {
        using var db = baza.Nova();
        var zivilo = new Zivilo { Ime = ime, SkupinaId = skupinaId, Cena = cena, CenaEnota = cenaEnota };
        db.Zivila.Add(zivilo);
        db.SaveChanges();
        return zivilo;
    }

    // dogodek porabe ali zavržka; privzeto se zgodi zdaj
    public static DogodekZaloge DodajDogodek(this TestnaBaza baza, int ziviloId, decimal kolicina, Enota enota,
        VrstaDogodka vrsta, int gospodinjstvoId = 1, DateTime? cas = null)
    {
        using var db = baza.Nova();
        var dogodek = new DogodekZaloge
        {
            GospodinjstvoId = gospodinjstvoId, ZiviloId = ziviloId, Kolicina = kolicina, Enota = enota,
            Vrsta = vrsta, UporabnikId = 1, Cas = cas ?? DateTime.UtcNow
        };
        db.DogodkiZaloge.Add(dogodek);
        db.SaveChanges();
        return dogodek;
    }

    public static Recept DodajRecept(this TestnaBaza baza, string ime, int avtorId, bool javen, params int[] ziviloIds)
    {
        using var db = baza.Nova();
        var recept = new Recept
        {
            Ime = ime, AvtorId = avtorId, Javen = javen, SteviloPorcij = 2, UstvarjenOb = DateTime.UtcNow
        };
        foreach (var id in ziviloIds)
            recept.Sestavine.Add(new SestavinaRecepta { ZiviloId = id, Kolicina = 1, Enota = Enota.kg });
        db.Recepti.Add(recept);
        db.SaveChanges();
        return recept;
    }

    // uporabniku doda alergen iz šifranta (UZ-1.2)
    public static void DodajAlergen(this TestnaBaza baza, int uporabnikId, int alergenId)
    {
        using var db = baza.Nova();
        var uporabnik = db.Uporabniki.Include(u => u.Alergeni).First(u => u.Id == uporabnikId);
        uporabnik.Alergeni.Add(db.Alergeni.Find(alergenId)!);
        db.SaveChanges();
    }

    // zaloga z rokom čez podano število dni (negativno = že poteklo, null = brez roka)
    public static ZalogaShrambe DodajZalogoZRokom(this TestnaBaza baza, string ime, int? dniDoRoka,
        int gospodinjstvoId = 1, int skupinaId = 5)
    {
        var zivilo = baza.DodajZivilo(ime, skupinaId);
        DateOnly? rok = dniDoRoka is null ? null : Svezost.Danes().AddDays(dniDoRoka.Value);
        return baza.DodajZalogo(zivilo.Id, 1, Enota.kg, gospodinjstvoId, dodalId: 1, rok: rok);
    }

    // nastavitve v pomnilniku (kot appsettings.json, npr. ("Admin:Email", "admin@primer.si"))
    public static IConfiguration Nastavitve(params (string Kljuc, string? Vrednost)[] vrednosti) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(vrednosti.Select(v => new KeyValuePair<string, string?>(v.Kljuc, v.Vrednost)))
            .Build();

    public static DateOnly Danes() => Svezost.Danes();
}

// lažen ponudnik e-pošte: zapomni si poslana sporočila, uspeh pošiljanja pa se nastavi v testu
internal sealed class LazniEposta : IEposta
{
    public List<(string Naslov, string Zadeva, string Besedilo)> Poslano { get; } = [];
    public bool Uspeh { get; set; } = true;

    public Task<bool> PosljiAsync(string naslov, string zadeva, string besedilo)
    {
        if (Uspeh) Poslano.Add((naslov, zadeva, besedilo));
        return Task.FromResult(Uspeh);
    }
}
