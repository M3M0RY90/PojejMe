using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Uporabniki;

// kar uporabnik pošlje pri ustvarjanju gospodinjstva (UZ-1.3)
public class GospodinjstvoVnos
{
    [Required, StringLength(100, MinimumLength = 1, ErrorMessage = "Ime mora imeti od 1 do 100 znakov.")]
    public string Ime { get; set; } = "";
}

// kar uporabnik pošlje, ko se želi pridružiti obstoječemu gospodinjstvu
public class PridruzitevVnos
{
    [Required]
    public string Koda { get; set; } = "";
}

// kateremu članu prenesemo lastništvo (UZ-1.4)
public class PrenosVnos
{
    [Range(1, int.MaxValue, ErrorMessage = "Izberi člana gospodinjstva.")]
    public int UporabnikId { get; set; }
}

public record ClanOdgovor(int Id, string Ime, bool JeLastnik);

// Koda in KodaVeljavnaDo sta prazni, če kode še ni ali je potekla (nova se ustvari s POST /api/gospodinjstvo/koda)
public record GospodinjstvoOdgovor(
    int Id,
    string Ime,
    List<ClanOdgovor> Clani,
    string? Koda,
    DateTime? KodaVeljavnaDo);
