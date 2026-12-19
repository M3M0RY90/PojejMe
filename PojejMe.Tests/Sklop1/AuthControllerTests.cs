using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Controllers.Uporabniki;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;
using PojejMe.Tests.Sklop2;
using static PojejMe.Tests.Sklop2.Rezultat;

namespace PojejMe.Tests.Sklop1;

// UZ-1.1 registracija, prijava, odjava in ponastavitev gesla (+ UZ-1.10 prvi administrator iz nastavitve Admin:Email)
[TestClass]
public class AuthControllerTests
{
    private const string Geslo = "geslo1234";

    private static readonly SymmetricSecurityKey Kljuc = new(Encoding.UTF8.GetBytes(new string('k', 40)));

    private TestnaBaza baza = null!;

    [TestInitialize]
    public void Pripravi() => baza = new TestnaBaza();

    [TestCleanup]
    public void Pocisti() => baza.Dispose();

    private AuthController Kontroler(int? sub = null, params (string Kljuc, string? Vrednost)[] nastavitve) =>
        TestnaBaza.Z(
            new AuthController(baza.Nova(), new ZetonStoritev(Kljuc), Pomozno.Nastavitve(nastavitve),
                NullLogger<AuthController>.Instance),
            sub);

    private async Task<UporabnikOdgovor> Registriraj(string ime, string email, string geslo = Geslo,
        params (string Kljuc, string? Vrednost)[] nastavitve) =>
        Vrednost(await Kontroler(null, nastavitve).Registracija(
            new RegistracijaVnos { Ime = ime, Email = email, Geslo = geslo }));

    private Uporabnik Iz(int id) => baza.Preberi(id);

    // ---------- registracija ----------

    [TestMethod]
    public async Task Test_Registracija_UstvariUporabnikaInOsebnoGospodinjstvo()
    {
        var odgovor = await Kontroler().Registracija(
            new RegistracijaVnos { Ime = "  Dana  ", Email = "  Dana@Primer.SI ", Geslo = Geslo });

        Assert.AreEqual(201, Status(odgovor));
        var r = Vrednost(odgovor);
        Assert.AreEqual("Dana", r.Ime);
        Assert.AreEqual("dana@primer.si", r.Email);

        var uporabnik = Iz(r.Id);
        Assert.IsTrue(uporabnik.JeLastnik);
        Assert.AreEqual(SistemskaVloga.Uporabnik, uporabnik.Vloga);
        Assert.IsFalse(uporabnik.Blokiran);
        Assert.IsNotNull(uporabnik.GesloHash);
        Assert.AreNotEqual(Geslo, uporabnik.GesloHash);   // geslo ni shranjeno v čistopisu

        using var db = baza.Nova();
        Assert.AreEqual("Gospodinjstvo Dana", db.Gospodinjstva.Find(uporabnik.GospodinjstvoId)!.Ime);
        Assert.AreEqual(r.GospodinjstvoId, uporabnik.GospodinjstvoId);
    }

    [TestMethod]
    public async Task Test_Registracija_PodvojenaEposta409()
    {
        await Registriraj("Dana", "dana@primer.si");

        var odgovor = await Kontroler().Registracija(
            new RegistracijaVnos { Ime = "Druga", Email = "DANA@primer.si", Geslo = Geslo });

        Assert.AreEqual(409, Status(odgovor));
    }

    [TestMethod]
    public async Task Test_Registracija_EpostaIzNastavitveAdminPostaneAdministrator()
    {
        var r = await Registriraj("Admin", "Admin@Primer.si", Geslo, ("Admin:Email", " ADMIN@primer.si "));

        Assert.AreEqual(SistemskaVloga.Administrator, Iz(r.Id).Vloga);
    }

    [TestMethod]
    public async Task Test_Registracija_DrugaEpostaOstaneNavadenUporabnik()
    {
        var r = await Registriraj("Dana", "dana@primer.si", Geslo, ("Admin:Email", "admin@primer.si"));

        Assert.AreEqual(SistemskaVloga.Uporabnik, Iz(r.Id).Vloga);
    }

    [TestMethod]
    public async Task Test_Registracija_BrezNastavitveAdminNihceNiAdministrator()
    {
        var r = await Registriraj("Dana", "dana@primer.si", Geslo, ("Admin:Email", " "));

        Assert.AreEqual(SistemskaVloga.Uporabnik, Iz(r.Id).Vloga);
    }

    // ---------- prijava ----------

    [TestMethod]
    public async Task Test_Prijava_VeljavnaPrijavaVrneZeton()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");

        var odgovor = await Kontroler().Prijava(new PrijavaVnos { Email = " DANA@primer.si ", Geslo = Geslo });

