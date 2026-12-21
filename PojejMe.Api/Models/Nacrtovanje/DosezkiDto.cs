namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.9: koliko točk prinese posamezna vrsta aktivnosti
public record PostavkaTock(string Opis, int Stevilo, int TockNaEnoto, int Tocke);

// značka (dosežek); Napredek / Cilj pokaže, koliko še manjka
public record Znacka(string Koda, string Ime, string Opis, bool Pridobljena, int Napredek, int Cilj);

// DniBrezZavrzkov: trenutni niz zaporednih dni brez zavržka (danes vključno); NajdaljsiNiz: rekord
public record OsebniDosezki(
    int UporabnikId,
    string Ime,
    int Tocke,
    int DniBrezZavrzkov,
    int NajdaljsiNiz,
    List<PostavkaTock> PoAktivnostih,
    List<Znacka> Znacke);

public record ClanLestvice(int Mesto, int UporabnikId, string Ime, int Tocke, int DniBrezZavrzkov, int SteviloZnack);

public record DosezkiGospodinjstva(
    int GospodinjstvoId,
    string Ime,
    int Tocke,
    int DniBrezZavrzkov,
    int NajdaljsiNiz,
    List<Znacka> Znacke,
    List<ClanLestvice> Lestvica);

// GET /api/dosezki
public record DosezkiOdgovor(OsebniDosezki Jaz, DosezkiGospodinjstva Gospodinjstvo);

// UZ-4.9 + UZ-3.10: GET /api/priljubljeni/gospodinjstvo -> priljubljeni recepti vseh članov (za načrtovanje jedilnika)
public record PriljubljenVGospodinjstvu(int ReceptId, string Recept, int SteviloClanov, List<string> Clani, int? CasPripraveMin);
