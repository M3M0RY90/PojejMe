using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Statistika;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.7 uravnoteženost shrambe: kontroler in preslikava skupin živil v kategorije (KategorijeHrane)
[TestClass]
public class UravnotezenostTests
{
    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private UravnotezenostController Kontroler(int sub) =>
        TestnaBaza.Z(new UravnotezenostController(baza.Nova()), sub);

    private void DodajZalogoSkupine(int skupinaId, int gospodinjstvoId = 1, decimal kolicina = 1)
    {
        var zivilo = baza.DodajZivilo($"Živilo skupine {skupinaId}", skupinaId);
        baza.DodajZalogo(zivilo.Id, kolicina, Enota.kg, gospodinjstvoId, dodalId: gospodinjstvoId == 1 ? 1 : 3);
    }

    // ---------- kontroler ----------

    [TestMethod]
    public async Task Test_Uravnotezenost_PraznaShrambaVrneNicleInSporocilo()
    {
        var r = Vrednost(await Kontroler(1).Uravnotezenost());

        Assert.AreEqual(0, r.SkupajZalog);
        Assert.AreEqual(0, r.Sadje + r.Zelenjava + r.Beljakovine + r.Predelana + r.Drugo);
        Assert.AreEqual("Shramba je prazna, zato ni deležev.", r.Sporocilo);
    }

    [TestMethod]
    public async Task Test_Uravnotezenost_EnakDelezMedTremiKategorijami()
    {
        DodajZalogoSkupine(1);   // sadje
        DodajZalogoSkupine(2);   // zelenjava
        DodajZalogoSkupine(3);   // predelana

        var r = Vrednost(await Kontroler(1).Uravnotezenost());

        Assert.AreEqual(3, r.SkupajZalog);
        Assert.AreEqual(34, r.Sadje);        // zaokrožanje: ostanek dobi prva kategorija
        Assert.AreEqual(33, r.Zelenjava);
        Assert.AreEqual(33, r.Predelana);
        Assert.AreEqual(0, r.Beljakovine);
        Assert.AreEqual(0, r.Drugo);
        Assert.IsNull(r.Sporocilo);
    }

    [TestMethod]
    public async Task Test_Uravnotezenost_BeljakovineInDrugoSeSestevajo()
    {
        DodajZalogoSkupine(5);   // mleko
        DodajZalogoSkupine(6);   // meso
        DodajZalogoSkupine(12);  // ni uvrščeno nikamor: drugo

        var r = Vrednost(await Kontroler(1).Uravnotezenost());

        Assert.AreEqual(67, r.Beljakovine);
        Assert.AreEqual(33, r.Drugo);
        Assert.AreEqual(100, r.Sadje + r.Zelenjava + r.Beljakovine + r.Predelana + r.Drugo);
    }

    [TestMethod]
    public async Task Test_Uravnotezenost_StejeZapiseVShrambiNeKolicine()
    {
        DodajZalogoSkupine(1, kolicina: 100);
        DodajZalogoSkupine(2, kolicina: 1);

        var r = Vrednost(await Kontroler(1).Uravnotezenost());

        Assert.AreEqual(50, r.Sadje);
        Assert.AreEqual(50, r.Zelenjava);
    }

    [TestMethod]
    public async Task Test_Uravnotezenost_TujeGospodinjstvoNiVkljuceno()
    {
        DodajZalogoSkupine(1);
        DodajZalogoSkupine(2, gospodinjstvoId: 2);

        var ana = Vrednost(await Kontroler(1).Uravnotezenost());
        var cene = Vrednost(await Kontroler(3).Uravnotezenost());

        Assert.AreEqual(1, ana.SkupajZalog);
        Assert.AreEqual(100, ana.Sadje);
        Assert.AreEqual(1, cene.SkupajZalog);
        Assert.AreEqual(100, cene.Zelenjava);
    }

    [TestMethod]
    public async Task Test_Uravnotezenost_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Uravnotezenost()));
    }

    // ---------- KategorijeHrane.Iz ----------

    [TestMethod]
    [DataRow(1, KategorijaHrane.Sadje)]
    [DataRow(2, KategorijaHrane.Zelenjava)]
    [DataRow(3, KategorijaHrane.Predelana)]
    [DataRow(4, KategorijaHrane.Beljakovine)]
    [DataRow(5, KategorijaHrane.Beljakovine)]
    [DataRow(6, KategorijaHrane.Beljakovine)]
    [DataRow(7, KategorijaHrane.Beljakovine)]
    [DataRow(8, KategorijaHrane.Beljakovine)]
    [DataRow(9, KategorijaHrane.Beljakovine)]
    [DataRow(10, KategorijaHrane.Drugo)]
    [DataRow(11, KategorijaHrane.Predelana)]
    [DataRow(12, KategorijaHrane.Drugo)]
    [DataRow(13, KategorijaHrane.Drugo)]
    [DataRow(14, KategorijaHrane.Drugo)]
    [DataRow(0, KategorijaHrane.Drugo)]
    [DataRow(999, KategorijaHrane.Drugo)]
    public void Test_Iz_PreslikaSkupinoVKategorijo(int skupinaId, KategorijaHrane pricakovana)
    {
        Assert.AreEqual(pricakovana, KategorijeHrane.Iz(skupinaId));
    }

    // ---------- KategorijeHrane.Odstotki ----------

    [TestMethod]
    public void Test_Odstotki_PrazniSeznamVrneNicle()
    {
        CollectionAssert.AreEqual(new[] { 0, 0, 0 }, KategorijeHrane.Odstotki([0, 0, 0]));
    }

    [TestMethod]
    public void Test_Odstotki_ZaokrozevanjeSeVednoSesteveVSto()
    {
        CollectionAssert.AreEqual(new[] { 34, 33, 33, 0, 0 }, KategorijeHrane.Odstotki([1, 1, 1, 0, 0]));
        CollectionAssert.AreEqual(new[] { 67, 33 }, KategorijeHrane.Odstotki([2, 1]));
    }

    [TestMethod]
    public void Test_Odstotki_NatancniDelezi()
    {
        CollectionAssert.AreEqual(new[] { 100 }, KategorijeHrane.Odstotki([5]));
        CollectionAssert.AreEqual(new[] { 50, 25, 25, 0 }, KategorijeHrane.Odstotki([2, 1, 1, 0]));
    }

    [TestMethod]
    public void Test_Odstotki_PoljubnaStevilaDajoVsotoSto()
    {
        int[][] primeri = [[7, 5, 3, 1, 1], [1, 2, 3, 4, 5], [13, 0, 29, 1, 6], [1, 0, 0, 0, 6]];

        foreach (var stevila in primeri)
            Assert.AreEqual(100, KategorijeHrane.Odstotki(stevila).Sum());
    }
}
