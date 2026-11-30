using System.Security.Claims;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Tests.Sklop2;

// UZ-2.6 oznaka svežosti in slovenski datum
[TestClass]
public class SvezostTests
{
    private static readonly DateOnly Danes = new(2026, 11, 30);

    [TestMethod]
    public void Test_DniDoRoka_BrezRoka_Null() => Assert.IsNull(Svezost.DniDoRoka(null, Danes));

    [TestMethod]
    public void Test_DniDoRoka_RazlikaVDneh() => Assert.AreEqual(3, Svezost.DniDoRoka(new DateOnly(2026, 12, 3), Danes));

    [TestMethod]
    public void Test_Oznaka_BrezRoka_Null() => Assert.IsNull(Svezost.Oznaka(null, Danes));

    [TestMethod]
    public void Test_Oznaka_Vceraj_Poteklo() =>
        Assert.AreEqual(OznakaRoka.Poteklo, Svezost.Oznaka(Danes.AddDays(-1), Danes));

    [TestMethod]
    public void Test_Oznaka_Danes_KmaluPotece() =>
        Assert.AreEqual(OznakaRoka.KmaluPotece, Svezost.Oznaka(Danes, Danes));

    [TestMethod]
    public void Test_Oznaka_CezTriDni_KmaluPotece() =>
        Assert.AreEqual(OznakaRoka.KmaluPotece, Svezost.Oznaka(Danes.AddDays(Svezost.MejaKmaluPotece), Danes));

    [TestMethod]
    public void Test_Oznaka_CezStiriDni_Sveze() =>
        Assert.AreEqual(OznakaRoka.Sveze, Svezost.Oznaka(Danes.AddDays(4), Danes));

    [TestMethod]
    public void Test_Barva_VseOznake()
    {
        Assert.AreEqual("zelena", Svezost.Barva(OznakaRoka.Sveze));
        Assert.AreEqual("rumena", Svezost.Barva(OznakaRoka.KmaluPotece));
        Assert.AreEqual("rdeca", Svezost.Barva(OznakaRoka.Poteklo));
        Assert.IsNull(Svezost.Barva(null));
    }

    [TestMethod]
    public void Test_Datum_PolnocPoUtcJeZeNaslednjiDanVSloveniji()
    {
        // 30. 11. ob 23.30 UTC je v Ljubljani (UTC+1) že 1. 12.
        Assert.AreEqual(new DateOnly(2026, 12, 1), Svezost.Datum(new DateTime(2026, 11, 30, 23, 30, 0)));
    }

    [TestMethod]
    public void Test_Danes_EnakoKotDatumZdaj() =>
        Assert.AreEqual(Svezost.Datum(DateTime.UtcNow), Svezost.Danes());
}

// UZ-2.4 predlog roka in UZ-2.10 privzeta lokacija
[TestClass]
public class PredlogRokaTests
{
    private static readonly DateOnly Danes = new(2026, 11, 30);

    [TestMethod]
    public void Test_DniZa_MlekoVHladilniku_5() => Assert.AreEqual(5, PredlogRoka.DniZa(5, Lokacija.Hladilnik));

    [TestMethod]
    public void Test_DniZa_ZamrzovalnikDaljsiOdHladilnika() =>
        Assert.IsTrue(PredlogRoka.DniZa(5, Lokacija.Zamrzovalnik) > PredlogRoka.DniZa(5, Lokacija.Hladilnik));

    [TestMethod]
    public void Test_DniZa_BrezPravila_Null() => Assert.IsNull(PredlogRoka.DniZa(13, Lokacija.Shramba));

    [TestMethod]
    public void Test_Datum_DanesPlusDni() =>
        Assert.AreEqual(new DateOnly(2026, 12, 5), PredlogRoka.Datum(5, Lokacija.Hladilnik, Danes));

    [TestMethod]
    public void Test_Datum_BrezPravila_Null() => Assert.IsNull(PredlogRoka.Datum(14, Lokacija.Hladilnik, Danes));

    [TestMethod]
    public void Test_PrivzetaLokacija_MlekoVHladilnik() =>
        Assert.AreEqual(Lokacija.Hladilnik, PredlogRoka.PrivzetaLokacija(5));

    [TestMethod]
    public void Test_PrivzetaLokacija_ZitaVShrambo() =>
        Assert.AreEqual(Lokacija.Shramba, PredlogRoka.PrivzetaLokacija(3));
}

// skupno iskanje uporabnika za shrambo in seznam
[TestClass]
public class TrenutniUporabnikTests
{
    private static ClaimsPrincipal Zeton(string sub) => new(new ClaimsIdentity([new Claim("sub", sub)], "test"));

    [TestMethod]
    public async Task Test_Nalozi_IzZetona()
    {
        using var baza = new TestnaBaza();
        using var db = baza.Nova();
        var u = await TrenutniUporabnik.Nalozi(db, Zeton("2"), glavaId: 3);
        Assert.AreEqual("Bor", u!.Ime); // žeton ima prednost pred glavo
    }

