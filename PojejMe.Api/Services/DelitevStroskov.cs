using PojejMe.Api.Models.Nacrtovanje;

namespace PojejMe.Api.Services;

// UZ-4.4 Delitev stroškov: skupne nakupe razdelimo enakomerno med člane gospodinjstva,
// osebne nakupe nosi samo plačnik. Iz razlike med plačanim in deležem izračunamo,
// kdo komu koliko nakaže, da so vsi poravnani (čim manj nakazil).
public static class DelitevStroskov
{
    public record Clan(int Id, string Ime);

    public static (List<StrosekClana> Clani, List<Poravnava> Poravnave) Razdeli(List<Nakup> nakupi, List<Clan> clani)
    {
        // udeleženci: trenutni člani in plačniki, ki so medtem morda zapustili gospodinjstvo (delež plačajo samo člani)
        var udelezenci = clani.ToList();
        foreach (var n in nakupi.Where(n => udelezenci.All(c => c.Id != n.PlacnikId)))
            udelezenci.Add(new Clan(n.PlacnikId, n.Placnik?.Ime ?? $"Uporabnik {n.PlacnikId}"));

        var skupno = nakupi.Where(n => n.Skupen).Sum(n => n.Cena);
        var delezi = RazdeliEnakomerno(skupno, clani.OrderBy(c => c.Id).Select(c => c.Id).ToList());

        var rezultat = udelezenci
            .OrderBy(c => c.Id)
            .Select(c =>
            {
                var placal = nakupi.Where(n => n.Skupen && n.PlacnikId == c.Id).Sum(n => n.Cena);
                var osebno = nakupi.Where(n => !n.Skupen && n.PlacnikId == c.Id).Sum(n => n.Cena);
                var delez = delezi.GetValueOrDefault(c.Id);
                return new StrosekClana(c.Id, c.Ime, placal, delez, osebno, placal - delez);
            })
            .ToList();

        return (rezultat, Poravnaj(rezultat));
    }

    // znesek razdeli na cente natančno; ostanek centov dobijo prvi člani (vsota se vedno ujema)
    public static Dictionary<int, decimal> RazdeliEnakomerno(decimal znesek, List<int> clani)
    {
        if (clani.Count == 0) return [];

        var centi = (long)Math.Round(znesek * 100, MidpointRounding.AwayFromZero);
        var osnova = centi / clani.Count;
        var ostanek = centi % clani.Count;

        return clani.Select((id, i) => (id, centi: osnova + (i < ostanek ? 1 : 0)))
            .ToDictionary(x => x.id, x => x.centi / 100m);
    }

    // pohlepno: največji dolžnik nakaže največjemu upniku, dokler niso vsi saldi 0
    public static List<Poravnava> Poravnaj(List<StrosekClana> clani)
    {
        var dolzniki = clani.Where(c => c.Saldo < 0).Select(c => (Clan: c, Znesek: -c.Saldo)).ToList();
        var upniki = clani.Where(c => c.Saldo > 0).Select(c => (Clan: c, Znesek: c.Saldo)).ToList();
        var poravnave = new List<Poravnava>();

        while (dolzniki.Count > 0 && upniki.Count > 0)
        {
            dolzniki = dolzniki.OrderByDescending(d => d.Znesek).ThenBy(d => d.Clan.UporabnikId).ToList();
            upniki = upniki.OrderByDescending(u => u.Znesek).ThenBy(u => u.Clan.UporabnikId).ToList();

            var d = dolzniki[0];
            var u = upniki[0];
            var znesek = Math.Min(d.Znesek, u.Znesek);
            poravnave.Add(new Poravnava(d.Clan.UporabnikId, d.Clan.Ime, u.Clan.UporabnikId, u.Clan.Ime, znesek));

            dolzniki[0] = (d.Clan, d.Znesek - znesek);
            upniki[0] = (u.Clan, u.Znesek - znesek);
            dolzniki.RemoveAll(x => x.Znesek == 0);
            upniki.RemoveAll(x => x.Znesek == 0);
        }

        return poravnave;
    }
}
