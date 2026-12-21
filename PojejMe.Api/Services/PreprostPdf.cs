using System.Globalization;
using System.Text;

namespace PojejMe.Api.Services;

// UZ-4.10: zelo preprost zapis PDF (A4, besedilo, črte in pravokotniki), brez zunanjih knjižnic.
// Uporablja vgrajeni pisavi Helvetica in Helvetica-Bold, ki ju ima vsak pregledovalnik PDF.
// Kodiranje je WinAnsi (vsebuje š, ž, é ...), manjkajoče slovenske in hrvaške črke (č, ć, đ)
// pa preslikamo na proste kode s tabelo /Differences.
public class PreprostPdf
{
    public const double Sirina = 595;  // A4 v točkah (1/72 palca)
    public const double Visina = 842;

    private readonly List<StringBuilder> strani = [];
    private StringBuilder Trenutna => strani[^1];

    public int SteviloStrani => strani.Count;

    public PreprostPdf() => NovaStran();

    public void NovaStran() => strani.Add(new StringBuilder());

    // y je merjen od spodnjega roba strani (tako kot v PDF)
    public void Besedilo(double x, double y, string besedilo, double velikost = 11, bool krepko = false,
        double sivina = 0, int? stran = null)
    {
        var cilj = stran is null ? Trenutna : strani[stran.Value];
        cilj.Append($"{Stevilo(sivina)} g BT /{(krepko ? "F2" : "F1")} {Stevilo(velikost)} Tf ")
            .Append($"{Stevilo(x)} {Stevilo(y)} Td (").Append(Kodiraj(besedilo)).Append(") Tj ET\n");
    }

    public void Crta(double x1, double y1, double x2, double y2, double debelina = 0.5, double sivina = 0.7)
    {
        Trenutna.Append($"{Stevilo(sivina)} G {Stevilo(debelina)} w {Stevilo(x1)} {Stevilo(y1)} m ")
            .Append($"{Stevilo(x2)} {Stevilo(y2)} l S\n");
    }

    public void Pravokotnik(double x, double y, double sirina, double visina, double sivina)
    {
        Trenutna.Append($"{Stevilo(sivina)} g {Stevilo(x)} {Stevilo(y)} {Stevilo(sirina)} {Stevilo(visina)} re f\n");
    }

    // približna širina besedila v Helvetici (povprečna črka je široka ~0,52 velikosti pisave)
    public static double OcenjenaSirina(string besedilo, double velikost) => besedilo.Length * velikost * 0.52;

    // skrajša besedilo, da se ne prekriva s sosednjim stolpcem
    public static string Skrajsaj(string besedilo, double sirina, double velikost)
    {
        var najvec = (int)(sirina / (velikost * 0.52));
        return besedilo.Length <= najvec ? besedilo : besedilo[..Math.Max(najvec - 1, 1)].TrimEnd() + "…";
    }

    public byte[] Shrani()
    {
        // objekti: 1 katalog, 2 strani, 3 kodiranje, 4 in 5 pisavi, nato za vsako stran objekt strani in vsebine
        var objekti = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "", // seznam strani dopolnimo spodaj, ko poznamo številke objektov
            "<< /Type /Encoding /BaseEncoding /WinAnsiEncoding " +
            "/Differences [127 /dcroat 129 /Ccaron 141 /ccaron 143 /Cacute 144 /cacute 157 /Dcroat] >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding 3 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding 3 0 R >>"
        };

        var otroci = new List<string>();
        foreach (var vsebina in strani)
        {
            var stObjektaStrani = objekti.Count + 1;
            otroci.Add($"{stObjektaStrani} 0 R");
            objekti.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Stevilo(Sirina)} {Stevilo(Visina)}] " +
                        $"/Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents {stObjektaStrani + 1} 0 R >>");
            var tok = vsebina.ToString();
            objekti.Add($"<< /Length {tok.Length} >>\nstream\n{tok}endstream");
        }
        objekti[1] = $"<< /Type /Pages /Kids [{string.Join(' ', otroci)}] /Count {strani.Count} >>";

        // vsak znak niza je en bajt (0–255), zato je Latin1 natančna preslikava v bajte
        var pdf = new StringBuilder("%PDF-1.4\n%âãÏÓ\n");
        var odmiki = new List<int>();
        for (var i = 0; i < objekti.Count; i++)
        {
            odmiki.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objekti[i]}\nendobj\n");
        }

        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objekti.Count + 1}\n0000000000 65535 f \n");
        foreach (var odmik in odmiki) pdf.Append($"{odmik:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objekti.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");

        return Encoding.Latin1.GetBytes(pdf.ToString());
    }

    private static string Stevilo(double x) => x.ToString("0.##", CultureInfo.InvariantCulture);

    // besedilo -> niz bajtov v kodiranju pisave, s posebnimi znaki PDF ubežanimi
    private static string Kodiraj(string besedilo)
    {
        var sb = new StringBuilder(besedilo.Length);
        foreach (var c in besedilo)
        {
            var bajt = c switch
            {
                '(' or ')' or '\\' => -1,
                >= ' ' and <= '~' => c,
                >= ' ' and <= 'ÿ' => c, // Latin-1 je v WinAnsi na istih mestih
                'Š' => 0x8A, 'š' => 0x9A, 'Ž' => 0x8E, 'ž' => 0x9E,
                'Č' => 0x81, 'č' => 0x8D, 'Ć' => 0x8F, 'ć' => 0x90, 'Đ' => 0x9D, 'đ' => 0x7F,
                '€' => 0x80, '–' => 0x96, '—' => 0x97, '•' => 0x95, '…' => 0x85,
                '„' => 0x84, '“' => 0x93, '”' => 0x94, '‘' => 0x91, '’' => 0x92,
                _ => '?'
            };
            if (bajt == -1) sb.Append('\\').Append(c);
            else sb.Append((char)bajt);
        }
        return sb.ToString();
    }
}
