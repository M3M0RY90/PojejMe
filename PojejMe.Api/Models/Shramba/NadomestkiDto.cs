using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Shramba;

// UZ-4.6: kar administrator pošlje pri POST /api/zivila/{id}/nadomestki
public class NadomestekVnos
{
    [Range(1, int.MaxValue, ErrorMessage = "Izberi živilo, ki je nadomestek.")]
    public int NadomestekId { get; set; }

    // koliko nadomestka uporabiš namesto 1 enote živila
    [Range(0.01, 100, ErrorMessage = "Razmerje mora biti med 0,01 in 100.")]
    public decimal Razmerje { get; set; } = 1;

    [StringLength(200, ErrorMessage = "Opomba je lahko dolga največ 200 znakov.")]
    public string? Opomba { get; set; }

    // true: doda tudi obratni par (nadomestek -> živilo) z obratnim razmerjem
    public bool Obojestransko { get; set; }
}

public record NadomestekOdgovor(int Id, int NadomestekId, string Nadomestek, decimal Razmerje, string? Opomba, List<string> Alergeni)
{
    public static NadomestekOdgovor Iz(NadomestekZivila n) => new(
        n.Id, n.NadomestekId, n.Nadomestek.Ime, n.Razmerje, n.Opomba,
        n.Nadomestek.Alergeni.OrderBy(a => a.Id).Select(a => a.Ime).ToList());
}

// predlog nadomestka za sestavino recepta; Kolicina je že preračunana z razmerjem
public record PredlogNadomestka(
    int ZiviloId,
    string Zivilo,
    decimal Kolicina,
    Enota Enota,
    decimal Razmerje,
    bool VShrambi,
    decimal NaVoljo,
    string Vir,
    string? Opomba);

public record NadomestkiSestavine(
    int ZiviloId,
    string Zivilo,
    decimal Kolicina,
    Enota Enota,
    List<string> Razlogi,
    List<PredlogNadomestka> Predlogi);

// GET /api/recepti/{id}/nadomestki
public record NadomestkiReceptaOdgovor(
    int ReceptId,
    string Recept,
    List<string> UpostevaniAlergeni,
    List<NadomestkiSestavine> Sestavine,
    string Sporocilo);
