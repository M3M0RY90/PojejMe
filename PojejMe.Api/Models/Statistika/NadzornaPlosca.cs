using PojejMe.Api.Models.Shramba;

namespace PojejMe.Api.Models.Statistika;

// UZ-1.5 začetni zaslon
public record KmaluPotecenoZivilo(
    int ZalogaId, string Zivilo, decimal Kolicina, Enota Enota, Lokacija Lokacija, DateOnly RokUporabnosti, int DniDoRoka);

public record ReceptDneva(int Id, string Ime, string Razlog);

public record PovzetekShrambe(int SteviloZalog, int KmaluPotece, int Poteklo, int SteviloClanov, string? Sporocilo);

public record NadzornaPloscaOdgovor(
    List<KmaluPotecenoZivilo> KmaluPotecena, ReceptDneva? ReceptDneva, PovzetekShrambe Povzetek);
