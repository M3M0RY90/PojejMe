using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Recepti;

// UZ-3.9: kar pošlje uporabnik pri POST /api/recepti/{id}/ocene
public class OcenaVnos
{
    [Range(1, 5, ErrorMessage = "Ocena mora biti med 1 in 5.")]
    public int? Ocena { get; set; }

    [StringLength(1000, ErrorMessage = "Komentar je lahko dolg največ 1000 znakov.")]
    public string? Komentar { get; set; }
}

public record OcenaOdgovor(int Id, int UporabnikId, string Uporabnik, int? Ocena, string? Komentar, DateTime UstvarjenoOb)
{
    public static OcenaOdgovor Iz(OcenaRecepta o) =>
        new(o.Id, o.UporabnikId, o.Uporabnik.Ime, o.Ocena, o.Komentar, o.UstvarjenoOb);
}

// GET /api/recepti/{id}/ocene: povprečje upošteva zadnjo oceno vsakega uporabnika
public record OceneReceptaOdgovor(
    int ReceptId,
    string Recept,
    decimal? PovprecnaOcena,
    int SteviloOcen,
    List<OcenaOdgovor> Mnenja);
