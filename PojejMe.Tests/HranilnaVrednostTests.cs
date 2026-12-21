using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;
using static PojejMe.Tests.Podatki;

namespace PojejMe.Tests;

// UZ-3.2 in UZ-3.3
[TestClass]
public class HranilnaVrednostTests
{
    private static readonly Zivilo Moka = NovoZivilo(1, "Moka", 364, 10, 76, 1);
    private static readonly Zivilo Mleko = NovoZivilo(2, "Mleko", 64, 3.3m, 4.8m, 3.6m);
    private static readonly Zivilo Maslo = NovoZivilo(3, "Maslo", 717, 0.9m, 0.1m, 81);
    private static readonly Zivilo Jajce = NovoZivilo(4, "Jajce", 155, 13, 1.1m, 11);

    [TestMethod]
    public void Test_Izracunaj_SkupajInNaPorcijo()
    {
        // 250 g moke + 0,5 l mleka, 4 porcije
        var recept = NovRecept(1, "Palačinke", 4, (Moka, 250, Enota.g), (Mleko, 0.5m, Enota.l));

        var rezultat = HranilnaVrednost.Izracunaj(recept);

        Assert.AreEqual(1230m, rezultat.Skupaj.EnergijaKcal);
        Assert.AreEqual(41.5m, rezultat.Skupaj.Beljakovine);
        Assert.AreEqual(214m, rezultat.Skupaj.OgljikoviHidrati);
        Assert.AreEqual(20.5m, rezultat.Skupaj.Mascobe);
        Assert.AreEqual(307.5m, rezultat.NaPorcijo.EnergijaKcal);
        Assert.AreEqual(10.4m, rezultat.NaPorcijo.Beljakovine);
        Assert.AreEqual(53.5m, rezultat.NaPorcijo.OgljikoviHidrati);
        Assert.AreEqual(5.1m, rezultat.NaPorcijo.Mascobe);
        Assert.AreEqual(0, rezultat.Opozorila.Count);
    }

    [TestMethod]
    public void Test_Izracunaj_SestavinaVKosih_NiUpostevanaInVrneOpozorilo()
    {
        var recept = NovRecept(2, "Omleta", 1, (Moka, 100, Enota.g), (Jajce, 2, Enota.kos));

        var rezultat = HranilnaVrednost.Izracunaj(recept);

        Assert.AreEqual(364m, rezultat.Skupaj.EnergijaKcal);
        Assert.AreEqual(1, rezultat.Opozorila.Count);
    }

    [TestMethod]
    public void Test_Povzetek_PrispevekPosameznihSestavin()
    {
        var recept = NovRecept(3, "Pecivo", 2, (Moka, 200, Enota.g), (Mleko, 300, Enota.ml), (Maslo, 50, Enota.g));

        var povzetek = HranilnaVrednost.Povzetek(recept);

        Assert.AreEqual(3, povzetek.Sestavine.Count);
        Assert.AreEqual(728m, povzetek.Sestavine[0].Hranila!.EnergijaKcal);
        Assert.AreEqual(192m, povzetek.Sestavine[1].Hranila!.EnergijaKcal);
        Assert.AreEqual(358.5m, povzetek.Sestavine[2].Hranila!.EnergijaKcal);
        Assert.AreEqual(1278.5m, povzetek.Skupaj.EnergijaKcal);
        Assert.AreEqual(639.3m, povzetek.NaPorcijo.EnergijaKcal);
    }
}
