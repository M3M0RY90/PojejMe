using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;
using static PojejMe.Tests.Podatki;

namespace PojejMe.Tests;

// UZ-3.4, UZ-3.5, UZ-3.7, UZ-3.8: logika, ki primerja recepte s shrambo
[TestClass]
public class ShrambaInReceptiTests
{
    private static readonly DateOnly Danes = new(2026, 11, 28);

    private static readonly Zivilo Moka = NovoZivilo(1, "Moka");
    private static readonly Zivilo Mleko = NovoZivilo(2, "Mleko");
    private static readonly Zivilo Jajce = NovoZivilo(3, "Jajce");
    private static readonly Zivilo Kvas = NovoZivilo(4, "Kvas");
    private static readonly Zivilo Jogurt = NovoZivilo(5, "Jogurt");
    private static readonly Zivilo Banana = NovoZivilo(6, "Banana");

    // ---------- UZ-3.4 Recepti iz shrambe ----------

    [TestMethod]
    public void Test_ReceptiIzShrambe_OdstotekInRazvrscanje()
    {
        var zaloge = new List<ZalogaShrambe>
        {
            NovaZaloga(1, Moka, 1, Enota.kg),
            NovaZaloga(2, Mleko, 1, Enota.l),
            NovaZaloga(3, Jajce, 6, Enota.kos)
        };
        var palacinke = NovRecept(1, "Palačinke", 2, (Moka, 250, Enota.g), (Mleko, 500, Enota.ml), (Jajce, 2, Enota.kos));
        var pecivo = NovRecept(2, "Pecivo", 2, (Moka, 2, Enota.kg), (Jajce, 3, Enota.kos));
        var kruh = NovRecept(3, "Kruh", 2, (Moka, 500, Enota.g), (Kvas, 20, Enota.g));

        var predlogi = ReceptiIzShrambe.Predlagaj([kruh, pecivo, palacinke], zaloge, vsi: false);

        Assert.AreEqual(3, predlogi.Count);
        Assert.AreEqual("Palačinke", predlogi[0].Ime);
        Assert.AreEqual(100, predlogi[0].OdstotekNaVoljo);
        Assert.IsTrue(predlogi[0].ImamVse);
        Assert.AreEqual(50, predlogi[1].OdstotekNaVoljo);
        // pri pecivu manjka moka: potrebna 2 kg, v shrambi 1 kg
        Assert.AreEqual(1m, predlogi.Single(p => p.Ime == "Pecivo").Manjka[0].VShrambi);
    }

    [TestMethod]
    public void Test_ReceptiIzShrambe_BrezSestavinIzShrambe_NiPredlagan()
    {
        var zaloge = new List<ZalogaShrambe> { NovaZaloga(1, Moka, 1, Enota.kg) };
        var recept = NovRecept(1, "Kvasni napitek", 1, (Kvas, 10, Enota.g));

        Assert.AreEqual(0, ReceptiIzShrambe.Predlagaj([recept], zaloge, vsi: false).Count);
        Assert.AreEqual(0, ReceptiIzShrambe.Predlagaj([recept], zaloge, vsi: true)[0].OdstotekNaVoljo);
    }

    // ---------- UZ-3.5 Reši hrano ----------

    [TestMethod]
    public void Test_ResiHrano_SamoZivilaSKratkimRokom()
    {
        var zaloge = new List<ZalogaShrambe>
        {
            NovaZaloga(1, Jogurt, 1, Enota.kg, Danes.AddDays(1)),
            NovaZaloga(2, Banana, 1, Enota.kg, Danes.AddDays(2)),
            NovaZaloga(3, Moka, 1, Enota.kg, Danes.AddDays(10)),
            NovaZaloga(4, Mleko, 1, Enota.l, Danes.AddDays(-1))
        };
        var smoothie = NovRecept(1, "Smoothie", 1, (Jogurt, 200, Enota.g), (Banana, 100, Enota.g));
        var kruh = NovRecept(2, "Kruh", 1, (Moka, 500, Enota.g));
        var napitek = NovRecept(3, "Napitek", 1, (Mleko, 200, Enota.ml));

        var odgovor = ResiHrano.Predlagaj([kruh, napitek, smoothie], zaloge, Danes, 3);

        CollectionAssert.AreEqual(new[] { "Jogurt", "Banana" }, odgovor.Zivila.Select(z => z.Zivilo).ToArray());
        Assert.AreEqual(1, odgovor.Recepti.Count);
        Assert.AreEqual("Smoothie", odgovor.Recepti[0].Ime);
        Assert.AreEqual(1, odgovor.Recepti[0].DniDoRoka);
    }

