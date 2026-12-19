using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Statistika;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.6 zavržena hrana po mesecih in ocena vrednosti
[TestClass]
public class ZavrzenoControllerTests
{
    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private ZavrzenoController Kontroler(int sub) => TestnaBaza.Z(new ZavrzenoController(baza.Nova()), sub);

    private static DateTime Utc(int leto, int mesec, int dan, int ura = 12) =>
        new(leto, mesec, dan, ura, 0, 0, DateTimeKind.Utc);

    // ---------- leto ----------

    [TestMethod]
    public async Task Test_Zavrzeno_PrivzetoLetoJeTrenutno()
    {
        var r = Vrednost(await Kontroler(1).Zavrzeno(null));

        Assert.AreEqual(Pomozno.Danes().Year, r.Leto);
        Assert.AreEqual(12, r.Meseci.Count);
        CollectionAssert.AreEqual(Enumerable.Range(1, 12).ToArray(), r.Meseci.Select(m => m.Mesec).ToArray());
    }

    [TestMethod]
    [DataRow(1999)]
    [DataRow(2101)]
    [DataRow(0)]
    public async Task Test_Zavrzeno_LetoIzvenObmocja400(int leto)
    {
        Assert.AreEqual(400, Status(await Kontroler(1).Zavrzeno(leto)));
    }

    [TestMethod]
    [DataRow(2000)]
    [DataRow(2100)]
    public async Task Test_Zavrzeno_MejniLetiStaVeljavni(int leto)
    {
        Assert.AreEqual(200, Status(await Kontroler(1).Zavrzeno(leto)));
    }

