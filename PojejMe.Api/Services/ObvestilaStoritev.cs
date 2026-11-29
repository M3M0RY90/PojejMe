using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Data;
using PojejMe.Api.Models.Obvestila;
using PojejMe.Api.Models.Uporabniki;

namespace PojejMe.Api.Services;

// UZ-1.9: skupna logika rokov za oba kanala (obvestila v aplikaciji in e-pošta);
// uporabljata jo GET /api/obvestila, ročni sprožilec in opravilo v ozadju
public class ObvestilaStoritev(PojejMeDbContext db, IEposta eposta, ILogger<ObvestilaStoritev> log)
{
    // ustvari manjkajoča obvestila za uporabnika; vrne samo nova
    // zaloge s potečenim rokom štejemo zraven, saj je tudi to živilo, ki ga je treba porabiti
    public async Task<List<Obvestilo>> UstvariManjkajoca(Uporabnik uporabnik)
    {
        var danes = Svezost.Danes();
        var meja = danes.AddDays(uporabnik.ObvestilaDniVnaprej);

        var zaloge = await db.ZalogeShrambe.AsNoTracking()
            .Include(z => z.Zivilo)
            .Where(z => z.GospodinjstvoId == uporabnik.GospodinjstvoId
                        && z.RokUporabnosti != null && z.RokUporabnosti <= meja)
            .ToListAsync();
        if (zaloge.Count == 0) return [];

        var ids = zaloge.Select(z => z.Id).ToList();
        var obstojeca = await db.Obvestila
            .Where(o => o.UporabnikId == uporabnik.Id && ids.Contains(o.ZalogaId))
            .Select(o => o.ZalogaId)
            .ToListAsync();

        var nova = zaloge
            .Where(z => !obstojeca.Contains(z.Id))
            .Select(z => new Obvestilo
            {
                UporabnikId = uporabnik.Id,
                ZalogaId = z.Id,
                Zivilo = z.Zivilo.Ime,
                RokUporabnosti = z.RokUporabnosti!.Value,
                Sporocilo = Besedilo(z.Zivilo.Ime, z.RokUporabnosti!.Value, danes),
                UstvarjenoOb = DateTime.UtcNow
            })
            .ToList();
        if (nova.Count == 0) return [];

        db.Obvestila.AddRange(nova);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // hkraten zahtevek (npr. opravilo v ozadju) je obvestilo že ustvaril: enolični indeks prepreči podvojitev
            foreach (var o in nova) db.Entry(o).State = EntityState.Detached;
            return [];
        }
        return nova;
    }

    // en povzetek po e-pošti za vsa še neposlana in neprebrana obvestila; vrne število obvestil v povzetku
    // izklopljeno obveščanje ali račun brez e-pošte: ne pošlje se nič
    public async Task<int> PosljiPovzetek(Uporabnik uporabnik)
    {
        if (!uporabnik.ObvestilaEPosta || string.IsNullOrWhiteSpace(uporabnik.Email)) return 0;

        var cakajoca = await db.Obvestila
            .Where(o => o.UporabnikId == uporabnik.Id && !o.EpostaPoslana && !o.Prebrano)
            .OrderBy(o => o.RokUporabnosti)
            .ToListAsync();
        if (cakajoca.Count == 0) return 0;

        var zadeva = cakajoca.Count == 1
            ? "Pojej.me: eno živilo kmalu poteče"
            : $"Pojej.me: {cakajoca.Count} živil kmalu poteče";
        var besedilo = $"Živjo {uporabnik.Ime},{Environment.NewLine}{Environment.NewLine}" +
                       string.Join(Environment.NewLine, cakajoca.Select(o => "- " + o.Sporocilo)) +
                       $"{Environment.NewLine}{Environment.NewLine}Pojej.me";

        if (!await eposta.PosljiAsync(uporabnik.Email, zadeva, besedilo)) return 0;

        foreach (var o in cakajoca) o.EpostaPoslana = true;
        await db.SaveChangesAsync();
        return cakajoca.Count;
    }

    // opravilo v ozadju: za vse uporabnike ustvari obvestila in pošlje e-pošto tistim, ki jo želijo
    public async Task PozeniZaVse()
    {
        var ids = await db.Uporabniki.Where(u => !u.Blokiran).Select(u => u.Id).ToListAsync();
        foreach (var id in ids)
        {
            var uporabnik = await db.Uporabniki.FirstOrDefaultAsync(u => u.Id == id);
            if (uporabnik is null) continue;

            await UstvariManjkajoca(uporabnik);
            await PosljiPovzetek(uporabnik);
        }
        log.LogInformation("Obvestila o rokih obdelana za {Stevilo} uporabnikov.", ids.Count);
    }

    private static string Besedilo(string zivilo, DateOnly rok, DateOnly danes)
    {
        var dni = rok.DayNumber - danes.DayNumber;
        var datum = rok.ToString("d. M. yyyy");
        return dni switch
        {
            < 0 => $"{zivilo}: rok uporabnosti je potekel ({datum}).",
            0 => $"{zivilo}: rok uporabnosti poteče danes ({datum}).",
            1 => $"{zivilo}: rok uporabnosti poteče jutri ({datum}).",
            _ => $"{zivilo}: rok uporabnosti poteče čez {dni} dni ({datum})."
        };
    }
}

// vsako uro požene PozeniZaVse; obvestila se ne podvajajo, zato pogostost ne vpliva na število e-pošte
public class ObvestilaOpravilo(IServiceScopeFactory scopes, ILogger<ObvestilaOpravilo> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            // počakamo, da se aplikacija zažene in migracije uporabijo
            await Task.Delay(TimeSpan.FromMinutes(1), ct);

            using var casovnik = new PeriodicTimer(TimeSpan.FromHours(1));
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<ObvestilaStoritev>().PozeniZaVse();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "Opravilo za obvestila o rokih je padlo.");
                }
            } while (await casovnik.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException)
        {
            // normalno ustavljanje aplikacije
        }
    }
}
