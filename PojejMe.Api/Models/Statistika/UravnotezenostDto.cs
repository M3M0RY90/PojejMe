namespace PojejMe.Api.Models.Statistika;

// UZ-1.7 uravnoteženost shrambe: deleži v odstotkih, skupaj vedno 100 (ali 0 pri prazni shrambi)
public record UravnotezenostOdgovor(
    int SkupajZalog, int Sadje, int Zelenjava, int Beljakovine, int Predelana, int Drugo, string? Sporocilo);
