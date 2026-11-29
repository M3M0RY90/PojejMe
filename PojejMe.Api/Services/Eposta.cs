using System.Net;
using System.Net.Mail;

namespace PojejMe.Api.Services;

// UZ-1.9: pošiljanje e-pošte
public interface IEposta
{
    // vrne true samo, če je ponudnik sporočilo sprejel
    Task<bool> PosljiAsync(string naslov, string zadeva, string besedilo);
}

// pošilja prek SMTP; nastavitve (lokalno appsettings.Development.json, na Azuru okoljske spremenljivke Smtp__*):
// Smtp:Gostitelj, Smtp:Vrata, Smtp:Uporabnik, Smtp:Geslo, Smtp:Posiljatelj, Smtp:Ssl
// za razvoj je primeren testni predal, npr. Mailtrap (sandbox.smtp.mailtrap.io, vrata 2525)
// če Smtp:Gostitelj ni nastavljen, se sporočilo samo zapiše v dnevnik in ne pošlje
public class SmtpEposta(IConfiguration config, ILogger<SmtpEposta> log) : IEposta
{
    public async Task<bool> PosljiAsync(string naslov, string zadeva, string besedilo)
    {
        var gostitelj = config["Smtp:Gostitelj"];
        if (string.IsNullOrWhiteSpace(gostitelj))
        {
            log.LogWarning("Smtp:Gostitelj ni nastavljen, e-pošta za {Naslov} ni poslana: {Zadeva}", naslov, zadeva);
            return false;
        }

        try
        {
            var vrata = int.TryParse(config["Smtp:Vrata"], out var v) ? v : 587;
            var ssl = !string.Equals(config["Smtp:Ssl"], "false", StringComparison.OrdinalIgnoreCase);

            using var odjemalec = new SmtpClient(gostitelj, vrata) { EnableSsl = ssl };
            var uporabnik = config["Smtp:Uporabnik"];
            if (!string.IsNullOrEmpty(uporabnik))
                odjemalec.Credentials = new NetworkCredential(uporabnik, config["Smtp:Geslo"]);

            var posiljatelj = config["Smtp:Posiljatelj"] ?? "obvestila@pojej.me";
            using var sporocilo = new MailMessage(posiljatelj, naslov, zadeva, besedilo);
            await odjemalec.SendMailAsync(sporocilo);
            return true;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Pošiljanje e-pošte na {Naslov} ni uspelo.", naslov);
            return false;
        }
    }
}
