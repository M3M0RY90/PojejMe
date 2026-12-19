using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Uporabniki;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.3 gospodinjstvo in povabilo s kodo, UZ-1.4 vloge (lastnik in član)
// testni podatki: gospodinjstvo 1 (Ana je lastnica, Bor član), gospodinjstvo 2 (Cene je lastnik)
[TestClass]
public class GospodinjstvoControllerTests
{
    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private GospodinjstvoController Kontroler(int sub) => TestnaBaza.Z(new GospodinjstvoController(baza.Nova()), sub);

    private static readonly DateTime Jutri = DateTime.UtcNow.AddDays(1);

    // ---------- UZ-1.3 branje ----------

    [TestMethod]
    public async Task Test_Pridobi_VrneGospodinjstvoInClane()
    {
        var r = Vrednost(await Kontroler(1).Pridobi());

        Assert.AreEqual("Testno gospodinjstvo A", r.Ime);
        Assert.AreEqual(2, r.Clani.Count);
        Assert.IsNull(r.Koda);
        Assert.IsNull(r.KodaVeljavnaDo);
    }

    [TestMethod]
    public async Task Test_Pridobi_PokazeSamoVeljavnoKodo()
    {
        baza.NastaviKodo(1, "ABCD2345", Jutri);
        Assert.AreEqual("ABCD2345", Vrednost(await Kontroler(1).Pridobi()).Koda);

        baza.NastaviKodo(1, "ABCD2345", DateTime.UtcNow.AddDays(-1));
        var potekla = Vrednost(await Kontroler(1).Pridobi());
        Assert.IsNull(potekla.Koda);
        Assert.IsNull(potekla.KodaVeljavnaDo);
    }

