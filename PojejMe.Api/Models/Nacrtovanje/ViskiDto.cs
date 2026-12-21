using System.ComponentModel.DataAnnotations;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.8: POST /api/viski -> objavi višek iz shrambe (brez količine: celotna zaloga)
public class VisekVnos
{
    [Range(1, int.MaxValue, ErrorMessage = "Izberi zalogo iz shrambe.")]
    public int ZalogaId { get; set; }

    [Range(0.01, 100000, ErrorMessage = "Količina mora biti večja od 0.")]
    public decimal? Kolicina { get; set; }

    [StringLength(500, ErrorMessage = "Opis je lahko dolg največ 500 znakov.")]
    public string? Opis { get; set; }

    [StringLength(200, ErrorMessage = "Kraj prevzema je lahko dolg največ 200 znakov.")]
    public string? KrajPrevzema { get; set; }
}

public record VisekOdgovor(
    int Id,
    int ZiviloId,
    string Zivilo,
    decimal Kolicina,
    Enota Enota,
    DateOnly? RokUporabnosti,
    int? DniDoRoka,
    string? Opis,
    string? KrajPrevzema,
    StanjeViska Stanje,
    string Objavil,
    string Gospodinjstvo,
    bool NasVisek,
    string? Rezerviral,
    DateTime ObjavljenoOb,
    DateTime? RezerviranoOb,
    DateTime? PrevzetoOb)
{
    public static VisekOdgovor Iz(Visek v, int mojeGospodinjstvoId) => new(
        v.Id, v.ZiviloId, v.Zivilo.Ime, v.Kolicina, v.Enota, v.RokUporabnosti,
        Svezost.DniDoRoka(v.RokUporabnosti, Svezost.Danes()), v.Opis, v.KrajPrevzema, v.Stanje,
        v.Objavil.Ime, v.Gospodinjstvo.Ime, v.GospodinjstvoId == mojeGospodinjstvoId, v.Rezerviral?.Ime,
        v.ObjavljenoOb, v.RezerviranoOb, v.PrevzetoOb);
}

// GET /api/viski/moji: kar je objavilo moje gospodinjstvo in kar sem rezerviral jaz
public record MojiViskiOdgovor(List<VisekOdgovor> Objavljeni, List<VisekOdgovor> Rezervirani);

public record VisekSporocilo(VisekOdgovor Visek, string Sporocilo);
