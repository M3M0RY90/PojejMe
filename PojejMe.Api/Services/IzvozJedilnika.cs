using System.Text;
using PojejMe.Api.Models.Nacrtovanje;

namespace PojejMe.Api.Services;

// UZ-4.10 Izvoz jedilnika: tedenski jedilnik (UZ-4.1) z razporedom kuhanja (UZ-4.2) v PDF in koledar (.ics)
public static class IzvozJedilnika
{
    // ---------- PDF ----------

    public static byte[] Pdf(JedilnikOdgovor jedilnik, string gospodinjstvo)
    {
        const double levo = 50, desno = PreprostPdf.Sirina - 50;
        const double stolpecRecept = 130, stolpecKuhar = 420;
        var pdf = new PreprostPdf();
        var y = PreprostPdf.Visina - 60;

        pdf.Besedilo(levo, y, "Tedenski jedilnik", 20, krepko: true);
        y -= 20;
        pdf.Besedilo(levo, y, $"{gospodinjstvo} • {jedilnik.Od:d. M. yyyy} – {jedilnik.Do:d. M. yyyy}", 11, sivina: 0.35);
        y -= 14;
        pdf.Crta(levo, y, desno, y, 1, 0.2);
        y -= 24;

        foreach (var dan in jedilnik.Dnevi)
        {
            var termini = Termini(dan);
            var visinaDneva = 22 + Math.Max(1, termini.Sum(t => Math.Max(t.Recepti.Count, 1))) * 15 + 10;
            if (y - visinaDneva < 60)
            {
                pdf.NovaStran();
                y = PreprostPdf.Visina - 60;
            }

            // glava dneva
            pdf.Pravokotnik(levo - 6, y - 6, desno - levo + 12, 20, 0.92);
            pdf.Besedilo(levo, y, $"{Veliko(dan.Dan)}, {dan.Datum:d. M. yyyy}", 12, krepko: true);
            y -= 22;

            if (termini.Count == 0)
            {
                pdf.Besedilo(stolpecRecept, y, "Ni načrtovanih obrokov.", 10, sivina: 0.5);
                y -= 15;
            }

            foreach (var t in termini)
            {
                pdf.Besedilo(levo, y, Jedilnik.ImeObroka(t.Obrok), 10, krepko: true);
                if (t.Kuhar is not null)
                    pdf.Besedilo(stolpecKuhar, y,
                        PreprostPdf.Skrajsaj($"Kuha: {t.Kuhar}", desno - stolpecKuhar, 10), 10, sivina: 0.3);

                if (t.Recepti.Count == 0)
                {
                    pdf.Besedilo(stolpecRecept, y, "(recept še ni izbran)", 10, sivina: 0.5);
                    y -= 15;
                }
                foreach (var o in t.Recepti)
                {
                    var vrstica = $"{o.Recept} ({o.SteviloPorcij} porc.)" + (o.Opomba is null ? "" : $" – {o.Opomba}");
                    pdf.Besedilo(stolpecRecept, y, PreprostPdf.Skrajsaj(vrstica, stolpecKuhar - stolpecRecept - 10, 10), 10);
                    y -= 15;
                }
            }

            y -= 10;
        }

        // noga z oštevilčenimi stranmi (skupno število strani poznamo šele na koncu)
        for (var i = 0; i < pdf.SteviloStrani; i++)
        {
            pdf.Besedilo(levo, 30, "Pojej.me – pametna shramba brez zavržkov", 8, sivina: 0.5, stran: i);
            pdf.Besedilo(desno - 50, 30, $"Stran {i + 1} / {pdf.SteviloStrani}", 8, sivina: 0.5, stran: i);
        }

        return pdf.Shrani();
    }

    // ---------- koledar (RFC 5545) ----------

