using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Services;

// UZ-4.7 Sezonska živila: ali je živilo v sezoni v izbranem mesecu.
// Prednost ima sezona, ki jo administrator vpiše pri živilu (SezonaOd–SezonaDo).
// Za sadje in zelenjavo brez vpisane sezone uporabimo vgrajeni koledar domačega (slovenskega) pridelka,
// ki ga prepoznamo po začetku besede v imenu živila (npr. "jabolk" -> "Jabolka zlati delišes").
public static class Sezona
{
    public const int SkupinaSadje = 1;
    public const int SkupinaZelenjava = 2;

    public const string VirZivilo = "sezona živila";
    public const string VirKoledar = "sezonski koledar";

    public record Vnos(string Koren, string Ime, int[] Meseci);

    // okvirni koledar domačega pridelka v Sloveniji (meseci, ko je pridelek sveže na voljo)
    public static readonly IReadOnlyList<Vnos> Koledar =
    [
        // sadje
        new("jabol", "Jabolka", [8, 9, 10, 11, 12, 1, 2, 3]),
        new("hrušk", "Hruške", [8, 9, 10, 11, 12]),
        new("jagod", "Jagode", [5, 6, 7]),
        new("češnj", "Češnje", [5, 6, 7]),
        new("višnj", "Višnje", [6, 7]),
        new("marelic", "Marelice", [6, 7, 8]),
        new("bresk", "Breskve", [7, 8, 9]),
        new("nektarin", "Nektarine", [7, 8, 9]),
        new("sliv", "Slive", [8, 9, 10]),
        new("grozdj", "Grozdje", [8, 9, 10]),
        new("malin", "Maline", [6, 7, 8, 9]),
        new("borovnic", "Borovnice", [7, 8]),
        new("ribez", "Ribez", [6, 7]),
        new("kosmulj", "Kosmulje", [6, 7]),
        new("lubenic", "Lubenice", [7, 8]),
        new("melon", "Melone", [7, 8, 9]),
        new("smokv", "Smokve", [8, 9]),
        new("kaki", "Kaki", [10, 11, 12]),
        new("kutin", "Kutine", [10, 11]),
        new("kostanj", "Kostanj", [9, 10, 11]),
        new("kivi", "Kivi", [11, 12, 1]),
        // zelenjava
        new("špinač", "Špinača", [3, 4, 5, 9, 10, 11]),
        new("motovil", "Motovilec", [10, 11, 12, 1, 2, 3]),
        new("radič", "Radič", [9, 10, 11, 12, 1, 2, 3]),
        new("solat", "Solata", [4, 5, 6, 7, 8, 9, 10]),
        new("rukol", "Rukola", [4, 5, 6, 9, 10]),
        new("redkvic", "Redkvice", [4, 5, 6, 9, 10]),
        new("špargl", "Šparglji", [4, 5, 6]),
        new("beluš", "Beluši", [4, 5, 6]),
        new("grah", "Grah", [5, 6, 7]),
        new("kolerab", "Koleraba", [5, 6, 7, 8, 9, 10]),
        new("blitv", "Blitva", [5, 6, 7, 8, 9, 10]),
        new("kumar", "Kumare", [6, 7, 8, 9]),
        new("bučk", "Bučke", [6, 7, 8, 9]),
        new("buč", "Buče", [9, 10, 11]),
        new("paradižnik", "Paradižnik", [7, 8, 9]),
        new("paprik", "Paprika", [7, 8, 9, 10]),
        new("jajčevec", "Jajčevci", [7, 8, 9]),
        new("fižol", "Fižol", [7, 8, 9]),
        new("koruz", "Koruza", [8, 9]),
        new("brokol", "Brokoli", [6, 7, 8, 9, 10]),
        new("cvetač", "Cvetača", [6, 7, 8, 9, 10, 11]),
        new("zelj", "Zelje", [7, 8, 9, 10, 11, 12]),
        new("ohrovt", "Ohrovt", [9, 10, 11, 12, 1, 2]),
        new("brstičn", "Brstični ohrovt", [10, 11, 12, 1, 2]),
        new("korenj", "Korenje", [6, 7, 8, 9, 10, 11]),
        new("pesa", "Rdeča pesa", [7, 8, 9, 10, 11]),
        new("zelena", "Zelena", [9, 10, 11]),
        new("pastinak", "Pastinak", [10, 11, 12, 1, 2]),
        new("repa", "Repa", [9, 10, 11, 12]),
        new("krompir", "Krompir", [6, 7, 8, 9, 10]),
        new("čebul", "Čebula", [7, 8, 9, 10]),
        new("česen", "Česen", [6, 7, 8]),
        new("česn", "Česen", [6, 7, 8]),
        new("por", "Por", [9, 10, 11, 12, 1, 2, 3]),
        new("hren", "Hren", [10, 11, 12, 1, 2, 3]),
        new("koromač", "Koromač", [6, 7, 8, 9, 10])
    ];

    // imena mesecev zapišemo sami, da ne zavisimo od kulturnih podatkov v zabojniku
    private static readonly string[] Meseci =
    [
        "januar", "februar", "marec", "april", "maj", "junij",
        "julij", "avgust", "september", "oktober", "november", "december"
    ];

    // vrne vir ("sezona živila" ali "sezonski koledar"), če je živilo v sezoni, sicer null
    public static string? VSezoni(Zivilo zivilo, int mesec)
    {
        if (zivilo.SezonaOd is not null && zivilo.SezonaDo is not null)
            return VRazponu(mesec, zivilo.SezonaOd.Value, zivilo.SezonaDo.Value) ? VirZivilo : null;

        if (zivilo.SkupinaId is not (SkupinaSadje or SkupinaZelenjava)) return null;
        var vnos = IzKoledarja(zivilo.Ime);
        return vnos is not null && vnos.Meseci.Contains(mesec) ? VirKoledar : null;
    }

    // razpon čez novo leto (npr. 11–2) vsebuje 11, 12, 1 in 2
    public static bool VRazponu(int mesec, int od, int @do) =>
        od <= @do ? mesec >= od && mesec <= @do : mesec >= od || mesec <= @do;

    // najdaljši koren, s katerim se začne katera od besed v imenu ("bučke" -> "bučk", ne "buč")
    public static Vnos? IzKoledarja(string ime)
    {
        var besede = ime.ToLowerInvariant().Split([' ', ',', '-', '(', ')'], StringSplitOptions.RemoveEmptyEntries);
        return Koledar
            .Where(v => besede.Any(b => b.StartsWith(v.Koren, StringComparison.Ordinal)))
            .OrderByDescending(v => v.Koren.Length)
            .FirstOrDefault();
    }

    // imena iz koledarja v vrstnem redu koledarja (najprej sadje, nato zelenjava)
    public static List<string> ImenaVMesecu(int mesec) =>
        Koledar.Where(v => v.Meseci.Contains(mesec)).Select(v => v.Ime).Distinct().ToList();

    public static string ImeMeseca(int mesec) => Meseci[mesec - 1];
}
