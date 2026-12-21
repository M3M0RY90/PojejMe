using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Obvestila;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Obvestila;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.9 obvestila o izteku roka: storitev (skupna logika), kontroler in opravilo v ozadju
// testni podatki: Ana (1) in Bor (2) imata skupno shrambo (gospodinjstvo 1), Cene (3) ima gospodinjstvo 2;
// vsak uporabnik ima privzeto obvestila 3 dni vnaprej in brez e-pošte
[TestClass]
public class ObvestilaTests
{
    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private static ObvestilaStoritev Storitev(PojejMeDbContext db, LazniEposta eposta) =>
        new(db, eposta, NullLogger<ObvestilaStoritev>.Instance);

    private (ObvestilaController Kontroler, LazniEposta Eposta) Kontroler(int sub)
    {
        var db = baza.Nova();
        var eposta = new LazniEposta();
        var kontroler = TestnaBaza.Z(new ObvestilaController(db, Storitev(db, eposta)), sub);
        return (kontroler, eposta);
    }

    // zaloga v gospodinjstvu 1 z rokom čez podano število dni (negativno = že poteklo)
    private ZalogaShrambe Zaloga(string ime, int? dniDoRoka, int gospodinjstvoId = 1)
    {
        var zivilo = baza.DodajZivilo(ime, 5);
        DateOnly? rok = dniDoRoka is null ? null : Pomozno.Danes().AddDays(dniDoRoka.Value);
        return baza.DodajZalogo(zivilo.Id, 1, Enota.kg, gospodinjstvoId, dodalId: 1, rok: rok);
    }

    private void VklopiEposto(int uporabnikId, string email) =>
        baza.Spremeni(uporabnikId, u => { u.Email = email; u.ObvestilaEPosta = true; });

    // ---------- storitev: ustvarjanje obvestil ----------

    [TestMethod]
    public async Task Test_UstvariManjkajoca_UstvariObvestilaSamoZaZalogeVMeji()
    {
        Zaloga("Jogurt", 1);      // v mejah (3 dni)
        Zaloga("Meso", -1);       // že poteklo, tudi to je treba porabiti
        Zaloga("Riž", 10);        // predaleč
        Zaloga("Sol", null);      // brez roka
        Zaloga("Cenetovo", 1, gospodinjstvoId: 2); // tuje gospodinjstvo

        using var db = baza.Nova();
        var ana = db.Uporabniki.Find(1)!;

        var nova = await Storitev(db, new LazniEposta()).UstvariManjkajoca(ana);

        Assert.AreEqual(2, nova.Count);
        CollectionAssert.AreEquivalent(new[] { "Jogurt", "Meso" }, nova.Select(o => o.Zivilo).ToArray());
        Assert.AreEqual(2, db.Obvestila.Count(o => o.UporabnikId == 1));
        Assert.IsTrue(nova.All(o => !o.Prebrano && !o.EpostaPoslana));
    }

    [TestMethod]
    public async Task Test_UstvariManjkajoca_BesediloGledeNaStDni()
    {
        Zaloga("Meso", -1);
        Zaloga("Mleko", 0);
        Zaloga("Jogurt", 1);
        Zaloga("Sir", 2);

        using var db = baza.Nova();
        var nova = await Storitev(db, new LazniEposta()).UstvariManjkajoca(db.Uporabniki.Find(1)!);

        string Sporocilo(string zivilo) => nova.Single(o => o.Zivilo == zivilo).Sporocilo;
        StringAssert.Contains(Sporocilo("Meso"), "rok uporabnosti je potekel");
        StringAssert.Contains(Sporocilo("Mleko"), "poteče danes");
        StringAssert.Contains(Sporocilo("Jogurt"), "poteče jutri");
        StringAssert.Contains(Sporocilo("Sir"), "poteče čez 2 dni");
    }

    [TestMethod]
    public async Task Test_UstvariManjkajoca_ObvestilaSeNePodvajajo()
    {
        Zaloga("Jogurt", 1);

        using var db = baza.Nova();
        var storitev = Storitev(db, new LazniEposta());
        var ana = db.Uporabniki.Find(1)!;

        Assert.AreEqual(1, (await storitev.UstvariManjkajoca(ana)).Count);
        Assert.AreEqual(0, (await storitev.UstvariManjkajoca(ana)).Count);
        Assert.AreEqual(1, db.Obvestila.Count());
    }

