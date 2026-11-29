using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Services;

// UZ-2.4: predlog roka uporabnosti glede na skupino živila (šifrant SkupinaZivil) in lokacijo
// število dni je okvirno (svež izdelek, odprta embalaža); skupine brez pravila nimajo predloga
public static class PredlogRoka
{
    private static readonly Dictionary<(int SkupinaId, Lokacija Lokacija), int> Dni = new()
    {
        [(1, Lokacija.Hladilnik)] = 7,   [(1, Lokacija.Zamrzovalnik)] = 240, [(1, Lokacija.Shramba)] = 5,   // Sadje
        [(2, Lokacija.Hladilnik)] = 7,   [(2, Lokacija.Zamrzovalnik)] = 240, [(2, Lokacija.Shramba)] = 5,   // Zelenjava
        [(3, Lokacija.Hladilnik)] = 5,   [(3, Lokacija.Zamrzovalnik)] = 90,  [(3, Lokacija.Shramba)] = 5,   // Žita
        [(4, Lokacija.Hladilnik)] = 3,   [(4, Lokacija.Zamrzovalnik)] = 180, [(4, Lokacija.Shramba)] = 365, // Stročnice
        [(5, Lokacija.Hladilnik)] = 5,   [(5, Lokacija.Zamrzovalnik)] = 90,                                 // Mleko
        [(6, Lokacija.Hladilnik)] = 2,   [(6, Lokacija.Zamrzovalnik)] = 180,                                // Meso
        [(7, Lokacija.Hladilnik)] = 1,   [(7, Lokacija.Zamrzovalnik)] = 120,                                // Ribe
        [(8, Lokacija.Hladilnik)] = 21,                                      [(8, Lokacija.Shramba)] = 14,  // Jajca
        [(9, Lokacija.Hladilnik)] = 180, [(9, Lokacija.Zamrzovalnik)] = 365, [(9, Lokacija.Shramba)] = 120, // Oreščki
        // 10 Olja, 11 Sladkarije, 12 Pijače, 13 Začimbe, 14 Drugo: rok je zelo različen, zato brez predloga
    };

    // število dni za skupino in lokacijo ali null, če pravila ni
    public static int? DniZa(int skupinaId, Lokacija lokacija) =>
        Dni.TryGetValue((skupinaId, lokacija), out var d) ? d : null;

    // predlagan datum: danes (po slovenskem času) + število dni
    public static DateOnly? Datum(int skupinaId, Lokacija lokacija, DateOnly danes) =>
        DniZa(skupinaId, lokacija) is int d ? danes.AddDays(d) : null;

    // UZ-2.10: kam gre živilo, če lokacija ni podana (hitro pokvarljivo v hladilnik, ostalo v shrambo)
    private static readonly HashSet<int> VHladilnik = [5, 6, 7, 8]; // mleko, meso, ribe, jajca

    public static Lokacija PrivzetaLokacija(int skupinaId) =>
        VHladilnik.Contains(skupinaId) ? Lokacija.Hladilnik : Lokacija.Shramba;
}
