using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Models.Obvestila;

// UZ-1.9: obvestilo uporabniku, da živilu v shrambi poteče rok uporabnosti
// ZalogaId je navaden stolpec (brez tujega ključa), ker zapis zaloge po porabi izgine, obvestilo pa ostane
// par (UporabnikId, ZalogaId) je enoličen, zato se obvestilo za isto živilo ne podvaja
public class Obvestilo
{
    public int Id { get; set; }

    public int UporabnikId { get; set; }
    public Uporabnik Uporabnik { get; set; } = null!;

    public int ZalogaId { get; set; }
    public string Zivilo { get; set; } = "";
    public DateOnly RokUporabnosti { get; set; }
    public string Sporocilo { get; set; } = "";

    public DateTime UstvarjenoOb { get; set; }
    public bool Prebrano { get; set; }
    public bool EpostaPoslana { get; set; }
}