    [TestMethod]
    public async Task Test_UstvariManjkajoca_BrezZalogNiObvestil()
    {
        using var db = baza.Nova();

        var nova = await Storitev(db, new LazniEposta()).UstvariManjkajoca(db.Uporabniki.Find(1)!);

        Assert.AreEqual(0, nova.Count);
    }

    [TestMethod]
    public async Task Test_UstvariManjkajoca_UposhtevaNastavitevDniVnaprej()
    {
        Zaloga("Riž", 10);
        baza.Spremeni(1, u => u.ObvestilaDniVnaprej = 10);

        using var db = baza.Nova();
        var nova = await Storitev(db, new LazniEposta()).UstvariManjkajoca(db.Uporabniki.Find(1)!);

        Assert.AreEqual(1, nova.Count);
    }

    [TestMethod]
    public async Task Test_UstvariManjkajoca_VsakClanDobiSvojeObvestilo()
    {
        Zaloga("Jogurt", 1);

        using var db = baza.Nova();
        var storitev = Storitev(db, new LazniEposta());
        await storitev.UstvariManjkajoca(db.Uporabniki.Find(1)!);
        await storitev.UstvariManjkajoca(db.Uporabniki.Find(2)!);

        Assert.AreEqual(1, db.Obvestila.Count(o => o.UporabnikId == 1));
        Assert.AreEqual(1, db.Obvestila.Count(o => o.UporabnikId == 2));
    }

    // ---------- storitev: e-pošta ----------

    [TestMethod]
    public async Task Test_PosljiPovzetek_PoslePovzetekInOznaciObvestilaKotPoslana()
    {
        Zaloga("Jogurt", 1);
        VklopiEposto(1, "ana@primer.si");
        var eposta = new LazniEposta();

        using var db = baza.Nova();
        var storitev = Storitev(db, eposta);
        var ana = db.Uporabniki.Find(1)!;
        await storitev.UstvariManjkajoca(ana);

        Assert.AreEqual(1, await storitev.PosljiPovzetek(ana));

        Assert.AreEqual(1, eposta.Poslano.Count);
        Assert.AreEqual("ana@primer.si", eposta.Poslano[0].Naslov);
        Assert.AreEqual("Pojej.me: eno živilo kmalu poteče", eposta.Poslano[0].Zadeva);
        StringAssert.Contains(eposta.Poslano[0].Besedilo, "Jogurt");
        Assert.IsTrue(db.Obvestila.All(o => o.EpostaPoslana));

        // drugič ni ničesar za poslati
        Assert.AreEqual(0, await storitev.PosljiPovzetek(ana));
        Assert.AreEqual(1, eposta.Poslano.Count);
    }

    [TestMethod]
    public async Task Test_PosljiPovzetek_VecObvestilVEnemSporocilu()
    {
        Zaloga("Jogurt", 1);
        Zaloga("Meso", -1);
        VklopiEposto(1, "ana@primer.si");
        var eposta = new LazniEposta();

        using var db = baza.Nova();
        var storitev = Storitev(db, eposta);
        var ana = db.Uporabniki.Find(1)!;
        await storitev.UstvariManjkajoca(ana);

        Assert.AreEqual(2, await storitev.PosljiPovzetek(ana));
        Assert.AreEqual(1, eposta.Poslano.Count);
        Assert.AreEqual("Pojej.me: 2 živil kmalu poteče", eposta.Poslano[0].Zadeva);
    }

    [TestMethod]
    public async Task Test_PosljiPovzetek_IzklopljenaEpostaNicNePosle()
    {
        Zaloga("Jogurt", 1);
        var eposta = new LazniEposta();

        using var db = baza.Nova();
        var storitev = Storitev(db, eposta);
        var ana = db.Uporabniki.Find(1)!;
        ana.Email = "ana@primer.si"; // e-pošta je izklopljena (privzeto)
        await storitev.UstvariManjkajoca(ana);

        Assert.AreEqual(0, await storitev.PosljiPovzetek(ana));
        Assert.AreEqual(0, eposta.Poslano.Count);
    }

    [TestMethod]
    public async Task Test_PosljiPovzetek_RacunBrezEposteNicNePosle()
    {
        Zaloga("Jogurt", 1);
        baza.Spremeni(1, u => u.ObvestilaEPosta = true); // Ana nima e-naslova
        var eposta = new LazniEposta();

        using var db = baza.Nova();
        var storitev = Storitev(db, eposta);
        var ana = db.Uporabniki.Find(1)!;
        await storitev.UstvariManjkajoca(ana);

        Assert.AreEqual(0, await storitev.PosljiPovzetek(ana));
    }

