using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Statistika;
using PojejMe.Api.Models.Shramba;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.8 poraba in zavržki skozi čas (obdobja 7d, 30d, 1l)
[TestClass]
public class PorabaControllerTests
{
    private TestnaBaza baza = null!;
    private int ziviloId;

    [TestInitialize]
    public void Pripravi()
    {
        baza = new TestnaBaza();
        ziviloId = baza.DodajZivilo("Moka", 3).Id;
    }

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private PorabaController Kontroler(int sub) => TestnaBaza.Z(new PorabaController(baza.Nova()), sub);

    private DateTime PrednjiDnevi(int dni) => DateTime.UtcNow.AddDays(-dni);

    // ---------- obdobje ----------

    [TestMethod]
    [DataRow("7d", 7)]
    [DataRow("30d", 30)]
    [DataRow("1l", 365)]
    public async Task Test_Poraba_StDnevovGledeNaObdobje(string obdobje, int stDnevov)
    {
        var r = Vrednost(await Kontroler(1).Poraba(obdobje));

        Assert.AreEqual(obdobje, r.Obdobje);
        Assert.AreEqual(stDnevov, r.Dnevi.Count);
        Assert.AreEqual(Pomozno.Danes(), r.Do);
        Assert.AreEqual(Pomozno.Danes().AddDays(-(stDnevov - 1)), r.Od);
        Assert.AreEqual(r.Od, r.Dnevi[0].Datum);
        Assert.AreEqual(r.Do, r.Dnevi[^1].Datum);
    }

    [TestMethod]
    public async Task Test_Poraba_PrivzetoObdobjeJe30Dni()
    {
        var r = Vrednost(await Kontroler(1).Poraba());

        Assert.AreEqual("30d", r.Obdobje);
        Assert.AreEqual(30, r.Dnevi.Count);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("14d")]
    [DataRow("7D")]
    public async Task Test_Poraba_NeveljavnoObdobje400(string obdobje)
    {
        Assert.AreEqual(400, Status(await Kontroler(1).Poraba(obdobje)));
    }

