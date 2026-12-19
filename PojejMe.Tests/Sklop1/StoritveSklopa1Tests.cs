using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Services;

namespace PojejMe.Tests.Sklop1;

// UZ-1.1 žetoni (JWT) in UZ-1.9 pošiljanje e-pošte prek SMTP
[TestClass]
public class StoritveSklopa1Tests
{
    private static SymmetricSecurityKey NovKljuc(char znak = 'k') =>
        new(Encoding.UTF8.GetBytes(new string(znak, 40)));

    private static TokenValidationParameters Parametri(SecurityKey kljuc) => new()
    {
        ValidIssuer = ZetonStoritev.Izdajatelj,
        ValidAudience = ZetonStoritev.Izdajatelj,
        IssuerSigningKey = kljuc,
        ClockSkew = TimeSpan.Zero
    };

    // ---------- ZetonStoritev ----------

    [TestMethod]
    public void Test_Ustvari_ZetonNosiIdInVerzijoUporabnika()
    {
        var storitev = new ZetonStoritev(NovKljuc());

        var (zeton, _) = storitev.Ustvari(new Uporabnik { Id = 7, ZetonVerzija = 3 });

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(zeton);
        Assert.AreEqual("7", jwt.Claims.First(c => c.Type == "sub").Value);
        Assert.AreEqual("3", jwt.Claims.First(c => c.Type == "verzija").Value);
        Assert.AreEqual("PojejMe", jwt.Issuer);
        Assert.AreEqual("PojejMe", jwt.Audiences.Single());
    }

    [TestMethod]
    public void Test_Ustvari_ZetonVeljaDveUri()
    {
        var storitev = new ZetonStoritev(NovKljuc());

        var (zeton, veljavenDo) = storitev.Ustvari(new Uporabnik { Id = 1 });

        var pricakovano = DateTime.UtcNow.Add(ZetonStoritev.Veljavnost);
        Assert.IsTrue(Math.Abs((veljavenDo - pricakovano).TotalSeconds) < 10);
        Assert.AreEqual(TimeSpan.FromHours(2), ZetonStoritev.Veljavnost);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(zeton);
        Assert.IsTrue(Math.Abs((jwt.ValidTo - veljavenDo).TotalSeconds) < 2);
    }

    [TestMethod]
    public void Test_Ustvari_ZetonSePreveriZIstimKljucem()
    {
        var kljuc = NovKljuc();
        var (zeton, _) = new ZetonStoritev(kljuc).Ustvari(new Uporabnik { Id = 1 });

        new JwtSecurityTokenHandler().ValidateToken(zeton, Parametri(kljuc), out var preverjen);

        Assert.IsNotNull(preverjen);
    }

    [TestMethod]
    public void Test_Ustvari_ZetonSZnanimDrugimKljucemNiVeljaven()
    {
        var (zeton, _) = new ZetonStoritev(NovKljuc('a')).Ustvari(new Uporabnik { Id = 1 });
        var zavrnjen = false;

        try
        {
            new JwtSecurityTokenHandler().ValidateToken(zeton, Parametri(NovKljuc('b')), out _);
        }
        catch (SecurityTokenException)
        {
            zavrnjen = true;
        }

        Assert.IsTrue(zavrnjen);
    }

    [TestMethod]
    public void Test_Ustvari_VerzijaVZetonuSeSpreminja()
    {
        var storitev = new ZetonStoritev(NovKljuc());
        var uporabnik = new Uporabnik { Id = 1, ZetonVerzija = 0 };

        var (prvi, _) = storitev.Ustvari(uporabnik);
        uporabnik.ZetonVerzija++;
        var (drugi, _) = storitev.Ustvari(uporabnik);

        var obdelovalec = new JwtSecurityTokenHandler();
        Assert.AreEqual("0", obdelovalec.ReadJwtToken(prvi).Claims.First(c => c.Type == "verzija").Value);
        Assert.AreEqual("1", obdelovalec.ReadJwtToken(drugi).Claims.First(c => c.Type == "verzija").Value);
    }

    // ---------- SmtpEposta ----------

    private static SmtpEposta Eposta(params (string Kljuc, string? Vrednost)[] nastavitve) =>
        new(Pomozno.Nastavitve(nastavitve), NullLogger<SmtpEposta>.Instance);

    [TestMethod]
    public async Task Test_PosljiAsync_BrezGostiteljaNiPoslano()
    {
        Assert.IsFalse(await Eposta().PosljiAsync("ana@primer.si", "Zadeva", "Besedilo"));
    }

