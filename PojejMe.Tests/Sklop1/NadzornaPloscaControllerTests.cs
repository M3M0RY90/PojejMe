using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Statistika;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.5 nadzorna plošča: živila pred iztekom, recept dneva in povzetek shrambe
// testni podatki: Ana (1) in Bor (2) imata gospodinjstvo 1, Cene (3) gospodinjstvo 2; receptov na začetku ni
[TestClass]
public class NadzornaPloscaControllerTests
{
    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private NadzornaPloscaController Kontroler(int sub) =>
        TestnaBaza.Z(new NadzornaPloscaController(baza.Nova()), sub);

    // ---------- povzetek shrambe ----------

    [TestMethod]
    public async Task Test_Pridobi_PraznaShrambaPrikazeSporocilo()
    {
        var r = Vrednost(await Kontroler(1).Pridobi());

        Assert.AreEqual(0, r.Povzetek.SteviloZalog);
        Assert.AreEqual(0, r.Povzetek.KmaluPotece);
        Assert.AreEqual(0, r.Povzetek.Poteklo);
        Assert.AreEqual(2, r.Povzetek.SteviloClanov);
        Assert.AreEqual("Shramba je prazna. Dodaj prvo živilo.", r.Povzetek.Sporocilo);
        Assert.AreEqual(0, r.KmaluPotecena.Count);
        Assert.IsNull(r.ReceptDneva);
    }

    [TestMethod]
    public async Task Test_Pridobi_BrezZivilKiBiKmaluPotekla()
    {
        baza.DodajZalogoZRokom("Riž", 10);
        baza.DodajZalogoZRokom("Sol", null);

        var r = Vrednost(await Kontroler(1).Pridobi());

        Assert.AreEqual(2, r.Povzetek.SteviloZalog);
        Assert.AreEqual(0, r.KmaluPotecena.Count);
        Assert.AreEqual("Nobeno živilo ne poteče v naslednjih 3 dneh.", r.Povzetek.Sporocilo);
    }

