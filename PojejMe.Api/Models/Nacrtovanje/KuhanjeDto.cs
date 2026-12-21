using System.ComponentModel.DataAnnotations;
using PojejMe.Api.Models.Recepti;

namespace PojejMe.Api.Models.Nacrtovanje;

// UZ-4.2: POST /api/kuhanje -> dodeli (ali prerazporedi) kuhanje v terminu
public class DezurstvoVnos
{
    [Required(ErrorMessage = "Datum je obvezen.")]
    public DateOnly? Datum { get; set; }

    [Required(ErrorMessage = "Vrsta obroka je obvezna (Zajtrk, Malica, Kosilo, Vecerja).")]
    public VrstaObroka? Obrok { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Izberi člana gospodinjstva.")]
    public int KuharId { get; set; }
}

public record DezurstvoOdgovor(int Id, DateOnly Datum, VrstaObroka Obrok, int KuharId, string Kuhar, string Dodelil)
{
    public static DezurstvoOdgovor Iz(DezurstvoKuhanja d) =>
        new(d.Id, d.Datum, d.Obrok, d.KuharId, d.Kuhar.Ime, d.Dodelil.Ime);
}

// POST /api/kuhanje/samodejno: enakomerno razporedi kuhanje med člane za obroke iz jedilnika
public class SamodejniRazporedVnos
{
    [Required(ErrorMessage = "Teden je obvezen.")]
    public DateOnly? Teden { get; set; }
}

public record SamodejniRazporedOdgovor(DateOnly Od, DateOnly Do, List<DezurstvoOdgovor> Dodeljeno, string Sporocilo);

// GET /api/kuhanje/opomniki: moja kuhanja v naslednjih dneh, s sestavinami, ki jih manjka
public record OpomnikKuhanja(
    int DezurstvoId,
    DateOnly Datum,
    string Dan,
    VrstaObroka Obrok,
    int DniDo,
    List<string> Recepti,
    List<ManjkajocaPostavka> Manjka,
    string Sporocilo);

public record OpomnikiOdgovor(List<OpomnikKuhanja> Kuhanja, List<ZamenjavaOdgovor> CakajoceZamenjave);

// POST /api/kuhanje/{id}/zamenjava
public class ZamenjavaVnos
{
    [Range(1, int.MaxValue, ErrorMessage = "Izberi člana gospodinjstva.")]
    public int PrejemnikId { get; set; }

    // neobvezno: termin prejemnika, ki ga v zameno prevzameš ti
    public int? ProtiDezurstvoId { get; set; }

    [StringLength(200, ErrorMessage = "Sporočilo je lahko dolgo največ 200 znakov.")]
    public string? Sporocilo { get; set; }
}

public record ZamenjavaOdgovor(
    int Id,
    DezurstvoOdgovor Dezurstvo,
    DezurstvoOdgovor? ProtiDezurstvo,
    string Predlagal,
    string Prejemnik,
    string? Sporocilo,
    StanjeZamenjave Stanje,
    DateTime UstvarjenoOb,
    DateTime? OdgovorjenoOb)
{
    public static ZamenjavaOdgovor Iz(ZamenjavaKuhanja z) => new(
        z.Id,
        DezurstvoOdgovor.Iz(z.Dezurstvo),
        z.ProtiDezurstvo is null ? null : DezurstvoOdgovor.Iz(z.ProtiDezurstvo),
        z.Predlagal.Ime,
        z.Prejemnik.Ime,
        z.Sporocilo,
        z.Stanje,
        z.UstvarjenoOb,
        z.OdgovorjenoOb);
}

public record ZamenjaveOdgovor(List<ZamenjavaOdgovor> Prejete, List<ZamenjavaOdgovor> Poslane);
