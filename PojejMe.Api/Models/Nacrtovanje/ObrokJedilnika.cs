using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Models.Nacrtovanje;

// vrstni red je tudi vrstni red obrokov v dnevu (zajtrk pred malico ...)
public enum VrstaObroka { Zajtrk, Malica, Kosilo, Vecerja }

// UZ-4.1: en obrok v tedenskem jedilniku gospodinjstva (npr. ponedeljek, kosilo: Golaž za 4 osebe)
// isti obrok ima lahko več receptov (npr. juha in glavna jed)
public class ObrokJedilnika
{
    public int Id { get; set; }

    public int GospodinjstvoId { get; set; }
    public Gospodinjstvo Gospodinjstvo { get; set; } = null!;

    public DateOnly Datum { get; set; }
    public VrstaObroka Obrok { get; set; }

    public int ReceptId { get; set; }
    public Recept Recept { get; set; } = null!;

    public int SteviloPorcij { get; set; }
    public string? Opomba { get; set; }

    public int DodalId { get; set; }
    public Uporabnik Dodal { get; set; } = null!;
    public DateTime DodanoOb { get; set; }
}