    [TestMethod]
    public async Task Test_Pridobi_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Pridobi()));
    }

    // ---------- UZ-1.3 ustvarjanje ----------

    [TestMethod]
    public async Task Test_Ustvari_PremakneUporabnikaVNovoGospodinjstvo()
    {
        var odgovor = await Kontroler(3).Ustvari(new GospodinjstvoVnos { Ime = "  Nova hiša  " });

        Assert.AreEqual(201, Status(odgovor));
        var r = Vrednost(odgovor);
        Assert.AreEqual("Nova hiša", r.Ime);
        Assert.AreEqual(1, r.Clani.Count);
        Assert.IsTrue(r.Clani[0].JeLastnik);
        Assert.IsTrue(Regex.IsMatch(r.Koda!, "^[A-Z2-9]{8}$"));

        // staro gospodinjstvo je bilo prazno in brez zalog, zato je izginilo
        using var db = baza.Nova();
        Assert.IsFalse(db.Gospodinjstva.Any(g => g.Id == 2));
        Assert.AreEqual(r.Id, baza.Preberi(3).GospodinjstvoId);
    }

    [TestMethod]
    public async Task Test_Ustvari_LastnikSClaniNeMoreOditi409()
    {
        // Ana je lastnica gospodinjstva, v katerem je tudi Bor
        Assert.AreEqual(409, Status(await Kontroler(1).Ustvari(new GospodinjstvoVnos { Ime = "Druga hiša" })));
        Assert.AreEqual(1, baza.Preberi(1).GospodinjstvoId);
    }

    [TestMethod]
    public async Task Test_Ustvari_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Ustvari(new GospodinjstvoVnos { Ime = "X" })));
    }

    // ---------- UZ-1.3 / 1.4 koda za povabilo ----------

    [TestMethod]
    public async Task Test_NovaKodaZaPovabilo_LastnikDobiKodo()
    {
        var r = Vrednost(await Kontroler(1).NovaKodaZaPovabilo());

        Assert.IsTrue(Regex.IsMatch(r.Koda!, "^[A-Z2-9]{8}$"));
        Assert.IsTrue(r.KodaVeljavnaDo > DateTime.UtcNow);
    }

    [TestMethod]
    public async Task Test_NovaKodaZaPovabilo_NovaKodaNadomestiStaro()
    {
        var prva = Vrednost(await Kontroler(1).NovaKodaZaPovabilo()).Koda;
        var druga = Vrednost(await Kontroler(1).NovaKodaZaPovabilo()).Koda;

        Assert.AreNotEqual(prva, druga);
        using var db = baza.Nova();
        Assert.AreEqual(druga, db.Gospodinjstva.Find(1)!.Koda);
    }

    [TestMethod]
    public async Task Test_NovaKodaZaPovabilo_ClanNiLastnik403()
    {
        Assert.AreEqual(403, Status(await Kontroler(2).NovaKodaZaPovabilo()));
    }

    [TestMethod]
    public async Task Test_NovaKodaZaPovabilo_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).NovaKodaZaPovabilo()));
    }

    // ---------- UZ-1.3 pridružitev ----------

    [TestMethod]
    public async Task Test_Pridruzi_VeljavnaKodaPremakneUporabnika()
    {
        baza.NastaviKodo(1, "ABCD2345", Jutri);

        // koda se primerja brez presledkov in z velikimi črkami
        var odgovor = await Kontroler(3).Pridruzi(new PridruzitevVnos { Koda = " abcd2345 " });

        Assert.AreEqual(200, Status(odgovor));
        Assert.AreEqual(3, Vrednost(odgovor).Clani.Count);
        var cene = baza.Preberi(3);
        Assert.AreEqual(1, cene.GospodinjstvoId);
        Assert.IsFalse(cene.JeLastnik);

        using var db = baza.Nova();
        Assert.IsFalse(db.Gospodinjstva.Any(g => g.Id == 2));
    }

    [TestMethod]
    public async Task Test_Pridruzi_NeznanaKoda404()
    {
        Assert.AreEqual(404, Status(await Kontroler(3).Pridruzi(new PridruzitevVnos { Koda = "NEOBSTAJ" })));
    }

    [TestMethod]
    public async Task Test_Pridruzi_PoteklaKoda410()
    {
        baza.NastaviKodo(2, "ABCD2345", DateTime.UtcNow.AddMinutes(-1));
        Assert.AreEqual(410, Status(await Kontroler(2).Pridruzi(new PridruzitevVnos { Koda = "ABCD2345" })));
    }

    [TestMethod]
    public async Task Test_Pridruzi_KodaBrezRokaVeljavnosti410()
    {
        baza.NastaviKodo(2, "ABCD2345", null);
        Assert.AreEqual(410, Status(await Kontroler(2).Pridruzi(new PridruzitevVnos { Koda = "ABCD2345" })));
    }

    [TestMethod]
    public async Task Test_Pridruzi_ZeClanGospodinjstva409()
    {
        baza.NastaviKodo(1, "ABCD2345", Jutri);
        Assert.AreEqual(409, Status(await Kontroler(2).Pridruzi(new PridruzitevVnos { Koda = "ABCD2345" })));
    }

    [TestMethod]
    public async Task Test_Pridruzi_LastnikSClaniNeMoreOditi409()
    {
        baza.NastaviKodo(2, "ABCD2345", Jutri);
        Assert.AreEqual(409, Status(await Kontroler(1).Pridruzi(new PridruzitevVnos { Koda = "ABCD2345" })));
        Assert.AreEqual(1, baza.Preberi(1).GospodinjstvoId);
    }

    [TestMethod]
    public async Task Test_Pridruzi_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Pridruzi(new PridruzitevVnos { Koda = "ABCD2345" })));
    }

    // ---------- UZ-1.4 člani in vloge ----------

    [TestMethod]
    public async Task Test_Clani_VrneClaneGospodinjstvaPoId()
    {
        var clani = Vrednost(await Kontroler(2).Clani());

        Assert.AreEqual(2, clani.Count);
        Assert.AreEqual("Ana", clani[0].Ime);
        Assert.IsTrue(clani[0].JeLastnik);
        Assert.AreEqual("Bor", clani[1].Ime);
        Assert.IsFalse(clani[1].JeLastnik);
    }

    [TestMethod]
    public async Task Test_Clani_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Clani()));
    }

    [TestMethod]
    public async Task Test_OdstraniClana_LastnikOdstraniClanaIngaPremakneVNovoGospodinjstvo()
    {
        Assert.AreEqual(204, Status(await Kontroler(1).OdstraniClana(2)));

        var bor = baza.Preberi(2);
        Assert.AreNotEqual(1, bor.GospodinjstvoId);
        Assert.IsTrue(bor.JeLastnik);
        using var db = baza.Nova();
        Assert.AreEqual("Gospodinjstvo Bor", db.Gospodinjstva.Find(bor.GospodinjstvoId)!.Ime);
    }

    [TestMethod]
    public async Task Test_OdstraniClana_ClanNiLastnik403()
    {
        Assert.AreEqual(403, Status(await Kontroler(2).OdstraniClana(1)));
    }

    [TestMethod]
    public async Task Test_OdstraniClana_SebeNeMoreOdstraniti409()
    {
        Assert.AreEqual(409, Status(await Kontroler(1).OdstraniClana(1)));
    }

    [TestMethod]
    public async Task Test_OdstraniClana_ClanDrugegaGospodinjstva404()
    {
        // Cene je član drugega gospodinjstva: za lastnico ne obstaja
        Assert.AreEqual(404, Status(await Kontroler(1).OdstraniClana(3)));
        Assert.AreEqual(2, baza.Preberi(3).GospodinjstvoId);
    }

    [TestMethod]
    public async Task Test_OdstraniClana_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).OdstraniClana(2)));
    }

    [TestMethod]
    public async Task Test_PrenesiLastnistvo_VlogiSeZamenjata()
    {
        Assert.AreEqual(204, Status(await Kontroler(1).PrenesiLastnistvo(new PrenosVnos { UporabnikId = 2 })));

        Assert.IsFalse(baza.Preberi(1).JeLastnik);
        Assert.IsTrue(baza.Preberi(2).JeLastnik);
    }

    [TestMethod]
    public async Task Test_PrenesiLastnistvo_ClanNiLastnik403()
    {
        Assert.AreEqual(403, Status(await Kontroler(2).PrenesiLastnistvo(new PrenosVnos { UporabnikId = 1 })));
    }

    [TestMethod]
    public async Task Test_PrenesiLastnistvo_NaSebe409()
    {
        Assert.AreEqual(409, Status(await Kontroler(1).PrenesiLastnistvo(new PrenosVnos { UporabnikId = 1 })));
    }

    [TestMethod]
    public async Task Test_PrenesiLastnistvo_NaClanaDrugegaGospodinjstva404()
    {
        Assert.AreEqual(404, Status(await Kontroler(1).PrenesiLastnistvo(new PrenosVnos { UporabnikId = 3 })));
        Assert.IsTrue(baza.Preberi(1).JeLastnik);
    }

    [TestMethod]
    public async Task Test_PrenesiLastnistvo_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).PrenesiLastnistvo(new PrenosVnos { UporabnikId = 2 })));
    }

    // ---------- zapustitev gospodinjstva ----------

    [TestMethod]
    public async Task Test_Zapusti_ClanDobiNovoOsebnoGospodinjstvo()
    {
        var odgovor = await Kontroler(2).Zapusti();

        Assert.AreEqual(201, Status(odgovor));
        var r = Vrednost(odgovor);
        Assert.AreEqual("Gospodinjstvo Bor", r.Ime);
        Assert.IsTrue(r.Clani.Single().JeLastnik);

        // staro gospodinjstvo ima še Ano, zato ostane
        using var db = baza.Nova();
        Assert.IsTrue(db.Gospodinjstva.Any(g => g.Id == 1));
    }

    [TestMethod]
    public async Task Test_Zapusti_LastnikSClaniNeMoreOditi409()
    {
        Assert.AreEqual(409, Status(await Kontroler(1).Zapusti()));
    }

    [TestMethod]
    public async Task Test_Zapusti_GospodinjstvoZZalogoSeNeIzbrise()
    {
        var zivilo = baza.DodajZivilo("Moka", 3);
        baza.DodajZalogo(zivilo.Id, 1, Enota.kg, gospodinjstvoId: 2, dodalId: 3);

        // Cene je sam v gospodinjstvu 2, ki pa ima zalogo: zapusti ga, a podatki ostanejo
        Assert.AreEqual(201, Status(await Kontroler(3).Zapusti()));

        using var db = baza.Nova();
        Assert.IsTrue(db.Gospodinjstva.Any(g => g.Id == 2));
        Assert.AreEqual(1, db.ZalogeShrambe.Count(z => z.GospodinjstvoId == 2));
    }

    [TestMethod]
    public async Task Test_Zapusti_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Zapusti()));
    }
}
