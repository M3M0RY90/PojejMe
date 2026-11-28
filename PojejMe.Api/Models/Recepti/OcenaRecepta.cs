using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Models.Recepti;

// UZ-3.9: ocena (1–5) in/ali komentar uporabnika pod receptom
public class OcenaRecepta
{
    public int Id { get; set; }

    public int ReceptId { get; set; }
    public Recept Recept { get; set; } = null!;

    public int UporabnikId { get; set; }
    public Uporabnik Uporabnik { get; set; } = null!;

    // obe polji sta neobvezni, vsaj eno mora biti izpolnjeno
    public int? Ocena { get; set; }
    public string? Komentar { get; set; }

    public DateTime UstvarjenoOb { get; set; }
}
