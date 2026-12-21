using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Shramba;

// podatki, ki jih administrator pošlje pri dodajanju ali urejanju živila
// [Range(0, ...)] zavrne negativne hranilne vrednosti še preden pridemo v kontroler (odgovor 400)
public class ZiviloVnos
{
    [Required, StringLength(100, MinimumLength = 1)]
    public string Ime { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Izberi skupino živila.")]
    public int SkupinaId { get; set; }

    [Range(0, 900, ErrorMessage = "Energijska vrednost ne sme biti negativna.")]
    public decimal EnergijaKcal { get; set; }

    [Range(0, 100, ErrorMessage = "Vrednost na 100 g mora biti med 0 in 100.")]
    public decimal Beljakovine { get; set; }

    [Range(0, 100, ErrorMessage = "Vrednost na 100 g mora biti med 0 in 100.")]
    public decimal OgljikoviHidrati { get; set; }

    [Range(0, 100, ErrorMessage = "Vrednost na 100 g mora biti med 0 in 100.")]
    public decimal Sladkorji { get; set; }

    [Range(0, 100, ErrorMessage = "Vrednost na 100 g mora biti med 0 in 100.")]
    public decimal Mascobe { get; set; }

    [Range(0, 100, ErrorMessage = "Vrednost na 100 g mora biti med 0 in 100.")]
    public decimal NasiceneMascobe { get; set; }

    [Range(0, 100, ErrorMessage = "Vrednost na 100 g mora biti med 0 in 100.")]
    public decimal Vlaknine { get; set; }

    [Range(0, 100, ErrorMessage = "Vrednost na 100 g mora biti med 0 in 100.")]
    public decimal Sol { get; set; }

    public List<int> AlergenIds { get; set; } = [];

    // UZ-1.6 neobvezna ocena cene: Cena velja za 1 enoto CenaEnota (npr. 2,50 za 1 kg)
    [Range(0, 100000, ErrorMessage = "Cena ne sme biti negativna.")]
    public decimal? Cena { get; set; }

    public Enota? CenaEnota { get; set; }

    // UZ-4.5 okvirni ceni v EUR (neobvezno)
    [Range(0.01, 10000, ErrorMessage = "Cena mora biti večja od 0.")]
    public decimal? CenaNaKg { get; set; }

    [Range(0.01, 10000, ErrorMessage = "Cena mora biti večja od 0.")]
    public decimal? CenaNaKos { get; set; }

    // UZ-4.7 sezona (meseca 1–12, oba vpisana ali nobeden)
    [Range(1, 12, ErrorMessage = "Mesec mora biti med 1 in 12.")]
    public int? SezonaOd { get; set; }

    [Range(1, 12, ErrorMessage = "Mesec mora biti med 1 in 12.")]
    public int? SezonaDo { get; set; }
}

// kar API vrne: namesto samih Id-jev tudi imena skupine in alergenov
public record ZiviloOdgovor(
    int Id,
    string Ime,
    int SkupinaId,
    string Skupina,
    decimal EnergijaKcal,
    decimal Beljakovine,
    decimal OgljikoviHidrati,
    decimal Sladkorji,
    decimal Mascobe,
    decimal NasiceneMascobe,
    decimal Vlaknine,
    decimal Sol,
    List<string> Alergeni,
    decimal? Cena,       // UZ-1.6
    Enota? CenaEnota,    // UZ-1.6
    decimal? CenaNaKg,   // UZ-4.5
    decimal? CenaNaKos,  // UZ-4.5
    int? SezonaOd,       // UZ-4.7
    int? SezonaDo)       // UZ-4.7
{
    public static ZiviloOdgovor Iz(Zivilo z) => new(
        z.Id, z.Ime, z.SkupinaId, z.Skupina.Ime,
        z.EnergijaKcal, z.Beljakovine, z.OgljikoviHidrati, z.Sladkorji,
        z.Mascobe, z.NasiceneMascobe, z.Vlaknine, z.Sol,
        z.Alergeni.OrderBy(a => a.Id).Select(a => a.Ime).ToList(),
        z.Cena, z.CenaEnota,
        z.CenaNaKg, z.CenaNaKos, z.SezonaOd, z.SezonaDo);
}

// UZ-2.8 hranilna vrednost na 100 g
public record HranilaZivila(
    decimal EnergijaKcal, decimal Beljakovine, decimal OgljikoviHidrati, decimal Sladkorji,
    decimal Mascobe, decimal NasiceneMascobe, decimal Vlaknine, decimal Sol);

// Hranila je null, ko ni podatkov; AlergeniIzProfila so alergeni živila, ki jih ima uporabnik v profilu
public record HranilnaVrednostZivilaOdgovor(
    int ZiviloId, string Zivilo, string Skupina, HranilaZivila? Hranila,
    List<string> Alergeni, List<string> AlergeniIzProfila, string? Opozorilo, string? Sporocilo);
