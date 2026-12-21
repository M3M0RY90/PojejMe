using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.1: kar pošlje član gospodinjstva pri dodajanju (POST) ali urejanju (PUT) obroka v jedilniku
public class ObrokVnos
{
    [Required(ErrorMessage = "Datum je obvezen.")]
    public DateOnly? Datum { get; set; }

    [Required(ErrorMessage = "Vrsta obroka je obvezna (Zajtrk, Malica, Kosilo, Vecerja).")]
    public VrstaObroka? Obrok { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Izberi recept.")]
    public int ReceptId { get; set; }

    // privzeto toliko porcij, kot jih ima recept
    [Range(1, 50, ErrorMessage = "Število porcij mora biti med 1 in 50.")]
    public int? SteviloPorcij { get; set; }

    [StringLength(200, ErrorMessage = "Opomba je lahko dolga največ 200 znakov.")]
    public string? Opomba { get; set; }
}

public record ObrokOdgovor(
    int Id,
    DateOnly Datum,
    VrstaObroka Obrok,
    int ReceptId,
    string Recept,
    int SteviloPorcij,
    string? Opomba,
    string Dodal)
{
    public static ObrokOdgovor Iz(ObrokJedilnika o) =>
        new(o.Id, o.Datum, o.Obrok, o.ReceptId, o.Recept.Ime, o.SteviloPorcij, o.Opomba, o.Dodal.Ime);
}

// en dan jedilnika: obroki in kdo kuha (UZ-4.2)
public record DanJedilnika(DateOnly Datum, string Dan, List<ObrokOdgovor> Obroki, List<DezurstvoOdgovor> Kuhanje);

// GET /api/jedilnik?teden=2026-11-30: teden je vedno od ponedeljka do nedelje
public record JedilnikOdgovor(DateOnly Od, DateOnly Do, int SteviloObrokov, List<DanJedilnika> Dnevi);

// POST /api/jedilnik/kopiraj: obroke iz enega tedna prepiše v drugega (dan v tednu ostane enak)
public class KopiranjeVnos
{
    [Required(ErrorMessage = "Teden, iz katerega kopiraš, je obvezen.")]
    public DateOnly? IzTedna { get; set; }

    [Required(ErrorMessage = "Teden, v katerega kopiraš, je obvezen.")]
    public DateOnly? VTeden { get; set; }

    // true: obstoječe obroke ciljnega tedna najprej odstranimo; false: dodamo zraven (brez podvajanja)
    public bool Zamenjaj { get; set; }

    // UZ-4.2: skopiraj tudi razpored kuhanja (samo za proste termine)
    public bool SKuhanjem { get; set; }
}

public record KopiranjeOdgovor(DateOnly Od, DateOnly Do, int Kopirano, int Preskoceno, int KopiranoKuhanj, string Sporocilo);
