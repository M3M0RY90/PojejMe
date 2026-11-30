using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Shramba;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop2;

// UZ-2.9 nakupovalni seznam, UZ-2.10 prenos v shrambo, UZ-2.3 ocena seznama
[TestClass]
public class NakupovalniSeznamControllerTests
{
    private TestnaBaza baza = null!;
    private Zivilo mleko = null!, kruh = null!, sol = null!;

    [TestInitialize]
    public void Pripravi()
    {
        baza = new TestnaBaza();
        mleko = baza.DodajZivilo("Mleko", 5);
        kruh = baza.DodajZivilo("Kruh", 3);
        sol = baza.DodajZivilo("Sol", 13);
    }

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private NakupovalniSeznamController Kontroler(int? sub = null) =>
        TestnaBaza.Z(new NakupovalniSeznamController(baza.Nova()), sub);

    private static PostavkaSeznamaVnos Vnos(int? ziviloId = null, string? ime = null, decimal kolicina = 1, Enota enota = Enota.kos) =>
        new() { ZiviloId = ziviloId, Ime = ime, Kolicina = kolicina, Enota = enota };

    [TestMethod]
    public async Task Test_VseKoncneTocke_BrezUporabnika_401()
    {
        var k = Kontroler();
        Assert.AreEqual(401, Status(await k.Seznam(null)));
        Assert.AreEqual(401, Status(await k.Ocena(null)));
        Assert.AreEqual(401, Status(await k.Dodaj(Vnos(kruh.Id), null)));
        Assert.AreEqual(401, Status(await k.Dopolni(1, new PostavkaSeznamaDopolnitev(), null)));
        Assert.AreEqual(401, Status(await k.VShrambo(new PrenosVShramboVnos { PostavkaIds = [1] }, null)));
        Assert.AreEqual(401, Status(await k.Odstrani(1, null)));
    }

    // ---------- UZ-2.9 ročni vnos ----------

    [TestMethod]
    public async Task Test_Dodaj_ZivilaIzBaze_201_DvaClanaVidita()
    {
        var r = await Kontroler().Dodaj(Vnos(kruh.Id, kolicina: 2), 1);

        Assert.AreEqual(201, Status(r));
        Assert.IsTrue(Vrednost(r).VBaziZivil);
        Assert.AreEqual("Kruh", Vrednost(await Kontroler(sub: 2).Seznam(null)).Single().Zivilo); // Bor
        Assert.AreEqual(0, Vrednost(await Kontroler().Seznam(3)).Count);                         // Cene
    }

    [TestMethod]
    public async Task Test_Dodaj_ProstoBesediloInImeIzBaze()
    {
        var k = Kontroler();
        var ingver = Vrednost(await k.Dodaj(Vnos(ime: " Ingver "), 1));
        var povezan = Vrednost(await Kontroler().Dodaj(Vnos(ime: "Mleko", enota: Enota.l), 1));

        Assert.AreEqual("Ingver", ingver.Zivilo);
        Assert.IsFalse(ingver.VBaziZivil);
        Assert.AreEqual(mleko.Id, povezan.ZiviloId); // ime iz baze se poveže samo
    }

    [TestMethod]
    public async Task Test_Dodaj_NapakeInPodvajanje()
    {
        baza.DodajPostavko(kruh.Id, 1, Enota.kos);
        baza.DodajPostavko(null, 1, Enota.kos, ime: "Ingver");
        var k = Kontroler();

        Assert.AreEqual(400, Status(await k.Dodaj(Vnos(kruh.Id, "Kruh"), 1))); // oboje
        Assert.AreEqual(400, Status(await k.Dodaj(Vnos(), 1)));              // nič
        Assert.AreEqual(400, Status(await k.Dodaj(Vnos(9999), 1)));          // neznano živilo
        Assert.AreEqual(409, Status(await k.Dodaj(Vnos(kruh.Id), 1)));       // isto živilo
        Assert.AreEqual(409, Status(await k.Dodaj(Vnos(ime: "Ingver"), 1))); // isto ime
        Assert.AreEqual(201, Status(await k.Dodaj(Vnos(kruh.Id), 3)));       // drugo gospodinjstvo sme
    }