    [TestMethod]
    public async Task Test_Pridobi_MejeObmocjaKmaluPotece()
    {
        baza.DodajZalogoZRokom("Pretekel", -1);   // poteklo, ni na seznamu kmalu poteče
        baza.DodajZalogoZRokom("Danes", 0);       // spodnja meja, vključena
        baza.DodajZalogoZRokom("TriDni", 3);      // zgornja meja, vključena
        baza.DodajZalogoZRokom("StiriDni", 4);    // že predaleč

        var r = Vrednost(await Kontroler(1).Pridobi());

        Assert.AreEqual(4, r.Povzetek.SteviloZalog);
        Assert.AreEqual(2, r.Povzetek.KmaluPotece);
        Assert.AreEqual(1, r.Povzetek.Poteklo);
        Assert.IsNull(r.Povzetek.Sporocilo);
        CollectionAssert.AreEqual(new[] { "Danes", "TriDni" }, r.KmaluPotecena.Select(z => z.Zivilo).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 3 }, r.KmaluPotecena.Select(z => z.DniDoRoka).ToArray());
    }

    [TestMethod]
    public async Task Test_Pridobi_KmaluPotecenaSoUrejenaPoRoku()
    {
        baza.DodajZalogoZRokom("Pozno", 3);
        baza.DodajZalogoZRokom("Zgodaj", 1);
        baza.DodajZalogoZRokom("Vmes", 2);

        var r = Vrednost(await Kontroler(1).Pridobi());

        CollectionAssert.AreEqual(new[] { "Zgodaj", "Vmes", "Pozno" }, r.KmaluPotecena.Select(z => z.Zivilo).ToArray());
    }

    [TestMethod]
    public async Task Test_Pridobi_VidiSamoLastnoGospodinjstvo()
    {
        baza.DodajZalogoZRokom("Cenetovo", 1, gospodinjstvoId: 2);

        var ana = Vrednost(await Kontroler(1).Pridobi());
        var cene = Vrednost(await Kontroler(3).Pridobi());

        Assert.AreEqual(0, ana.Povzetek.SteviloZalog);
        Assert.AreEqual(1, cene.Povzetek.SteviloZalog);
        Assert.AreEqual(1, cene.Povzetek.SteviloClanov);
        Assert.AreEqual("Cenetovo", cene.KmaluPotecena.Single().Zivilo);
    }

    [TestMethod]
    public async Task Test_Pridobi_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Pridobi()));
    }

    // ---------- recept dneva ----------

    [TestMethod]
    public async Task Test_Pridobi_ReceptDnevaBrezReceptovJeNull()
    {
        baza.DodajZalogoZRokom("Jogurt", 1);

        Assert.IsNull(Vrednost(await Kontroler(1).Pridobi()).ReceptDneva);
    }

    [TestMethod]
    public async Task Test_Pridobi_ReceptDnevaPorabiZivilaKiKmaluPotecejo()
    {
        var jogurt = baza.DodajZalogoZRokom("Jogurt", 1);
        var moka = baza.DodajZivilo("Moka", 3);
        baza.DodajRecept("Brez kritičnih", 1, false, moka.Id);
        var primeren = baza.DodajRecept("Z jogurtom", 1, false, jogurt.ZiviloId);

        var recept = Vrednost(await Kontroler(1).Pridobi()).ReceptDneva!;

        Assert.AreEqual(primeren.Id, recept.Id);
        Assert.AreEqual("Z jogurtom", recept.Ime);
        Assert.AreEqual("Porabi živila, ki kmalu potečejo.", recept.Razlog);
    }

    [TestMethod]
    public async Task Test_Pridobi_ReceptDnevaImaPrednostRecepisVecKriticnimiZivili()
    {
        var a = baza.DodajZalogoZRokom("A", 1);
        var b = baza.DodajZalogoZRokom("B", 2);
        baza.DodajRecept("Samo A", 1, false, a.ZiviloId);
        var oba = baza.DodajRecept("A in B", 1, false, a.ZiviloId, b.ZiviloId);

        Assert.AreEqual(oba.Id, Vrednost(await Kontroler(1).Pridobi()).ReceptDneva!.Id);
    }

    [TestMethod]
    public async Task Test_Pridobi_ReceptDnevaBrezKriticnihZivilJeSplosenPredlog()
    {
        var moka = baza.DodajZivilo("Moka", 3);
        baza.DodajRecept("Palačinke", 1, false, moka.Id);

        var recept = Vrednost(await Kontroler(1).Pridobi()).ReceptDneva!;

        Assert.AreEqual("Palačinke", recept.Ime);
        Assert.AreEqual("Predlog za danes.", recept.Razlog);
    }

    [TestMethod]
    public async Task Test_Pridobi_ReceptDnevaVidiSamoSvojeInJavneRecepte()
    {
        var moka = baza.DodajZivilo("Moka", 3);
        var tuj = baza.DodajRecept("Cenetov zasebni", 3, false, moka.Id);

        // zaseben recept drugega uporabnika ni na voljo
        Assert.IsNull(Vrednost(await Kontroler(1).Pridobi()).ReceptDneva);

        var javen = baza.DodajRecept("Cenetov javni", 3, true, moka.Id);
        var predlog = Vrednost(await Kontroler(1).Pridobi()).ReceptDneva!;

        Assert.AreNotEqual(tuj.Id, predlog.Id);
        Assert.AreEqual(javen.Id, predlog.Id);
    }

    [TestMethod]
    public async Task Test_Pridobi_ReceptDnevaIzpusciReceptZAlergenomUporabnika()
    {
        var alergenId = 1;
        var nevarno = baza.DodajZivilo("Orehi", 9, 0, alergenId);
        var varno = baza.DodajZivilo("Riž", 3);
        baza.DodajRecept("Z orehi", 1, false, nevarno.Id);
        var primeren = baza.DodajRecept("Rižota", 1, false, varno.Id);
        baza.DodajAlergen(1, alergenId);

        var recept = Vrednost(await Kontroler(1).Pridobi()).ReceptDneva!;

        Assert.AreEqual(primeren.Id, recept.Id);
    }

    [TestMethod]
    public async Task Test_Pridobi_ReceptDnevaJeNullCeVsiReceptiVsebujejoAlergen()
    {
        var alergenId = 1;
        var nevarno = baza.DodajZivilo("Orehi", 9, 0, alergenId);
        baza.DodajRecept("Z orehi", 1, false, nevarno.Id);
        baza.DodajAlergen(1, alergenId);

        Assert.IsNull(Vrednost(await Kontroler(1).Pridobi()).ReceptDneva);
    }

    [TestMethod]
    public async Task Test_Pridobi_ReceptDnevaMedEnakovrednimiIzberePoDnevuVLetu()
    {
        var moka = baza.DodajZivilo("Moka", 3);
        var prvi = baza.DodajRecept("Prvi", 1, false, moka.Id);
        var drugi = baza.DodajRecept("Drugi", 1, false, moka.Id);
        var ids = new[] { prvi.Id, drugi.Id }.OrderBy(i => i).ToArray();

        var recept = Vrednost(await Kontroler(1).Pridobi()).ReceptDneva!;

        Assert.AreEqual(ids[Pomozno.Danes().DayNumber % 2], recept.Id);
    }
}
