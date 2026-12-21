using System.ComponentModel.DataAnnotations;
using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.4: kar pošlje član pri POST /api/stroski (nakupe lahko beleži tudi pri dodajanju v shrambo, UZ-2.2)
public class NakupVnos
{
    // opis ali živilo: vsaj eno mora biti izpolnjeno
    [StringLength(200, ErrorMessage = "Opis je lahko dolg največ 200 znakov.")]
    public string? Opis { get; set; }

    public int? ZiviloId { get; set; }

    [Range(0.01, 100000, ErrorMessage = "Količina mora biti večja od 0.")]
    public decimal? Kolicina { get; set; }

    public Enota? Enota { get; set; }

    [Required(ErrorMessage = "Cena je obvezna.")]
    [Range(0.01, 100000, ErrorMessage = "Cena mora biti večja od 0.")]
    public decimal? Cena { get; set; }

    // privzeto danes
    public DateOnly? Datum { get; set; }

    // false: osebni nakup, ki ga plača samo plačnik (ne deli se med člane)
    public bool Skupen { get; set; } = true;
}

public record NakupOdgovor(
    int Id,
    string Opis,
    int? ZiviloId,
    string? Zivilo,
    decimal? Kolicina,
    Enota? Enota,
    decimal Cena,
    DateOnly Datum,
    bool Skupen,
    int PlacnikId,
    string Placnik)
{
    public static NakupOdgovor Iz(Nakup n) => new(
        n.Id, n.Opis, n.ZiviloId, n.Zivilo?.Ime, n.Kolicina, n.Enota, n.Cena, n.Datum, n.Skupen,
        n.PlacnikId, n.Placnik.Ime);
}

// Saldo > 0: drugi člani mu dolgujejo; Saldo < 0: on dolguje drugim
public record StrosekClana(
    int UporabnikId,
    string Ime,
    decimal PlacalSkupno,
    decimal DelezSkupnih,
    decimal OsebniStroski,
    decimal Saldo);

// predlagano nakazilo za poravnavo: Od nakaže Komu znesek
public record Poravnava(int OdId, string Od, int KomuId, string Komu, decimal Znesek);

public record StrosekSkupine(string Skupina, decimal Znesek);

// GET /api/stroski/mesecno?mesec=2026-11
public record MesecniStroskiOdgovor(
    string Mesec,
    decimal Skupaj,
    decimal SkupniStroski,
    decimal OsebniStroski,
    int SteviloNakupov,
    decimal SkupajPrejsnjiMesec,
    List<StrosekClana> Clani,
    List<Poravnava> Poravnave,
    List<StrosekSkupine> PoSkupinah);
