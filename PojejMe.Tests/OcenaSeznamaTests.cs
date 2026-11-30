using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Tests;

// UZ-2.3 ocena nakupovalnega seznama
[TestClass]
public class OcenaSeznamaTests
{
    private static readonly DateOnly Danes = new(2026, 11, 30);
    private static readonly Zivilo Mleko = new() { Id = 1, Ime = "Mleko" };
    private static readonly Zivilo Kruh = new() { Id = 2, Ime = "Kruh" };

    private static PostavkaNakupovalnegaSeznama Postavka(int id, Zivilo z, decimal kolicina, Enota enota) =>
        new() { Id = id, ZiviloId = z.Id, Zivilo = z, Kolicina = kolicina, Enota = enota };

    private static DogodekZaloge Zavrzek(Zivilo z, int dniNazaj) =>
        new() { ZiviloId = z.Id, Vrsta = VrstaDogodka.Zavrzeno, Cas = new DateTime(2026, 11, 30, 10, 0, 0).AddDays(-dniNazaj) };

    [TestMethod]
    public void Test_Izracunaj_DvaZavrzkaV30Dneh_Opozorilo()
    {
        var o = OcenaSeznama.Izracunaj([Postavka(1, Mleko, 1, Enota.l)], [],
            [Zavrzek(Mleko, 3), Zavrzek(Mleko, 20)], Danes);

        Assert.AreEqual(2, o.Postavke[0].Zavrzeno30Dni);
        Assert.IsTrue(o.Postavke[0].Problematicna);
        Assert.AreEqual("Slaba", o.Opis);
    }

    [TestMethod]
    public void Test_Izracunaj_ZavrzekStarejsiOd30Dni_SeNeSteje()
    {
        var o = OcenaSeznama.Izracunaj([Postavka(1, Mleko, 1, Enota.l)], [],
            [Zavrzek(Mleko, 3), Zavrzek(Mleko, 45)], Danes);

        Assert.AreEqual(1, o.Postavke[0].Zavrzeno30Dni);
        Assert.IsFalse(o.Postavke[0].Problematicna);
    }

    [TestMethod]
    public void Test_Izracunaj_ZeVShrambi_PredlagaManjsoKolicino_ZPretvorboEnot()
    {
        // na seznamu 1 l, v shrambi 400 ml -> kupiti 0,6 l
        var zaloga = new ZalogaShrambe { ZiviloId = Mleko.Id, Kolicina = 400, Enota = Enota.ml };
        var o = OcenaSeznama.Izracunaj([Postavka(1, Mleko, 1, Enota.l)], [zaloga], [Zavrzek(Kruh, 1)], Danes);

        Assert.AreEqual(0.4m, o.Postavke[0].VShrambi);
        Assert.AreEqual(0.6m, o.Postavke[0].PredlaganaKolicina);
    }

    [TestMethod]
    public void Test_Izracunaj_BrezProblematicnih_DobraOcena()
    {
        var o = OcenaSeznama.Izracunaj([Postavka(1, Kruh, 1, Enota.kos)], [], [Zavrzek(Mleko, 1)], Danes);

        Assert.AreEqual(100, o.Tocke);
        Assert.AreEqual("Dobra", o.Opis);
    }

    [TestMethod]
    public void Test_Izracunaj_BrezZgodovineZavrzkov_OcenaNiNaVoljo()
    {
        var o = OcenaSeznama.Izracunaj([Postavka(1, Kruh, 1, Enota.kos)], [], [], Danes);

        Assert.IsNull(o.Tocke);
        StringAssert.Contains(o.Sporocilo, "še ni na voljo");
    }

    [TestMethod]
    public void Test_Izracunaj_PrazenSeznam_OcenaSeNeIzracuna()
    {
        var o = OcenaSeznama.Izracunaj([], [], [Zavrzek(Mleko, 1)], Danes);

        Assert.IsNull(o.Tocke);
        Assert.AreEqual(0, o.Postavke.Count);
    }
}
