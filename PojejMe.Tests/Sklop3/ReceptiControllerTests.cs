using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Recepti;
using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Shramba;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;
using static PojejMe.Tests.Sklop3.Sklop3Pomozno;

namespace PojejMe.Tests.Sklop3;

// UZ-3.1 do UZ-3.8: kontroler receptov
[TestClass]
public class ReceptiControllerTests
{
    private TestnaBaza baza = null!;
    private string mapa = null!;
    private Zivilo moka = null!, mleko = null!, jajca = null!, kvas = null!, zelenjava = null!;

    [TestInitialize]
    public void Pripravi()
    {
        baza = new TestnaBaza();
        mapa = Path.Combine(Path.GetTempPath(), "pojejme-testi-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(mapa);
        moka = baza.DodajZivilo("Moka", 3, 364);
        mleko = baza.DodajZivilo("Mleko", 5, 64);
        jajca = baza.DodajZivilo("Jajca", 8, 155);
        kvas = baza.DodajZivilo("Kvas", 14, 105);
        zelenjava = baza.DodajZivilo("Zelenjava", 2, 20);
    }

    [TestCleanup]
    public void Pocisti()
    {
        baza.Dispose();
        if (Directory.Exists(mapa)) Directory.Delete(mapa, true);
    }

    // webRoot: "" = mapa/wwwroot, null = brez WebRootPath (uporabi se ContentRootPath/wwwroot)
    private ReceptiController Kontroler(int? sub = 1, string? webRoot = "")
    {
        var koren = webRoot == "" ? Path.Combine(mapa, "wwwroot") : webRoot;
        return TestnaBaza.Z(new ReceptiController(baza.Nova(), new TestnoOkolje(mapa, koren)), sub);
    }

    private async Task<int> Ustvari(ReceptVnos vnos, int sub = 1) => Vrednost(await Kontroler(sub).Dodaj(vnos)).Id;

    private ReceptVnos Palacinke() => Vnos("Palacinke", S(moka.Id, 250, Enota.g), S(mleko.Id, 0.5m, Enota.l));

    private static IFormFile Datoteka(string ime, int velikost) =>
        new FormFile(new MemoryStream(new byte[velikost]), 0, velikost, "slika", ime);

    // ---------- UZ-3.1 dodajanje, pregled, urejanje ----------

    [TestMethod]
    public async Task Test_Dodaj_VeljavenRecept_201()
    {
        var vnos = Palacinke();
        vnos.Ime = "  Palacinke  ";
        vnos.Opis = "  Hitre  ";
        vnos.Koraki = [" Zmešaj. ", "Speci."];
        vnos.PrehranskeOmejitveIds = [1, 1];
        vnos.Javen = true;

        var r = await Kontroler().Dodaj(vnos);

        Assert.AreEqual(201, Status(r));
        var o = Vrednost(r);
        Assert.AreEqual("Palacinke", o.Ime);
        Assert.AreEqual("Hitre", o.Opis);
        Assert.AreEqual(2, o.Sestavine.Count);
        CollectionAssert.AreEqual(new[] { "Zmešaj.", "Speci." }, o.Koraki);
        CollectionAssert.AreEqual(new[] { "Vegetarijansko" }, o.PrehranskeOmejitve);
        Assert.IsTrue(o.Javen);
        Assert.AreEqual(30, o.CasPripraveMin);
        // 250 g moke (364 kcal/100 g) + 0,5 l mleka (64 kcal/100 g) = 910 + 320
        Assert.AreEqual(1230m, o.HranilneVrednosti.Skupaj.EnergijaKcal);
    }

    [TestMethod]
    public async Task Test_Dodaj_PrazenOpis_ShraniNull()
    {
        var vnos = Palacinke();
        vnos.Opis = "   ";

        var o = Vrednost(await Kontroler().Dodaj(vnos));

        Assert.IsNull(o.Opis);
    }

    [TestMethod]
    public async Task Test_Dodaj_NeveljavenVnos_400()
    {
        var vnos = Vnos("Napacen", S(9999, 100, Enota.g));
        vnos.Koraki = ["Zmešaj.", "  "];
        vnos.PrehranskeOmejitveIds = [99];

        var r = await Kontroler().Dodaj(vnos);

        Assert.AreEqual(400, Status(r));
        var napake = Napake(r);
        Assert.IsTrue(napake.ContainsKey(nameof(ReceptVnos.Koraki)));
        Assert.IsTrue(napake.ContainsKey(nameof(ReceptVnos.Sestavine)));
        Assert.IsTrue(napake.ContainsKey(nameof(ReceptVnos.PrehranskeOmejitveIds)));
    }

    [TestMethod]
    public async Task Test_Seznam_SamoMojiRecepti_PoAbecedi()
    {
        await Ustvari(Vnos("Zelenjavna juha", S(zelenjava.Id, 300, Enota.g)));
        await Ustvari(Vnos("Ajdovi zganci", S(moka.Id, 200, Enota.g)));
        await Ustvari(Vnos("Borov recept", S(moka.Id, 100, Enota.g)), sub: 2);

        var seznam = Vrednost(await Kontroler(1).Seznam());

        CollectionAssert.AreEqual(new[] { "Ajdovi zganci", "Zelenjavna juha" }, seznam.Select(r => r.Ime).ToArray());
    }

    [TestMethod]
    public async Task Test_Podrobno_SvojJavenTujIn404()
    {
        var zaseben = await Ustvari(Palacinke());
        var javenVnos = Palacinke();
        javenVnos.Javen = true;
        var javen = await Ustvari(javenVnos);

        Assert.AreEqual(200, Status(await Kontroler(1).Podrobno(zaseben)));
        Assert.AreEqual(404, Status(await Kontroler(2).Podrobno(zaseben)));
        Assert.AreEqual(200, Status(await Kontroler(2).Podrobno(javen)));
        Assert.AreEqual(404, Status(await Kontroler(1).Podrobno(9999)));
    }

    [TestMethod]
    public async Task Test_Uredi_ZamenjaSestavineInKorake()
    {
        var id = await Ustvari(Palacinke());
        var nov = Vnos("Omleta", S(jajca.Id, 3, Enota.kos));
        nov.Koraki = ["Speci jajca."];
        nov.PrehranskeOmejitveIds = [2];
        nov.SteviloPorcij = 4;

        var r = await Kontroler().Uredi(id, nov);

        Assert.AreEqual(200, Status(r));
        var o = Vrednost(r);
        Assert.AreEqual("Omleta", o.Ime);
        Assert.AreEqual(4, o.SteviloPorcij);
        Assert.AreEqual(jajca.Id, o.Sestavine.Single().ZiviloId);
        CollectionAssert.AreEqual(new[] { "Speci jajca." }, o.Koraki);
        CollectionAssert.AreEqual(new[] { "Vegansko" }, o.PrehranskeOmejitve);
        Assert.IsNotNull(o.PosodobljenOb);
        using var db = baza.Nova();
        Assert.AreEqual(1, db.SestavineReceptov.Count(s => s.ReceptId == id));
    }

    [TestMethod]
    public async Task Test_Uredi_TujNeobstojecInNeveljaven()
    {
        var id = await Ustvari(Palacinke());
        var neveljaven = Palacinke();
        neveljaven.Koraki = [""];

        Assert.AreEqual(404, Status(await Kontroler(2).Uredi(id, Palacinke())));
        Assert.AreEqual(404, Status(await Kontroler(1).Uredi(9999, Palacinke())));
        Assert.AreEqual(400, Status(await Kontroler(1).Uredi(id, neveljaven)));
    }

    // ---------- UZ-3.1 slika recepta ----------

    [TestMethod]
    public async Task Test_NaloziSliko_ShraniInZamenjaStaro()
    {
        var id = await Ustvari(Palacinke());
        var slike = Path.Combine(mapa, "wwwroot", "slike-receptov");

        var prva = Vrednost(await Kontroler().NaloziSliko(id, Datoteka("slika.PNG", 10)));
        var prvaDatoteka = Path.Combine(slike, Path.GetFileName(prva.Slika!));
        Assert.IsTrue(prva.Slika!.StartsWith($"/slike-receptov/{id}-"));
        Assert.IsTrue(prva.Slika.EndsWith(".png"));
        Assert.IsTrue(File.Exists(prvaDatoteka));

        var druga = Vrednost(await Kontroler().NaloziSliko(id, Datoteka("slika.jpg", 10)));

        Assert.IsFalse(File.Exists(prvaDatoteka));
        Assert.IsTrue(File.Exists(Path.Combine(slike, Path.GetFileName(druga.Slika!))));
        Assert.IsNotNull(druga.PosodobljenOb);
    }

    [TestMethod]
    public async Task Test_NaloziSliko_StaraDatotekaNeObstaja()
    {
        var id = await Ustvari(Palacinke());
        using (var db = baza.Nova())
        {
            db.Recepti.Single(r => r.Id == id).SlikaPot = "/slike-receptov/izbrisana.png";
            db.SaveChanges();
        }

        var r = await Kontroler().NaloziSliko(id, Datoteka("nova.webp", 10));

        Assert.AreEqual(200, Status(r));
        Assert.IsTrue(Vrednost(r).Slika!.EndsWith(".webp"));
    }

    [TestMethod]
    public async Task Test_NaloziSliko_BrezWebRoot_ShraniVContentRoot()
    {
        var id = await Ustvari(Palacinke());

        var o = Vrednost(await Kontroler(webRoot: null).NaloziSliko(id, Datoteka("slika.jpeg", 10)));

        Assert.IsTrue(File.Exists(Path.Combine(mapa, "wwwroot", "slike-receptov", Path.GetFileName(o.Slika!))));
    }

    [TestMethod]
    public async Task Test_NaloziSliko_NapacnaDatotekaIn404()
    {
        var id = await Ustvari(Palacinke());

        Assert.AreEqual(400, Status(await Kontroler().NaloziSliko(id, Datoteka("dokument.pdf", 10))));
        Assert.AreEqual(400, Status(await Kontroler().NaloziSliko(id, Datoteka("prazna.png", 0))));
        var prevelika = new FormFile(Stream.Null, 0, 6 * 1024 * 1024, "slika", "velika.png");
        Assert.AreEqual(400, Status(await Kontroler().NaloziSliko(id, prevelika)));
        Assert.AreEqual(404, Status(await Kontroler(2).NaloziSliko(id, Datoteka("slika.png", 10))));
    }

    // ---------- UZ-3.2 hranilna vrednost ----------

    [TestMethod]
    public async Task Test_HranilnaVrednostRecepta_SvojIn404()
    {
        var id = await Ustvari(Palacinke());

        var o = Vrednost(await Kontroler(1).HranilnaVrednostRecepta(id));

        Assert.AreEqual(1230m, o.Skupaj.EnergijaKcal);
        Assert.AreEqual(615m, o.NaPorcijo.EnergijaKcal);
        Assert.AreEqual(404, Status(await Kontroler(2).HranilnaVrednostRecepta(id)));
    }

    // ---------- UZ-3.4 recepti iz shrambe ----------

    [TestMethod]
    public async Task Test_IzShrambe_OdstotekInPretecenaZivila()
    {
        baza.DodajZalogo(moka.Id, 1, Enota.kg);
        baza.DodajZalogo(mleko.Id, 1, Enota.l, rok: Danes(-1));          // pretečeno, ne šteje
        baza.DodajZalogo(jajca.Id, 6, Enota.kos, gospodinjstvoId: 2);    // drugo gospodinjstvo
        await Ustvari(Palacinke());
        await Ustvari(Vnos("Kvasni napitek", S(kvas.Id, 10, Enota.g)));

        var predlogi = Vrednost(await Kontroler().IzShrambe());
        var vsi = Vrednost(await Kontroler().IzShrambe(vsi: true));

        Assert.AreEqual(1, predlogi.Count);
        Assert.AreEqual(50, predlogi[0].OdstotekNaVoljo);
        Assert.AreEqual(2, vsi.Count);
        Assert.AreEqual(0, vsi.Single(p => p.Ime == "Kvasni napitek").OdstotekNaVoljo);
    }

    [TestMethod]
    public async Task Test_IzShrambe_NeznanUporabnik_401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).IzShrambe()));
    }

    // ---------- UZ-3.5 reši hrano ----------

    [TestMethod]
    public async Task Test_ResiHranoPredlogi_KriticnaZivila()
    {
        baza.DodajZalogo(mleko.Id, 1, Enota.l, rok: Danes(1));
        baza.DodajZalogo(moka.Id, 1, Enota.kg);                          // brez roka
        await Ustvari(Palacinke());
        await Ustvari(Vnos("Kruh", S(moka.Id, 500, Enota.g)));

        var o = Vrednost(await Kontroler().ResiHranoPredlogi(3));

        Assert.AreEqual(3, o.Dni);
        Assert.AreEqual("Mleko", o.Zivila.Single().Zivilo);
        Assert.AreEqual("Palacinke", o.Recepti.Single().Ime);
        Assert.AreEqual(1, o.Recepti[0].DniDoRoka);
    }

    [TestMethod]
    public async Task Test_ResiHranoPredlogi_NeveljavniDneviIn401()
    {
        Assert.AreEqual(400, Status(await Kontroler().ResiHranoPredlogi(0)));
        Assert.AreEqual(400, Status(await Kontroler().ResiHranoPredlogi(31)));
        Assert.AreEqual(401, Status(await Kontroler(999).ResiHranoPredlogi()));
    }

    // ---------- UZ-3.6 iskanje ----------

    private async Task PripraviZaIskanje()
    {
        var palacinke = Palacinke();                                     // 615 kcal na porcijo, 30 min
        palacinke.PrehranskeOmejitveIds = [1];
        await Ustvari(palacinke);

        var solata = Vnos("Solata", S(zelenjava.Id, 300, Enota.g));     // 30 kcal na porcijo, 10 min
        solata.CasPripraveMin = 10;
        solata.PrehranskeOmejitveIds = [1, 2];
        await Ustvari(solata);

        var kruh = Vnos("Kruh", S(moka.Id, 1, Enota.kg));               // 1820 kcal na porcijo, brez časa
        kruh.CasPripraveMin = null;
        await Ustvari(kruh);

        await Ustvari(Vnos("Tuj recept", S(moka.Id, 100, Enota.g)), sub: 2);
    }

    private async Task<string[]> Najdi(string? ime = null, int? maxCas = null, decimal? minKcal = null,
        decimal? maxKcal = null, List<int>? omejitve = null) =>
        Vrednost(await Kontroler().Iskanje(ime, maxCas, minKcal, maxKcal, omejitve)).Select(r => r.Ime).ToArray();

    [TestMethod]
    public async Task Test_Iskanje_PoImenuInCasu()
    {
        await PripraviZaIskanje();

        CollectionAssert.AreEqual(new[] { "Kruh", "Palacinke", "Solata" }, await Najdi());
        CollectionAssert.AreEqual(new[] { "Kruh", "Palacinke", "Solata" }, await Najdi(ime: "   "));
        CollectionAssert.AreEqual(new[] { "Palacinke" }, await Najdi(ime: " Pala "));
        CollectionAssert.AreEqual(new[] { "Solata" }, await Najdi(maxCas: 15));
        CollectionAssert.AreEqual(Array.Empty<string>(), await Najdi(ime: "Ne obstaja"));
    }

    [TestMethod]
    public async Task Test_Iskanje_PoKalorijahInOmejitvah()
    {
        await PripraviZaIskanje();

        CollectionAssert.AreEqual(new[] { "Kruh", "Palacinke" }, await Najdi(minKcal: 100));
        CollectionAssert.AreEqual(new[] { "Solata" }, await Najdi(maxKcal: 100));
        CollectionAssert.AreEqual(new[] { "Palacinke", "Solata" }, await Najdi(omejitve: [1, 1]));
        CollectionAssert.AreEqual(new[] { "Solata" }, await Najdi(omejitve: [1, 2]));
        CollectionAssert.AreEqual(new[] { "Palacinke" }, await Najdi(maxCas: 60, minKcal: 100, maxKcal: 1000, omejitve: [1]));
    }

    [TestMethod]
    public async Task Test_Iskanje_NeveljavniFiltri_400()
    {
        Assert.AreEqual(400, Status(await Kontroler().Iskanje(null, 0, null, null, null)));
        Assert.AreEqual(400, Status(await Kontroler().Iskanje(null, null, -1, null, null)));
        Assert.AreEqual(400, Status(await Kontroler().Iskanje(null, null, null, -1, null)));
        Assert.AreEqual(400, Status(await Kontroler().Iskanje(null, null, 500, 100, null)));
    }

    // ---------- UZ-3.7 skuhal sem ----------

    [TestMethod]
    public async Task Test_SkuhalSem_OdstejeIzShrambeInOdstraniPrazne()
    {
        var zalogaMoke = baza.DodajZalogo(moka.Id, 250, Enota.g);
        var zalogaMleka = baza.DodajZalogo(mleko.Id, 1, Enota.l);
        var id = await Ustvari(Palacinke());

        var r = await Kontroler().SkuhalSem(id, null);

        Assert.AreEqual(201, Status(r));
        var o = Vrednost(r);
        Assert.IsFalse(o.ZeZabelezeno);
        Assert.AreEqual(2, o.SteviloPorcij);
        Assert.AreEqual(2, o.Poraba.Count);
        using var db = baza.Nova();
        Assert.IsNull(db.ZalogeShrambe.Find(zalogaMoke.Id));             // porabljena v celoti
        Assert.AreEqual(0.5m, db.ZalogeShrambe.Find(zalogaMleka.Id)!.Kolicina);
        Assert.AreEqual(1, db.PripraveReceptov.Count());
    }

    [TestMethod]
    public async Task Test_SkuhalSem_IstiKljucSamoEnkrat()
    {
        var zaloga = baza.DodajZalogo(moka.Id, 1, Enota.kg);
        baza.DodajZalogo(mleko.Id, 1, Enota.l);
        var id = await Ustvari(Palacinke());

        var prva = await Kontroler().SkuhalSem(id, new SkuhalSemVnos { Kljuc = " k1 " });
        var druga = await Kontroler().SkuhalSem(id, new SkuhalSemVnos { Kljuc = "k1" });

        Assert.AreEqual(201, Status(prva));
        Assert.AreEqual(200, Status(druga));
        Assert.IsTrue(Vrednost(druga).ZeZabelezeno);
        Assert.AreEqual(0, Vrednost(druga).Poraba.Count);
        using var db = baza.Nova();
        Assert.AreEqual(0.75m, db.ZalogeShrambe.Find(zaloga.Id)!.Kolicina);
    }

    [TestMethod]
    public async Task Test_SkuhalSem_ManjPorcijInPrazenKljuc()
    {
        var zaloga = baza.DodajZalogo(moka.Id, 1000, Enota.g);
        baza.DodajZalogo(mleko.Id, 1, Enota.l);
        var id = await Ustvari(Palacinke());

        // 1 od 2 porcij: polovica sestavin (125 g moke)
        var r = await Kontroler().SkuhalSem(id, new SkuhalSemVnos { SteviloPorcij = 1, Kljuc = "   " });

        Assert.AreEqual(201, Status(r));
        using var db = baza.Nova();
        Assert.AreEqual(875m, db.ZalogeShrambe.Find(zaloga.Id)!.Kolicina);
        Assert.IsNull(db.PripraveReceptov.Single().Kljuc);
    }

    [TestMethod]
    public async Task Test_SkuhalSem_ManjkaSestavina_409InKljubTemu()
    {
        var zaloga = baza.DodajZalogo(moka.Id, 1, Enota.kg);
        var id = await Ustvari(Vnos("Kruh", S(moka.Id, 500, Enota.g), S(kvas.Id, 20, Enota.g)));

        var zavrnjeno = await Kontroler().SkuhalSem(id, new SkuhalSemVnos());
        Assert.AreEqual(409, Status(zavrnjeno));
        var zavrnitev = (SkuhalSemZavrnitev)((ObjectResult)zavrnjeno.Result!).Value!;
        Assert.AreEqual("Kvas", zavrnitev.Manjka.Single().Zivilo);
        using (var db = baza.Nova())
            Assert.AreEqual(1m, db.ZalogeShrambe.Find(zaloga.Id)!.Kolicina);   // nič odšteto

        var r = await Kontroler().SkuhalSem(id, new SkuhalSemVnos { KljubTemu = true });

        Assert.AreEqual(201, Status(r));
        Assert.AreEqual("Kvas", Vrednost(r).Manjka.Single().Zivilo);
        using var db2 = baza.Nova();
        Assert.AreEqual(0.5m, db2.ZalogeShrambe.Find(zaloga.Id)!.Kolicina);
    }

    [TestMethod]
    public async Task Test_SkuhalSem_NeznanUporabnikInTujRecept()
    {
        var id = await Ustvari(Palacinke());

        Assert.AreEqual(401, Status(await Kontroler(999).SkuhalSem(id, null)));
        Assert.AreEqual(404, Status(await Kontroler(2).SkuhalSem(id, null)));
    }

    // ---------- UZ-3.8 manjkajoče sestavine ----------

    [TestMethod]
    public async Task Test_Manjkajoce_KolicinaZaDokupInVseVShrambi()
    {
        baza.DodajZalogo(moka.Id, 1, Enota.kg);
        baza.DodajZalogo(mleko.Id, 200, Enota.ml);
        baza.DodajZalogo(jajca.Id, 6, Enota.kos);
        var palacinke = await Ustvari(Palacinke());
        var omleta = await Ustvari(Vnos("Omleta", S(jajca.Id, 3, Enota.kos)));

        var o = Vrednost(await Kontroler().Manjkajoce(palacinke));
        var vse = Vrednost(await Kontroler().Manjkajoce(omleta));

        Assert.IsFalse(o.ImamVse);
        Assert.AreEqual("Mleko", o.Manjka.Single().Zivilo);
        // recept zahteva 0,5 l mleka, v shrambi je 200 ml = 0,2 l
        Assert.AreEqual(0.3m, o.Manjka[0].Dokupiti);
        Assert.AreEqual(Enota.l, o.Manjka[0].Enota);
        Assert.IsTrue(vse.ImamVse);
    }

    [TestMethod]
    public async Task Test_Manjkajoce_NeznanUporabnikIn404()
    {
        var id = await Ustvari(Palacinke());

        Assert.AreEqual(401, Status(await Kontroler(999).Manjkajoce(id)));
        Assert.AreEqual(404, Status(await Kontroler(2).Manjkajoce(id)));
        Assert.AreEqual(404, Status(await Kontroler().ManjkajoceNaSeznam(9999)));
    }

    [TestMethod]
    public async Task Test_ManjkajoceNaSeznam_SamoManjkajoceBrezPodvajanja()
    {
        baza.DodajZalogo(moka.Id, 1, Enota.kg);
        baza.DodajZalogo(mleko.Id, 200, Enota.ml);
        baza.DodajZalogo(jajca.Id, 6, Enota.kos);
        var palacinke = await Ustvari(Palacinke());
        var omleta = await Ustvari(Vnos("Omleta", S(jajca.Id, 3, Enota.kos)));

        var prvic = Vrednost(await Kontroler().ManjkajoceNaSeznam(palacinke));
        var drugic = Vrednost(await Kontroler().ManjkajoceNaSeznam(palacinke));
        var nicNovega = Vrednost(await Kontroler().ManjkajoceNaSeznam(omleta));

        Assert.AreEqual(1, prvic.Dodano.Count);
        Assert.AreEqual(0, prvic.ZeNaSeznamu.Count);
        Assert.AreEqual(0, drugic.Dodano.Count);
        Assert.AreEqual(1, drugic.ZeNaSeznamu.Count);
        Assert.AreEqual(0, nicNovega.Dodano.Count);
        StringAssert.Contains(nicNovega.Sporocilo, "vse sestavine");
        using var db = baza.Nova();
        var postavka = db.PostavkeNakupovalnegaSeznama.Single();
        Assert.AreEqual(mleko.Id, postavka.ZiviloId);
        Assert.AreEqual(0.3m, postavka.Kolicina);
        Assert.AreEqual(Enota.l, postavka.Enota);
        Assert.AreEqual(palacinke, postavka.IzReceptaId);
    }

    [TestMethod]
    public async Task Test_ManjkajoceNaSeznam_PodvojenaSestavinaVReceptu()
    {
        // isto živilo dvakrat v receptu: na seznam gre samo enkrat
        var id = await Ustvari(Vnos("Dvojni kvas", S(kvas.Id, 10, Enota.g), S(kvas.Id, 5, Enota.g)));

        var o = Vrednost(await Kontroler().ManjkajoceNaSeznam(id));

        Assert.AreEqual(1, o.Dodano.Count);
        Assert.AreEqual(1, o.ZeNaSeznamu.Count);
    }
}