    // ---------- UZ-2.10 dopolnitev in odstranitev ----------

    [TestMethod]
    public async Task Test_Dopolni_ZivilaKolicinaEnota()
    {
        var p = baza.DodajPostavko(null, 100, Enota.g, ime: "Ingver");
        var ingver = baza.DodajZivilo("Ingver", 2);

        var r = Vrednost(await Kontroler().Dopolni(p.Id,
            new PostavkaSeznamaDopolnitev { ZiviloId = ingver.Id, Kolicina = 0.2m, Enota = Enota.kg }, 1));

        Assert.IsTrue(r.VBaziZivil);
        Assert.AreEqual(0.2m, r.Kolicina);
        Assert.AreEqual(Enota.kg, r.Enota);

        // isti ZiviloId še enkrat: nič se ne spremeni, brez napake
        Assert.AreEqual(200, Status(await Kontroler().Dopolni(p.Id, new PostavkaSeznamaDopolnitev { ZiviloId = ingver.Id }, 1)));
    }

    [TestMethod]
    public async Task Test_Dopolni_Napake()
    {
        var p = baza.DodajPostavko(null, 1, Enota.kos, ime: "Ingver");
        baza.DodajPostavko(kruh.Id, 1, Enota.kos);
        var k = Kontroler();

        Assert.AreEqual(404, Status(await k.Dopolni(p.Id, new PostavkaSeznamaDopolnitev(), 3)));
        Assert.AreEqual(400, Status(await k.Dopolni(p.Id, new PostavkaSeznamaDopolnitev { ZiviloId = 9999 }, 1)));
        Assert.AreEqual(409, Status(await k.Dopolni(p.Id, new PostavkaSeznamaDopolnitev { ZiviloId = kruh.Id }, 1)));
    }

    [TestMethod]
    public async Task Test_Odstrani_Svojo_204_Tujo_404()
    {
        var p = baza.DodajPostavko(kruh.Id, 1, Enota.kos);

        Assert.AreEqual(404, Status(await Kontroler().Odstrani(p.Id, 3)));
        Assert.AreEqual(204, Status(await Kontroler().Odstrani(p.Id, 2)));
    }

    // ---------- UZ-2.10 prenos v shrambo ----------

    [TestMethod]
    public async Task Test_VShrambo_VecHkrati_RokInPrivzetaLokacija()
    {
        var a = baza.DodajPostavko(mleko.Id, 1, Enota.l);
        var b = baza.DodajPostavko(kruh.Id, 2, Enota.kos);
        var c = baza.DodajPostavko(sol.Id, 1, Enota.kg);

        var r = Vrednost(await Kontroler().VShrambo(new PrenosVShramboVnos { PostavkaIds = [a.Id, b.Id, c.Id, a.Id] }, 1));

        Assert.AreEqual(3, r.Preneseno.Count);
        Assert.AreEqual("V shrambo prenesenih 3 izdelkov.", r.Sporocilo);
        Assert.AreEqual(Lokacija.Hladilnik, r.Preneseno[0].Lokacija);
        Assert.AreEqual(Svezost.Danes().AddDays(5), r.Preneseno[0].RokUporabnosti);
        Assert.AreEqual(Lokacija.Shramba, r.Preneseno[1].Lokacija);
        Assert.IsNull(r.Preneseno[2].RokUporabnosti); // sol: ni pravila
        Assert.AreEqual(0, Vrednost(await Kontroler().Seznam(1)).Count);
    }

