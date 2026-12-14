using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;
using static PojejMe.Tests.Podatki;

namespace PojejMe.Tests;

// sklop 4: logika, ki ne potrebuje baze (jedilnik, stroški, cene, nadomestki, sezona, dosežki, izvoz)
[TestClass]
public class Sklop4Tests
{
    private static readonly DateOnly Danes = new(2026, 11, 29); // nedelja

    private static readonly Zivilo Moka = NovoZivilo(1, "Moka");
    private static readonly Zivilo Mleko = NovoZivilo(2, "Mleko");
    private static readonly Zivilo Jajce = NovoZivilo(3, "Jajce");

    // ---------- UZ-4.1 Tedenski jedilnik ----------

    [TestMethod]
    public void Jedilnik_TedenSeZacneSPonedeljkom()
    {
        Assert.AreEqual(new DateOnly(2026, 11, 23), Jedilnik.ZacetekTedna(Danes));               // nedelja
        Assert.AreEqual(new DateOnly(2026, 11, 30), Jedilnik.ZacetekTedna(new(2026, 11, 30)));   // ponedeljek
        Assert.AreEqual(new DateOnly(2026, 11, 30), Jedilnik.ZacetekTedna(new(2026, 12, 3)));    // četrtek
        Assert.AreEqual("nedelja", Jedilnik.ImeDneva(Danes));
    }

    [TestMethod]
    public void Jedilnik_ZdruziSesteje_EnakeSestavine_InSkalira()
    {
        var palacinke = NovRecept(1, "Palačinke", 2, (Moka, 200, Enota.g), (Mleko, 400, Enota.ml));
        var kruh = NovRecept(2, "Kruh", 1, (Moka, 500, Enota.g));

        var zdruzen = Jedilnik.Zdruzi("termin", [(palacinke, 4), (kruh, 1)]);

        // palačinke za 4 osebe: 400 g moke + 500 g za kruh
        Assert.AreEqual(900m, zdruzen.Sestavine.Single(s => s.ZiviloId == Moka.Id).Kolicina);
        Assert.AreEqual(800m, zdruzen.Sestavine.Single(s => s.ZiviloId == Mleko.Id).Kolicina);
    }

    // ---------- UZ-4.4 Delitev stroškov ----------

    private static Nakup NovNakup(int placnikId, decimal cena, bool skupen = true) =>
        new() { PlacnikId = placnikId, Cena = cena, Skupen = skupen, Placnik = new Uporabnik { Id = placnikId, Ime = $"U{placnikId}" } };

    [TestMethod]
    public void DelitevStroskov_EnakomernoInPoravnava()
    {
        var clani = new List<DelitevStroskov.Clan> { new(1, "Ana"), new(2, "Bor"), new(3, "Cene") };
        var nakupi = new List<Nakup> { NovNakup(1, 30), NovNakup(2, 15), NovNakup(3, 5, skupen: false) };

        var (poClanih, poravnave) = DelitevStroskov.Razdeli(nakupi, clani);

        // skupno 45 EUR -> 15 EUR na člana; osebni nakup Ceneta se ne deli
        Assert.AreEqual(15m, poClanih.Single(c => c.UporabnikId == 1).DelezSkupnih);
        Assert.AreEqual(15m, poClanih.Single(c => c.UporabnikId == 1).Saldo);
        Assert.AreEqual(0m, poClanih.Single(c => c.UporabnikId == 2).Saldo);
        Assert.AreEqual(-15m, poClanih.Single(c => c.UporabnikId == 3).Saldo);
        Assert.AreEqual(5m, poClanih.Single(c => c.UporabnikId == 3).OsebniStroski);

        Assert.AreEqual(1, poravnave.Count);
        Assert.AreEqual(3, poravnave[0].OdId);
        Assert.AreEqual(1, poravnave[0].KomuId);
        Assert.AreEqual(15m, poravnave[0].Znesek);
    }

    [TestMethod]
    public void DelitevStroskov_CentiSeVednoUjemajo()
    {
        var delezi = DelitevStroskov.RazdeliEnakomerno(10m, [1, 2, 3]);

        Assert.AreEqual(10m, delezi.Values.Sum());
        Assert.AreEqual(3.34m, delezi[1]);
        Assert.AreEqual(3.33m, delezi[3]);
    }

    // ---------- UZ-4.5 Cene ----------

