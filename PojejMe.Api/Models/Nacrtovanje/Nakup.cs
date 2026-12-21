using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.4: nakup hrane, ki ga je plačal član gospodinjstva
// skupen nakup si razdelijo vsi člani, osebnega (npr. osebno živilo iz UZ-4.3) nosi samo plačnik
// živilo, količina in enota niso obvezni (npr. "tedenski nakup na tržnici"); če so vpisani,
// se iz njih oceni cena živila za UZ-4.5
public class Nakup
{
    public int Id { get; set; }

    public int GospodinjstvoId { get; set; }
    public Gospodinjstvo Gospodinjstvo { get; set; } = null!;

    public int PlacnikId { get; set; }
    public Uporabnik Placnik { get; set; } = null!;

    public string Opis { get; set; } = "";

    public int? ZiviloId { get; set; }
    public Zivilo? Zivilo { get; set; }
    public decimal? Kolicina { get; set; }
    public Enota? Enota { get; set; }

    // cena v evrih za celotno količino
    public decimal Cena { get; set; }
    public DateOnly Datum { get; set; }
    public bool Skupen { get; set; }

    public DateTime DodanoOb { get; set; }
}
