using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Models.Nacrtovanje;

public enum StanjeViska { Objavljen, Rezerviran, Prevzet, Preklican }

// UZ-4.8: višek hrane iz shrambe, ki ga gospodinjstvo ponudi drugim uporabnikom
// ob objavi ostane v shrambi; ob prevzemu se odšteje iz shrambe darovalca (dogodek Podarjeno)
// in doda v shrambo gospodinjstva, ki ga je rezerviralo
public class Visek
{
    public int Id { get; set; }

    public int GospodinjstvoId { get; set; }
    public Gospodinjstvo Gospodinjstvo { get; set; } = null!;

    public int ObjavilId { get; set; }
    public Uporabnik Objavil { get; set; } = null!;

    // zaloga, iz katere je višek; null, če je zaloga medtem izginila iz shrambe
    public int? ZalogaId { get; set; }
    public ZalogaShrambe? Zaloga { get; set; }

    public int ZiviloId { get; set; }
    public Zivilo Zivilo { get; set; } = null!;

    public decimal Kolicina { get; set; }
    public Enota Enota { get; set; }
    public DateOnly? RokUporabnosti { get; set; }

    public string? Opis { get; set; }
    public string? KrajPrevzema { get; set; }

    public StanjeViska Stanje { get; set; }
    public DateTime ObjavljenoOb { get; set; }

    public int? RezerviralId { get; set; }
    public Uporabnik? Rezerviral { get; set; }
    public DateTime? RezerviranoOb { get; set; }
    public DateTime? PrevzetoOb { get; set; }
}
