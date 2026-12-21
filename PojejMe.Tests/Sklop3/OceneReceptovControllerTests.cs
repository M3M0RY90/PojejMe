using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Recepti;
using PojejMe.Api.Models.Recepti;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop3;

// UZ-3.9 ocene in komentarji
[TestClass]
public class OceneReceptovControllerTests
{
    private TestnaBaza baza = null!;
    private Recept javen = null!, zaseben = null!;

    [TestInitialize]
    public void Pripravi()
    {
        baza = new TestnaBaza();
        javen = baza.DodajRecept("Javne palacinke", avtorId: 1, javen: true);
        zaseben = baza.DodajRecept("Skrivni recept", avtorId: 1, javen: false);
    }

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private OceneReceptovController Kontroler(int? sub) => TestnaBaza.Z(new OceneReceptovController(baza.Nova()), sub);

    private Task<Microsoft.AspNetCore.Mvc.ActionResult<OcenaOdgovor>> Oddaj(int sub, int? ocena, string? komentar, int? receptId = null) =>
        Kontroler(sub).Dodaj(receptId ?? javen.Id, new OcenaVnos { Ocena = ocena, Komentar = komentar });

    [TestMethod]
    public async Task Test_Seznam_BrezOcen_PovprecjeNull()
    {
        var o = Vrednost(await Kontroler(1).Seznam(javen.Id));

        Assert.AreEqual("Javne palacinke", o.Recept);
        Assert.IsNull(o.PovprecnaOcena);
        Assert.AreEqual(0, o.SteviloOcen);
        Assert.AreEqual(0, o.Mnenja.Count);
    }

    [TestMethod]
    public async Task Test_Dodaj_OcenaInKomentar_201()
    {
        var r = await Oddaj(2, 5, "  Odlicne!  ");

        Assert.AreEqual(201, Status(r));
        var o = Vrednost(r);
        Assert.AreEqual(5, o.Ocena);
        Assert.AreEqual("Odlicne!", o.Komentar);
        Assert.AreEqual("Bor", o.Uporabnik);
        Assert.AreEqual(2, o.UporabnikId);
    }

    [TestMethod]
    public async Task Test_Dodaj_SamoKomentarAliSamoOcena()
    {
        var komentar = Vrednost(await Oddaj(2, null, "Naredil sem jih se enkrat."));
        var ocena = Vrednost(await Oddaj(3, 4, "   "));

        Assert.IsNull(komentar.Ocena);
        Assert.AreEqual(4, ocena.Ocena);
        Assert.IsNull(ocena.Komentar);
    }

    [TestMethod]
    public async Task Test_Dodaj_BrezOceneInKomentarja_400()
    {
        Assert.AreEqual(400, Status(await Oddaj(2, null, "   ")));
        Assert.AreEqual(400, Status(await Oddaj(2, null, null)));
    }

    [TestMethod]
    public async Task Test_Seznam_PovprecjeIzZadnjeOceneVsakegaUporabnika()
    {
        await Oddaj(2, 5, null);
        await Oddaj(3, 4, "Dobro");
        await Oddaj(2, 3, null);                       // Bor spremeni mnenje: šteje samo njegova zadnja ocena
        await Oddaj(3, null, "Se komentar");           // komentar brez ocene ne šteje v povprečje

        var o = Vrednost(await Kontroler(1).Seznam(javen.Id));

        Assert.AreEqual(3.5m, o.PovprecnaOcena);       // (3 + 4) / 2
        Assert.AreEqual(2, o.SteviloOcen);
        Assert.AreEqual(4, o.Mnenja.Count);
        Assert.AreEqual("Se komentar", o.Mnenja[0].Komentar);   // najnovejše prvo
    }

    [TestMethod]
    public async Task Test_ZasebenTujRecept_404()
    {
        Assert.AreEqual(404, Status(await Kontroler(2).Seznam(zaseben.Id)));
        Assert.AreEqual(404, Status(await Oddaj(2, 5, null, zaseben.Id)));
        Assert.AreEqual(200, Status(await Kontroler(1).Seznam(zaseben.Id)));   // avtor svoj recept vidi
        Assert.AreEqual(404, Status(await Kontroler(1).Seznam(9999)));
    }

    [TestMethod]
    public async Task Test_Dodaj_NeznanUporabnik_401()
    {
        Assert.AreEqual(401, Status(await Oddaj(999, 5, null)));
    }
}
