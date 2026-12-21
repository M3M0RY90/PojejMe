using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Services;

// UZ-4.6 Nadomestki sestavin: za sestavino, ki je v shrambi ni (dovolj) ali vsebuje alergen uporabnika (UZ-1.2),
// predlaga nadomestke. Najprej pare iz baze nadomestkov (ureja administrator), nato živila iste skupine,
// ki jih gospodinjstvo že ima v shrambi. Nadomestki z alergeni uporabnika se nikoli ne predlagajo.
public static class NadomestkiSestavin
{
    public const string VirBaza = "priporočen nadomestek";
    public const string VirShramba = "iz shrambe (ista skupina živil)";

    public static List<NadomestkiSestavine> Predlagaj(Recept recept, HashSet<int> alergeni,
        List<NadomestekZivila> pari, List<ZalogaShrambe> zaloge, bool vse, int najvec = 5)
    {
        var rezultat = new List<NadomestkiSestavine>();

        foreach (var s in recept.Sestavine.OrderBy(s => s.Id))
        {
            var razlogi = new List<string>();
            foreach (var a in s.Zivilo.Alergeni.Where(a => alergeni.Contains(a.Id)).OrderBy(a => a.Id))
                razlogi.Add($"vsebuje alergen: {a.Ime}");

            var vShrambi = ReceptiIzShrambe.KolicinaVShrambi(zaloge, s.ZiviloId, s.Enota);
            if (vShrambi < s.Kolicina)
                razlogi.Add(vShrambi == 0 ? "ni v shrambi" : $"v shrambi je samo {vShrambi:0.##} {s.Enota}");

            if (razlogi.Count == 0 && !vse) continue;

            var predlogi = new List<PredlogNadomestka>();

            // 1) pari iz baze nadomestkov
            foreach (var par in pari.Where(p => p.ZiviloId == s.ZiviloId))
                Dodaj(predlogi, par.Nadomestek, par.Razmerje, VirBaza, par.Opomba);

            // 2) živila iste skupine iz shrambe (razmerje 1 : 1)
            foreach (var z in zaloge.Select(z => z.Zivilo).Where(z => z is not null).DistinctBy(z => z.Id)
                         .Where(z => z.SkupinaId == s.Zivilo.SkupinaId && z.Id != s.ZiviloId)
                         .OrderBy(z => z.Ime))
                Dodaj(predlogi, z, 1, VirShramba, null);

            rezultat.Add(new NadomestkiSestavine(s.ZiviloId, s.Zivilo.Ime, s.Kolicina, s.Enota, razlogi,
                predlogi
                    // priporočeni najprej, med njimi tisti, ki jih je doma dovolj
                    .OrderBy(p => p.Vir == VirBaza ? 0 : 1)
                    .ThenByDescending(p => p.VShrambi)
                    .Take(najvec)
                    .ToList()));

            void Dodaj(List<PredlogNadomestka> seznam, Zivilo nadomestek, decimal razmerje, string vir, string? opomba)
            {
                if (seznam.Any(p => p.ZiviloId == nadomestek.Id)) return;
                if (nadomestek.Alergeni.Any(a => alergeni.Contains(a.Id))) return;

                var potrebno = Math.Round(s.Kolicina * razmerje, 2);
                var naVoljo = Math.Round(ReceptiIzShrambe.KolicinaVShrambi(zaloge, nadomestek.Id, s.Enota), 2);
                seznam.Add(new PredlogNadomestka(nadomestek.Id, nadomestek.Ime, potrebno, s.Enota, razmerje,
                    naVoljo >= potrebno, naVoljo, vir, opomba));
            }
        }

        return rezultat;
    }
}
