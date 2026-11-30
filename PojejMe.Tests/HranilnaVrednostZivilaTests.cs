using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Tests;

// UZ-2.8 hranilna vrednost živila in alergeni iz profila
[TestClass]
public class HranilnaVrednostZivilaTests
{
    private static readonly Alergen Gluten = new() { Id = 1, Ime = "Gluten" };
    private static readonly Alergen Mleko = new() { Id = 7, Ime = "Mleko" };
    private static readonly Alergen Oreski = new() { Id = 8, Ime = "Oreški" };

    private static Zivilo Kruh() => new()
    {
        Id = 1, Ime = "Kruh", Skupina = new SkupinaZivil { Ime = "Žita" },
        EnergijaKcal = 250, Beljakovine = 9, OgljikoviHidrati = 45, Alergeni = [Gluten]
    };

    [TestMethod]
    public void Test_Izracunaj_AlergenIzProfila_Opozorilo()
    {
        var r = HranilnaVrednostZivila.Izracunaj(Kruh(), [Gluten, Oreski]);

        CollectionAssert.AreEqual(new[] { "Gluten" }, r.AlergeniIzProfila);
        StringAssert.Contains(r.Opozorilo, "Gluten");
    }

    [TestMethod]
    public void Test_Izracunaj_ZiviloBrezAlergenovIzProfila_BrezOpozorila()
    {
        var r = HranilnaVrednostZivila.Izracunaj(Kruh(), [Mleko]);

        Assert.IsNull(r.Opozorilo);
        Assert.AreEqual(0, r.AlergeniIzProfila.Count);
    }

    [TestMethod]
    public void Test_Izracunaj_ProfilBrezAlergenov_BrezOpozorila()
    {
        var r = HranilnaVrednostZivila.Izracunaj(Kruh(), []);

        Assert.IsNull(r.Opozorilo);
        Assert.IsNull(r.Sporocilo);
    }

    [TestMethod]
    public void Test_Izracunaj_VseVrednostiNic_NiPodatkov()
    {
        var sol = new Zivilo { Id = 2, Ime = "Sol", Skupina = new SkupinaZivil { Ime = "Začimbe" } };
        var r = HranilnaVrednostZivila.Izracunaj(sol, []);

        Assert.IsNull(r.Hranila);
        StringAssert.Contains(r.Sporocilo, "Ni podatkov");
    }

    [TestMethod]
    public void Test_Izracunaj_BrezUporabnika_AlergenovNePreverja()
    {
        var r = HranilnaVrednostZivila.Izracunaj(Kruh(), null);

        Assert.IsNull(r.Opozorilo);
        Assert.AreEqual(250m, r.Hranila!.EnergijaKcal);
        CollectionAssert.AreEqual(new[] { "Gluten" }, r.Alergeni);
    }
}
