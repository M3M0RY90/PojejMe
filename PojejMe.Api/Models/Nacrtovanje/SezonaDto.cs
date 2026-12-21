namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.7: živilo iz baze živil, ki je v izbranem mesecu v sezoni
public record SezonskoZivilo(int ZiviloId, string Ime, string Skupina, string Vir, bool VShrambi);

// recept, ki vsebuje sezonska živila; najprej tisti z največ sezonskimi sestavinami
public record SezonskiRecept(
    int ReceptId,
    string Ime,
    int SezonskihSestavin,
    int SteviloSestavin,
    int Odstotek,
    List<string> SezonskeSestavine);

// GET /api/sezonska-zivila?mesec=11
// IzKoledarja: sezonski pridelki iz koledarja, ki jih v bazi živil še ni (administrator jih lahko doda)
public record SezonskaZivilaOdgovor(
    int Mesec,
    string ImeMeseca,
    List<SezonskoZivilo> Zivila,
    List<string> IzKoledarja,
    List<SezonskiRecept> Recepti);
