using PojejMe.Api.Models.Nacrtovanje;
using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Services;

// UZ-4.5 Prilagoditev receptov proračunu: ocena cene recepta iz cen živil.
// Cena živila: povprečje zadnjih nakupov gospodinjstva (UZ-4.4, s količino), sicer okvirna cena iz baze živil.
// Upošteva se shramba: kar je že doma, ni treba kupiti (ZaNakup).
public static class Cene
{
    public const int UpostevanihNakupov = 5;

    // cena na gram (tudi ml) in na kos
    public record CenaZivila(decimal? NaGram, decimal? NaKos, string Vir);

    public static Dictionary<int, CenaZivila> Oceni(IEnumerable<Zivilo> zivila, List<Nakup> nakupi)
    {
        var cene = new Dictionary<int, CenaZivila>();
        foreach (var z in zivila.DistinctBy(z => z.Id))
        {
            var zadnji = nakupi
                .Where(n => n.ZiviloId == z.Id && n.Kolicina > 0 && n.Enota is not null)
                .OrderByDescending(n => n.Datum).ThenByDescending(n => n.Id)
                .Take(UpostevanihNakupov)
                .ToList();

            // povprečje, uteženo s količino: skupna cena / skupna količina
            var vGramih = zadnji.Where(n => n.Enota != Enota.kos).ToList();
            var vKosih = zadnji.Where(n => n.Enota == Enota.kos).ToList();
            decimal? naGram = vGramih.Count == 0 ? null
                : vGramih.Sum(n => n.Cena) / vGramih.Sum(n => Enote.VGrame(n.Kolicina!.Value, n.Enota!.Value)!.Value);
            decimal? naKos = vKosih.Count == 0 ? null : vKosih.Sum(n => n.Cena) / vKosih.Sum(n => n.Kolicina!.Value);

            var izNakupov = naGram is not null || naKos is not null;
            naGram ??= z.CenaNaKg / 1000;
            naKos ??= z.CenaNaKos;

            var vir = izNakupov ? "nakupi gospodinjstva"
                : naGram is not null || naKos is not null ? "okvirna cena" : "ni podatka";
            cene[z.Id] = new CenaZivila(naGram, naKos, vir);
        }
        return cene;
    }

    // cena količine v dani enoti; null, če cene za to vrsto enote ni (npr. cena na kg, recept v kosih)
    public static decimal? CenaKolicine(CenaZivila? cena, decimal kolicina, Enota enota)
    {
        if (cena is null) return null;
        if (enota == Enota.kos) return cena.NaKos * kolicina;
        var grami = Enote.VGrame(kolicina, enota);
        return cena.NaGram * grami;
    }

    public static CenaRecepta OceniRecept(Recept recept, int porcije, Dictionary<int, CenaZivila> cene,
        List<ZalogaShrambe> zaloge)
    {
        var skaliran = Jedilnik.ZaPorcije(recept, porcije);
        var sestavine = new List<CenaSestavine>();

        foreach (var s in skaliran.Sestavine.OrderBy(s => s.Id))
        {
            var vShrambi = Math.Round(ReceptiIzShrambe.KolicinaVShrambi(zaloge, s.ZiviloId, s.Enota), 2);
            var dokupiti = Math.Max(s.Kolicina - vShrambi, 0);
            var cena = cene.GetValueOrDefault(s.ZiviloId);
            var celotna = CenaKolicine(cena, s.Kolicina, s.Enota);
            var dokup = dokupiti == 0 ? 0 : CenaKolicine(cena, dokupiti, s.Enota);

            sestavine.Add(new CenaSestavine(s.ZiviloId, s.Zivilo.Ime, s.Kolicina, s.Enota,
                Math.Min(vShrambi, s.Kolicina), dokupiti, Zaokrozi(celotna), Zaokrozi(dokup),
                celotna is null ? "ni podatka" : cena!.Vir));
        }

        var brezCene = sestavine.Where(s => s.Cena is null).Select(s => s.Zivilo).ToList();
        decimal? skupaj = brezCene.Count == 0 ? sestavine.Sum(s => s.Cena!.Value) : null;
        // ZaNakup je znan, če poznamo ceno vsega, kar je treba kupiti (cena živil iz shrambe ni pomembna)
        decimal? zaNakup = sestavine.All(s => s.CenaDokupa is not null) ? sestavine.Sum(s => s.CenaDokupa!.Value) : null;

        return new CenaRecepta(recept.Id, recept.Ime, porcije, skupaj,
            skupaj is null ? null : Zaokrozi(skupaj / Math.Max(porcije, 1)), zaNakup, brezCene, sestavine);
    }

    // cenejši nadomestki (UZ-4.6) za sestavine, ki jih je treba kupiti
    public static List<CenejsiNadomestek> CenejsiNadomestki(CenaRecepta ocena, List<NadomestekZivila> pari,
        Dictionary<int, CenaZivila> cene, List<ZalogaShrambe> zaloge, HashSet<int> alergeni)
    {
        var rezultat = new List<CenejsiNadomestek>();
        foreach (var s in ocena.Sestavine.Where(s => s.Dokupiti > 0 && s.CenaDokupa > 0))
        {
            foreach (var par in pari.Where(p => p.ZiviloId == s.ZiviloId))
            {
                if (par.Nadomestek.Alergeni.Any(a => alergeni.Contains(a.Id))) continue;

                var potrebno = Math.Round(s.Dokupiti * par.Razmerje, 2);
                var vShrambi = ReceptiIzShrambe.KolicinaVShrambi(zaloge, par.NadomestekId, s.Enota);
                var manjka = Math.Max(potrebno - vShrambi, 0);
                var cenaNadomestka = manjka == 0 ? 0 : CenaKolicine(cene.GetValueOrDefault(par.NadomestekId), manjka, s.Enota);
                if (cenaNadomestka is null || cenaNadomestka >= s.CenaDokupa) continue;

                var zaokrozena = Zaokrozi(cenaNadomestka)!.Value;
                rezultat.Add(new CenejsiNadomestek(s.ZiviloId, s.Zivilo, par.NadomestekId, par.Nadomestek.Ime,
                    potrebno, s.Enota, s.CenaDokupa!.Value, zaokrozena, s.CenaDokupa!.Value - zaokrozena, manjka == 0));
            }
        }
        return rezultat.OrderByDescending(n => n.Prihranek).ToList();
    }

    public static decimal? Zaokrozi(decimal? znesek) =>
        znesek is null ? null : Math.Round(znesek.Value, 2, MidpointRounding.AwayFromZero);
}
