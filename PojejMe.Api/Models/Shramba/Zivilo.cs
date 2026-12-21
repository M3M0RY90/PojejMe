namespace PojejMe.Api.Models.Shramba;

// živilo iz skupne baze živil (šifrant), ki ga ureja administrator
// hranilne vrednosti so na 100 g živila
public class Zivilo
{
    public int Id { get; set; }
    public string Ime { get; set; } = "";

    public int SkupinaId { get; set; }
    public SkupinaZivil Skupina { get; set; } = null!;

    public decimal EnergijaKcal { get; set; }
    public decimal Beljakovine { get; set; }
    public decimal OgljikoviHidrati { get; set; }
    public decimal Sladkorji { get; set; }
    public decimal Mascobe { get; set; }
    public decimal NasiceneMascobe { get; set; }
    public decimal Vlaknine { get; set; }
    public decimal Sol { get; set; }

    // UZ-1.6 ocena vrednosti zavržene hrane: cena za 1 enoto CenaEnota (npr. 2,50 EUR za 1 kg ali za 1 kos)
    // brez cene (null) se živilo pri vrednosti ne šteje, v statistiki pa je označeno kot "brez cene"
    public decimal? Cena { get; set; }
    public Enota? CenaEnota { get; set; }

    // povezava več-na-več: eno živilo ima lahko več alergenov
    public List<Alergen> Alergeni { get; set; } = [];

    // UZ-4.5 okvirna cena v evrih (na kg oz. l in na kos); uporabi se, kadar gospodinjstvo
    // tega živila še ni kupilo (UZ-4.4), sicer ima prednost cena iz zadnjih nakupov
    public decimal? CenaNaKg { get; set; }
    public decimal? CenaNaKos { get; set; }

    // UZ-4.7 sezona (meseca 1–12, oba vključena; Od > Do pomeni sezono čez novo leto, npr. 11–2)
    // če ni vpisana, se za sadje in zelenjavo uporabi vgrajeni sezonski koledar (Services/Sezona.cs)
    public int? SezonaOd { get; set; }
    public int? SezonaDo { get; set; }
}