    [TestMethod]
    public void Cene_NakupiImajoPrednostPredOkvirnoCeno_ShrambaZmanjsaNakup()
    {
        var moka = NovoZivilo(10, "Moka");
        moka.CenaNaKg = 5m; // okvirna cena se ne uporabi, ker obstaja nakup
        var jajce = NovoZivilo(11, "Jajce");
        jajce.CenaNaKos = 0.30m;
        var nakupi = new List<Nakup>
        {
            new() { ZiviloId = 10, Kolicina = 1, Enota = Enota.kg, Cena = 1.20m, Datum = Danes }
        };

        var cene = Cene.Oceni([moka, jajce], nakupi);
        var recept = NovRecept(1, "Palačinke", 2, (moka, 500, Enota.g), (jajce, 4, Enota.kos));
        var zaloge = new List<ZalogaShrambe> { NovaZaloga(1, jajce, 6, Enota.kos) };

        var ocena = Cene.OceniRecept(recept, 2, cene, zaloge);

        Assert.AreEqual(1.80m, ocena.Skupaj);   // 0,60 moka + 1,20 jajca
        Assert.AreEqual(0.60m, ocena.ZaNakup);  // jajca so doma
        Assert.AreEqual(0.90m, ocena.NaPorcijo);
        Assert.AreEqual("nakupi gospodinjstva", ocena.Sestavine[0].Vir);
    }

    [TestMethod]
    public void Cene_BrezPodatka_NiOcene()
    {
        var recept = NovRecept(1, "Kruh", 1, (Moka, 500, Enota.g));
        var ocena = Cene.OceniRecept(recept, 1, Cene.Oceni([Moka], []), []);

        Assert.IsNull(ocena.Skupaj);
        Assert.IsNull(ocena.ZaNakup);
        CollectionAssert.AreEqual(new[] { "Moka" }, ocena.BrezCene);
    }

    // ---------- UZ-4.6 Nadomestki ----------

    [TestMethod]
    public void Nadomestki_AlergenInManjkajoce_BrezNadomestkovZAlergeni()
    {
        var mlecniAlergen = new Alergen { Id = 7, Ime = "Mleko" };
        var mleko = NovoZivilo(20, "Mleko");
        mleko.SkupinaId = 5; // mlečni izdelki (jajca so v drugi skupini, zato niso predlog iz shrambe)
        mleko.Alergeni.Add(mlecniAlergen);
        var ovseni = NovoZivilo(21, "Ovseni napitek");
        var smetana = NovoZivilo(22, "Smetana");
        smetana.Alergeni.Add(mlecniAlergen);

        var pari = new List<NadomestekZivila>
        {
            new() { ZiviloId = 20, NadomestekId = 21, Nadomestek = ovseni, Razmerje = 1 },
            new() { ZiviloId = 20, NadomestekId = 22, Nadomestek = smetana, Razmerje = 0.5m }
        };
        var recept = NovRecept(1, "Palačinke", 2, (mleko, 500, Enota.ml), (Jajce, 2, Enota.kos));
        var zaloge = new List<ZalogaShrambe> { NovaZaloga(1, mleko, 1, Enota.l), NovaZaloga(2, Jajce, 6, Enota.kos) };

        var predlogi = NadomestkiSestavin.Predlagaj(recept, [7], pari, zaloge, vse: false);

        // jajca so doma in brez alergena -> brez predlogov; mleko ima alergen
        Assert.AreEqual(1, predlogi.Count);
        Assert.AreEqual("vsebuje alergen: Mleko", predlogi[0].Razlogi.Single());
        Assert.AreEqual("Ovseni napitek", predlogi[0].Predlogi.Single().Zivilo);
    }

    // ---------- UZ-4.7 Sezona ----------

    [TestMethod]
    public void Sezona_VpisanaSezonaInKoledar()
    {
        var bucke = new Zivilo { Id = 1, Ime = "Bučke", SkupinaId = Sezona.SkupinaZelenjava, SezonaOd = 6, SezonaDo = 9 };
        var jabolka = new Zivilo { Id = 2, Ime = "Jabolka zlati delišes", SkupinaId = Sezona.SkupinaSadje };
        var pesto = new Zivilo { Id = 3, Ime = "Pesto", SkupinaId = 13 };

        Assert.AreEqual(Sezona.VirZivilo, Sezona.VSezoni(bucke, 7));
        Assert.IsNull(Sezona.VSezoni(bucke, 11));
        Assert.AreEqual(Sezona.VirKoledar, Sezona.VSezoni(jabolka, 1)); // sezona čez novo leto
        Assert.IsNull(Sezona.VSezoni(jabolka, 6));
        Assert.IsNull(Sezona.VSezoni(pesto, 7)); // koledar velja samo za sadje in zelenjavo
        Assert.IsTrue(Sezona.VRazponu(1, 11, 2));
        Assert.AreEqual("Bučke", Sezona.IzKoledarja("bučke mlade")!.Ime); // daljši koren ima prednost
    }

    // ---------- UZ-4.9 Dosežki ----------

