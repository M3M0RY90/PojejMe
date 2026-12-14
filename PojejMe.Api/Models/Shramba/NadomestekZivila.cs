namespace PojejMe.Api.Models.Shramba;

// UZ-4.6: primeren nadomestek živila (npr. maslo -> margarina, mleko -> ovseni napitek)
// Razmerje pove, koliko nadomestka uporabiš namesto 1 enote živila (npr. 0,8 = 80 g olja namesto 100 g masla)
// ureja ga administrator, tako kot bazo živil (UZ-2.1)
public class NadomestekZivila
{
    public int Id { get; set; }

    public int ZiviloId { get; set; }
    public Zivilo Zivilo { get; set; } = null!;

    public int NadomestekId { get; set; }
    public Zivilo Nadomestek { get; set; } = null!;

    public decimal Razmerje { get; set; } = 1;
    public string? Opomba { get; set; }
}