    [TestMethod]
    public async Task Test_Nalozi_IzGlave()
    {
        using var baza = new TestnaBaza();
        using var db = baza.Nova();
        var u = await TrenutniUporabnik.Nalozi(db, new ClaimsPrincipal(), glavaId: 3);
        Assert.AreEqual("Cene", u!.Ime);
    }

    [TestMethod]
    public async Task Test_Nalozi_BrezZetonaInGlave_Null()
    {
        using var baza = new TestnaBaza();
        using var db = baza.Nova();
        Assert.IsNull(await TrenutniUporabnik.Nalozi(db, new ClaimsPrincipal(), glavaId: null));
    }

    [TestMethod]
    public async Task Test_Nalozi_NeobstojecId_Null()
    {
        using var baza = new TestnaBaza();
        using var db = baza.Nova();
        Assert.IsNull(await TrenutniUporabnik.Nalozi(db, Zeton("999"), glavaId: null));
    }
}

// UZ-2.3 robni primeri ocene, ki jih ne pokrijejo OcenaSeznamaTests
[TestClass]
public class OcenaSeznamaRobniTests
{
    private static readonly DateOnly Danes = new(2026, 11, 30);
    private static readonly Zivilo Mleko = new() { Id = 1, Ime = "Mleko" };
    private static readonly Zivilo Kruh = new() { Id = 2, Ime = "Kruh" };
    private static readonly DogodekZaloge Zavrzek = new() { ZiviloId = 99, Vrsta = VrstaDogodka.Zavrzeno, Cas = new DateTime(2026, 11, 29) };

    private static PostavkaNakupovalnegaSeznama Postavka(int id, Zivilo z, decimal kolicina, Enota enota) =>
        new() { Id = id, ZiviloId = z.Id, Zivilo = z, Kolicina = kolicina, Enota = enota };

    [TestMethod]
    public void Test_Izracunaj_ProstoBesedilo_SeNeOcenjuje()
    {
        var o = OcenaSeznama.Izracunaj([new PostavkaNakupovalnegaSeznama { Id = 1, Ime = "Ingver", Kolicina = 1, Enota = Enota.kos }],
            [], [Zavrzek], Danes);

        Assert.IsNull(o.Tocke);
        StringAssert.Contains(o.Sporocilo, "ni izdelkov iz baze");
        StringAssert.Contains(o.Postavke[0].Opozorila[0], "ni v bazi");
    }

    [TestMethod]
    public void Test_Izracunaj_PolovicaProblematicnih_Srednja()
    {
        var zaloga = new ZalogaShrambe { ZiviloId = Mleko.Id, Kolicina = 2, Enota = Enota.l };
        var o = OcenaSeznama.Izracunaj([Postavka(1, Mleko, 1, Enota.l), Postavka(2, Kruh, 1, Enota.kos)], [zaloga], [Zavrzek], Danes);

        Assert.AreEqual(50, o.Tocke);
        Assert.AreEqual("Srednja", o.Opis);
        Assert.AreEqual(0m, o.Postavke[0].PredlaganaKolicina); // 2 l v shrambi, na seznamu 1 l -> dovolj
        StringAssert.Contains(o.Postavke[0].Opozorila[0], "že dovolj");
    }

    [TestMethod]
    public void Test_Izracunaj_ZalogaVNepretvorljiviEnoti()
    {
        // na seznamu 500 g kruha, v shrambi 2 kosa: količin ni mogoče primerjati
        var zaloga = new ZalogaShrambe { ZiviloId = Kruh.Id, Kolicina = 2, Enota = Enota.kos };
        var o = OcenaSeznama.Izracunaj([Postavka(1, Kruh, 500, Enota.g)], [zaloga], [Zavrzek], Danes);

        Assert.AreEqual(0m, o.Postavke[0].VShrambi);
        Assert.IsNull(o.Postavke[0].PredlaganaKolicina);
        StringAssert.Contains(o.Postavke[0].Opozorila[0], "drugi enoti");
    }
}

// preslikave entitet v odgovore API-ja (metode Iz): vsa polja se prenesejo pravilno
[TestClass]
public class PreslikaveSklopa2Tests
{
    private static readonly SkupinaZivil Mlecni = new() { Id = 5, Ime = "Mleko in mlečni izdelki" };

    private static Zivilo Mleko() => new()
    {
        Id = 7, Ime = "Mleko", SkupinaId = 5, Skupina = Mlecni, EnergijaKcal = 64, Beljakovine = 3.3m,
        OgljikoviHidrati = 4.8m, Sladkorji = 4.8m, Mascobe = 3.5m, NasiceneMascobe = 2.3m, Vlaknine = 0.1m, Sol = 0.1m,
        Cena = 1.2m, CenaEnota = Enota.l, Alergeni = [new Alergen { Id = 7, Ime = "Mleko" }]
    };

