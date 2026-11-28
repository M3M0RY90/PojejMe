using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Shramba;

namespace PojejMe.Tests;

// pomožne metode za sestavljanje testnih podatkov (brez baze)
internal static class Podatki
{
    public static Zivilo NovoZivilo(int id, string ime, decimal kcal = 0, decimal beljakovine = 0,
        decimal ogljikoviHidrati = 0, decimal mascobe = 0) =>
        new()
        {
            Id = id,
            Ime = ime,
            EnergijaKcal = kcal,
            Beljakovine = beljakovine,
            OgljikoviHidrati = ogljikoviHidrati,
            Mascobe = mascobe
        };

    public static Recept NovRecept(int id, string ime, int porcije, params (Zivilo zivilo, decimal kolicina, Enota enota)[] sestavine)
    {
        var recept = new Recept { Id = id, Ime = ime, SteviloPorcij = porcije };
        var zaporedje = 1;
        foreach (var (zivilo, kolicina, enota) in sestavine)
        {
            recept.Sestavine.Add(new SestavinaRecepta
            {
                Id = id * 100 + zaporedje++,
                ReceptId = id,
                Recept = recept,
                ZiviloId = zivilo.Id,
                Zivilo = zivilo,
                Kolicina = kolicina,
                Enota = enota
            });
        }
        return recept;
    }

    public static ZalogaShrambe NovaZaloga(int id, Zivilo zivilo, decimal kolicina, Enota enota, DateOnly? rok = null) =>
        new()
        {
            Id = id,
            ZiviloId = zivilo.Id,
            Zivilo = zivilo,
            Kolicina = kolicina,
            Enota = enota,
            RokUporabnosti = rok
        };
}
