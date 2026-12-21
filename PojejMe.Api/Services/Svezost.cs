namespace PojejMe.Api.Services;

// UZ-2.6: oznaka svežosti glede na rok uporabnosti
public enum OznakaRoka { Sveze, KmaluPotece, Poteklo }

public static class Svezost
{
    // koliko dni pred rokom je živilo že »kmalu poteče« (danes in naslednji 3 dnevi)
    public const int MejaKmaluPotece = 3;

    private static readonly TimeZoneInfo Slovenija = NajdiCasovniPas("Europe/Ljubljana");

    // današnji datum po slovenskem času; strežnik na Azuru teče v UTC, zato bi bil med polnočjo
    // in 1h (2h poleti) sicer še včerajšnji dan
    public static DateOnly Danes() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Slovenija));

    // dan (po slovenskem času), na katerega se je zgodil dogodek, zapisan v UTC (UZ-4.9)
    public static DateOnly Datum(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Slovenija));

    // slovenski lokalni čas -> UTC (za izvoz v koledar, UZ-4.10)
    public static DateTime VUtc(DateOnly datum, TimeOnly cas) =>
        TimeZoneInfo.ConvertTimeToUtc(datum.ToDateTime(cas, DateTimeKind.Unspecified), Slovenija);

    public static int? DniDoRoka(DateOnly? rok, DateOnly danes) =>
        rok is null ? null : rok.Value.DayNumber - danes.DayNumber;

    public static OznakaRoka? Oznaka(DateOnly? rok, DateOnly danes) => DniDoRoka(rok, danes) switch
    {
        null => null,                                 // brez roka: brez oznake
        < 0 => OznakaRoka.Poteklo,                    // rok je že mimo
        <= MejaKmaluPotece => OznakaRoka.KmaluPotece, // danes ali v naslednjih 3 dneh
        _ => OznakaRoka.Sveze
    };

    public static string? Barva(OznakaRoka? oznaka) => oznaka switch
    {
        OznakaRoka.Sveze => "zelena",
        OznakaRoka.KmaluPotece => "rumena",
        OznakaRoka.Poteklo => "rdeca",
        _ => null
    };

    // če strežnik časovnega pasu ne pozna (npr. slika brez podatkov o pasovih), uporabimo UTC
    public static TimeZoneInfo NajdiCasovniPas(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }
}
