using Microsoft.EntityFrameworkCore;
using PojejMe.Api.Models.Obvestila;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Models.Uporabniki;
using PojejMe.Api.Models.Recepti;
using PojejMe.Api.Models.Nacrtovanje;

namespace PojejMe.Api.Data;

// skupni dostop do baze za vse sklope
// vsak sklop doda svoje tabele kot DbSet v ločen razdelek spodaj
public class PojejMeDbContext(DbContextOptions<PojejMeDbContext> options) : DbContext(options)
{
    // --- Sklop 1: uporabniki, gospodinjstvo in statistika ---
    // minimalni različici, ki ju je za shrambo dodal sklop 2; sklop 1 ju razširi
    public DbSet<Gospodinjstvo> Gospodinjstva => Set<Gospodinjstvo>();
    public DbSet<Uporabnik> Uporabniki => Set<Uporabnik>();
    public DbSet<PrehranskaOmejitev> PrehranskeOmejitve => Set<PrehranskaOmejitev>();
    public DbSet<Obvestilo> Obvestila => Set<Obvestilo>();

    // --- Sklop 2: shramba in nakupovalni seznam ---
    public DbSet<Zivilo> Zivila => Set<Zivilo>();
    public DbSet<SkupinaZivil> SkupineZivil => Set<SkupinaZivil>();
    public DbSet<Alergen> Alergeni => Set<Alergen>();
    public DbSet<ZalogaShrambe> ZalogeShrambe => Set<ZalogaShrambe>();
    public DbSet<PostavkaNakupovalnegaSeznama> PostavkeNakupovalnegaSeznama => Set<PostavkaNakupovalnegaSeznama>();
    public DbSet<DogodekZaloge> DogodkiZaloge => Set<DogodekZaloge>();
    public DbSet<NadomestekZivila> NadomestkiZivil => Set<NadomestekZivila>(); // UZ-4.6

    // --- Sklop 3: recepti ---
    public DbSet<Recept> Recepti => Set<Recept>();
    public DbSet<SestavinaRecepta> SestavineReceptov => Set<SestavinaRecepta>();
    public DbSet<KorakPriprave> KorakiPriprave => Set<KorakPriprave>();
    public DbSet<PripravaRecepta> PripraveReceptov => Set<PripravaRecepta>();
    public DbSet<OcenaRecepta> OceneReceptov => Set<OcenaRecepta>();
    public DbSet<PriljubljenRecept> PriljubljeniRecepti => Set<PriljubljenRecept>();

    // --- Sklop 4: načrtovanje, skupno življenje in stroški ---
    public DbSet<ObrokJedilnika> ObrokiJedilnika => Set<ObrokJedilnika>();
    public DbSet<DezurstvoKuhanja> DezurstvaKuhanja => Set<DezurstvoKuhanja>();
    public DbSet<ZamenjavaKuhanja> ZamenjaveKuhanja => Set<ZamenjavaKuhanja>();
    public DbSet<Nakup> Nakupi => Set<Nakup>();
    public DbSet<Visek> Viski => Set<Visek>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // --- Sklop 1 (minimalno) ---
        modelBuilder.Entity<Gospodinjstvo>(e =>
        {
            e.Property(g => g.Ime).HasMaxLength(100);
            // UZ-1.3: koda za povabilo je enolična (več vrednosti NULL MySQL dovoli)
            e.Property(g => g.Koda).HasMaxLength(8);
            e.HasIndex(g => g.Koda).IsUnique();
            e.HasMany(g => g.Clani).WithOne(u => u.Gospodinjstvo).HasForeignKey(u => u.GospodinjstvoId);
            // testni podatki, dokler sklop 1 nima registracije
            e.HasData(
                new Gospodinjstvo { Id = 1, Ime = "Testno gospodinjstvo A" },
                new Gospodinjstvo { Id = 2, Ime = "Testno gospodinjstvo B" });
        });