    [TestMethod]
    public void Test_ResiHrano_RazvrscanjePoNajblizjemRoku()
    {
        var zaloge = new List<ZalogaShrambe>
        {
            NovaZaloga(1, Jogurt, 1, Enota.kg, Danes.AddDays(1)),
            NovaZaloga(2, Moka, 1, Enota.kg, Danes.AddDays(10))
        };
        var kruh = NovRecept(1, "Kruh", 1, (Moka, 500, Enota.g));
        var smoothie = NovRecept(2, "Smoothie", 1, (Jogurt, 200, Enota.g));

        var odgovor = ResiHrano.Predlagaj([kruh, smoothie], zaloge, Danes, 10);

        CollectionAssert.AreEqual(new[] { "Smoothie", "Kruh" }, odgovor.Recepti.Select(r => r.Ime).ToArray());
    }

    // ---------- UZ-3.7 Skuhal sem ----------

    [TestMethod]
    public void Test_SkuhaniRecept_NajprejPorabiZalogoZNajblizjimRokom()
    {
        var velika = NovaZaloga(1, Moka, 1, Enota.kg, Danes.AddDays(30));
        var mala = NovaZaloga(2, Moka, 200, Enota.g, Danes.AddDays(2));
        var recept = NovRecept(1, "Palačinke", 2, (Moka, 300, Enota.g));

        var nacrt = SkuhaniRecept.Nacrtuj(recept, [velika, mala], porcije: 2);

        Assert.AreEqual(0, nacrt.Manjka.Count);
        Assert.AreEqual(2, nacrt.Odstetja.Count);
        Assert.AreSame(mala, nacrt.Odstetja[0].Zaloga);
        Assert.AreEqual(200m, nacrt.Odstetja[0].Odstej);
        Assert.AreSame(velika, nacrt.Odstetja[1].Zaloga);
        Assert.AreEqual(0.1m, nacrt.Odstetja[1].Odstej);
        Assert.AreEqual(300m, nacrt.Poraba[0].Porabljeno);
    }

    [TestMethod]
    public void Test_SkuhaniRecept_ManjPorcij_SorazmernoManj()
    {
        var zaloga = NovaZaloga(1, Moka, 1, Enota.kg);
        var recept = NovRecept(1, "Palačinke", 2, (Moka, 300, Enota.g));

        var nacrt = SkuhaniRecept.Nacrtuj(recept, [zaloga], porcije: 1);

        Assert.AreEqual(0.15m, nacrt.Odstetja.Single().Odstej);
    }

    [TestMethod]
    public void Test_SkuhaniRecept_ManjkajocaSestavina()
    {
        var recept = NovRecept(1, "Kruh", 1, (Moka, 500, Enota.g), (Kvas, 20, Enota.g));

        var nacrt = SkuhaniRecept.Nacrtuj(recept, [NovaZaloga(1, Moka, 1, Enota.kg)], porcije: 1);

        Assert.AreEqual(1, nacrt.Manjka.Count);
        Assert.AreEqual("Kvas", nacrt.Manjka[0].Zivilo);
    }

    // ---------- UZ-3.8 Manjkajoče sestavine ----------

    [TestMethod]
    public void Test_ManjkajoceSestavine_KolicinaZaDokup()
    {
        var zaloge = new List<ZalogaShrambe> { NovaZaloga(1, Mleko, 200, Enota.ml), NovaZaloga(2, Moka, 1, Enota.kg) };
        var recept = NovRecept(1, "Palačinke", 2, (Moka, 250, Enota.g), (Mleko, 500, Enota.ml));

        var manjka = ManjkajoceSestavine.Izracunaj(recept, zaloge);

        Assert.AreEqual(1, manjka.Count);
        Assert.AreEqual("Mleko", manjka[0].Zivilo);
        Assert.AreEqual(200m, manjka[0].VShrambi);
        Assert.AreEqual(300m, manjka[0].Dokupiti);
    }

    [TestMethod]
    public void Test_ManjkajoceSestavine_VseVShrambi_NicNeManjka()
    {
        var recept = NovRecept(1, "Omleta", 1, (Jajce, 3, Enota.kos));

        Assert.AreEqual(0, ManjkajoceSestavine.Izracunaj(recept, [NovaZaloga(1, Jajce, 6, Enota.kos)]).Count);
    }
}
