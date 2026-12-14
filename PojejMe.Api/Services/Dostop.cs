using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Services;

// skupni pogoji dostopa za sklop 4, da so poizvedbe v vseh kontrolerjih enake
public static class Dostop
{
    // UZ-4.3: zaloge, ki jih uporabnik sme porabiti: skupna živila gospodinjstva in njegova osebna živila
    // (osebnih živil drugih članov ne štejemo kot razpoložljiva za recepte)
    public static IQueryable<ZalogaShrambe> DostopneZa(this IQueryable<ZalogaShrambe> zaloge, Uporabnik uporabnik)
    {
        var gospodinjstvoId = uporabnik.GospodinjstvoId;
        var uporabnikId = uporabnik.Id;
        return zaloge.Where(z => z.GospodinjstvoId == gospodinjstvoId
                                 && (z.LastnikId == null || z.LastnikId == uporabnikId));
    }

    // UZ-4.1: recepti, ki jih uporabnik lahko uvrsti v jedilnik ali dobi med predlogi:
    // svoji, javni (UZ-3.9) in recepti drugih članov gospodinjstva (skupni jedilnik)
    public static IQueryable<Recept> VidniZa(this IQueryable<Recept> recepti, Uporabnik uporabnik)
    {
        var gospodinjstvoId = uporabnik.GospodinjstvoId;
        var uporabnikId = uporabnik.Id;
        return recepti.Where(r => r.AvtorId == uporabnikId || r.Javen || r.Avtor.GospodinjstvoId == gospodinjstvoId);
    }
}
