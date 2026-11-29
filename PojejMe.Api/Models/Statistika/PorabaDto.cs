namespace PojejMe.Api.Models.Statistika;

// UZ-1.8 poraba in zavržki po dnevih
public record PorabaDan(
    DateOnly Datum, decimal PorabljenoKg, decimal ZavrzenoKg, decimal PorabljenoKos, decimal ZavrzenoKos);

public record PorabaSkupaj(decimal PorabljenoKg, decimal ZavrzenoKg, decimal PorabljenoKos, decimal ZavrzenoKos);

public record PorabaPoDnevihOdgovor(
    string Obdobje, DateOnly Od, DateOnly Do, List<PorabaDan> Dnevi, PorabaSkupaj Skupaj, string? Sporocilo);
