using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.2: kdo v gospodinjstvu kuha določen obrok določenega dne
// za isti termin (dan + obrok) je v gospodinjstvu lahko dodeljen samo en kuhar
public class DezurstvoKuhanja
{
    public int Id { get; set; }

    public int GospodinjstvoId { get; set; }
    public Gospodinjstvo Gospodinjstvo { get; set; } = null!;

    public DateOnly Datum { get; set; }
    public VrstaObroka Obrok { get; set; }

    public int KuharId { get; set; }
    public Uporabnik Kuhar { get; set; } = null!;

    public int DodelilId { get; set; }
    public Uporabnik Dodelil { get; set; } = null!;
    public DateTime DodeljenoOb { get; set; }
}

public enum StanjeZamenjave { Caka, Sprejeta, Zavrnjena, Preklicana }

// UZ-4.2: prošnja za zamenjavo kuhanja
// brez ProtiDezurstvo prejemnik prevzame termin; s ProtiDezurstvo si termina zamenjata
public class ZamenjavaKuhanja
{
    public int Id { get; set; }

    public int DezurstvoId { get; set; }
    public DezurstvoKuhanja Dezurstvo { get; set; } = null!;

    public int? ProtiDezurstvoId { get; set; }
    public DezurstvoKuhanja? ProtiDezurstvo { get; set; }

    public int PredlagalId { get; set; }
    public Uporabnik Predlagal { get; set; } = null!;

    public int PrejemnikId { get; set; }
    public Uporabnik Prejemnik { get; set; } = null!;

    public string? Sporocilo { get; set; }
    public StanjeZamenjave Stanje { get; set; }

    public DateTime UstvarjenoOb { get; set; }
    public DateTime? OdgovorjenoOb { get; set; }
}
