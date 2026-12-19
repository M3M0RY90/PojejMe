using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Uporabniki;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.10 administracija uporabnikov: sistemske vloge in blokada računov
// testni podatki: Ana (1), Bor (2) in Cene (3) so ob zagonu navadni uporabniki
[TestClass]
public class AdminControllerTests
{
    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private AdminController Kontroler(int sub) => TestnaBaza.Z(new AdminController(baza.Nova()), sub);

    private void PostaviAdmina(int uporabnikId) =>
        baza.Spremeni(uporabnikId, u => u.Vloga = SistemskaVloga.Administrator);

    // ---------- seznam ----------

    [TestMethod]
    public async Task Test_Seznam_AdministratorVidiVseUporabnike()
    {
        PostaviAdmina(1);

        var seznam = Vrednost(await Kontroler(1).Seznam());

        Assert.AreEqual(3, seznam.Count);
        Assert.AreEqual("Ana", seznam[0].Ime);
        Assert.AreEqual(SistemskaVloga.Administrator, seznam[0].Vloga);
        Assert.AreEqual(SistemskaVloga.Uporabnik, seznam[1].Vloga);
        Assert.IsFalse(seznam[2].Blokiran);
    }

    [TestMethod]
    public async Task Test_Seznam_NavadenUporabnik403()
    {
        Assert.AreEqual(403, Status(await Kontroler(2).Seznam()));
    }

    [TestMethod]
    public async Task Test_Seznam_NeznanUporabnik403()
    {
        Assert.AreEqual(403, Status(await Kontroler(999).Seznam()));
    }

    [TestMethod]
    public async Task Test_Seznam_BlokiranAdministrator403()
    {
        PostaviAdmina(1);
        baza.Spremeni(1, u => u.Blokiran = true);

        Assert.AreEqual(403, Status(await Kontroler(1).Seznam()));
    }

    // ---------- vloga ----------

    [TestMethod]
    public async Task Test_NastaviVlogo_AdministratorPovisaUporabnika()
    {
        PostaviAdmina(1);

        var odgovor = await Kontroler(1).NastaviVlogo(2, new VlogaVnos { Vloga = SistemskaVloga.Administrator });

        Assert.AreEqual(204, Status(odgovor));
        Assert.AreEqual(SistemskaVloga.Administrator, baza.Preberi(2).Vloga);
    }

    [TestMethod]
    public async Task Test_NastaviVlogo_NavadenUporabnik403()
    {
        var odgovor = await Kontroler(2).NastaviVlogo(3, new VlogaVnos { Vloga = SistemskaVloga.Administrator });

        Assert.AreEqual(403, Status(odgovor));
        Assert.AreEqual(SistemskaVloga.Uporabnik, baza.Preberi(3).Vloga);
    }

    [TestMethod]
    public async Task Test_NastaviVlogo_NeobstojecUporabnik404()
    {
        PostaviAdmina(1);

        Assert.AreEqual(404, Status(await Kontroler(1).NastaviVlogo(999, new VlogaVnos { Vloga = SistemskaVloga.Uporabnik })));
    }

    [TestMethod]
    public async Task Test_NastaviVlogo_ZadnjemuAdministratorjuNiMogoceVzetiVloge409()
    {
        PostaviAdmina(1);

        Assert.AreEqual(409, Status(await Kontroler(1).NastaviVlogo(1, new VlogaVnos { Vloga = SistemskaVloga.Uporabnik })));
        Assert.AreEqual(SistemskaVloga.Administrator, baza.Preberi(1).Vloga);
    }

    [TestMethod]
    public async Task Test_NastaviVlogo_ZDvemaAdministratorjemaJeVzetjeVlogeMogoce()
    {
        PostaviAdmina(1);
        PostaviAdmina(2);

        Assert.AreEqual(204, Status(await Kontroler(1).NastaviVlogo(2, new VlogaVnos { Vloga = SistemskaVloga.Uporabnik })));
        Assert.AreEqual(SistemskaVloga.Uporabnik, baza.Preberi(2).Vloga);
    }

    [TestMethod]
    public async Task Test_NastaviVlogo_IstaVlogaNiSpremembe()
    {
        PostaviAdmina(1);

        // zadnji administrator ostane administrator (ni sprememba, zato ni napake)
        Assert.AreEqual(204, Status(await Kontroler(1).NastaviVlogo(1, new VlogaVnos { Vloga = SistemskaVloga.Administrator })));
    }

    // ---------- blokada ----------

    [TestMethod]
    public async Task Test_NastaviBlokado_BlokiraUporabnikaInPonistiZetone()
    {
        PostaviAdmina(1);

        var odgovor = await Kontroler(1).NastaviBlokado(2, new BlokadaVnos { Blokiran = true });

        Assert.AreEqual(204, Status(odgovor));
        var bor = baza.Preberi(2);
        Assert.IsTrue(bor.Blokiran);
        Assert.AreEqual(1, bor.ZetonVerzija);
    }

    [TestMethod]
    public async Task Test_NastaviBlokado_PonovnaBlokadaNePovecaVerzijeZetona()
    {
        PostaviAdmina(1);

        await Kontroler(1).NastaviBlokado(2, new BlokadaVnos { Blokiran = true });
        await Kontroler(1).NastaviBlokado(2, new BlokadaVnos { Blokiran = true });

        Assert.AreEqual(1, baza.Preberi(2).ZetonVerzija);
    }

    [TestMethod]
    public async Task Test_NastaviBlokado_OdblokiraUporabnika()
    {
        PostaviAdmina(1);
        baza.Spremeni(2, u => { u.Blokiran = true; u.ZetonVerzija = 1; });

        Assert.AreEqual(204, Status(await Kontroler(1).NastaviBlokado(2, new BlokadaVnos { Blokiran = false })));

        var bor = baza.Preberi(2);
        Assert.IsFalse(bor.Blokiran);
        Assert.AreEqual(1, bor.ZetonVerzija);
    }

    [TestMethod]
    public async Task Test_NastaviBlokado_SebeNeMoreBlokirati409()
    {
        PostaviAdmina(1);

        Assert.AreEqual(409, Status(await Kontroler(1).NastaviBlokado(1, new BlokadaVnos { Blokiran = true })));
        Assert.IsFalse(baza.Preberi(1).Blokiran);
    }

    [TestMethod]
    public async Task Test_NastaviBlokado_NavadenUporabnik403()
    {
        Assert.AreEqual(403, Status(await Kontroler(2).NastaviBlokado(3, new BlokadaVnos { Blokiran = true })));
        Assert.IsFalse(baza.Preberi(3).Blokiran);
    }

    [TestMethod]
    public async Task Test_NastaviBlokado_NeobstojecUporabnik404()
    {
        PostaviAdmina(1);

        Assert.AreEqual(404, Status(await Kontroler(1).NastaviBlokado(999, new BlokadaVnos { Blokiran = true })));
    }

    [TestMethod]
    public async Task Test_NastaviBlokado_BlokiranAdministratorNeMoreVecUpravljati()
    {
        PostaviAdmina(1);
        PostaviAdmina(2);

        await Kontroler(1).NastaviBlokado(2, new BlokadaVnos { Blokiran = true });

        // blokiran administrator ni več administrator za namen upravljanja
        Assert.AreEqual(403, Status(await Kontroler(2).NastaviBlokado(3, new BlokadaVnos { Blokiran = true })));
    }
}
