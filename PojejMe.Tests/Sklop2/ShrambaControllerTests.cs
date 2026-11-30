using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Shramba;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop2;

// UZ-2.2, 2.4, 2.5, 2.6, 2.7 in samodejno dodajanje na seznam (UZ-2.9)
[TestClass]
public class ShrambaControllerTests
{
    private TestnaBaza baza = null!;
    private Zivilo mleko = null!, kruh = null!, sol = null!;

    [TestInitialize]
    public void Pripravi()
    {
        baza = new TestnaBaza();
        mleko = baza.DodajZivilo("Mleko", 5);  // pravilo: hladilnik 5 dni
        kruh = baza.DodajZivilo("Kruh", 3);
        sol = baza.DodajZivilo("Sol", 13);     // ni pravila za rok
    }

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private ShrambaController Kontroler(int? sub = null) => TestnaBaza.Z(new ShrambaController(baza.Nova()), sub);

    private static ZalogaVnos Vnos(int ziviloId, decimal kolicina = 1, Enota enota = Enota.l,
        Lokacija lokacija = Lokacija.Hladilnik, DateOnly? rok = null) =>
        new() { ZiviloId = ziviloId, Kolicina = kolicina, Enota = enota, Lokacija = lokacija, RokUporabnosti = rok };

    // ---------- brez uporabnika: vse končne točke vrnejo 401 ----------

    [TestMethod]
    public async Task Test_VseKoncneTocke_BrezUporabnika_401()
    {
        var k = Kontroler();
        Assert.AreEqual(401, Status(await k.Seznam(null)));
        Assert.AreEqual(401, Status(await k.Pregled(null, null, null, null)));
        Assert.AreEqual(401, Status(await k.PoRoku(null)));
        Assert.AreEqual(401, Status(await k.Podrobno(1, null)));
        Assert.AreEqual(401, Status(await k.Dodaj(Vnos(mleko.Id), null)));
        Assert.AreEqual(401, Status(await k.Porabi(1, new PorabaVnos(), null)));
        Assert.AreEqual(401, Status(await k.Dogodki(null, null)));
        Assert.AreEqual(TrenutniUporabnik.NeznanDetail, Podrobnosti(await k.Seznam(null)));
    }

    // ---------- UZ-2.2 dodajanje in branje ----------

    [TestMethod]
    public async Task Test_Seznam_SamoZalogeSvojegaGospodinjstva()
    {
        baza.DodajZalogo(mleko.Id, 1, Enota.l);
        baza.DodajZalogo(kruh.Id, 1, Enota.kos, gospodinjstvoId: 2, dodalId: 3);

        var ana = Vrednost(await Kontroler().Seznam(1));
        var cene = Vrednost(await Kontroler(sub: 3).Seznam(null)); // prijavljen z žetonom

        Assert.AreEqual("Mleko", ana.Single().Zivilo);
        Assert.AreEqual("Kruh", cene.Single().Zivilo);
    }

    [TestMethod]
    public async Task Test_Podrobno_TujaZaloga_404_SvojaVrne()
    {
        var z = baza.DodajZalogo(mleko.Id, 1, Enota.l);

        Assert.AreEqual(404, Status(await Kontroler().Podrobno(z.Id, 3)));
        Assert.AreEqual("Mleko", Vrednost(await Kontroler().Podrobno(z.Id, 1)).Zivilo);
    }

    [TestMethod]
    public async Task Test_Dodaj_NeobstojeceZivilo_400()
    {
        Assert.AreEqual(400, Status(await Kontroler().Dodaj(Vnos(9999), 1)));
    }

    [TestMethod]
    public async Task Test_Dodaj_PretecenRok_Opozorilo()
    {
        var r = Vrednost(await Kontroler().Dodaj(Vnos(mleko.Id, rok: Svezost.Danes().AddDays(-1)), 1));

        Assert.AreEqual("Rok uporabnosti je že potekel.", r.Opozorilo);
        Assert.AreEqual(OznakaRoka.Poteklo, r.Oznaka);
        Assert.AreEqual("rdeca", r.Barva);
    }