    [TestMethod]
    public async Task Test_Poraba_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Poraba()));
    }

    // ---------- vsebina ----------

    [TestMethod]
    public async Task Test_Poraba_BrezDogodkovJeSporociloInNicle()
    {
        var r = Vrednost(await Kontroler(1).Poraba());

        Assert.AreEqual("Ni podatkov za izbrano obdobje.", r.Sporocilo);
        Assert.AreEqual(0m, r.Skupaj.PorabljenoKg);
        Assert.AreEqual(0m, r.Skupaj.ZavrzenoKg);
        Assert.IsTrue(r.Dnevi.All(d => d.PorabljenoKg == 0 && d.ZavrzenoKos == 0));
    }

    [TestMethod]
    public async Task Test_Poraba_SestejeKolicinePoVrstahInEnotah()
    {
        baza.DodajDogodek(ziviloId, 500, Enota.g, VrstaDogodka.Porabljeno);
        baza.DodajDogodek(ziviloId, 1, Enota.kg, VrstaDogodka.Porabljeno);
        baza.DodajDogodek(ziviloId, 250, Enota.ml, VrstaDogodka.Porabljeno);   // ml štejemo kot g
        baza.DodajDogodek(ziviloId, 3, Enota.kos, VrstaDogodka.Porabljeno);
        baza.DodajDogodek(ziviloId, 100, Enota.g, VrstaDogodka.Zavrzeno);
        baza.DodajDogodek(ziviloId, 2, Enota.kos, VrstaDogodka.Zavrzeno);

        var r = Vrednost(await Kontroler(1).Poraba("7d"));

        Assert.IsNull(r.Sporocilo);
        var danes = r.Dnevi[^1];
        Assert.AreEqual(1.75m, danes.PorabljenoKg);
        Assert.AreEqual(3m, danes.PorabljenoKos);
        Assert.AreEqual(0.1m, danes.ZavrzenoKg);
        Assert.AreEqual(2m, danes.ZavrzenoKos);
        Assert.AreEqual(danes.PorabljenoKg, r.Skupaj.PorabljenoKg);
        Assert.AreEqual(danes.ZavrzenoKos, r.Skupaj.ZavrzenoKos);
        Assert.AreEqual(0m, r.Dnevi[0].PorabljenoKg);
    }

    [TestMethod]
    public async Task Test_Poraba_KilogramiSoZaokrozeniNaTriMesta()
    {
        baza.DodajDogodek(ziviloId, 1234, Enota.g, VrstaDogodka.Porabljeno);
        baza.DodajDogodek(ziviloId, 1, Enota.g, VrstaDogodka.Zavrzeno);

        var r = Vrednost(await Kontroler(1).Poraba("7d"));

        Assert.AreEqual(1.234m, r.Skupaj.PorabljenoKg);
        Assert.AreEqual(0.001m, r.Skupaj.ZavrzenoKg);
    }

    [TestMethod]
    public async Task Test_Poraba_DogodekSeUvrstiVSvojDan()
    {
        baza.DodajDogodek(ziviloId, 1, Enota.kg, VrstaDogodka.Porabljeno, cas: PrednjiDnevi(2));

        var r = Vrednost(await Kontroler(1).Poraba("7d"));

        Assert.AreEqual(1m, r.Dnevi[^3].PorabljenoKg);
        Assert.AreEqual(1m, r.Skupaj.PorabljenoKg);
        Assert.AreEqual(0m, r.Dnevi[^1].PorabljenoKg);
    }

    [TestMethod]
    public async Task Test_Poraba_StarejsiDogodekJeSamoVDaljsemObdobju()
    {
        baza.DodajDogodek(ziviloId, 1, Enota.kg, VrstaDogodka.Porabljeno, cas: PrednjiDnevi(10));

        var teden = Vrednost(await Kontroler(1).Poraba("7d"));
        var mesec = Vrednost(await Kontroler(1).Poraba("30d"));

        Assert.AreEqual(0m, teden.Skupaj.PorabljenoKg);
        Assert.AreEqual("Ni podatkov za izbrano obdobje.", teden.Sporocilo);
        Assert.AreEqual(1m, mesec.Skupaj.PorabljenoKg);
    }

    [TestMethod]
    public async Task Test_Poraba_MejaObdobjaJeVkljucena()
    {
        // 6 dni nazaj je še prvi dan 7-dnevnega obdobja, 7 dni nazaj ne več
        baza.DodajDogodek(ziviloId, 1, Enota.kg, VrstaDogodka.Porabljeno, cas: PrednjiDnevi(6));
        baza.DodajDogodek(ziviloId, 10, Enota.kg, VrstaDogodka.Porabljeno, cas: PrednjiDnevi(7));

        var r = Vrednost(await Kontroler(1).Poraba("7d"));

        Assert.AreEqual(1m, r.Dnevi[0].PorabljenoKg);
        Assert.AreEqual(1m, r.Skupaj.PorabljenoKg);
    }

    [TestMethod]
    public async Task Test_Poraba_TujeGospodinjstvoNiVidno()
    {
        baza.DodajDogodek(ziviloId, 5, Enota.kg, VrstaDogodka.Porabljeno, gospodinjstvoId: 2);

        var ana = Vrednost(await Kontroler(1).Poraba("7d"));
        var cene = Vrednost(await Kontroler(3).Poraba("7d"));

        Assert.AreEqual(0m, ana.Skupaj.PorabljenoKg);
        Assert.AreEqual(5m, cene.Skupaj.PorabljenoKg);
    }

    [TestMethod]
    public async Task Test_Poraba_ClanaIstegaGospodinjstvaVidiIstePodatke()
    {
        baza.DodajDogodek(ziviloId, 2, Enota.kg, VrstaDogodka.Porabljeno);

        Assert.AreEqual(2m, Vrednost(await Kontroler(2).Poraba("7d")).Skupaj.PorabljenoKg);
    }
}
