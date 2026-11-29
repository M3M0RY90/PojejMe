using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Services;

// UZ-2.3 ocena nakupovalnega seznama glede na pretekle zavržke in trenutne zaloge
// čista funkcija (brez baze), zato jo lahko preverimo z enotskimi testi
public static class OcenaSeznama
{
    public const int Obdobje = 30;   // zadnjih 30 dni
    public const int MejaZavrzkov = 2; // vsaj dvakrat zavrženo -> opozorilo

    public static OcenaSeznamaOdgovor Izracunaj(
        List<PostavkaNakupovalnegaSeznama> postavke, List<ZalogaShrambe> zaloge,
        List<DogodekZaloge> zavrzki, DateOnly danes)
    {
        // prazen seznam: ocena se ne izračuna (pogoj 5)
        if (postavke.Count == 0)
            return new(null, null, "Seznam je prazen, ocena se ne izračuna.", []);

        var od = danes.AddDays(-Obdobje);
        var ocene = postavke.Select(p => OceniPostavko(p, zaloge, zavrzki, od)).ToList();

        // gospodinjstvo še nikoli ni nič zavrglo: ocene ni, predlogi glede zaloge pa so vseeno prikazani (pogoj 4)
        if (zavrzki.Count == 0)
            return new(null, null,
                "Ocena še ni na voljo, ker gospodinjstvo še nima zgodovine zavržkov.", ocene);

        var ocenjene = ocene.Where(o => o.ZiviloId is not null).ToList();
        if (ocenjene.Count == 0)
            return new(null, null, "Na seznamu ni izdelkov iz baze živil, ocena se ne izračuna.", ocene);

        var dobre = ocenjene.Count(o => !o.Problematicna);
        var tocke = (int)Math.Round(100m * dobre / ocenjene.Count);
        var (opis, sporocilo) = tocke switch
        {
            100 => ("Dobra", "Dobra ocena: na seznamu ni izdelkov, ki jih pogosto zavržeš ali jih že imaš dovolj."),
            >= 50 => ("Srednja", $"Srednja ocena: {ocenjene.Count - dobre} od {ocenjene.Count} izdelkov je problematičnih."),
            _ => ("Slaba", $"Slaba ocena: {ocenjene.Count - dobre} od {ocenjene.Count} izdelkov je problematičnih.")
        };

        return new(tocke, opis, sporocilo, ocene);
    }

    private static OcenaPostavke OceniPostavko(
        PostavkaNakupovalnegaSeznama p, List<ZalogaShrambe> zaloge, List<DogodekZaloge> zavrzki, DateOnly od)
    {
        var ime = p.Zivilo?.Ime ?? p.Ime ?? "";

        // izdelek iz prostega besedila ni povezan z bazo, zato o njem ne vemo ničesar
        if (p.ZiviloId is null)
            return new(p.Id, null, ime, p.Kolicina, p.Enota, 0, null, null, false,
                ["Izdelka ni v bazi živil, zato ga ni mogoče oceniti."]);

        var opozorila = new List<string>();

        // pogoj 1: kolikokrat je bilo živilo zavrženo v zadnjih 30 dneh
        var zavrzeno = zavrzki.Count(d => d.ZiviloId == p.ZiviloId && Svezost.Datum(d.Cas) >= od);
        if (zavrzeno >= MejaZavrzkov)
            opozorila.Add($"V zadnjih {Obdobje} dneh si ga zavrgel {zavrzeno}-krat. Kupi manj ali ga ne kupi.");

        // pogoj 2: koliko ga je že v shrambi, v enoti postavke (zaloge v nepretvorljivi enoti, npr. kos proti g, izpustimo)
        var istega = zaloge.Where(z => z.ZiviloId == p.ZiviloId).ToList();
        decimal? vShrambi = null;
        decimal? predlog = null;
        if (istega.Count > 0)
        {
            vShrambi = istega.Sum(z => Enote.Pretvori(z.Kolicina, z.Enota, p.Enota) ?? 0);
            if (vShrambi > 0)
            {
                predlog = Math.Max(0, p.Kolicina - vShrambi.Value);
                opozorila.Add(predlog == 0
                    ? $"V shrambi ga imaš že dovolj ({vShrambi:0.##} {p.Enota}), ni ga treba kupiti."
                    : $"V shrambi ga že imaš {vShrambi:0.##} {p.Enota}, dovolj je kupiti {predlog:0.##} {p.Enota}.");
            }
            else
            {
                opozorila.Add("V shrambi ga že imaš, a v drugi enoti, zato količine ni mogoče primerjati.");
            }
        }

        return new(p.Id, p.ZiviloId, ime, p.Kolicina, p.Enota, zavrzeno, vShrambi, predlog,
            opozorila.Count > 0, opozorila);
    }
}
