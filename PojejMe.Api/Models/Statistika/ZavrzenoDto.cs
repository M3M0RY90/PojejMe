namespace PojejMe.Api.Models.Statistika;

// UZ-1.6 zavržena hrana po mesecih
public record ZavrzenoMesec(
    int Mesec, int SteviloZavrzenih, decimal KolicinaKg, decimal KolicinaKos, decimal VrednostEur, int BrezCene);

public record ZavrzenoOdgovor(int Leto, List<ZavrzenoMesec> Meseci, ZavrzenoMesec Skupaj);
