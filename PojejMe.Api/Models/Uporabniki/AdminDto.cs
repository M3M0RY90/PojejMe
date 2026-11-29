using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Uporabniki;

// UZ-1.10: kaj administrator vidi o računu (gesla ali njegovega zgoščenega zapisa nikoli ne vračamo)
public record AdminUporabnikOdgovor(
    int Id, string Ime, string? Email, SistemskaVloga Vloga, bool Blokiran, int GospodinjstvoId)
{
    public static AdminUporabnikOdgovor Iz(Uporabnik u) =>
        new(u.Id, u.Ime, u.Email, u.Vloga, u.Blokiran, u.GospodinjstvoId);
}

public class VlogaVnos
{
    [Required]
    public SistemskaVloga? Vloga { get; set; }
}

public class BlokadaVnos
{
    [Required]
    public bool? Blokiran { get; set; }
}
