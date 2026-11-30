using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Shramba;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop2;

// UZ-2.1 urejanje živil (administrator) in UZ-2.8 hranilna vrednost
[TestClass]
public class ZivilaControllerTests
{
    private const string Kljuc = "testni-admin-kljuc";
    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private ZivilaController Kontroler(int? sub = null, string? adminKljuc = Kljuc)
    {
        var nastavitve = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Admin:Kljuc"] = adminKljuc })
            .Build();
        return TestnaBaza.Z(new ZivilaController(baza.Nova(), nastavitve), sub);
    }

    private static ZiviloVnos Vnos(string ime = "Jabolko", int skupinaId = 1, params int[] alergeni) =>
        new() { Ime = ime, SkupinaId = skupinaId, EnergijaKcal = 52, OgljikoviHidrati = 14, AlergenIds = [.. alergeni] };

    // ---------- branje ----------

    [TestMethod]
    public async Task Test_Seznam_IskanjeInFilterPoSkupini()
    {
        baza.DodajZivilo("Jabolko", 1);
        baza.DodajZivilo("Mleko", 5);
        var k = Kontroler();

        Assert.AreEqual(2, (await k.Seznam(null, null)).Count);
        Assert.AreEqual("Jabolko", (await k.Seznam("Jab", null)).Single().Ime);
        Assert.AreEqual("Mleko", (await k.Seznam(null, 5)).Single().Ime);
        Assert.AreEqual(2, (await k.Seznam("  ", null)).Count);
    }

    [TestMethod]
    public async Task Test_Podrobno_ObstojeceIn404()
    {
        var z = baza.DodajZivilo("Kruh", 3, 247, 1);
        var k = Kontroler();

        var r = Vrednost(await k.Podrobno(z.Id));
        Assert.AreEqual("Žita in žitni izdelki", r.Skupina);
        CollectionAssert.AreEqual(new[] { "Gluten" }, r.Alergeni);
        Assert.AreEqual(404, Status(await k.Podrobno(9999)));
    }

    [TestMethod]
    public async Task Test_SkupineInAlergeni_Sifranta()
    {
        var k = Kontroler();
        Assert.AreEqual(14, (await k.Skupine()).Count);
        Assert.AreEqual("Gluten", (await k.Alergeni())[0].Ime);
    }

    // ---------- UZ-2.8 hranilna vrednost ----------

    [TestMethod]
    public async Task Test_HranilnaVrednost_AlergenIzProfilaPrijavljenega()
    {
        var kruh = baza.DodajZivilo("Kruh", 3, 247, 1, 6);
        using (var db = baza.Nova())
        {
            var ana = db.Uporabniki.Include(u => u.Alergeni).Single(u => u.Id == 1);
            ana.Alergeni.Add(db.Alergeni.Find(1)!);
            db.SaveChanges();
        }

        var r = Vrednost(await Kontroler(sub: 1).HranilnaVrednost(kruh.Id, null));

        CollectionAssert.AreEqual(new[] { "Gluten" }, r.AlergeniIzProfila);
        StringAssert.Contains(r.Opozorilo, "Gluten");
        Assert.AreEqual(247m, r.Hranila!.EnergijaKcal);
    }

    [TestMethod]
    public async Task Test_HranilnaVrednost_PoGlaviProfilBrezAlergenov()
    {
        var kruh = baza.DodajZivilo("Kruh", 3, 247, 1);
        var r = Vrednost(await Kontroler().HranilnaVrednost(kruh.Id, 2));

        Assert.IsNull(r.Opozorilo);
        Assert.IsNull(r.Sporocilo);
    }

    [TestMethod]
    public async Task Test_HranilnaVrednost_BrezUporabnika_NeznanUporabnik_404()
    {
        var sol = baza.DodajZivilo("Sol", 13);
        var k = Kontroler();

        var brez = Vrednost(await k.HranilnaVrednost(sol.Id, null));
        Assert.IsNull(brez.Hranila);
        StringAssert.Contains(brez.Sporocilo, "Ni podatkov");
        StringAssert.Contains(brez.Sporocilo, "prijavi");
        Assert.AreEqual(401, Status(await k.HranilnaVrednost(sol.Id, 999)));
        Assert.AreEqual(404, Status(await k.HranilnaVrednost(9999, 1)));
    }

    // ---------- UZ-2.1 urejanje: dovoljenja ----------