        modelBuilder.Entity<Uporabnik>(e =>
        {
            e.Property(u => u.Ime).HasMaxLength(100);
            // UZ-1.1a: e-pošta je enolična (več vrednosti NULL MySQL dovoli, zato testni uporabniki ne motijo)
            e.Property(u => u.Email).HasMaxLength(255);
            e.HasIndex(u => u.Email).IsUnique();

            // UZ-1.9: obstoječi uporabniki dobijo opozorilo 3 dni pred iztekom
            e.Property(u => u.ObvestilaDniVnaprej).HasDefaultValue(3);

            // UZ-1.2: povezava več-na-več v eno smer (alergen ne pozna uporabnikov), vmesni tabeli poimenujemo sami
            e.HasMany(u => u.Alergeni).WithMany().UsingEntity(j => j.ToTable("UporabnikAlergen"));
            e.HasMany(u => u.PrehranskeOmejitve).WithMany().UsingEntity(j => j.ToTable("UporabnikOmejitev"));

            e.HasData(
                new Uporabnik { Id = 1, Ime = "Ana", GospodinjstvoId = 1, JeLastnik = true },
                new Uporabnik { Id = 2, Ime = "Bor", GospodinjstvoId = 1 },
                new Uporabnik { Id = 3, Ime = "Cene", GospodinjstvoId = 2, JeLastnik = true });
        });

        // UZ-1.2: šifrant prehranskih omejitev
        modelBuilder.Entity<PrehranskaOmejitev>(e =>
        {
            e.Property(o => o.Ime).HasMaxLength(50);
            e.HasData(
                new PrehranskaOmejitev { Id = 1, Ime = "Vegetarijansko" },
                new PrehranskaOmejitev { Id = 2, Ime = "Vegansko" },
                new PrehranskaOmejitev { Id = 3, Ime = "Brez svinjine" },
                new PrehranskaOmejitev { Id = 4, Ime = "Halal" },
                new PrehranskaOmejitev { Id = 5, Ime = "Košer" });
        });

