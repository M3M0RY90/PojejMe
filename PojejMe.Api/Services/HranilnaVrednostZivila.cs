using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Services;

// UZ-2.8 hranilna vrednost živila in opozorilo za alergene iz uporabnikovega profila
// čista funkcija (brez baze), zato jo lahko preverimo z enotskimi testi
public static class HranilnaVrednostZivila
{
    // alergeniProfila: null = uporabnik ni znan (alergenov ne preverjamo), prazen seznam = profil brez alergenov
    public static HranilnaVrednostZivilaOdgovor Izracunaj(Zivilo z, List<Alergen>? alergeniProfila)
    {
        var alergeni = z.Alergeni.OrderBy(a => a.Id).Select(a => a.Ime).ToList();

        // pogoj 4: administrator ni vnesel nobene vrednosti (vse so 0), zato podatkov ni
        var imaPodatke = z.EnergijaKcal != 0 || z.Beljakovine != 0 || z.OgljikoviHidrati != 0 || z.Sladkorji != 0
            || z.Mascobe != 0 || z.NasiceneMascobe != 0 || z.Vlaknine != 0 || z.Sol != 0;
        var hranila = imaPodatke
            ? new HranilaZivila(z.EnergijaKcal, z.Beljakovine, z.OgljikoviHidrati, z.Sladkorji,
                z.Mascobe, z.NasiceneMascobe, z.Vlaknine, z.Sol)
            : null;

        // pogoji 1–3: presek alergenov živila in profila
        List<string> zadetki = [];
        string? opozorilo = null;
        if (alergeniProfila is not null)
        {
            var izProfila = alergeniProfila.Select(a => a.Id).ToHashSet();
            zadetki = z.Alergeni.Where(a => izProfila.Contains(a.Id)).OrderBy(a => a.Id).Select(a => a.Ime).ToList();
            if (zadetki.Count > 0)
                opozorilo = $"Pozor: {z.Ime} vsebuje alergen iz tvojega profila: {string.Join(", ", zadetki)}.";
        }

        var sporocila = new List<string>();
        if (hranila is null) sporocila.Add("Ni podatkov o hranilni vrednosti.");
        if (alergeniProfila is null)
            sporocila.Add("Za preverjanje alergenov iz profila se prijavi ali pošlji X-Uporabnik-Id.");

        return new(z.Id, z.Ime, z.Skupina?.Ime ?? "", hranila, alergeni, zadetki, opozorilo,
            sporocila.Count > 0 ? string.Join(" ", sporocila) : null);
    }
}