    [TestMethod]
    public async Task Test_VShrambo_PodanaLokacija()
    {
        var a = baza.DodajPostavko(mleko.Id, 1, Enota.l);

        var r = Vrednost(await Kontroler().VShrambo(
            new PrenosVShramboVnos { PostavkaIds = [a.Id], Lokacija = Lokacija.Zamrzovalnik }, 1));

        Assert.AreEqual(Lokacija.Zamrzovalnik, r.Preneseno[0].Lokacija);
        Assert.AreEqual(Svezost.Danes().AddDays(90), r.Preneseno[0].RokUporabnosti);
    }

    [TestMethod]
    public async Task Test_VShrambo_IzdelekBrezZivila_ZahtevaDopolnitev()
    {
        var ingver = baza.DodajPostavko(null, 1, Enota.kos, ime: "Ingver");
        var k = baza.DodajPostavko(kruh.Id, 1, Enota.kos);

        var delno = Vrednost(await Kontroler().VShrambo(new PrenosVShramboVnos { PostavkaIds = [ingver.Id, k.Id] }, 1));
        var nic = Vrednost(await Kontroler().VShrambo(new PrenosVShramboVnos { PostavkaIds = [ingver.Id] }, 1));

        Assert.AreEqual(1, delno.Preneseno.Count);
        Assert.AreEqual("Ingver", delno.PotrebnaDopolnitev.Single().Ime);
        StringAssert.Contains(delno.Sporocilo, "1 jih je treba dopolniti");
        StringAssert.StartsWith(nic.Sporocilo, "Nič ni bilo preneseno");
        Assert.AreEqual(ingver.Id, Vrednost(await Kontroler().Seznam(1)).Single().Id); // ingver ostane
    }

    [TestMethod]
    public async Task Test_VShrambo_PostavkaBrezImenaInZivila()
    {
        var p = baza.DodajPostavko(null, 1, Enota.kos);
        var r = Vrednost(await Kontroler().VShrambo(new PrenosVShramboVnos { PostavkaIds = [p.Id] }, 1));
        Assert.AreEqual("", r.PotrebnaDopolnitev.Single().Ime);
    }

    [TestMethod]
    public async Task Test_VShrambo_TujaAliNeobstojecaPostavka_404_NicSeNePrenese()
    {
        var p = baza.DodajPostavko(kruh.Id, 1, Enota.kos);

        Assert.AreEqual(404, Status(await Kontroler().VShrambo(new PrenosVShramboVnos { PostavkaIds = [p.Id, 9999] }, 1)));
        Assert.AreEqual(404, Status(await Kontroler().VShrambo(new PrenosVShramboVnos { PostavkaIds = [p.Id] }, 3)));
        Assert.AreEqual(1, Vrednost(await Kontroler().Seznam(1)).Count);
    }

    // ---------- UZ-2.3 ocena ----------

    [TestMethod]
    public async Task Test_Ocena_ZavrzkiInZaloga()
    {
        baza.DodajZavrzek(mleko.Id);
        baza.DodajZavrzek(mleko.Id, dniNazaj: 10);
        baza.DodajZalogo(kruh.Id, 1, Enota.kos);
        baza.DodajPostavko(mleko.Id, 1, Enota.l);
        baza.DodajPostavko(kruh.Id, 3, Enota.kos);

        var r = Vrednost(await Kontroler().Ocena(1));

        Assert.AreEqual(0, r.Tocke);
        Assert.AreEqual(2, r.Postavke[0].Zavrzeno30Dni);
        Assert.AreEqual(2m, r.Postavke[1].PredlaganaKolicina);
    }

    [TestMethod]
    public async Task Test_Ocena_GospodinjstvoBrezZavrzkov()
    {
        baza.DodajZavrzek(mleko.Id); // zavržek gospodinjstva 1 ne šteje za Ceneta
        baza.DodajPostavko(kruh.Id, 1, Enota.kos, gospodinjstvoId: 2);

        var r = Vrednost(await Kontroler().Ocena(3));

        Assert.IsNull(r.Tocke);
        StringAssert.Contains(r.Sporocilo, "še ni na voljo");
    }
}