        // UZ-1.9 obvestila: eno obvestilo na par (uporabnik, zaloga)
        modelBuilder.Entity<Obvestilo>(e =>
        {
            e.Property(o => o.Zivilo).HasMaxLength(100);
            e.Property(o => o.Sporocilo).HasMaxLength(300);
            e.HasIndex(o => new { o.UporabnikId, o.ZalogaId }).IsUnique();
            e.HasOne(o => o.Uporabnik).WithMany().HasForeignKey(o => o.UporabnikId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // --- Sklop 2 ---
        modelBuilder.Entity<Zivilo>(e =>
        {
            e.Property(z => z.Ime).HasMaxLength(100);
            // baza sama prepreči dve živili z enakim imenom (pogoj 3 pri UZ-2.1)
            e.HasIndex(z => z.Ime).IsUnique();

            // skupine ni mogoče izbrisati, dokler jo uporablja kakšno živilo
            e.HasOne(z => z.Skupina).WithMany().HasForeignKey(z => z.SkupinaId)
                .OnDelete(DeleteBehavior.Restrict);

            // vmesna tabela ZiviloAlergen za povezavo več-na-več
            e.HasMany(z => z.Alergeni).WithMany(a => a.Zivila)
                .UsingEntity(j => j.ToTable("ZiviloAlergen"));

            // UZ-1.6 ocena cene (cena za 1 enoto); enoto hranimo kot besedilo, tako kot drugje
            e.Property(z => z.Cena).HasPrecision(10, 2);
            e.Property(z => z.CenaEnota).HasConversion<string>().HasMaxLength(10);

            foreach (var lastnost in new[] { nameof(Zivilo.EnergijaKcal), nameof(Zivilo.Beljakovine),
                         nameof(Zivilo.OgljikoviHidrati), nameof(Zivilo.Sladkorji), nameof(Zivilo.Mascobe),
                         nameof(Zivilo.NasiceneMascobe), nameof(Zivilo.Vlaknine), nameof(Zivilo.Sol) })
            {
                e.Property(lastnost).HasPrecision(6, 2);
            }

            // UZ-4.5 okvirne cene
            e.Property(z => z.CenaNaKg).HasPrecision(8, 2);
            e.Property(z => z.CenaNaKos).HasPrecision(8, 2);
        });

        modelBuilder.Entity<ZalogaShrambe>(e =>
        {
            e.Property(z => z.Kolicina).HasPrecision(10, 2);
            // enoto in lokacijo shranimo kot besedilo ("Hladilnik"), da je baza berljiva
            e.Property(z => z.Enota).HasConversion<string>().HasMaxLength(10);
            e.Property(z => z.Lokacija).HasConversion<string>().HasMaxLength(20);

            e.HasOne(z => z.Gospodinjstvo).WithMany().HasForeignKey(z => z.GospodinjstvoId)
                .OnDelete(DeleteBehavior.Cascade);
            // Restrict: živila, ki je v kakšni shrambi, ni mogoče izbrisati (pogoj 5 pri UZ-2.1)
            e.HasOne(z => z.Zivilo).WithMany().HasForeignKey(z => z.ZiviloId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(z => z.Dodal).WithMany().HasForeignKey(z => z.DodalId)
                .OnDelete(DeleteBehavior.Restrict);
            // UZ-4.3 lastnik osebnega živila
            e.HasOne(z => z.Lastnik).WithMany().HasForeignKey(z => z.LastnikId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // UZ-2.7 dnevnik porabe in zavržkov
        modelBuilder.Entity<DogodekZaloge>(e =>
        {
            e.Property(d => d.Kolicina).HasPrecision(10, 2);
            e.Property(d => d.Enota).HasConversion<string>().HasMaxLength(10);
            e.Property(d => d.Vrsta).HasConversion<string>().HasMaxLength(20);
            e.Property(d => d.Razlog).HasMaxLength(200);

            e.HasOne(d => d.Gospodinjstvo).WithMany().HasForeignKey(d => d.GospodinjstvoId)
                .OnDelete(DeleteBehavior.Cascade);
            // živila z zgodovino porabe ni mogoče izbrisati iz baze živil, da statistika ostane pravilna
            e.HasOne(d => d.Zivilo).WithMany().HasForeignKey(d => d.ZiviloId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.Uporabnik).WithMany().HasForeignKey(d => d.UporabnikId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SkupinaZivil>(e =>
        {
            e.Property(s => s.Ime).HasMaxLength(50);
            e.HasData(
                new SkupinaZivil { Id = 1, Ime = "Sadje" },
                new SkupinaZivil { Id = 2, Ime = "Zelenjava" },
                new SkupinaZivil { Id = 3, Ime = "Žita in žitni izdelki" },
                new SkupinaZivil { Id = 4, Ime = "Stročnice" },
                new SkupinaZivil { Id = 5, Ime = "Mleko in mlečni izdelki" },
                new SkupinaZivil { Id = 6, Ime = "Meso in mesni izdelki" },
                new SkupinaZivil { Id = 7, Ime = "Ribe in morski sadeži" },
                new SkupinaZivil { Id = 8, Ime = "Jajca" },
                new SkupinaZivil { Id = 9, Ime = "Oreščki in semena" },
                new SkupinaZivil { Id = 10, Ime = "Olja in maščobe" },
                new SkupinaZivil { Id = 11, Ime = "Sladkor in sladkarije" },
                new SkupinaZivil { Id = 12, Ime = "Pijače" },
                new SkupinaZivil { Id = 13, Ime = "Začimbe in omake" },
                new SkupinaZivil { Id = 14, Ime = "Drugo" });
        });

        modelBuilder.Entity<Alergen>(e =>
        {
            e.Property(a => a.Ime).HasMaxLength(50);
            e.HasData(
                new Alergen { Id = 1, Ime = "Gluten" },
                new Alergen { Id = 2, Ime = "Raki" },
                new Alergen { Id = 3, Ime = "Jajca" },
                new Alergen { Id = 4, Ime = "Ribe" },
                new Alergen { Id = 5, Ime = "Arašidi" },
                new Alergen { Id = 6, Ime = "Soja" },
                new Alergen { Id = 7, Ime = "Mleko" },
                new Alergen { Id = 8, Ime = "Oreški" },
                new Alergen { Id = 9, Ime = "Listna zelena" },
                new Alergen { Id = 10, Ime = "Gorčično seme" },
                new Alergen { Id = 11, Ime = "Sezamovo seme" },
                new Alergen { Id = 12, Ime = "Žveplov dioksid in sulfiti" },
                new Alergen { Id = 13, Ime = "Volčji bob" },
                new Alergen { Id = 14, Ime = "Mehkužci" });
        });

        // --- Sklop 3: UZ-3.1 Recepti ---
        modelBuilder.Entity<Recept>(e =>
        {
            e.Property(r => r.Ime).HasMaxLength(100);
            e.Property(r => r.Opis).HasMaxLength(1000);
            e.Property(r => r.SlikaPot).HasMaxLength(255);
            e.HasOne(r => r.Avtor).WithMany().HasForeignKey(r => r.AvtorId);
            // ob brisanju recepta se zbrišejo tudi njegove sestavine in koraki
            e.HasMany(r => r.Sestavine).WithOne(s => s.Recept).HasForeignKey(s => s.ReceptId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(r => r.Koraki).WithOne(k => k.Recept).HasForeignKey(k => k.ReceptId).OnDelete(DeleteBehavior.Cascade);
            // UZ-3.6: povezava več-na-več z šifrantom prehranskih omejitev (vmesna tabela ReceptOmejitev)
            e.HasMany(r => r.PrehranskeOmejitve).WithMany().UsingEntity(j => j.ToTable("ReceptOmejitev"));
        });

        modelBuilder.Entity<SestavinaRecepta>(e =>
        {
            e.Property(s => s.Kolicina).HasPrecision(10, 2);
            e.Property(s => s.Enota).HasConversion<string>().HasMaxLength(10);
            // živila, ki ga uporablja kakšen recept, ni mogoče izbrisati
            e.HasOne(s => s.Zivilo).WithMany().HasForeignKey(s => s.ZiviloId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<KorakPriprave>(e => e.Property(k => k.Opis).HasMaxLength(1000));

        // nakupovalni seznam (osnovna različica pri UZ-3.8)
        modelBuilder.Entity<PostavkaNakupovalnegaSeznama>(e =>
        {
            e.Property(p => p.Kolicina).HasPrecision(10, 2);
            e.Property(p => p.Enota).HasConversion<string>().HasMaxLength(10);
            e.HasOne<Gospodinjstvo>().WithMany().HasForeignKey(p => p.GospodinjstvoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.Zivilo).WithMany().HasForeignKey(p => p.ZiviloId).OnDelete(DeleteBehavior.Restrict);
            // UZ-2.10: izdelek, ki ga ni v bazi živil (prosto besedilo)
            e.Property(p => p.Ime).HasMaxLength(100);
        });

        // --- Sklop 3: UZ-3.7 Skuhal sem ---
        modelBuilder.Entity<PripravaRecepta>(e =>
        {
            e.Property(p => p.Kljuc).HasMaxLength(64);
            // isti ključ za isti recept je lahko zabeležen samo enkrat (pogoj 6 pri UZ-3.7)
            e.HasIndex(p => new { p.ReceptId, p.Kljuc }).IsUnique();
            e.HasOne(p => p.Recept).WithMany().HasForeignKey(p => p.ReceptId).OnDelete(DeleteBehavior.Cascade);
        });

        // --- Sklop 3: UZ-3.9 Ocene in komentarji ---
        modelBuilder.Entity<OcenaRecepta>(e =>
        {
            e.Property(o => o.Komentar).HasMaxLength(1000);
            e.HasOne(o => o.Recept).WithMany().HasForeignKey(o => o.ReceptId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(o => o.Uporabnik).WithMany().HasForeignKey(o => o.UporabnikId).OnDelete(DeleteBehavior.Cascade);
        });

        // --- Sklop 3: UZ-3.10 Priljubljeni recepti ---
        modelBuilder.Entity<PriljubljenRecept>(e =>
        {
            // sestavljen ključ: isti recept je pri istem uporabniku lahko shranjen samo enkrat (pogoj 5)
            e.HasKey(p => new { p.UporabnikId, p.ReceptId });
            e.HasOne(p => p.Uporabnik).WithMany().HasForeignKey(p => p.UporabnikId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(p => p.Recept).WithMany().HasForeignKey(p => p.ReceptId).OnDelete(DeleteBehavior.Cascade);
        });

        // --- Sklop 4: UZ-4.1 Tedenski jedilnik ---
        modelBuilder.Entity<ObrokJedilnika>(e =>
        {
            e.Property(o => o.Obrok).HasConversion<string>().HasMaxLength(10);
            e.Property(o => o.Opomba).HasMaxLength(200);
            // jedilnik se vedno bere po gospodinjstvu in tednu
            e.HasIndex(o => new { o.GospodinjstvoId, o.Datum });
            e.HasOne(o => o.Gospodinjstvo).WithMany().HasForeignKey(o => o.GospodinjstvoId)
                .OnDelete(DeleteBehavior.Cascade);
            // ob brisanju recepta izgine tudi iz jedilnika
            e.HasOne(o => o.Recept).WithMany().HasForeignKey(o => o.ReceptId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(o => o.Dodal).WithMany().HasForeignKey(o => o.DodalId).OnDelete(DeleteBehavior.Restrict);
        });

        // --- Sklop 4: UZ-4.2 Razpored kuhanja ---
        modelBuilder.Entity<DezurstvoKuhanja>(e =>
        {
            e.Property(d => d.Obrok).HasConversion<string>().HasMaxLength(10);
            // en kuhar na termin (dan + obrok) v gospodinjstvu
            e.HasIndex(d => new { d.GospodinjstvoId, d.Datum, d.Obrok }).IsUnique();
            e.HasOne(d => d.Gospodinjstvo).WithMany().HasForeignKey(d => d.GospodinjstvoId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(d => d.Kuhar).WithMany().HasForeignKey(d => d.KuharId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.Dodelil).WithMany().HasForeignKey(d => d.DodelilId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ZamenjavaKuhanja>(e =>
        {
            e.Property(z => z.Stanje).HasConversion<string>().HasMaxLength(15);
            e.Property(z => z.Sporocilo).HasMaxLength(200);
            // ob odstranitvi kuhanja izginejo tudi prošnje za njegovo zamenjavo
            e.HasOne(z => z.Dezurstvo).WithMany().HasForeignKey(z => z.DezurstvoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(z => z.ProtiDezurstvo).WithMany().HasForeignKey(z => z.ProtiDezurstvoId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(z => z.Predlagal).WithMany().HasForeignKey(z => z.PredlagalId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(z => z.Prejemnik).WithMany().HasForeignKey(z => z.PrejemnikId).OnDelete(DeleteBehavior.Restrict);
        });

        // --- Sklop 4: UZ-4.4 Delitev stroškov hrane ---
        modelBuilder.Entity<Nakup>(e =>
        {
            e.Property(n => n.Opis).HasMaxLength(200);
            e.Property(n => n.Cena).HasPrecision(10, 2);
            e.Property(n => n.Kolicina).HasPrecision(10, 2);
            e.Property(n => n.Enota).HasConversion<string>().HasMaxLength(10);
            // mesečni pregled bere nakupe po gospodinjstvu in datumu
            e.HasIndex(n => new { n.GospodinjstvoId, n.Datum });
            e.HasOne(n => n.Gospodinjstvo).WithMany().HasForeignKey(n => n.GospodinjstvoId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(n => n.Placnik).WithMany().HasForeignKey(n => n.PlacnikId).OnDelete(DeleteBehavior.Restrict);
            // živila s zabeleženimi nakupi ni mogoče izbrisati, da ostanejo stroški pravilni
            e.HasOne(n => n.Zivilo).WithMany().HasForeignKey(n => n.ZiviloId).OnDelete(DeleteBehavior.Restrict);
        });

        // --- Sklop 4: UZ-4.6 Nadomestki sestavin ---
        modelBuilder.Entity<NadomestekZivila>(e =>
        {
            e.Property(n => n.Razmerje).HasPrecision(6, 2);
            e.Property(n => n.Opomba).HasMaxLength(200);
            // isti par (živilo, nadomestek) je lahko vpisan samo enkrat
            e.HasIndex(n => new { n.ZiviloId, n.NadomestekId }).IsUnique();
            // ob brisanju živila iz baze izginejo tudi njegovi nadomestki
            e.HasOne(n => n.Zivilo).WithMany().HasForeignKey(n => n.ZiviloId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(n => n.Nadomestek).WithMany().HasForeignKey(n => n.NadomestekId).OnDelete(DeleteBehavior.Cascade);
        });

        // --- Sklop 4: UZ-4.8 Deljenje viškov ---
        modelBuilder.Entity<Visek>(e =>
        {
            e.Property(v => v.Kolicina).HasPrecision(10, 2);
            e.Property(v => v.Enota).HasConversion<string>().HasMaxLength(10);
            e.Property(v => v.Opis).HasMaxLength(500);
            e.Property(v => v.KrajPrevzema).HasMaxLength(200);
            // stanje je žeton sočasnosti: če dva hkrati rezervirata isti višek, uspe samo prvi
            e.Property(v => v.Stanje).HasConversion<string>().HasMaxLength(15).IsConcurrencyToken();
            e.HasIndex(v => v.Stanje);
            e.HasOne(v => v.Gospodinjstvo).WithMany().HasForeignKey(v => v.GospodinjstvoId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(v => v.Objavil).WithMany().HasForeignKey(v => v.ObjavilId).OnDelete(DeleteBehavior.Restrict);
            // ko zaloga izgine iz shrambe (poraba, zavržek), višek ostane brez povezave
            e.HasOne(v => v.Zaloga).WithMany().HasForeignKey(v => v.ZalogaId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(v => v.Zivilo).WithMany().HasForeignKey(v => v.ZiviloId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(v => v.Rezerviral).WithMany().HasForeignKey(v => v.RezerviralId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
