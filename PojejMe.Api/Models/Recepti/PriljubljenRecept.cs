using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Models.Recepti;

// UZ-3.10: recept v osebni zbirki priljubljenih uporabnika
// ključ je (UporabnikId, ReceptId), zato je isti recept pri istem uporabniku lahko shranjen samo enkrat
public class PriljubljenRecept
{
    public int UporabnikId { get; set; }
    public Uporabnik Uporabnik { get; set; } = null!;

    public int ReceptId { get; set; }
    public Recept Recept { get; set; } = null!;

    public DateTime DodanoOb { get; set; }
}

// odgovor na POST /api/priljubljeni/{receptId}
public record PriljubljenOdgovor(int ReceptId, string Recept, bool ZeShranjen, DateTime DodanoOb);
