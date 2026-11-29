namespace PojejMe.Api.Services;

public enum KategorijaHrane { Sadje, Zelenjava, Beljakovine, Predelana, Drugo }

// UZ-1.7: preslikava 14 skupin živil (šifrant SkupinaZivil) v štiri kategorije uravnoteženosti
// skupine, ki jih ne uvrstimo nikamor (olja, pijače, začimbe, drugo), štejejo kot "Drugo"
public static class KategorijeHrane
{
    private static readonly Dictionary<int, KategorijaHrane> PoSkupini = new()
    {
        [1] = KategorijaHrane.Sadje,       // Sadje
        [2] = KategorijaHrane.Zelenjava,   // Zelenjava
        [3] = KategorijaHrane.Predelana,   // Žita in žitni izdelki (kruh, testenine, kosmiči)
        [4] = KategorijaHrane.Beljakovine, // Stročnice
        [5] = KategorijaHrane.Beljakovine, // Mleko in mlečni izdelki
        [6] = KategorijaHrane.Beljakovine, // Meso in mesni izdelki
        [7] = KategorijaHrane.Beljakovine, // Ribe in morski sadeži
        [8] = KategorijaHrane.Beljakovine, // Jajca
        [9] = KategorijaHrane.Beljakovine, // Oreščki in semena
        [11] = KategorijaHrane.Predelana,  // Sladkor in sladkarije
    };

    public static KategorijaHrane Iz(int skupinaId) =>
        PoSkupini.TryGetValue(skupinaId, out var k) ? k : KategorijaHrane.Drugo;

    // celoštevilski odstotki, ki se vedno seštejejo v 100 (metoda največjih ostankov)
    public static int[] Odstotki(int[] stevila)
    {
        var skupaj = stevila.Sum();
        if (skupaj == 0) return new int[stevila.Length];

        var osnova = stevila.Select(s => s * 100 / skupaj).ToArray();
        var manjka = 100 - osnova.Sum();
        var vrstniRed = Enumerable.Range(0, stevila.Length)
            .OrderByDescending(i => stevila[i] * 100 % skupaj)
            .ThenBy(i => i)
            .Take(manjka);
        foreach (var i in vrstniRed) osnova[i]++;
        return osnova;
    }
}
