using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Shramba;

// nakupovalni seznam gospodinjstva (osnovna različica iz UZ-3.8, UZ-2.9 doda ročni vnos in samodejno dodajanje)
public class PostavkaNakupovalnegaSeznama
{
    public int Id { get; set; }
    public int GospodinjstvoId { get; set; }

    public int ZiviloId { get; set; }
    public Zivilo Zivilo { get; set; } = null!;

    public decimal Kolicina { get; set; }
    public Enota Enota { get; set; }

    public DateTime DodanoOb { get; set; }

    // UZ-3.8: iz katerega recepta je bila postavka dodana (null pri ročnem vnosu)
    public int? IzReceptaId { get; set; }

    // UZ-2.9: true, če je postavko dodal sistem, ker je živila v shrambi zmanjkalo
    public bool Samodejno { get; set; }
}

// UZ-2.9 ročni vnos na seznam
public class PostavkaSeznamaVnos
{
    [Range(1, int.MaxValue, ErrorMessage = "Izberi živilo iz baze.")]
    public int ZiviloId { get; set; }

    [Range(0.01, 100000, ErrorMessage = "Količina mora biti večja od 0.")]
    public decimal Kolicina { get; set; }

    [Required]
    public Enota? Enota { get; set; }
}

public record PostavkaSeznamaOdgovor(
    int Id,
    int ZiviloId,
    string Zivilo,
    decimal Kolicina,
    Enota Enota,
    int? IzReceptaId,
    bool Samodejno,
    DateTime DodanoOb)
{
    public static PostavkaSeznamaOdgovor Iz(PostavkaNakupovalnegaSeznama p) =>
        new(p.Id, p.ZiviloId, p.Zivilo.Ime, p.Kolicina, p.Enota, p.IzReceptaId, p.Samodejno, p.DodanoOb);
}