    // en dogodek za vsak termin (dan + obrok), v katerem je načrtovan recept ali dodeljen kuhar
    // UID je stalen, zato ponoven uvoz v koledar dogodek posodobi namesto podvoji
    public static byte[] Ics(JedilnikOdgovor jedilnik, Dictionary<int, List<string>> sestavine,
        int gospodinjstvoId, int uporabnikId, DateTime zdaj)
    {
        var sb = new StringBuilder();
        void Vrstica(string v) => Prepogni(sb, v);

        Vrstica("BEGIN:VCALENDAR");
        Vrstica("VERSION:2.0");
        Vrstica("PRODID:-//Pojej.me//Tedenski jedilnik//SL");
        Vrstica("CALSCALE:GREGORIAN");
        Vrstica("METHOD:PUBLISH");
        Vrstica($"X-WR-CALNAME:{Ubezi($"Jedilnik {jedilnik.Od:d. M.} – {jedilnik.Do:d. M. yyyy}")}");

        foreach (var dan in jedilnik.Dnevi)
        foreach (var t in Termini(dan))
        {
            var (zacetek, trajanje) = Jedilnik.CasObroka(t.Obrok);
            var od = Svezost.VUtc(dan.Datum, zacetek);
            var obrok = Jedilnik.ImeObroka(t.Obrok);
            var naslov = t.Recepti.Count == 0
                ? $"{obrok}: kuha {t.Kuhar}"
                : $"{obrok}: {string.Join(", ", t.Recepti.Select(r => r.Recept))}";

            var opis = new List<string>();
            if (t.Kuhar is not null) opis.Add($"Kuha: {t.Kuhar}");
            foreach (var r in t.Recepti)
            {
                opis.Add($"{r.Recept} ({r.SteviloPorcij} porc.)" + (r.Opomba is null ? "" : $" – {r.Opomba}"));
                if (sestavine.TryGetValue(r.ReceptId, out var seznam))
                    opis.AddRange(seznam.Select(s => $"  • {s}"));
            }

            Vrstica("BEGIN:VEVENT");
            Vrstica($"UID:jedilnik-{gospodinjstvoId}-{dan.Datum:yyyyMMdd}-{t.Obrok}@pojej.me");
            Vrstica($"DTSTAMP:{Utc(zdaj)}");
            Vrstica($"DTSTART:{Utc(od)}");
            Vrstica($"DTEND:{Utc(od.Add(trajanje))}");
            Vrstica($"SUMMARY:{Ubezi(naslov)}");
            if (opis.Count > 0) Vrstica($"DESCRIPTION:{Ubezi(string.Join("\n", opis))}");
            Vrstica($"CATEGORIES:{Ubezi(obrok)}");

            // UZ-4.2 opomnik: kdor kuha, ga dobi eno uro pred obrokom
            if (t.KuharId == uporabnikId)
            {
                Vrstica("BEGIN:VALARM");
                Vrstica("ACTION:DISPLAY");
                Vrstica("TRIGGER:-PT1H");
                Vrstica($"DESCRIPTION:{Ubezi($"Danes kuhaš: {naslov}")}");
                Vrstica("END:VALARM");
            }
            Vrstica("END:VEVENT");
        }

        Vrstica("END:VCALENDAR");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    // ---------- pomožne metode ----------

    private record Termin(VrstaObroka Obrok, List<ObrokOdgovor> Recepti, string? Kuhar, int? KuharId);

    // termini dneva v vrstnem redu obrokov: tisti z recepti in tisti, ki imajo samo kuharja
    private static List<Termin> Termini(DanJedilnika dan) => Enum.GetValues<VrstaObroka>()
        .Select(v =>
        {
            var kuhar = dan.Kuhanje.FirstOrDefault(k => k.Obrok == v);
            return new Termin(v, dan.Obroki.Where(o => o.Obrok == v).ToList(), kuhar?.Kuhar, kuhar?.KuharId);
        })
        .Where(t => t.Recepti.Count > 0 || t.Kuhar is not null)
        .ToList();

    private static string Veliko(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    private static string Utc(DateTime cas) => cas.ToString("yyyyMMdd'T'HHmmss'Z'");

    // RFC 5545 3.3.11: v besedilu ubežimo \ ; , in nove vrstice
    private static string Ubezi(string s) => s
        .Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,")
        .Replace("\r\n", "\\n").Replace("\n", "\\n");

    // RFC 5545 3.1: vrstica največ 75 bajtov, nadaljevanje se začne s presledkom; konec vrstice je CRLF
    private static void Prepogni(StringBuilder sb, string vrstica)
    {
        var bajtov = 0;
        // po znakih Unicode (Rune), da večbajtnega znaka (č, emoji) ne razpolovimo
        foreach (var znak in vrstica.EnumerateRunes())
        {
            if (bajtov + znak.Utf8SequenceLength > 75)
            {
                sb.Append("\r\n ");
                bajtov = 1;
            }
            sb.Append(znak.ToString());
            bajtov += znak.Utf8SequenceLength;
        }
        sb.Append("\r\n");
    }
}