        Assert.AreEqual(200, Status(odgovor));
        var r = Vrednost(odgovor);
        Assert.IsTrue(r.VeljavenDo > DateTime.UtcNow);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(r.Zeton);
        Assert.AreEqual(uporabnik.Id.ToString(), jwt.Claims.First(c => c.Type == "sub").Value);
    }

    [TestMethod]
    public async Task Test_Prijava_NapacnoGeslo401()
    {
        await Registriraj("Dana", "dana@primer.si");

        Assert.AreEqual(401, Status(await Kontroler().Prijava(new PrijavaVnos { Email = "dana@primer.si", Geslo = "napacno-geslo" })));
    }

    [TestMethod]
    public async Task Test_Prijava_NeznanaEposta401()
    {
        Assert.AreEqual(401, Status(await Kontroler().Prijava(new PrijavaVnos { Email = "nihce@primer.si", Geslo = Geslo })));
    }

    [TestMethod]
    public async Task Test_Prijava_RacunBrezGeslaNeMoreVPrijavo401()
    {
        // testni uporabniki (Ana, Bor, Cene) nimajo gesla
        baza.Spremeni(1, u => u.Email = "ana@primer.si");

        Assert.AreEqual(401, Status(await Kontroler().Prijava(new PrijavaVnos { Email = "ana@primer.si", Geslo = Geslo })));
    }

    [TestMethod]
    public async Task Test_Prijava_BlokiranRacun403()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");
        baza.Spremeni(uporabnik.Id, u => u.Blokiran = true);

        Assert.AreEqual(403, Status(await Kontroler().Prijava(new PrijavaVnos { Email = "dana@primer.si", Geslo = Geslo })));
    }

    [TestMethod]
    public async Task Test_Prijava_BlokiranRacunZNapacnimGeslomNeRazkrijeBlokade()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");
        baza.Spremeni(uporabnik.Id, u => u.Blokiran = true);

        Assert.AreEqual(401, Status(await Kontroler().Prijava(new PrijavaVnos { Email = "dana@primer.si", Geslo = "napacno-geslo" })));
    }

    [TestMethod]
    public async Task Test_Prijava_EpostaIzNastavitveAdminPostaneAdministratorOdPrijave()
    {
        var uporabnik = await Registriraj("Admin", "admin@primer.si");   // registriran, preden je bila nastavitev določena
        Assert.AreEqual(SistemskaVloga.Uporabnik, Iz(uporabnik.Id).Vloga);

        var odgovor = await Kontroler(null, ("Admin:Email", "admin@primer.si"))
            .Prijava(new PrijavaVnos { Email = "admin@primer.si", Geslo = Geslo });

        Assert.AreEqual(200, Status(odgovor));
        Assert.AreEqual(SistemskaVloga.Administrator, Iz(uporabnik.Id).Vloga);
    }

    [TestMethod]
    public async Task Test_Prijava_ZeObstojecAdministratorOstaneAdministrator()
    {
        var nastavitve = new[] { ("Admin:Email", (string?)"admin@primer.si") };
        var uporabnik = await Registriraj("Admin", "admin@primer.si", Geslo, nastavitve);

        var odgovor = await Kontroler(null, nastavitve).Prijava(new PrijavaVnos { Email = "admin@primer.si", Geslo = Geslo });

        Assert.AreEqual(200, Status(odgovor));
        Assert.AreEqual(SistemskaVloga.Administrator, Iz(uporabnik.Id).Vloga);
    }

    // ---------- odjava in jaz ----------

    [TestMethod]
    public async Task Test_Odjava_PovecaVerzijoZetona()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");

        Assert.AreEqual(204, Status(await Kontroler(uporabnik.Id).Odjava()));
        Assert.AreEqual(1, Iz(uporabnik.Id).ZetonVerzija);

        Assert.AreEqual(204, Status(await Kontroler(uporabnik.Id).Odjava()));
        Assert.AreEqual(2, Iz(uporabnik.Id).ZetonVerzija);
    }

    [TestMethod]
    public async Task Test_Odjava_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Odjava()));
    }

    [TestMethod]
    public async Task Test_Jaz_VrneTrenutnegaUporabnika()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");

        var r = Vrednost(await Kontroler(uporabnik.Id).Jaz());

        Assert.AreEqual(uporabnik.Id, r.Id);
        Assert.AreEqual("Dana", r.Ime);
        Assert.AreEqual("dana@primer.si", r.Email);
    }

    [TestMethod]
    public async Task Test_Jaz_NeznanUporabnik401()
    {
        Assert.AreEqual(401, Status(await Kontroler(999).Jaz()));
    }

    // ---------- pozabljeno geslo in ponastavitev ----------

    private static readonly (string, string?)[] ZetonVOdgovoru = [("Ponastavitev:ZetonVOdgovoru", "true")];

    [TestMethod]
    public async Task Test_PozabljenoGeslo_NeznanaEpostaDaIstiOdgovorBrezZetona()
    {
        var r = Vrednost(await Kontroler(null, ZetonVOdgovoru).PozabljenoGeslo(
            new PozabljenoGesloVnos { Email = "nihce@primer.si" }));

        StringAssert.Contains(r.Sporocilo, "Če račun s to e-pošto obstaja");
        Assert.IsNull(r.RazvojniZeton);
    }

    [TestMethod]
    public async Task Test_PozabljenoGeslo_ObstojecaEpostaShraniSamoZgostitevZetona()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");

        var r = Vrednost(await Kontroler().PozabljenoGeslo(new PozabljenoGesloVnos { Email = "dana@primer.si" }));

        // sporočilo je enako kot pri neznani e-pošti, žeton pa se ne vrne (nastavitev ni vklopljena)
        StringAssert.Contains(r.Sporocilo, "Če račun s to e-pošto obstaja");
        Assert.IsNull(r.RazvojniZeton);
        var shranjen = Iz(uporabnik.Id);
        Assert.IsNotNull(shranjen.PonastavitevHash);
        Assert.IsTrue(shranjen.PonastavitevPoteceOb > DateTime.UtcNow.AddMinutes(50));
        Assert.IsTrue(shranjen.PonastavitevPoteceOb <= DateTime.UtcNow.AddHours(1).AddMinutes(1));
    }

    [TestMethod]
    public async Task Test_PozabljenoGeslo_RazvojniZetonVrnjenCeJeVklopljen()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");

        var r = Vrednost(await Kontroler(null, ZetonVOdgovoru).PozabljenoGeslo(
            new PozabljenoGesloVnos { Email = "Dana@primer.si" }));

        Assert.AreEqual(64, r.RazvojniZeton!.Length);
        Assert.AreNotEqual(r.RazvojniZeton, Iz(uporabnik.Id).PonastavitevHash);   // v bazi je samo zgostitev
    }

    [TestMethod]
    public async Task Test_PonastaviGeslo_NovoGesloVeljaStaroNe()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");
        var zeton = Vrednost(await Kontroler(null, ZetonVOdgovoru).PozabljenoGeslo(
            new PozabljenoGesloVnos { Email = "dana@primer.si" })).RazvojniZeton!;

        var odgovor = await Kontroler().PonastaviGeslo(new PonastavitevVnos { Zeton = $" {zeton} ", NovoGeslo = "novo-geslo-123" });

        Assert.AreEqual(204, Status(odgovor));
        var shranjen = Iz(uporabnik.Id);
        Assert.IsNull(shranjen.PonastavitevHash);
        Assert.IsNull(shranjen.PonastavitevPoteceOb);
        Assert.AreEqual(1, shranjen.ZetonVerzija);
        Assert.AreEqual(200, Status(await Kontroler().Prijava(new PrijavaVnos { Email = "dana@primer.si", Geslo = "novo-geslo-123" })));
        Assert.AreEqual(401, Status(await Kontroler().Prijava(new PrijavaVnos { Email = "dana@primer.si", Geslo = Geslo })));
    }

    [TestMethod]
    public async Task Test_PonastaviGeslo_ZetonJeEnkraten400()
    {
        await Registriraj("Dana", "dana@primer.si");
        var zeton = Vrednost(await Kontroler(null, ZetonVOdgovoru).PozabljenoGeslo(
            new PozabljenoGesloVnos { Email = "dana@primer.si" })).RazvojniZeton!;
        await Kontroler().PonastaviGeslo(new PonastavitevVnos { Zeton = zeton, NovoGeslo = "novo-geslo-123" });

        var drugic = await Kontroler().PonastaviGeslo(new PonastavitevVnos { Zeton = zeton, NovoGeslo = "tretje-geslo-1" });

        Assert.AreEqual(400, Status(drugic));
    }

    [TestMethod]
    public async Task Test_PonastaviGeslo_NeznanZeton400()
    {
        await Registriraj("Dana", "dana@primer.si");

        Assert.AreEqual(400, Status(await Kontroler().PonastaviGeslo(
            new PonastavitevVnos { Zeton = "NEVELJAVEN", NovoGeslo = "novo-geslo-123" })));
    }

    [TestMethod]
    public async Task Test_PonastaviGeslo_PotekelZeton400()
    {
        var uporabnik = await Registriraj("Dana", "dana@primer.si");
        var zeton = Vrednost(await Kontroler(null, ZetonVOdgovoru).PozabljenoGeslo(
            new PozabljenoGesloVnos { Email = "dana@primer.si" })).RazvojniZeton!;
        baza.Spremeni(uporabnik.Id, u => u.PonastavitevPoteceOb = DateTime.UtcNow.AddMinutes(-1));

        Assert.AreEqual(400, Status(await Kontroler().PonastaviGeslo(
            new PonastavitevVnos { Zeton = zeton, NovoGeslo = "novo-geslo-123" })));
        Assert.AreEqual(200, Status(await Kontroler().Prijava(new PrijavaVnos { Email = "dana@primer.si", Geslo = Geslo })));
    }
}