    [TestMethod]
    public async Task Test_Dodaj_RocniRok_BrezOpozorila()
    {
        var rok = Svezost.Danes().AddDays(10);
        var r = await Kontroler().Dodaj(Vnos(mleko.Id, rok: rok), 1);

        Assert.AreEqual(201, Status(r));
        Assert.AreEqual(rok, Vrednost(r).RokUporabnosti);
        Assert.IsNull(Vrednost(r).Opozorilo);
        Assert.AreEqual("Ana", Vrednost(r).Dodal);
    }

    // ---------- UZ-2.4 predlog roka ----------

    [TestMethod]
    public async Task Test_Dodaj_BrezRoka_UporabiPredlog()
    {
        var r = Vrednost(await Kontroler().Dodaj(Vnos(mleko.Id), 1));

        Assert.AreEqual(Svezost.Danes().AddDays(5), r.RokUporabnosti);
        StringAssert.Contains(r.Opozorilo, "uporabljen je predlog");
    }

    [TestMethod]
    public async Task Test_Dodaj_BrezRokaInBrezPravila_OpozoriloVpisiSam()
    {
        var r = Vrednost(await Kontroler().Dodaj(Vnos(sol.Id, lokacija: Lokacija.Shramba, enota: Enota.kg), 1));

        Assert.IsNull(r.RokUporabnosti);
        StringAssert.Contains(r.Opozorilo, "vpiši ga sam");
    }

    [TestMethod]
    public async Task Test_Predlog_ZPraviloInBrez_In404()
    {
        var k = Kontroler();
        var zMlekom = Vrednost(await k.Predlog(mleko.Id, Lokacija.Zamrzovalnik));
        var zSoljo = Vrednost(await k.Predlog(sol.Id, Lokacija.Shramba));

        Assert.AreEqual(90, zMlekom.Dni);
        Assert.AreEqual(Svezost.Danes().AddDays(90), zMlekom.Rok);
        Assert.IsNull(zSoljo.Rok);
        StringAssert.Contains(zSoljo.Sporocilo, "ni pravila");
        Assert.AreEqual(404, Status(await k.Predlog(9999, Lokacija.Hladilnik)));
    }

    // ---------- UZ-2.5 pregled po lokacijah ----------

    [TestMethod]
    public async Task Test_Pregled_FiltriInStetjePoLokacijah()
    {
        baza.DodajZalogo(mleko.Id, 1, Enota.l);
        baza.DodajZalogo(kruh.Id, 1, Enota.kos, lokacija: Lokacija.Shramba);
        var k = Kontroler();

        var vse = Vrednost(await k.Pregled(null, null, null, 1));
        var hladilnik = Vrednost(await k.Pregled(Lokacija.Hladilnik, null, null, 1));
        var iskanje = Vrednost(await k.Pregled(null, "  Kru ", null, 1));
        var skupina = Vrednost(await k.Pregled(null, null, 5, 1));

        Assert.AreEqual(2, vse.Stevilo);
        Assert.AreEqual(0, vse.PoLokacijah[Lokacija.Zamrzovalnik]);
        Assert.IsNull(vse.Sporocilo);
        Assert.AreEqual("Mleko", hladilnik.Zaloge.Single().Zivilo);
        Assert.AreEqual("Kruh", iskanje.Zaloge.Single().Zivilo);
        Assert.AreEqual("Mleko", skupina.Zaloge.Single().Zivilo);
    }

