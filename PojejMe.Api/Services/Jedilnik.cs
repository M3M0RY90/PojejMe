using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Recepti;

namespace PojejMe.Api.Services;

// UZ-4.1 in UZ-4.2: skupna pravila za tedenski jedilnik in razpored kuhanja
// teden je vedno od ponedeljka do nedelje; poljuben datum se zaokroži na ponedeljek svojega tedna
public static class Jedilnik
{
    private static readonly string[] Dnevi =
        ["nedelja", "ponedeljek", "torek", "sreda", "četrtek", "petek", "sobota"];

    public static DateOnly ZacetekTedna(DateOnly datum)
    {
        // DayOfWeek: nedelja = 0, ponedeljek = 1 ... zato nedeljo štejemo kot 7. dan
        var odmik = ((int)datum.DayOfWeek + 6) % 7;
        return datum.AddDays(-odmik);
    }

    public static (DateOnly Od, DateOnly Do) Teden(DateOnly? datum)
    {
        var od = ZacetekTedna(datum ?? Svezost.Danes());
        return (od, od.AddDays(6));
    }

    public static string ImeDneva(DateOnly datum) => Dnevi[(int)datum.DayOfWeek];

    public static string ImeObroka(VrstaObroka obrok) => obrok switch
    {
        VrstaObroka.Vecerja => "Večerja",
        _ => obrok.ToString()
    };

    // recepti, skalirani na načrtovano število porcij, združeni v en "navidezen" recept:
    // enake sestavine (živilo + enota) se seštejejo, da jih ManjkajoceSestavine ne primerja s shrambo dvakrat
    public static Recept Zdruzi(string ime, IEnumerable<(Recept Recept, int Porcije)> recepti)
    {
        var zdruzen = new Recept { Ime = ime, SteviloPorcij = 1 };
        var id = 1;
        foreach (var skupina in recepti
                     .SelectMany(r => r.Recept.Sestavine.Select(s => (Sestavina: s,
                         Faktor: (decimal)r.Porcije / Math.Max(r.Recept.SteviloPorcij, 1))))
                     .GroupBy(x => (x.Sestavina.ZiviloId, x.Sestavina.Enota)))
        {
            var prva = skupina.First().Sestavina;
            zdruzen.Sestavine.Add(new SestavinaRecepta
            {
                Id = id++,
                ZiviloId = prva.ZiviloId,
                Zivilo = prva.Zivilo,
                Enota = prva.Enota,
                Kolicina = Math.Round(skupina.Sum(x => x.Sestavina.Kolicina * x.Faktor), 2)
            });
        }
        return zdruzen;
    }

    // en recept, skaliran na drugo število porcij (UZ-4.5)
    public static Recept ZaPorcije(Recept recept, int porcije)
    {
        var skaliran = Zdruzi(recept.Ime, [(recept, porcije)]);
        skaliran.Id = recept.Id;
        skaliran.SteviloPorcij = porcije;
        return skaliran;
    }

    // okviren začetek in trajanje obroka (po slovenskem času) za izvoz v koledar (UZ-4.10)
    public static (TimeOnly Zacetek, TimeSpan Trajanje) CasObroka(VrstaObroka obrok) => obrok switch
    {
        VrstaObroka.Zajtrk => (new TimeOnly(7, 30), TimeSpan.FromMinutes(30)),
        VrstaObroka.Malica => (new TimeOnly(10, 0), TimeSpan.FromMinutes(30)),
        VrstaObroka.Kosilo => (new TimeOnly(13, 0), TimeSpan.FromHours(1)),
        _ => (new TimeOnly(19, 0), TimeSpan.FromHours(1))
    };
}
