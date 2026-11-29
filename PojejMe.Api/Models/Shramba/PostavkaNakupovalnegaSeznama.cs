using System.ComponentModel.DataAnnotations;

namespace PojejMe.Api.Models.Shramba;

// nakupovalni seznam gospodinjstva (osnovna različica iz UZ-3.8, UZ-2.9 doda ročni vnos in samodejno dodajanje)
public class PostavkaNakupovalnegaSeznama
{
    public int Id { get; set; }
    public int GospodinjstvoId { get; set; }

    // UZ-2.10: izdelek je lahko tudi prosto besedilo (Ime), ki ga v bazi živil ni; tak ima ZiviloId null
    // in ga je treba pred prenosom v shrambo dopolniti z živilom iz baze
    public int? ZiviloId { get; set; }
    public Zivilo? Zivilo { get; set; }
    public string? Ime { get; set; }

    public decimal Kolicina { get; set; }
    public Enota Enota { get; set; }

    public DateTime DodanoOb { get; set; }

    // UZ-3.8: iz katerega recepta je bila postavka dodana (null pri ročnem vnosu)
    public int? IzReceptaId { get; set; }

    // UZ-2.9: true, če je postavko dodal sistem, ker je živila v shrambi zmanjkalo
    public bool Samodejno { get; set; }
}

// UZ-2.9 ročni vnos na seznam: živilo iz baze (ZiviloId) ali prosto besedilo (Ime, UZ-2.10)
public class PostavkaSeznamaVnos
{
    [Range(1, int.MaxValue, ErrorMessage = "Izberi živilo iz baze.")]
    public int? ZiviloId { get; set; }

    [MaxLength(100)]
    public string? Ime { get; set; }

    [Range(0.01, 100000, ErrorMessage = "Količina mora biti večja od 0.")]
    public decimal Kolicina { get; set; }

    [Required]
    public Enota? Enota { get; set; }
}

// UZ-2.10 dopolnitev postavke (npr. izdelku iz prostega besedila izberemo živilo iz baze); prazna polja ostanejo
public class PostavkaSeznamaDopolnitev
{
    [Range(1, int.MaxValue, ErrorMessage = "Izberi živilo iz baze.")]
    public int? ZiviloId { get; set; }

    [Range(0.01, 100000, ErrorMessage = "Količina mora biti večja od 0.")]
    public decimal? Kolicina { get; set; }

    public Enota? Enota { get; set; }
}

public record PostavkaSeznamaOdgovor(
    int Id,
    int? ZiviloId,
    string Zivilo,
    decimal Kolicina,
    Enota Enota,
    int? IzReceptaId,
    bool Samodejno,
    bool VBaziZivil,
    DateTime DodanoOb)
{
    public static PostavkaSeznamaOdgovor Iz(PostavkaNakupovalnegaSeznama p) =>
        new(p.Id, p.ZiviloId, p.Zivilo?.Ime ?? p.Ime ?? "", p.Kolicina, p.Enota, p.IzReceptaId, p.Samodejno,
            p.ZiviloId is not null, p.DodanoOb);
}

// UZ-2.10 prenos označenih postavk v shrambo; Lokacija null = privzeta glede na skupino živila
public class PrenosVShramboVnos
{
    [MinLength(1, ErrorMessage = "Označi vsaj eno postavko.")]
    public List<int> PostavkaIds { get; set; } = [];

    public Lokacija? Lokacija { get; set; }
}

public record PostavkaZaDopolnitev(int Id, string Ime, string Sporocilo);

public record PrenosVShramboOdgovor(
    List<ZalogaOdgovor> Preneseno, List<PostavkaZaDopolnitev> PotrebnaDopolnitev, string Sporocilo);

// UZ-2.3 ocena nakupovalnega seznama
// Problematicna: pogosto zavrženo ali že v shrambi; PredlaganaKolicina: koliko je še treba kupiti (null = ni predloga)
public record OcenaPostavke(
    int Id, int? ZiviloId, string Izdelek, decimal Kolicina, Enota Enota,
    int Zavrzeno30Dni, decimal? VShrambi, decimal? PredlaganaKolicina, bool Problematicna, List<string> Opozorila);

// Tocke in Opis sta null, kadar se ocena ne izračuna (prazen seznam, ni zgodovine zavržkov)
public record OcenaSeznamaOdgovor(int? Tocke, string? Opis, string Sporocilo, List<OcenaPostavke> Postavke);
