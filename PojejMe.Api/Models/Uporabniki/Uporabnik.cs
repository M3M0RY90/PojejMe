using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Models.Uporabniki;

// sklop 1 razširja minimalno različico iz sklopa 2 (kdo je dodal živilo, kateremu gospodinjstvu pripada)
// obstoječih lastnosti (Id, Ime, GospodinjstvoId, Gospodinjstvo) ne preimenujte, ker jih uporablja shramba
public class Uporabnik
{
    public int Id { get; set; }
    public string Ime { get; set; } = "";

    // UZ-1.1 prijava: pri testnih uporabnikih (Ana, Bor, Cene) sta prazna, zato se z njimi ni mogoče prijaviti,
    // shramba pa jih še vedno prepozna po glavi X-Uporabnik-Id
    public string? Email { get; set; }
    public string? GesloHash { get; set; }

    // ob vsaki odjavi (in ponastavitvi gesla) se poveča; žeton z manjšo številko ne velja več
    public int ZetonVerzija { get; set; }

    // ponastavitev gesla: v bazi hranimo samo zgoščeno vrednost žetona, tako kot pri geslu
    public string? PonastavitevHash { get; set; }
    public DateTime? PonastavitevPoteceOb { get; set; }

    // UZ-1.2 profil: prehranske omejitve in alergeni uporabnika (povezavi več-na-več, prazen seznam = brez omejitev)
    public List<PrehranskaOmejitev> PrehranskeOmejitve { get; set; } = [];
    public List<Alergen> Alergeni { get; set; } = [];

    // UZ-1.10 sistemska vloga in blokada računa (blokiran uporabnik se ne more prijaviti, njegovi žetoni ne veljajo)
    public SistemskaVloga Vloga { get; set; }
    public bool Blokiran { get; set; }

    // UZ-1.9 obvestila o izteku roka: koliko dni vnaprej opozoriti in ali poslati še e-pošto
    public int ObvestilaDniVnaprej { get; set; } = 3;
    public bool ObvestilaEPosta { get; set; }

    // UZ-1.4 vloge: lastnik gospodinjstva upravlja člane in kodo za povabilo, ostali so člani
    // v gospodinjstvu je vedno natanko en lastnik (pravilo držijo kontrolerji, ne baza)
    public bool JeLastnik { get; set; }

    public int GospodinjstvoId { get; set; }
    public Gospodinjstvo Gospodinjstvo { get; set; } = null!;
}