    [TestMethod]
    public async Task Test_Pregled_SporocilaKoNiZadetkov()
    {
        baza.DodajZalogo(mleko.Id, 1, Enota.l);
        var k = Kontroler();

        Assert.AreEqual("Ni zadetkov za »xyz«.", Vrednost(await k.Pregled(null, "xyz", null, 1)).Sporocilo);
        Assert.AreEqual("Ni zadetkov za izbrane filtre.", Vrednost(await k.Pregled(null, null, 3, 1)).Sporocilo);
        Assert.AreEqual("Lokacija Shramba je prazna.", Vrednost(await k.Pregled(Lokacija.Shramba, null, null, 1)).Sporocilo);
        Assert.AreEqual("Shramba je prazna.", Vrednost(await k.Pregled(null, null, null, 3)).Sporocilo);
    }

    // ---------- UZ-2.6 razvrščanje po roku ----------

    [TestMethod]
    public async Task Test_PoRoku_NajprejNajkrajsiRok_BrezRokaNaKoncu()
    {
        var danes = Svezost.Danes();
        baza.DodajZalogo(sol.Id, 1, Enota.kg);
        baza.DodajZalogo(kruh.Id, 1, Enota.kos, rok: danes.AddDays(7));
        baza.DodajZalogo(mleko.Id, 1, Enota.l, rok: danes.AddDays(1));

        var r = Vrednost(await Kontroler().PoRoku(1));

        CollectionAssert.AreEqual(new[] { "Mleko", "Kruh", "Sol" }, r.Select(z => z.Zivilo).ToArray());
        Assert.AreEqual(OznakaRoka.KmaluPotece, r[0].Oznaka);
        Assert.AreEqual(OznakaRoka.Sveze, r[1].Oznaka);
        Assert.IsNull(r[2].Oznaka);
    }

    // ---------- UZ-2.7 poraba in zavržki ----------

    [TestMethod]
    public async Task Test_Porabi_Delno_OstanePreostanek()
    {
        var z = baza.DodajZalogo(kruh.Id, 500, Enota.g);

        var r = Vrednost(await Kontroler().Porabi(z.Id, new PorabaVnos { Kolicina = 200 }, 1));

        Assert.AreEqual(300m, r.Zaloga!.Kolicina);
        Assert.AreEqual(VrstaDogodka.Porabljeno, r.Dogodek.Vrsta);
        Assert.AreEqual(200m, r.Dogodek.Kolicina);
        Assert.IsFalse(r.DodanoNaSeznam);
        StringAssert.Contains(r.Sporocilo, "ostane 300 g");
    }

    [TestMethod]
    public async Task Test_Porabi_VecKotJeNaVoljo_400_NicSeNeSpremeni()
    {
        var z = baza.DodajZalogo(kruh.Id, 300, Enota.g);

        Assert.AreEqual(400, Status(await Kontroler().Porabi(z.Id, new PorabaVnos { Kolicina = 400 }, 1)));

        using var db = baza.Nova();
        Assert.AreEqual(300m, db.ZalogeShrambe.Single().Kolicina);
        Assert.AreEqual(0, db.DogodkiZaloge.Count());
    }

    [TestMethod]
    public async Task Test_Porabi_TujaZaloga_404()
    {
        var z = baza.DodajZalogo(kruh.Id, 1, Enota.kos);
        Assert.AreEqual(404, Status(await Kontroler().Porabi(z.Id, new PorabaVnos(), 3)));
    }

    [TestMethod]
    public async Task Test_Porabi_Vse_IzginePrideNaSeznam()
    {
        var z = baza.DodajZalogo(mleko.Id, 1, Enota.l);

        var r = Vrednost(await Kontroler().Porabi(z.Id, new PorabaVnos(), 1));

        Assert.IsNull(r.Zaloga);
        Assert.IsTrue(r.DodanoNaSeznam);
        StringAssert.Contains(r.Sporocilo, "Dodano na nakupovalni seznam.");
        using var db = baza.Nova();
        Assert.AreEqual(0, db.ZalogeShrambe.Count());
        Assert.IsTrue(db.PostavkeNakupovalnegaSeznama.Single().Samodejno);
    }