    [TestMethod]
    public void Test_NajdiCasovniPas_NeznanPas_Utc() =>
        Assert.AreEqual(TimeZoneInfo.Utc, Svezost.NajdiCasovniPas("Ne/Obstaja"));

    [TestMethod]
    public void Test_NajdiCasovniPas_Ljubljana() =>
        Assert.AreEqual(TimeSpan.FromHours(1), Svezost.NajdiCasovniPas("Europe/Ljubljana").BaseUtcOffset);

    [TestMethod]
    public void Test_ZiviloOdgovor_Iz_VsaPolja()
    {
        var o = ZiviloOdgovor.Iz(Mleko());

        Assert.AreEqual((7, "Mleko", 5, "Mleko in mlečni izdelki"), (o.Id, o.Ime, o.SkupinaId, o.Skupina));
        Assert.AreEqual((64m, 3.3m, 4.8m, 4.8m), (o.EnergijaKcal, o.Beljakovine, o.OgljikoviHidrati, o.Sladkorji));
        Assert.AreEqual((3.5m, 2.3m, 0.1m, 0.1m), (o.Mascobe, o.NasiceneMascobe, o.Vlaknine, o.Sol));
        Assert.AreEqual((1.2m, Enota.l), (o.Cena, o.CenaEnota));
        CollectionAssert.AreEqual(new[] { "Mleko" }, o.Alergeni);
    }

    [TestMethod]
    public void Test_HranilnaVrednostZivila_Izracunaj_VsaHranila_BrezSkupine()
    {
        var z = Mleko();
        z.Skupina = null!;
        var r = HranilnaVrednostZivila.Izracunaj(z, []);
        var h = r.Hranila!;

        Assert.AreEqual("", r.Skupina);
        Assert.AreEqual((7, "Mleko"), (r.ZiviloId, r.Zivilo));
        Assert.AreEqual((64m, 3.3m, 4.8m, 4.8m), (h.EnergijaKcal, h.Beljakovine, h.OgljikoviHidrati, h.Sladkorji));
        Assert.AreEqual((3.5m, 2.3m, 0.1m, 0.1m), (h.Mascobe, h.NasiceneMascobe, h.Vlaknine, h.Sol));
    }

    [TestMethod]
    public void Test_ZalogaOdgovor_Iz_VsaPolja()
    {
        var danes = Svezost.Danes();
        var cas = new DateTime(2026, 11, 30, 8, 0, 0);
        var zaloga = new ZalogaShrambe
        {
            Id = 3, ZiviloId = 7, Zivilo = Mleko(), Kolicina = 1, Enota = Enota.l, Lokacija = Lokacija.Hladilnik,
            RokUporabnosti = danes.AddDays(10), Dodal = new() { Ime = "Ana" }, DodanoOb = cas
        };

        var o = ZalogaOdgovor.Iz(zaloga, "opozorilo");

        Assert.AreEqual((3, 7, "Mleko", "Mleko in mlečni izdelki"), (o.Id, o.ZiviloId, o.Zivilo, o.Skupina));
        Assert.AreEqual((1m, Enota.l, Lokacija.Hladilnik), (o.Kolicina, o.Enota, o.Lokacija));
        Assert.AreEqual((danes.AddDays(10), 10, OznakaRoka.Sveze, "zelena"), (o.RokUporabnosti, o.DniDoRoka, o.Oznaka, o.Barva));
        Assert.AreEqual(("Ana", cas, "opozorilo"), (o.Dodal, o.DodanoOb, o.Opozorilo));
    }

    [TestMethod]
    public void Test_PostavkaSeznamaOdgovor_Iz_VsaPolja_InBrezImena()
    {
        var cas = new DateTime(2026, 11, 30, 8, 0, 0);
        var o = PostavkaSeznamaOdgovor.Iz(new PostavkaNakupovalnegaSeznama
        {
            Id = 4, ZiviloId = 7, Zivilo = Mleko(), Kolicina = 2, Enota = Enota.l, IzReceptaId = 9, Samodejno = true, DodanoOb = cas
        });
        var prazna = PostavkaSeznamaOdgovor.Iz(new PostavkaNakupovalnegaSeznama { Id = 5 });

        Assert.AreEqual((4, 7, "Mleko", 2m, Enota.l), (o.Id, o.ZiviloId, o.Zivilo, o.Kolicina, o.Enota));
        Assert.AreEqual((9, true, true, cas), (o.IzReceptaId, o.Samodejno, o.VBaziZivil, o.DodanoOb));
        Assert.AreEqual(("", false), (prazna.Zivilo, prazna.VBaziZivil));
    }

    [TestMethod]
    public void Test_OcenaSeznama_Izracunaj_PostavkaBrezImena()
    {
        var o = OcenaSeznama.Izracunaj([new PostavkaNakupovalnegaSeznama { Id = 1 }], [], [], new DateOnly(2026, 11, 30));
        Assert.AreEqual("", o.Postavke[0].Izdelek);
    }
}
