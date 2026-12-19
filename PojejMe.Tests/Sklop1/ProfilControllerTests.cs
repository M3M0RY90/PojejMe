using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Uporabniki;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.2 profil: prehranske omejitve in alergeni prijavljenega uporabnika
// testni podatki: prehranske omejitve 1–5, alergeni 1–14
[TestClass]
public class ProfilControllerTests
{
    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private ProfilController Kontroler(int sub) => TestnaBaza.Z(new ProfilController(baza.Nova()), sub);

    [TestMethod]
    public async Task Test_Pridobi_NovProfilNimaOmejitevInAlergenov()
    {
        var r = Vrednost(await Kontroler(1).Pridobi());

        Assert.AreEqual(1, r.Id);
        Assert.AreEqual("Ana", r.Ime);
        Assert.AreEqual(0, r.PrehranskeOmejitve.Count);
        Assert.AreEqual(0, r.Alergeni.Count);
    }

    [TestMethod]
    public async Task Test_Pridobi_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Pridobi()));
    }

    [TestMethod]
    public async Task Test_Uredi_ShraniIzbireInJihVrneUrejene()
    {
        var odgovor = await Kontroler(1).Uredi(new ProfilVnos { PrehranskeOmejitveIds = [2, 1], AlergenIds = [3, 1] });

        Assert.AreEqual(200, Status(odgovor));
        var r = Vrednost(odgovor);
        CollectionAssert.AreEqual(new[] { 1, 2 }, r.PrehranskeOmejitve.Select(o => o.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 3 }, r.Alergeni.Select(a => a.Id).ToArray());

        // izbire so res v bazi
        var znova = Vrednost(await Kontroler(1).Pridobi());
        Assert.AreEqual(2, znova.PrehranskeOmejitve.Count);
        Assert.AreEqual(2, znova.Alergeni.Count);
    }

    [TestMethod]
    public async Task Test_Uredi_SeznamNadomestiPrejsnjeIzbire()
    {
        await Kontroler(1).Uredi(new ProfilVnos { PrehranskeOmejitveIds = [1, 2], AlergenIds = [1, 2] });

        var r = Vrednost(await Kontroler(1).Uredi(new ProfilVnos { PrehranskeOmejitveIds = [3], AlergenIds = [4] }));

        CollectionAssert.AreEqual(new[] { 3 }, r.PrehranskeOmejitve.Select(o => o.Id).ToArray());
        CollectionAssert.AreEqual(new[] { 4 }, r.Alergeni.Select(a => a.Id).ToArray());
    }

    [TestMethod]
    public async Task Test_Uredi_PrazenSeznamPomeniBrezOmejitev()
    {
        await Kontroler(1).Uredi(new ProfilVnos { PrehranskeOmejitveIds = [1], AlergenIds = [1] });

        var r = Vrednost(await Kontroler(1).Uredi(new ProfilVnos()));

        Assert.AreEqual(0, r.PrehranskeOmejitve.Count);
        Assert.AreEqual(0, r.Alergeni.Count);
    }

    [TestMethod]
    public async Task Test_Uredi_DvakratPoslanIdSeStejeEnkrat()
    {
        var r = Vrednost(await Kontroler(1).Uredi(new ProfilVnos { PrehranskeOmejitveIds = [1, 1], AlergenIds = [2, 2, 2] }));

        Assert.AreEqual(1, r.PrehranskeOmejitve.Count);
        Assert.AreEqual(1, r.Alergeni.Count);
    }

    [TestMethod]
    public async Task Test_Uredi_NeznanaOmejitev400InNicSeNeShrani()
    {
        var odgovor = await Kontroler(1).Uredi(new ProfilVnos { PrehranskeOmejitveIds = [1, 99], AlergenIds = [1] });

        Assert.AreEqual(400, Status(odgovor));
        var r = Vrednost(await Kontroler(1).Pridobi());
        Assert.AreEqual(0, r.PrehranskeOmejitve.Count);
        Assert.AreEqual(0, r.Alergeni.Count);
    }

    [TestMethod]
    public async Task Test_Uredi_NeznanAlergen400()
    {
        var odgovor = await Kontroler(1).Uredi(new ProfilVnos { AlergenIds = [999] });

        Assert.AreEqual(400, Status(odgovor));
    }

    [TestMethod]
    public async Task Test_Uredi_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Uredi(new ProfilVnos())));
    }

    [TestMethod]
    public async Task Test_Uredi_VplivaSamoNaSvojProfil()
    {
        await Kontroler(1).Uredi(new ProfilVnos { AlergenIds = [1] });

        Assert.AreEqual(0, Vrednost(await Kontroler(2).Pridobi()).Alergeni.Count);
    }

    [TestMethod]
    public async Task Test_Omejitve_VrneSifrantUrejenPoId()
    {
        var omejitve = await Kontroler(1).Omejitve();

        Assert.AreEqual(5, omejitve.Count);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, omejitve.Select(o => o.Id).ToArray());
        Assert.IsTrue(omejitve.All(o => !string.IsNullOrWhiteSpace(o.Ime)));
    }
}
