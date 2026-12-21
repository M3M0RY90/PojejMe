using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Recepti;
using PojejMe.Api.Models.Recepti;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop3;

// UZ-3.10 priljubljeni recepti
[TestClass]
public class PriljubljeniControllerTests
{
    private TestnaBaza baza = null!;
    private Recept anaJaven = null!, anaZaseben = null!, borov = null!;

    [TestInitialize]
    public void Pripravi()
    {
        baza = new TestnaBaza();
        anaJaven = baza.DodajRecept("Anin javni", avtorId: 1, javen: true);
        anaZaseben = baza.DodajRecept("Anin zasebni", avtorId: 1);
        borov = baza.DodajRecept("Borov", avtorId: 2);
    }

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private PriljubljeniController Kontroler(int? sub) => TestnaBaza.Z(new PriljubljeniController(baza.Nova()), sub);

    private async Task<string[]> Zbirka(int sub) =>
        Vrednost(await Kontroler(sub).Seznam()).Select(r => r.Ime).ToArray();

    [TestMethod]
    public async Task Test_Dodaj_SvojInJavenRecept_201()
    {
        var javni = await Kontroler(2).Dodaj(anaJaven.Id);
        var svoj = await Kontroler(2).Dodaj(borov.Id);

        Assert.AreEqual(201, Status(javni));
        Assert.AreEqual(201, Status(svoj));
        Assert.IsFalse(Vrednost(javni).ZeShranjen);
        Assert.AreEqual("Anin javni", Vrednost(javni).Recept);
    }

    [TestMethod]
    public async Task Test_Dodaj_ZeShranjen_200BrezPodvajanja()
    {
        await Kontroler(2).Dodaj(anaJaven.Id);

        var r = await Kontroler(2).Dodaj(anaJaven.Id);

        Assert.AreEqual(200, Status(r));
        Assert.IsTrue(Vrednost(r).ZeShranjen);
        CollectionAssert.AreEqual(new[] { "Anin javni" }, await Zbirka(2));
    }

    [TestMethod]
    public async Task Test_Dodaj_ZasebenTujInNeobstojec_404()
    {
        Assert.AreEqual(404, Status(await Kontroler(2).Dodaj(anaZaseben.Id)));
        Assert.AreEqual(404, Status(await Kontroler(2).Dodaj(9999)));
    }

    [TestMethod]
    public async Task Test_Dodaj_NapakaPriShranjevanju_NePodvoji()
    {
        // uporabnik 999 ne obstaja: tuji ključ v bazi zapis zavrne (enako kot pri hkratnem podvojenem zahtevku)
        var r = await Kontroler(999).Dodaj(anaJaven.Id);

        Assert.AreEqual(200, Status(r));
        Assert.IsTrue(Vrednost(r).ZeShranjen);
        using var db = baza.Nova();
        Assert.AreEqual(0, db.PriljubljeniRecepti.Count());
    }

    [TestMethod]
    public async Task Test_Seznam_LocenaZbirkaNajnovejsiNajprej()
    {
        await Kontroler(2).Dodaj(anaJaven.Id);
        await Kontroler(2).Dodaj(borov.Id);

        CollectionAssert.AreEqual(new[] { "Borov", "Anin javni" }, await Zbirka(2));
        CollectionAssert.AreEqual(Array.Empty<string>(), await Zbirka(1));
    }

    [TestMethod]
    public async Task Test_Seznam_ReceptVZasebnegaSeNePrikaze()
    {
        await Kontroler(1).Dodaj(anaJaven.Id);
        await Kontroler(2).Dodaj(anaJaven.Id);
        using (var db = baza.Nova())
        {
            db.Recepti.Single(r => r.Id == anaJaven.Id).Javen = false;
            db.SaveChanges();
        }

        CollectionAssert.AreEqual(Array.Empty<string>(), await Zbirka(2));   // Bor ga ne vidi več
        CollectionAssert.AreEqual(new[] { "Anin javni" }, await Zbirka(1));  // Ana (avtorica) ga še vidi
    }

    [TestMethod]
    public async Task Test_Odstrani_204In404()
    {
        await Kontroler(2).Dodaj(anaJaven.Id);

        Assert.AreEqual(204, Status(await Kontroler(2).Odstrani(anaJaven.Id)));
        Assert.AreEqual(404, Status(await Kontroler(2).Odstrani(anaJaven.Id)));
        CollectionAssert.AreEqual(Array.Empty<string>(), await Zbirka(2));
    }
}