    [TestMethod]
    public void Dosezki_NizBrezZavrzkov()
    {
        var zacetek = Danes.AddDays(-20);

        Assert.AreEqual((21, 21), Dosezki.NizBrezZavrzkov(Danes, zacetek, []));
        // zavržek pred 3 dnevi: trenutni niz 3 dni, najdaljši pa 17 (od začetka do dneva pred zavržkom)
        Assert.AreEqual((3, 17), Dosezki.NizBrezZavrzkov(Danes, zacetek, [Danes.AddDays(-3)]));
        Assert.AreEqual((0, 20), Dosezki.NizBrezZavrzkov(Danes, zacetek, [Danes]));
        Assert.AreEqual((0, 0), Dosezki.NizBrezZavrzkov(Danes, null, []));
    }

    [TestMethod]
    public void Dosezki_TockeNikoliPodNic_ZnackePoCilju()
    {
        var a = new Dosezki.Aktivnost(1, 0, 10, 1, 0, 0, 0, 0, Danes, [Danes]);

        var dosezki = Dosezki.Osebni(1, "Ana", a, Danes);

        Assert.AreEqual(0, dosezki.Tocke); // 10 + 15 - 30 < 0
        Assert.IsTrue(dosezki.Znacke.Single(z => z.Koda == "prvi-recept").Pridobljena);
        Assert.IsTrue(dosezki.Znacke.Single(z => z.Koda == "dobrotnik").Pridobljena);
        Assert.IsFalse(dosezki.Znacke.Single(z => z.Koda == "kuharski-mojster").Pridobljena);
        Assert.AreEqual(1, dosezki.Znacke.Single(z => z.Koda == "kuharski-mojster").Napredek);
    }

    // ---------- UZ-4.10 Izvoz ----------

    private static JedilnikOdgovor TestniJedilnik()
    {
        var od = new DateOnly(2026, 11, 30);
        var dnevi = Enumerable.Range(0, 7).Select(i => new DanJedilnika(od.AddDays(i), Jedilnik.ImeDneva(od.AddDays(i)), [], [])).ToList();
        dnevi[0] = dnevi[0] with
        {
            Obroki = [new ObrokOdgovor(1, od, VrstaObroka.Kosilo, 5, "Golaž, z žganci; in kruhom", 4, null, "Ana")],
            Kuhanje = [new DezurstvoOdgovor(1, od, VrstaObroka.Kosilo, 7, "Čedo", "Ana")]
        };
        return new JedilnikOdgovor(od, od.AddDays(6), 1, dnevi);
    }

    [TestMethod]
    public void Izvoz_Ics_UbezanoBesediloUtcInOpomnikZaKuharja()
    {
        var ics = Encoding.UTF8.GetString(IzvozJedilnika.Ics(TestniJedilnik(), [], 3, 7, new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc)));

        StringAssert.StartsWith(ics, "BEGIN:VCALENDAR\r\n");
        StringAssert.Contains(ics, "SUMMARY:Kosilo: Golaž\\, z žganci\\; in kruhom\r\n");
        StringAssert.Contains(ics, "DTSTART:20261130T120000Z"); // 13:00 po slovenskem (zimskem) času
        StringAssert.Contains(ics, "UID:jedilnik-3-20261130-Kosilo@pojej.me");
        StringAssert.Contains(ics, "BEGIN:VALARM");
        Assert.IsTrue(ics.Split("\r\n").All(v => Encoding.UTF8.GetByteCount(v) <= 75));

        // drug uporabnik ne dobi opomnika
        var drugi = Encoding.UTF8.GetString(IzvozJedilnika.Ics(TestniJedilnik(), [], 3, 8, DateTime.UtcNow));
        Assert.IsFalse(drugi.Contains("BEGIN:VALARM"));
    }

    [TestMethod]
    public void Izvoz_Pdf_VeljavnaStrukturaInSlovenskeCrke()
    {
        var pdf = IzvozJedilnika.Pdf(TestniJedilnik(), "Gospodinjstvo Čžš");
        var besedilo = Encoding.Latin1.GetString(pdf);

        StringAssert.StartsWith(besedilo, "%PDF-1.4");
        StringAssert.Contains(besedilo, "%%EOF");
        StringAssert.Contains(besedilo, "/Differences");
        // Č -> 0x81, ž -> 0x9E, š -> 0x9A v kodiranju pisave
        StringAssert.Contains(besedilo, "Gospodinjstvo \u0081\u009e\u009a");

        // kazalo xref mora kazati na začetke objektov
        var xref = int.Parse(besedilo[(besedilo.LastIndexOf("startxref\n", StringComparison.Ordinal) + 10)..].Split('\n')[0]);
        StringAssert.StartsWith(besedilo[xref..], "xref");
    }
}
