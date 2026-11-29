using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Obvestila;

public record ObvestiloOdgovor(
    int Id, string Zivilo, DateOnly RokUporabnosti, string Sporocilo, bool Prebrano, DateTime UstvarjenoOb)
{
    public static ObvestiloOdgovor Iz(Obvestilo o) =>
        new(o.Id, o.Zivilo, o.RokUporabnosti, o.Sporocilo, o.Prebrano, o.UstvarjenoOb);
}

// kolikšen del shrambe sproži obvestilo in ali želi uporabnik še e-pošto
public class NastavitveVnos
{
    [Range(1, 30, ErrorMessage = "Število dni vnaprej mora biti od 1 do 30.")]
    public int DniVnaprej { get; set; }

    public bool EPosta { get; set; }
}

public record NastavitveOdgovor(int DniVnaprej, bool EPosta);