    [TestMethod]
    public async Task Test_PosljiPovzetek_BrezObvestilNicNePosle()
    {
        VklopiEposto(1, "ana@primer.si");
        var eposta = new LazniEposta();

        using var db = baza.Nova();

        Assert.AreEqual(0, await Storitev(db, eposta).PosljiPovzetek(db.Uporabniki.Find(1)!));
        Assert.AreEqual(0, eposta.Poslano.Count);
    }

    [TestMethod]
    public async Task Test_PosljiPovzetek_PreberanaObvestilaNeGredoVPovzetek()
    {
        Zaloga("Jogurt", 1);
        VklopiEposto(1, "ana@primer.si");
        var eposta = new LazniEposta();

        using var db = baza.Nova();
        var storitev = Storitev(db, eposta);
        var ana = db.Uporabniki.Find(1)!;
        await storitev.UstvariManjkajoca(ana);
        foreach (var o in db.Obvestila.ToList()) o.Prebrano = true;
        db.SaveChanges();

        Assert.AreEqual(0, await storitev.PosljiPovzetek(ana));
    }

    [TestMethod]
    public async Task Test_PosljiPovzetek_ZavrnjenoPosiljanjeNeOznaciObvestilKotPoslanih()
    {
        Zaloga("Jogurt", 1);
        VklopiEposto(1, "ana@primer.si");
        var eposta = new LazniEposta { Uspeh = false };

        using var db = baza.Nova();
        var storitev = Storitev(db, eposta);
        var ana = db.Uporabniki.Find(1)!;
        await storitev.UstvariManjkajoca(ana);

        Assert.AreEqual(0, await storitev.PosljiPovzetek(ana));
        Assert.IsTrue(db.Obvestila.All(o => !o.EpostaPoslana));
    }

    // ---------- storitev: opravilo za vse uporabnike ----------

    [TestMethod]
    public async Task Test_PozeniZaVse_PreskociBlokiraneUporabnike()
    {
        Zaloga("Jogurt", 1);
        VklopiEposto(1, "ana@primer.si");
        baza.Spremeni(2, u => u.Blokiran = true);
        var eposta = new LazniEposta();

        using var db = baza.Nova();
        await Storitev(db, eposta).PozeniZaVse();

        Assert.AreEqual(1, db.Obvestila.Count(o => o.UporabnikId == 1));
        Assert.AreEqual(0, db.Obvestila.Count(o => o.UporabnikId == 2));
        Assert.AreEqual(1, eposta.Poslano.Count);
    }

    // ---------- kontroler: seznam ----------

    [TestMethod]
    public async Task Test_Seznam_UstvariManjkajocaInVrneNeprebranaPrva()
    {
        Zaloga("Sir", 2);
        Zaloga("Jogurt", 1);
        var (k, _) = Kontroler(1);

        var seznam = Vrednost(await k.Seznam());

        Assert.AreEqual(2, seznam.Count);
        Assert.AreEqual("Jogurt", seznam[0].Zivilo);   // krajši rok je prej
        Assert.AreEqual("Sir", seznam[1].Zivilo);
        Assert.IsTrue(seznam.All(o => !o.Prebrano));
    }

    [TestMethod]
    public async Task Test_Seznam_SamoNeprebrana()
    {
        Zaloga("Sir", 2);
        Zaloga("Jogurt", 1);
        var (k, _) = Kontroler(1);
        var prvi = Vrednost(await k.Seznam())[0];
        await Kontroler(1).Kontroler.OznaciKotPrebrano(prvi.Id);

        var vsa = Vrednost(await Kontroler(1).Kontroler.Seznam());
        var neprebrana = Vrednost(await Kontroler(1).Kontroler.Seznam(neprebrana: true));

        Assert.AreEqual(2, vsa.Count);
        Assert.IsTrue(vsa[1].Prebrano);                 // prebrano gre na konec seznama
        Assert.AreEqual(1, neprebrana.Count);
        Assert.AreEqual("Sir", neprebrana[0].Zivilo);
    }