    [TestMethod]
    public async Task Test_Porabi_Vse_ZeNaSeznamu_NeDodaSeEnkrat()
    {
        var z = baza.DodajZalogo(mleko.Id, 1, Enota.l);
        baza.DodajPostavko(mleko.Id, 2, Enota.l);

        var r = Vrednost(await Kontroler().Porabi(z.Id, new PorabaVnos(), 1));

        Assert.IsFalse(r.DodanoNaSeznam);
        using var db = baza.Nova();
        Assert.AreEqual(1, db.PostavkeNakupovalnegaSeznama.Count());
    }

    [TestMethod]
    public async Task Test_Porabi_Vse_SeImamoDrugoZalogo_NeDodaNaSeznam()
    {
        var z = baza.DodajZalogo(mleko.Id, 1, Enota.l);
        baza.DodajZalogo(mleko.Id, 1, Enota.l);

        Assert.IsFalse(Vrednost(await Kontroler().Porabi(z.Id, new PorabaVnos(), 1)).DodanoNaSeznam);
    }

    [TestMethod]
    public async Task Test_Zavrzi_Vse_ZRazlogom_NeDodaNaSeznam()
    {
        var z = baza.DodajZalogo(mleko.Id, 1, Enota.l);

        var r = Vrednost(await Kontroler().Zavrzi(z.Id, new ZavrzekVnos { Razlog = "  pokvarjeno " }, 1));

        Assert.AreEqual(VrstaDogodka.Zavrzeno, r.Dogodek.Vrsta);
        Assert.AreEqual("pokvarjeno", r.Dogodek.Razlog);
        Assert.IsFalse(r.DodanoNaSeznam);
        StringAssert.StartsWith(r.Sporocilo, "Zavrženo: Mleko");
    }

    [TestMethod]
    public async Task Test_Zavrzi_PrazenRazlog_ShraniNull()
    {
        var z = baza.DodajZalogo(mleko.Id, 2, Enota.l);

        var r = Vrednost(await Kontroler().Zavrzi(z.Id, new ZavrzekVnos { Kolicina = 1, Razlog = "   " }, 1));

        Assert.IsNull(r.Dogodek.Razlog);
        StringAssert.StartsWith(r.Sporocilo, "Zavrženo 1 l");
    }

    [TestMethod]
    public async Task Test_Dogodki_NajnovejsiNajprej_FilterPoVrsti()
    {
        var a = baza.DodajZalogo(mleko.Id, 2, Enota.l);
        var k = Kontroler();
        await k.Porabi(a.Id, new PorabaVnos { Kolicina = 1 }, 1);
        await Kontroler().Zavrzi(a.Id, new ZavrzekVnos(), 1);

        var vsi = Vrednost(await Kontroler().Dogodki(null, 1));
        var zavrzki = Vrednost(await Kontroler().Dogodki(VrstaDogodka.Zavrzeno, 1));

        Assert.AreEqual(2, vsi.Count);
        Assert.AreEqual(VrstaDogodka.Zavrzeno, vsi[0].Vrsta);
        Assert.AreEqual("Ana", vsi[0].Uporabnik);
        Assert.AreEqual(1, zavrzki.Count);
        Assert.AreEqual(0, Vrednost(await Kontroler().Dogodki(null, 3)).Count);
    }

    [TestMethod]
    public async Task Test_Porabi_DogodekInZalogaVIstiTransakciji()
    {
        var z = baza.DodajZalogo(kruh.Id, 2, Enota.kos);
        await Kontroler().Porabi(z.Id, new PorabaVnos { Kolicina = 1 }, 2); // Bor iz istega gospodinjstva

        using var db = baza.Nova();
        var dogodek = await db.DogodkiZaloge.Include(d => d.Uporabnik).SingleAsync();
        Assert.AreEqual("Bor", dogodek.Uporabnik.Ime);
        Assert.AreEqual(1m, db.ZalogeShrambe.Single().Kolicina);
    }
}