    [TestMethod]
    public async Task Test_PosljiAsync_PrazenGostiteljNiPoslano()
    {
        Assert.IsFalse(await Eposta(("Smtp:Gostitelj", "  ")).PosljiAsync("ana@primer.si", "Zadeva", "Besedilo"));
    }

    [TestMethod]
    public async Task Test_PosljiAsync_NedostopenStrezenikVrneFalse()
    {
        // vrata, na katerih nihče ne posluša: povezava je zavrnjena takoj
        var vrata = ProstaVrata();
        var eposta = Eposta(
            ("Smtp:Gostitelj", "127.0.0.1"), ("Smtp:Vrata", vrata.ToString()), ("Smtp:Ssl", "false"),
            ("Smtp:Uporabnik", "uporabnik"), ("Smtp:Geslo", "geslo"), ("Smtp:Posiljatelj", "pojej@primer.si"));

        Assert.IsFalse(await eposta.PosljiAsync("ana@primer.si", "Zadeva", "Besedilo"));
    }

    [TestMethod]
    public async Task Test_PosljiAsync_NeveljavenNaslovVrneFalse()
    {
        var vrata = ProstaVrata();
        var eposta = Eposta(("Smtp:Gostitelj", "127.0.0.1"), ("Smtp:Vrata", vrata.ToString()), ("Smtp:Ssl", "false"));

        Assert.IsFalse(await eposta.PosljiAsync("to-ni-naslov", "Zadeva", "Besedilo"));
    }

    [TestMethod]
    public async Task Test_PosljiAsync_SprejetoSporociloVrneTrue()
    {
        var strezenik = new TcpListener(IPAddress.Loopback, 0);
        strezenik.Start();
        try
        {
            var vrata = ((IPEndPoint)strezenik.LocalEndpoint).Port;
            var zapisnikTask = LazniSmtp(strezenik);
            var eposta = Eposta(("Smtp:Gostitelj", "127.0.0.1"), ("Smtp:Vrata", vrata.ToString()), ("Smtp:Ssl", "false"));

            var uspeh = await eposta.PosljiAsync("ana@primer.si", "Zadeva", "Besedilo").WaitAsync(TimeSpan.FromSeconds(15));
            var zapisnik = await zapisnikTask.WaitAsync(TimeSpan.FromSeconds(15));

            Assert.IsTrue(uspeh);
            StringAssert.Contains(zapisnik, "RCPT TO:<ana@primer.si>");
            StringAssert.Contains(zapisnik, "MAIL FROM:<obvestila@pojej.me>");   // privzeti pošiljatelj
            StringAssert.Contains(zapisnik, "Subject: Zadeva");
        }
        finally
        {
            strezenik.Stop();
        }
    }

    private static int ProstaVrata()
    {
        var poslusalec = new TcpListener(IPAddress.Loopback, 0);
        poslusalec.Start();
        var vrata = ((IPEndPoint)poslusalec.LocalEndpoint).Port;
        poslusalec.Stop();
        return vrata;
    }

    // najmanjši možen SMTP strežnik: sprejme eno sejo in vrne zapisnik prejetih vrstic
    private static async Task<string> LazniSmtp(TcpListener strezenik)
    {
        using var odjemalec = await strezenik.AcceptTcpClientAsync();
        await using var tok = odjemalec.GetStream();
        using var bralnik = new StreamReader(tok, Encoding.ASCII);
        await using var pisalnik = new StreamWriter(tok, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
        var zapisnik = new StringBuilder();
        var vPodatkih = false;

        await pisalnik.WriteLineAsync("220 lazni smtp");
        while (await bralnik.ReadLineAsync() is { } vrstica)
        {
            zapisnik.AppendLine(vrstica);
            if (vPodatkih)
            {
                if (vrstica != ".") continue;
                vPodatkih = false;
                await pisalnik.WriteLineAsync("250 sprejeto");
            }
            else if (vrstica.StartsWith("DATA", StringComparison.OrdinalIgnoreCase))
            {
                vPodatkih = true;
                await pisalnik.WriteLineAsync("354 pisi");
            }
            else if (vrstica.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase))
            {
                await pisalnik.WriteLineAsync("221 nasvidenje");
                break;
            }
            else
            {
                await pisalnik.WriteLineAsync("250 v redu");
            }
        }

        return zapisnik.ToString();
    }
}
