using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;
using static PojejMe.Tests.Podatki;

namespace PojejMe.Tests.Sklop3;

// sklop 3: dodatni primeri za storitve (robni primeri, ki jih osnovni testi ne pokrijejo)
[TestClass]
public class StoritveSklopa3Tests
{
    private static readonly DateOnly Danes = new(2026, 12, 19);

    private static readonly Zivilo Moka = NovoZivilo(1, "Moka", 364, 10, 76, 1);
    private static readonly Zivilo Mleko = NovoZivilo(2, "Mleko", 64);
    private static readonly Zivilo Jajce = NovoZivilo(3, "Jajce", 155);
    private static readonly Zivilo Jogurt = NovoZivilo(4, "Jogurt", 60);
    private static readonly Zivilo Banana = NovoZivilo(5, "Banana", 89);

    // ---------- Enote ----------

    [TestMethod]
    public void Test_Pretvori_LitriVMililitre() => Assert.AreEqual(1000m, Enote.Pretvori(1m, Enota.l, Enota.ml));

    [TestMethod]
    public void Test_Pretvori_GramiVKilograme() => Assert.AreEqual(0.25m, Enote.Pretvori(250m, Enota.g, Enota.kg));

    [TestMethod]
    public void Test_VGrame_VseEnote()
    {
        Assert.AreEqual(200m, Enote.VGrame(200m, Enota.g));
        Assert.AreEqual(200m, Enote.VGrame(200m, Enota.ml));
        Assert.AreEqual(2000m, Enote.VGrame(2m, Enota.kg));
        Assert.AreEqual(1500m, Enote.VGrame(1.5m, Enota.l));
        Assert.IsNull(Enote.VGrame(3m, Enota.kos));
    }

    // ---------- HranilnaVrednost ----------

    [TestMethod]
    public void Test_Izracunaj_ReceptBrezSestavinIn0Porcij()
    {
        var recept = NovRecept(1, "Prazen", 0);

        var rezultat = HranilnaVrednost.Izracunaj(recept);

        Assert.AreEqual(0m, rezultat.Skupaj.EnergijaKcal);
        Assert.AreEqual(0m, rezultat.NaPorcijo.EnergijaKcal);
    }

    [TestMethod]
    public void Test_Povzetek_SestavinaVKosihBrezPrispevka()
    {
        var recept = NovRecept(1, "Omleta", 1, (Jajce, 2, Enota.kos), (Moka, 1, Enota.kg));

        var povzetek = HranilnaVrednost.Povzetek(recept);

        Assert.IsNull(povzetek.Sestavine[0].Hranila);
        Assert.AreEqual(3640m, povzetek.Sestavine[1].Hranila!.EnergijaKcal);
        Assert.AreEqual(1, povzetek.Opozorila.Count);
    }

    // ---------- ReceptiIzShrambe ----------

    [TestMethod]
    public void Test_ReceptiIzShrambe_ReceptBrezSestavinSePreskoci()
    {
        var prazen = NovRecept(1, "Prazen", 1);

        Assert.AreEqual(0, ReceptiIzShrambe.Predlagaj([prazen], [NovaZaloga(1, Moka, 1, Enota.kg)], vsi: true).Count);
    }

    [TestMethod]
    public void Test_KolicinaVShrambi_NepretvorljivaEnotaNeSteje()
    {
        // jajca v shrambi so v kosih, recept pa jih zahteva v gramih: teh zalog ni mogoče pretvoriti
        var zaloge = new List<ZalogaShrambe> { NovaZaloga(1, Jajce, 6, Enota.kos), NovaZaloga(2, Jajce, 100, Enota.g) };

        Assert.AreEqual(100m, ReceptiIzShrambe.KolicinaVShrambi(zaloge, Jajce.Id, Enota.g));
    }

    // ---------- ResiHrano ----------

    [TestMethod]
    public void Test_ResiHrano_EnakRok_PrednostReceptuZVecKriticnimiZivili()
    {
        var zaloge = new List<ZalogaShrambe>
        {
            NovaZaloga(1, Jogurt, 1, Enota.kg, Danes.AddDays(2)),
            NovaZaloga(2, Jogurt, 1, Enota.kg, Danes.AddDays(1)),    // pri več zalogah šteje najbližji rok
            NovaZaloga(3, Banana, 1, Enota.kg, Danes.AddDays(1)),
            NovaZaloga(4, Mleko, 1, Enota.l)                          // brez roka: ni kritično
        };
        var samoJogurt = NovRecept(1, "A samo jogurt", 1, (Jogurt, 100, Enota.g), (Jogurt, 50, Enota.g));
        var oboje = NovRecept(2, "B jogurt in banana", 1, (Jogurt, 100, Enota.g), (Banana, 100, Enota.g));

        var odgovor = ResiHrano.Predlagaj([samoJogurt, oboje], zaloge, Danes, 3);

        CollectionAssert.AreEqual(new[] { "B jogurt in banana", "A samo jogurt" }, odgovor.Recepti.Select(r => r.Ime).ToArray());
        Assert.AreEqual(1, odgovor.Recepti[1].ZivilaZRokom.Count);   // isto živilo dvakrat šteje enkrat
        Assert.AreEqual(Danes.AddDays(1), odgovor.Zivila.Single(z => z.Zivilo == "Jogurt").RokUporabnosti);
    }

    // ---------- SkuhaniRecept ----------

    [TestMethod]
    public void Test_Nacrtuj_DovoljZeIzPrveZaloge()
    {
        var prva = NovaZaloga(1, Moka, 1, Enota.kg, Danes.AddDays(1));
        var druga = NovaZaloga(2, Moka, 1, Enota.kg, Danes.AddDays(5));
        var recept = NovRecept(1, "Kruh", 1, (Moka, 300, Enota.g));

        var nacrt = SkuhaniRecept.Nacrtuj(recept, [druga, prva], porcije: 1);

        Assert.AreSame(prva, nacrt.Odstetja.Single().Zaloga);         // druga zaloga se ne dotakne
    }

    [TestMethod]
    public void Test_Nacrtuj_NepretvorljivaInPraznaZaloga()
    {
        var kosi = NovaZaloga(1, Jajce, 6, Enota.kos);
        var grami = NovaZaloga(2, Jajce, 100, Enota.g);
        // isto živilo dvakrat: prva sestavina porabi vse grame, za drugo ostane 0 g
        var recept = NovRecept(1, "Jajčna jed", 1, (Jajce, 100, Enota.g), (Jajce, 50, Enota.g));

        var nacrt = SkuhaniRecept.Nacrtuj(recept, [kosi, grami], porcije: 1);

        Assert.AreEqual(1, nacrt.Odstetja.Count);
        Assert.AreSame(grami, nacrt.Odstetja[0].Zaloga);
        Assert.AreEqual(1, nacrt.Manjka.Count);
        Assert.AreEqual(0m, nacrt.Manjka[0].VShrambi);
    }

    [TestMethod]
    public void Test_Nacrtuj_Recept0Porcij()
    {
        var recept = NovRecept(1, "Brez porcij", 0, (Mleko, 200, Enota.ml));

        var nacrt = SkuhaniRecept.Nacrtuj(recept, [NovaZaloga(1, Mleko, 1, Enota.l)], porcije: 1);

        Assert.AreEqual(0.2m, nacrt.Odstetja.Single().Odstej);
    }
}
