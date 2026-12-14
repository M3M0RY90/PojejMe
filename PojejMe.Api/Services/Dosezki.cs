using PojejMe.Api.Models.Nacrtovanje;

namespace PojejMe.Api.Services;

// UZ-4.9 Točke, nizi brez zavržkov in značke. Nič se ne shranjuje: vse se izračuna iz obstoječih zapisov
// (priprave receptov UZ-3.7, poraba in zavržki UZ-2.7, priljubljeni UZ-3.10, kuhanje UZ-4.2, viški UZ-4.8),
// zato so točke vedno usklajene s tem, kar se je res zgodilo.
public static class Dosezki
{
    public const int TockSkuhan = 10;
    public const int TockPorabljeno = 2;
    public const int TockZavrzeno = -3;
    public const int TockPodarjen = 15;
    public const int TockPrevzet = 5;
    public const int TockKuhanje = 5;
    public const int TockPriljubljen = 3;
    public const int TockDanBrezZavrzkov = 1;

    // aktivnost enega uporabnika; Zacetek je dan prve aktivnosti (od takrat štejemo dneve brez zavržkov)
    public record Aktivnost(
        int Skuhanih,
        int Porabljenih,
        int Zavrzenih,
        int Podarjenih,
        int Prevzetih,
        int OpravljenihKuhanj,
        int PriljubljenoPriDrugih,
        int Priljubljenih,
        DateOnly? Zacetek,
        IReadOnlyCollection<DateOnly> DneviZavrzkov);

    // trenutni niz: dnevi od zadnjega zavržka (izključno) do danes (vključno); najdaljši: največja vrzel
    public static (int Trenutni, int Najdaljsi) NizBrezZavrzkov(DateOnly danes, DateOnly? zacetek, IEnumerable<DateOnly> dneviZavrzkov)
    {
        if (zacetek is null || zacetek > danes) return (0, 0);

        var zavrzki = dneviZavrzkov.Where(d => d >= zacetek && d <= danes).Distinct().OrderBy(d => d).ToList();
        var meje = new List<DateOnly> { zacetek.Value.AddDays(-1) };
        meje.AddRange(zavrzki);
        meje.Add(danes.AddDays(1));

        var trenutni = danes.DayNumber - meje[^2].DayNumber;
        var najdaljsi = meje.Zip(meje.Skip(1), (a, b) => b.DayNumber - a.DayNumber - 1).Max();
        return (trenutni, najdaljsi);
    }

    public static OsebniDosezki Osebni(int uporabnikId, string ime, Aktivnost a, DateOnly danes)
    {
        var (trenutni, najdaljsi) = NizBrezZavrzkov(danes, a.Zacetek, a.DneviZavrzkov);

        var postavke = new List<PostavkaTock>
        {
            Postavka("Skuhani recepti", a.Skuhanih, TockSkuhan),
            Postavka("Porabljena živila", a.Porabljenih, TockPorabljeno),
            Postavka("Zavržena živila", a.Zavrzenih, TockZavrzeno),
            Postavka("Podarjeni viški", a.Podarjenih, TockPodarjen),
            Postavka("Prevzeti viški", a.Prevzetih, TockPrevzet),
            Postavka("Opravljena kuhanja", a.OpravljenihKuhanj, TockKuhanje),
            Postavka("Moji recepti med priljubljenimi drugih", a.PriljubljenoPriDrugih, TockPriljubljen),
            Postavka("Zaporedni dnevi brez zavržkov", trenutni, TockDanBrezZavrzkov)
        };

        var znacke = new List<Znacka>
        {
            Nova("prvi-recept", "Prvi obrok", "Skuhaj prvi recept.", a.Skuhanih, 1),
            Nova("kuharski-mojster", "Kuharski mojster", "Skuhaj 25 receptov.", a.Skuhanih, 25),
            Nova("teden-brez-zavrzkov", "Teden brez zavržkov", "7 zaporednih dni brez zavržka.", najdaljsi, 7),
            Nova("mesec-brez-zavrzkov", "Mesec brez zavržkov", "30 zaporednih dni brez zavržka.", najdaljsi, 30),
            Nova("zbiratelj", "Zbiratelj receptov", "Shrani 10 receptov med priljubljene.", a.Priljubljenih, 10),
            Nova("priljubljen-avtor", "Priljubljen avtor", "Tvoje recepte so drugi 3-krat shranili med priljubljene.", a.PriljubljenoPriDrugih, 3),
            Nova("dobrotnik", "Dobrotnik", "Podari prvi višek hrane.", a.Podarjenih, 1),
            Nova("resevalec-hrane", "Reševalec hrane", "Prevzemi 3 viške drugih gospodinjstev.", a.Prevzetih, 3),
            Nova("zanesljiv-kuhar", "Zanesljiv kuhar", "Opravi 10 dodeljenih kuhanj.", a.OpravljenihKuhanj, 10)
        };

        // zavržki točke zmanjšajo, a skupaj nikoli ne gremo pod 0
        var tocke = Math.Max(postavke.Sum(p => p.Tocke), 0);
        return new OsebniDosezki(uporabnikId, ime, tocke, trenutni, najdaljsi, postavke, znacke);
    }

    public static List<Znacka> ZnackeGospodinjstva(int najdaljsiNiz, int najvecObrokovVTednu, int clanovSKuhanjem,
        int clanov, int podarjenihViskov, int nakupov) =>
    [
        Nova("gospodinjstvo-teden-brez-zavrzkov", "Skupaj brez zavržkov", "Gospodinjstvo 7 zaporednih dni brez zavržka.", najdaljsiNiz, 7),
        Nova("gospodinjstvo-mesec-brez-zavrzkov", "Mesec brez zavržkov", "Gospodinjstvo 30 zaporednih dni brez zavržka.", najdaljsiNiz, 30),
        Nova("nacrtovalci", "Načrtovalci", "V enem tednu načrtujte vsaj 7 obrokov.", najvecObrokovVTednu, 7),
        Nova("skupna-kuhinja", "Skupna kuhinja", "Vsak član gospodinjstva ima vsaj eno kuhanje.", clanovSKuhanjem, Math.Max(clanov, 2)),
        Nova("deljenje-je-skrb", "Deljenje je skrb", "Podarite 5 viškov hrane.", podarjenihViskov, 5),
        Nova("knjigovodje", "Knjigovodje", "Zabeležite 10 nakupov hrane.", nakupov, 10)
    ];

    private static PostavkaTock Postavka(string opis, int stevilo, int naEnoto) => new(opis, stevilo, naEnoto, stevilo * naEnoto);

    private static Znacka Nova(string koda, string ime, string opis, int napredek, int cilj) =>
        new(koda, ime, opis, napredek >= cilj, Math.Min(napredek, cilj), cilj);
}