    [TestMethod]
    public async Task Test_Zavrzeno_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Zavrzeno(2025)));
    }

    // ---------- vsebina ----------

    [TestMethod]
    public async Task Test_Zavrzeno_BrezDogodkovSoVsiMesecniNicelni()
    {
        var r = Vrednost(await Kontroler(1).Zavrzeno(2025));

        Assert.IsTrue(r.Meseci.All(m => m.SteviloZavrzenih == 0 && m.VrednostEur == 0));
        Assert.AreEqual(0, r.Skupaj.SteviloZavrzenih);
        Assert.AreEqual(0m, r.Skupaj.VrednostEur);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_VrednostJeKolicinaKratCena()
    {
        var zivilo = baza.DodajZiviloSCeno("Sir", 5, 2.5m, Enota.kg);   // 2,50 EUR za 1 kg
        baza.DodajDogodek(zivilo.Id, 500, Enota.g, VrstaDogodka.Zavrzeno, cas: Utc(2025, 3, 15));

        var r = Vrednost(await Kontroler(1).Zavrzeno(2025));

        var marec = r.Meseci[2];
        Assert.AreEqual(3, marec.Mesec);
        Assert.AreEqual(1, marec.SteviloZavrzenih);
        Assert.AreEqual(0.5m, marec.KolicinaKg);
        Assert.AreEqual(0m, marec.KolicinaKos);
        Assert.AreEqual(1.25m, marec.VrednostEur);
        Assert.AreEqual(0, marec.BrezCene);
        Assert.AreEqual(1.25m, r.Skupaj.VrednostEur);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_VrednostSeZaokrozaNaCente()
    {
        var zivilo = baza.DodajZiviloSCeno("Začimba", 10, 0.125m, Enota.kg);
        baza.DodajDogodek(zivilo.Id, 1, Enota.kg, VrstaDogodka.Zavrzeno, cas: Utc(2025, 3, 15));

        var r = Vrednost(await Kontroler(1).Zavrzeno(2025));

        Assert.AreEqual(0.13m, r.Meseci[2].VrednostEur);   // navzgor, ne na sodo
    }

    [TestMethod]
    public async Task Test_Zavrzeno_ZivilaBrezCeneSeStejejoPosebej()
    {
        var brez = baza.DodajZivilo("Kruh", 3);
        baza.DodajDogodek(brez.Id, 2, Enota.kg, VrstaDogodka.Zavrzeno, cas: Utc(2025, 4, 2));

        var r = Vrednost(await Kontroler(1).Zavrzeno(2025));

        var april = r.Meseci[3];
        Assert.AreEqual(1, april.SteviloZavrzenih);
        Assert.AreEqual(2m, april.KolicinaKg);
        Assert.AreEqual(0m, april.VrednostEur);
        Assert.AreEqual(1, april.BrezCene);
        Assert.AreEqual(1, r.Skupaj.BrezCene);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_NeprimerljivaEnotaSeNeVstejeVVrednost()
    {
        var zivilo = baza.DodajZiviloSCeno("Sir", 5, 2.5m, Enota.kg);
        baza.DodajDogodek(zivilo.Id, 2, Enota.kos, VrstaDogodka.Zavrzeno, cas: Utc(2025, 5, 10));

        var r = Vrednost(await Kontroler(1).Zavrzeno(2025));

        var maj = r.Meseci[4];
        Assert.AreEqual(2m, maj.KolicinaKos);
        Assert.AreEqual(0m, maj.KolicinaKg);
        Assert.AreEqual(0m, maj.VrednostEur);
        Assert.AreEqual(1, maj.BrezCene);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_CenaNaKosInZavrzekVGramih()
    {
        var naKos = baza.DodajZiviloSCeno("Jajce", 8, 0.3m, Enota.kos);
        baza.DodajDogodek(naKos.Id, 10, Enota.kos, VrstaDogodka.Zavrzeno, cas: Utc(2025, 6, 1));   // 10 * 0,30
        baza.DodajDogodek(naKos.Id, 100, Enota.g, VrstaDogodka.Zavrzeno, cas: Utc(2025, 6, 2));    // g ni mogoče v kos

        var r = Vrednost(await Kontroler(1).Zavrzeno(2025));

        var junij = r.Meseci[5];
        Assert.AreEqual(2, junij.SteviloZavrzenih);
        Assert.AreEqual(3m, junij.VrednostEur);
        Assert.AreEqual(1, junij.BrezCene);
        Assert.AreEqual(10m, junij.KolicinaKos);
        Assert.AreEqual(0.1m, junij.KolicinaKg);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_PorabljenoSeNeSteje()
    {
        var zivilo = baza.DodajZiviloSCeno("Sir", 5, 2.5m, Enota.kg);
        baza.DodajDogodek(zivilo.Id, 1, Enota.kg, VrstaDogodka.Porabljeno, cas: Utc(2025, 3, 15));

        var r = Vrednost(await Kontroler(1).Zavrzeno(2025));

        Assert.AreEqual(0, r.Skupaj.SteviloZavrzenih);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_SkupajSesteveVseMesece()
    {
        var zivilo = baza.DodajZiviloSCeno("Sir", 5, 2m, Enota.kg);
        baza.DodajDogodek(zivilo.Id, 1, Enota.kg, VrstaDogodka.Zavrzeno, cas: Utc(2025, 1, 10));
        baza.DodajDogodek(zivilo.Id, 2, Enota.kg, VrstaDogodka.Zavrzeno, cas: Utc(2025, 7, 10));
        baza.DodajDogodek(zivilo.Id, 3, Enota.kg, VrstaDogodka.Zavrzeno, cas: Utc(2025, 7, 20));

        var r = Vrednost(await Kontroler(1).Zavrzeno(2025));

        Assert.AreEqual(0, r.Skupaj.Mesec);
        Assert.AreEqual(3, r.Skupaj.SteviloZavrzenih);
        Assert.AreEqual(6m, r.Skupaj.KolicinaKg);
        Assert.AreEqual(12m, r.Skupaj.VrednostEur);
        Assert.AreEqual(1, r.Meseci[0].SteviloZavrzenih);
        Assert.AreEqual(2, r.Meseci[6].SteviloZavrzenih);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_DrugoLetoNiVkljuceno()
    {
        var zivilo = baza.DodajZiviloSCeno("Sir", 5, 2m, Enota.kg);
        baza.DodajDogodek(zivilo.Id, 1, Enota.kg, VrstaDogodka.Zavrzeno, cas: Utc(2024, 6, 10));

        Assert.AreEqual(0, Vrednost(await Kontroler(1).Zavrzeno(2025)).Skupaj.SteviloZavrzenih);
        Assert.AreEqual(1, Vrednost(await Kontroler(1).Zavrzeno(2024)).Skupaj.SteviloZavrzenih);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_MesecSeStejePoSlovenskemCasu()
    {
        if (Svezost.NajdiCasovniPas("Europe/Ljubljana") == TimeZoneInfo.Utc)
            Assert.Inconclusive("Časovni pas Europe/Ljubljana v tem okolju ni na voljo.");

        // 31. 12. 2024 ob 23:30 UTC je v Sloveniji že 1. 1. 2025
        var zivilo = baza.DodajZiviloSCeno("Sir", 5, 2m, Enota.kg);
        baza.DodajDogodek(zivilo.Id, 1, Enota.kg, VrstaDogodka.Zavrzeno, cas: Utc(2024, 12, 31, 23).AddMinutes(30));

        Assert.AreEqual(1, Vrednost(await Kontroler(1).Zavrzeno(2025)).Meseci[0].SteviloZavrzenih);
        Assert.AreEqual(0, Vrednost(await Kontroler(1).Zavrzeno(2024)).Meseci[11].SteviloZavrzenih);
    }

    [TestMethod]
    public async Task Test_Zavrzeno_TujeGospodinjstvoNiVidno()
    {
        var zivilo = baza.DodajZiviloSCeno("Sir", 5, 2m, Enota.kg);
        baza.DodajDogodek(zivilo.Id, 1, Enota.kg, VrstaDogodka.Zavrzeno, gospodinjstvoId: 2, cas: Utc(2025, 3, 15));

        Assert.AreEqual(0, Vrednost(await Kontroler(1).Zavrzeno(2025)).Skupaj.SteviloZavrzenih);
        Assert.AreEqual(1, Vrednost(await Kontroler(3).Zavrzeno(2025)).Skupaj.SteviloZavrzenih);
    }
}