    [TestMethod]
    public async Task Test_Dodaj_BrezKljuca_NapacenKljuc_NiNastavljen_403()
    {
        Assert.AreEqual(403, Status(await Kontroler().Dodaj(Vnos(), null)));
        Assert.AreEqual(403, Status(await Kontroler().Dodaj(Vnos(), "napacen")));
        Assert.AreEqual(403, Status(await Kontroler(adminKljuc: null).Dodaj(Vnos(), Kljuc)));
        Assert.AreEqual(403, Status(await Kontroler(sub: 1).Dodaj(Vnos(), null))); // Ana ni administrator
    }

    [TestMethod]
    public async Task Test_Dodaj_PrijavljenAdministrator_201_BlokiranNe()
    {
        using (var db = baza.Nova())
        {
            db.Uporabniki.Add(new Uporabnik { Id = 10, Ime = "Admin", GospodinjstvoId = 1, Vloga = SistemskaVloga.Administrator });
            db.Uporabniki.Add(new Uporabnik { Id = 11, Ime = "Blokiran", GospodinjstvoId = 1, Vloga = SistemskaVloga.Administrator, Blokiran = true });
            db.SaveChanges();
        }

        Assert.AreEqual(201, Status(await Kontroler(sub: 10, adminKljuc: null).Dodaj(Vnos(), null)));
        Assert.AreEqual(403, Status(await Kontroler(sub: 11, adminKljuc: null).Dodaj(Vnos("Hruška"), null)));
    }

    // ---------- UZ-2.1 urejanje: veljavnost vnosa ----------

    [TestMethod]
    public async Task Test_Dodaj_Veljaven_201_ZAlergeniInCeno()
    {
        var vnos = Vnos("  Pšenični kruh ", 3, 1, 1, 11);
        vnos.Cena = 2.5m;
        vnos.CenaEnota = Enota.kg;

        var r = await Kontroler().Dodaj(vnos, Kljuc);

        Assert.AreEqual(201, Status(r));
        var z = Vrednost(r);
        Assert.AreEqual("Pšenični kruh", z.Ime); // presledki odstranjeni
        CollectionAssert.AreEqual(new[] { "Gluten", "Sezamovo seme" }, z.Alergeni); // podvojen Id 1 samo enkrat
        Assert.AreEqual(Enota.kg, z.CenaEnota);
    }

    [TestMethod]
    public async Task Test_Dodaj_NapakeVnosa()
    {
        baza.DodajZivilo("Jabolko", 1);
        var k = Kontroler();
        var brezEnote = Vnos("Hruška");
        brezEnote.Cena = 1;

        Assert.AreEqual(409, Status(await k.Dodaj(Vnos("Jabolko"), Kljuc)));     // isto ime
        Assert.AreEqual(400, Status(await k.Dodaj(Vnos("Hruška", 99), Kljuc)));  // neznana skupina
        Assert.AreEqual(400, Status(await k.Dodaj(brezEnote, Kljuc)));           // cena brez enote
        Assert.AreEqual(400, Status(await k.Dodaj(Vnos("Hruška", 1, 99), Kljuc))); // neznan alergen
    }

    [TestMethod]
    public async Task Test_Uredi_Veljaven_403_404_Napaka()
    {
        var z = baza.DodajZivilo("Jabolko", 1, 52, 1);
        baza.DodajZivilo("Hruška", 1);
        var k = Kontroler();
        var vnos = Vnos("Zeleno jabolko", 1);
        vnos.CenaEnota = Enota.kg; // brez cene se enota ne shrani

        var r = Vrednost(await k.Uredi(z.Id, vnos, Kljuc));
        Assert.AreEqual("Zeleno jabolko", r.Ime);
        Assert.AreEqual(0, r.Alergeni.Count);
        Assert.IsNull(r.CenaEnota);

        Assert.AreEqual(403, Status(await k.Uredi(z.Id, vnos, null)));
        Assert.AreEqual(404, Status(await k.Uredi(9999, vnos, Kljuc)));
        Assert.AreEqual(409, Status(await k.Uredi(z.Id, Vnos("Hruška"), Kljuc)));
    }

    [TestMethod]
    public async Task Test_Izbrisi_Neuporabljeno_204_VUporabi_409()
    {
        var prosto = baza.DodajZivilo("Jabolko", 1);
        var vShrambi = baza.DodajZivilo("Mleko", 5);
        baza.DodajZalogo(vShrambi.Id, 1, Enota.l);

        Assert.AreEqual(204, Status(await Kontroler().Izbrisi(prosto.Id, Kljuc)));
        Assert.AreEqual(409, Status(await Kontroler().Izbrisi(vShrambi.Id, Kljuc)));
        Assert.AreEqual(404, Status(await Kontroler().Izbrisi(9999, Kljuc)));
        Assert.AreEqual(403, Status(await Kontroler().Izbrisi(prosto.Id, null)));
    }
}