    [TestMethod]
    public async Task Test_Seznam_NeznanUporabnik401()
    {
        var (k, _) = Kontroler(999);

        Assert.AreEqual(401, Status(await k.Seznam()));
    }

    // ---------- kontroler: oznaka prebranega ----------

    [TestMethod]
    public async Task Test_OznaciKotPrebrano_OznaciLastnoObvestilo()
    {
        Zaloga("Jogurt", 1);
        var obvestilo = Vrednost(await Kontroler(1).Kontroler.Seznam()).Single();

        Assert.AreEqual(204, Status(await Kontroler(1).Kontroler.OznaciKotPrebrano(obvestilo.Id)));

        using var db = baza.Nova();
        Assert.IsTrue(db.Obvestila.Single().Prebrano);
    }

    [TestMethod]
    public async Task Test_OznaciKotPrebrano_TujeObvestiloNiVidno404()
    {
        Zaloga("Jogurt", 1);
        var anino = Vrednost(await Kontroler(1).Kontroler.Seznam()).Single();

        Assert.AreEqual(404, Status(await Kontroler(2).Kontroler.OznaciKotPrebrano(anino.Id)));

        using var db = baza.Nova();
        Assert.IsFalse(db.Obvestila.Single().Prebrano);
    }

    [TestMethod]
    public async Task Test_OznaciKotPrebrano_NeobstojeceObvestilo404()
    {
        Assert.AreEqual(404, Status(await Kontroler(1).Kontroler.OznaciKotPrebrano(999)));
    }

    // ---------- kontroler: nastavitve ----------

    [TestMethod]
    public async Task Test_Nastavitve_PrivzeteVrednosti()
    {
        var r = Vrednost(await Kontroler(1).Kontroler.Nastavitve());

        Assert.AreEqual(3, r.DniVnaprej);
        Assert.IsFalse(r.EPosta);
    }

    [TestMethod]
    public async Task Test_Nastavitve_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Kontroler.Nastavitve()));
    }

    [TestMethod]
    public async Task Test_NastaviNastavitve_ShraniNovoVrednost()
    {
        var odgovor = await Kontroler(1).Kontroler.NastaviNastavitve(new NastavitveVnos { DniVnaprej = 7, EPosta = true });

        Assert.AreEqual(200, Status(odgovor));
        Assert.AreEqual(7, Vrednost(odgovor).DniVnaprej);
        var ana = baza.Preberi(1);
        Assert.AreEqual(7, ana.ObvestilaDniVnaprej);
        Assert.IsTrue(ana.ObvestilaEPosta);
    }

    [TestMethod]
    public async Task Test_NastaviNastavitve_NeznanUporabnik401()
    {
        var odgovor = await Kontroler(999).Kontroler.NastaviNastavitve(new NastavitveVnos { DniVnaprej = 7 });

        Assert.AreEqual(401, Status(odgovor));
    }

    // ---------- kontroler: ročni sprožilec e-pošte ----------

    [TestMethod]
    public async Task Test_PosljiZdaj_UstvariObvestilaInPosljePovzetek()
    {
        Zaloga("Jogurt", 1);
        VklopiEposto(1, "ana@primer.si");
        var (k, eposta) = Kontroler(1);

        Assert.AreEqual(204, Status(await k.PosljiZdaj()));

        Assert.AreEqual(1, eposta.Poslano.Count);
        using var db = baza.Nova();
        Assert.AreEqual(1, db.Obvestila.Count());
    }

    [TestMethod]
    public async Task Test_PosljiZdaj_IzklopljenaEpostaNicNePosle()
    {
        Zaloga("Jogurt", 1);
        var (k, eposta) = Kontroler(1);

        Assert.AreEqual(204, Status(await k.PosljiZdaj()));
        Assert.AreEqual(0, eposta.Poslano.Count);
    }

    [TestMethod]
    public async Task Test_PosljiZdaj_NeznanUporabnik401()
    {
        var (k, _) = Kontroler(999);

        Assert.AreEqual(401, Status(await k.PosljiZdaj()));
    }

    // ---------- opravilo v ozadju ----------

    [TestMethod]
    public async Task Test_ObvestilaOpravilo_StartInStopBrezNapake()
    {
        var scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        var opravilo = new ObvestilaOpravilo(scopes, NullLogger<ObvestilaOpravilo>.Instance);

        await opravilo.StartAsync(CancellationToken.None);
        await opravilo.StopAsync(CancellationToken.None);
    }
}
