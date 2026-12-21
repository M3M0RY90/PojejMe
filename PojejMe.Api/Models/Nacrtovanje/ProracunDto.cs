using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.5: ocenjena cena sestavine; Dokupiti je del, ki ga v shrambi ni (v enoti recepta)
// cene so null, kadar za živilo ni ne nakupov (UZ-4.4) ne okvirne cene
public record CenaSestavine(
    int ZiviloId,
    string Zivilo,
    decimal Kolicina,
    Enota Enota,
    decimal VShrambi,
    decimal Dokupiti,
    decimal? Cena,
    decimal? CenaDokupa,
    string Vir);

// Skupaj: cena vseh sestavin; ZaNakup: koliko stane, kar je treba še kupiti (upošteva shrambo)
public record CenaRecepta(
    int ReceptId,
    string Recept,
    int SteviloPorcij,
    decimal? Skupaj,
    decimal? NaPorcijo,
    decimal? ZaNakup,
    List<string> BrezCene,
    List<CenaSestavine> Sestavine);

// GET /api/recepti/proracun?znesek=10&porcije=4
public record ProracunOdgovor(decimal? Znesek, int? SteviloPorcij, List<CenaRecepta> Recepti, string? Sporocilo);

public record CenejsaAlternativa(CenaRecepta Cena, decimal Prihranek, int SkupnihSestavin, List<string> PrehranskeOmejitve);

// UZ-4.5 + UZ-4.6: cenejši nadomestek sestavine, ki bi jo bilo treba kupiti
public record CenejsiNadomestek(
    int ZiviloId,
    string Zivilo,
    int NadomestekId,
    string Nadomestek,
    decimal Kolicina,
    Enota Enota,
    decimal CenaZivila,
    decimal CenaNadomestka,
    decimal Prihranek,
    bool VShrambi);

// GET /api/recepti/{id}/cenejse
public record CenejseOdgovor(
    CenaRecepta Recept,
    List<CenejsaAlternativa> Alternative,
    List<CenejsiNadomestek> CenejsiNadomestki,
    string Sporocilo);
