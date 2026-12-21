using System.Globalization;
using System.Text;

namespace Cryptforge.TelemetryReport;

// The owner's page after the closed test (docs/73 task 65): one self-contained HTML file in Turkish - no script, font or
// picture from anywhere else - for a phone or a desk, light or dark. Every share has its count beside it. It names no
// phone, session or run, and prints of what a phone wrote only the game's own ids (Sources.Name) and the build's version.
public static class Dashboard
{
    private static readonly NumberFormatInfo Turkish = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = "." };

    // The drawing's width in its own units: about a phone's card, so text keeps its size there.
    private const double Width = 320;

    // The page is UTF-8, so only the markup's own characters are escaped.
    private static string Html(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
    private static string At(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
    private static string Num(double v, string format = "0.#") => double.IsNaN(v) ? "-" : v.ToString(format, Turkish);
    private static string Share(int n, int of) => of == 0 ? "henüz yok" : $"%{Num(100.0 * n / of, n > 0 && 100.0 * n / of < 1 ? "0.0#" : "0")} · {n}/{of}";
    private static double Part(int n, int of) => of == 0 ? 0 : 100.0 * n / of;
    private static double Median(List<double> sorted) => sorted.Count == 0 ? double.NaN : sorted[Math.Min(sorted.Count - 1, sorted.Count / 2)];
    private static string Time(double seconds) => double.IsNaN(seconds) ? "-" : seconds < 90 ? Num(seconds, "0") + " sn" : Num(seconds / 60) + " dk";

    // One bar: its label above it, its value beside its tip, and what the tooltip adds.
    private sealed record Bar(string Label, double Value, string Text, string Tip);

    public static string Build(List<Phone> phones, string? note = null)
    {
        DashboardNumbers n = DashboardNumbers.Read(phones);
        var page = new StringBuilder();
        page.Append("<!DOCTYPE html>\n<html lang=\"tr\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n" +
                    "<title>Kapalı test panosu</title>\n<style>").Append(Style).Append("</style>\n</head>\n<body>\n<main>\n<header>\n<h1>Kapalı test panosu</h1>\n");
        if (note != null)
            page.Append($"<p class=\"note\">{Html(note)}</p>\n");
        if (n.Phones == 0)
            return page.Append("<p>Hiç telemetri satırı okunmadı.</p>\n</header>\n</main>\n</body>\n</html>\n").ToString();
        page.Append($"<p>{n.Phones} telefon, {n.From.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)} - {n.To.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)} (İstanbul günleri). " +
                    $"Tek bir telefon her oranı yaklaşık {Num(100.0 / n.Phones, "0")} puan oynatır: sayılar davranışı ve hataları gösterir, pazarı değil.</p>\n</header>\n");

        (int back, int mature) = n.Back(0);
        DashboardNumbers.Step second = n.Funnel[^1];
        page.Append("<section class=\"tiles\">\n");
        Tile("Ertesi gün dönen (D1)", mature == 0 ? "henüz yok" : "%" + Num(Part(back, mature), "0"), mature == 0 ? "" : $"{back}/{mature} telefon · hedef %30-35", "hero");
        Tile("Başlayan sefer", Num(n.RunsStarted, "#,0"), $"telefon başına {Num((double)n.RunsStarted / n.Phones)}");
        Tile("Tipik sefer", double.IsNaN(Median(n.RunMinutes)) ? "-" : Num(Median(n.RunMinutes), "0") + " dk", $"{n.RunMinutes.Count} biten seferin ortancası");
        Tile("İlk oturumda ikinci sefer", n.FirstSeen == 0 ? "henüz yok" : "%" + Num(Part(second.Phones, n.FirstSeen), "0"), $"{second.Phones}/{n.FirstSeen} telefon");
        page.Append("</section>\n<div class=\"grid\">\n");

        // Retention.
        string[] targets = { "%30-35", "%10-12", "%4-6" };
        int[] low = { 30, 10, 4 };
        Card("Oyuncular geri dönüyor mu?", "İlk açılıştan 1, 7 ve 30 gün sonra oynayan telefonlar; yalnız o güne yaşı yeten telefonlar sayılır. Kesikli çizgi hedefin alt sınırı." + LostFirst(" (ilk günü, dosyalarındaki ilk gün)"),
            Bars(Enumerable.Range(0, 3).Select(i =>
            {
                (int retained, int of) = n.Back(i);
                return new Bar($"{ClosedTestReport.RetentionDays[i]}. gün (hedef {targets[i]})", Part(retained, of), Share(retained, of), $"{Share(retained, of)} telefon, hedef {targets[i]}");
            }).ToList(), 100, i => low[i]),
            Table(new[] { "İlk açılış", "Telefon", "1. gün", "7. gün", "30. gün" }, n.Cohorts.Select(c => new[] { c.Day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
                c.Installs.ToString(Turkish) }.Concat(Enumerable.Range(0, 3).Select(i => Share(c.Retained[i], c.Mature[i]))).ToArray())));

        // The first session.
        Card("İlk oturumda nerede kopuyorlar?", "İlk açılıştaki oturum. Her adım ayrı sayılır: ilk kapıdan önce de ölünebilir." + LostFirst(" (burada sayılmadı)"),
            Bars(n.Funnel.Select(s => new Bar(s.Name, Part(s.Phones, n.FirstSeen), Share(s.Phones, n.FirstSeen), $"{s.Phones}/{n.FirstSeen} telefon, açılıştan ortanca {Time(Median(s.Seconds))}")).ToList(), 100),
            Table(new[] { "Adım", "Telefon", "Açılıştan (ortanca)" }, n.Funnel.Select(s => new[] { s.Name, Share(s.Phones, n.FirstSeen), Time(Median(s.Seconds)) })));

        // Run lengths.
        int[] buckets = n.LengthBuckets();
        string Bucket(int i) => i == DashboardNumbers.LastBucket ? $"{i * DashboardNumbers.BucketMinutes}+" : $"{i * DashboardNumbers.BucketMinutes}-{(i + 1) * DashboardNumbers.BucketMinutes}";
        Card("Bir sefer kaç dakika sürüyor?", "Biten seferlerin dövüş süresi (seçim ve duraklatma hariç), dakika.",
            n.RunMinutes.Count == 0 ? Empty : Columns(buckets.Select((c, i) => new Bar(Bucket(i), c, c.ToString(Turkish), $"{Bucket(i)} dk: {Share(c, n.RunMinutes.Count)} sefer")).ToList()),
            Table(new[] { "Dakika", "Sefer" }, buckets.Select((c, i) => new[] { Bucket(i), Share(c, n.RunMinutes.Count) })));

        // Deaths.
        int deaths = n.Deaths.Count;
        var floors = n.Deaths.GroupBy(d => d.Floor).OrderBy(g => g.Key.Length).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (Name: g.Key == "?" ? "Bilinmeyen kat" : g.Key + ". kat", Count: g.Count())).ToList();
        Card("Hangi katta ölüyorlar?", $"Yenilgiyle biten {deaths} sefer, son girilen odanın katına göre.",
            Bars(floors.Select(f => new Bar(f.Name, Part(f.Count, deaths), Share(f.Count, deaths), $"{f.Name}: {Share(f.Count, deaths)} ölüm")).ToList(), 100),
            Table(new[] { "Kat", "Ölüm" }, floors.Select(f => new[] { f.Name, Share(f.Count, deaths) })));
        var killers = n.Deaths.GroupBy(d => d.Killer is "killed" or "(none)" ? "Bilinmeyen" : Sources.Name(d.Killer)).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (Name: g.Key, Count: g.Count(), Floors: string.Join(", ", g.GroupBy(d => d.Floor).OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key}. kat {f.Count()}")))).ToList();
        Card("Onları kim öldürüyor?", killers.Count > 8 ? "Son darbeyi vuran; en çok öldüren 8'i, kalanı tabloda." : "Son darbeyi vuran.",
            Bars(killers.Take(8).Select(k => new Bar(k.Name, Part(k.Count, deaths), Share(k.Count, deaths), $"{k.Name}: {k.Floors}")).ToList(), 100),
            Table(new[] { "Öldüren", "Ölüm", "Katlar" }, killers.Select(k => new[] { k.Name, Share(k.Count, deaths), k.Floors })));

        // Heroes.
        int runs = n.Heroes.Sum(h => h.Runs);
        Card("Hangi kahramanı oynuyorlar?", $"Başlayan {runs} seferin kahramanı.",
            Bars(n.Heroes.Select(h => new Bar(Sources.Name(h.Id), Part(h.Runs, runs), Share(h.Runs, runs), $"{h.Phones} telefon, zafer {Share(h.Won, h.Ended)}")).ToList(), 100),
            Table(new[] { "Kahraman", "Sefer", "Telefon", "Zafer", "Kapıdan çıkış" },
                n.Heroes.Select(h => new[] { Sources.Name(h.Id), Share(h.Runs, runs), h.Phones.ToString(Turkish), Share(h.Won, h.Ended), Share(h.Extracted, h.Ended) })));

        // Weapons.
        var offered = n.Weapons.Where(w => w.Offered > 0).OrderByDescending(w => Part(w.Taken, w.Offered)).ThenBy(w => w.Id, StringComparer.Ordinal).ToList();
        IEnumerable<string[]> WeaponTable() => n.Weapons.Select(w => new[] { Sources.Name(w.Id), Share(w.Taken, w.Offered), Share(w.Won, w.Carried) });
        string[] weaponHead = { "Silah", "Önerilince alınan", "Taşıyanın zaferi" };
        Card("Önerilen hangi silahı alıyorlar?", "Kartı en az bir kez çıkan seferlerde o silahın alınma oranı.",
            Bars(offered.Select(w => new Bar(Sources.Name(w.Id), Part(w.Taken, w.Offered), Share(w.Taken, w.Offered), $"{w.Offered} seferde önerildi, {w.Taken} seferde alındı")).ToList(), 100),
            Table(weaponHead, WeaponTable()));
        var carried = n.Weapons.Where(w => w.Carried > 0).OrderByDescending(w => Part(w.Won, w.Carried)).ThenBy(w => w.Id, StringComparer.Ordinal).ToList();
        double all = Part(n.Won, n.Ended);
        Card("Hangi silahla kazanıyorlar?", $"Biten seferlerde, silahı taşıyanların zafer oranı. Kesikli çizgi bütün seferler: {Share(n.Won, n.Ended)}. Uzun yaşayan daha çok silah toplar; oran tek başına güç demek değil.",
            Bars(carried.Select(w => new Bar(Sources.Name(w.Id), Part(w.Won, w.Carried), Share(w.Won, w.Carried), $"{w.Carried} seferde taşındı, {w.Won} zafer")).ToList(), 100, _ => all),
            Table(weaponHead, WeaponTable()));

        // Achievements.
        var rows = AchievementsReport.Shown(n.Achievements).Select(id => AchievementsReport.Count(id, n.Achievements)).ToList();
        var firstDay = rows.Where(r => r.Day1 > 0).OrderByDescending(r => Part(r.Day1, r.Phones)).ThenBy(r => r.Id, StringComparer.Ordinal).ToList();
        string Simulated(string id)
        {
            if (!Sources.Simulated.TryGetValue(id, out List<SimulatedCell>? cells))
                return "-";
            string low = Num(cells.Min(c => c.RunPercent)), high = Num(cells.Max(c => c.RunPercent));
            return $"%{(low == high ? low : low + "-" + high)} · {Sources.SimulatedRuns} seferde";
        }
        Card("İlk gün hangi başarımlar kazanılıyor?",
            $"O kahramanı oynayan telefonların payı; {(firstDay.Count > 10 ? "en sık 10'u, " : "")}kalanı ve simülasyonla karşılaştırma tabloda. Yalnız telemetrinin gösterebildiği başarımlar; adlar taslak.{LostFirst(" (ilk günü, dosyalarındaki ilk gün)")}",
            Bars(firstDay.Take(10).Select(r => new Bar(Sources.Name(r.Id), Part(r.Day1, r.Phones), Share(r.Day1, r.Phones),
                $"7 günde {Share(r.ByD7, r.MatureD7)}, ilk saatte {Share(r.FirstHour, r.PlayedAnHour)}")).ToList(), 100),
            Table(new[] { "Başarım", "İlk gün", "7 günde", "İlk saatte", "Tek seferde", "Simülasyon (tek seferde)" }, rows.Select(r => new[] { Sources.Name(r.Id), Share(r.Day1, r.Phones),
                Share(r.ByD7, r.MatureD7), Share(r.FirstHour, r.PlayedAnHour), Share(r.RunsGranting, r.Runs), r.Id == AchievementsReport.RecordOnly ? "telemetride yok" : Simulated(r.Id) })));

        // Crashes and lost lines.
        int cut = n.Builds.Sum(b => b.CutShort), open = n.Builds.Sum(b => b.NeverClosed);
        string Health(string name, long count, string of) =>
            $"<li><span class=\"{(count == 0 ? "good" : "warn")}\" aria-hidden=\"true\">{(count == 0 ? "✓" : "!")}</span><strong>{count.ToString("#,0", Turkish)}</strong> {Html(name)} <small>{Html(of)}</small></li>";
        Card("Oyun çöküyor mu, günlükler sağlam mı?", "Telemetri çökmeyi adıyla yazmaz; en yakın iz, arka plana geçmeden kesilen oturumdur (telefonun son oturumu sayılmaz).",
            "<ul class=\"health\">" + Health("aniden kesilen oturum", cut, Share(cut, n.Sessions)) + Health("hiç kapanmayan sefer", open, Share(open, n.RunsStarted)) +
            Health("yırtık ya da bozuk satır", n.Broken, Share(n.Broken, n.Lines + n.Broken)) + Health("telefonun yazamadığı satır", n.Dropped, "") + "</ul>",
            Table(new[] { "Sürüm", "Oturum", "Kesilen", "Sefer", "Kapanmayan" }, n.Builds.Select(b => new[] { Version(b.Version), b.Sessions.ToString(Turkish), Share(b.CutShort, b.Sessions),
                b.Runs.ToString(Turkish), Share(b.NeverClosed, b.Runs) })));

        page.Append("</div>\n<div id=\"tip\" role=\"status\" hidden></div>\n</main>\n<script>").Append(Script).Append("</script>\n</body>\n</html>\n");
        return page.ToString();

        string LostFirst(string how) => n.FirstSeen == n.Phones ? "" : $" İlk açılışı dosyalarında kalmamış telefon: {n.Phones - n.FirstSeen}/{n.Phones}{how}.";
        void Tile(string label, string value, string small, string kind = "") =>
            page.Append($"<div class=\"tile {kind}\"><span>{Html(label)}</span><strong>{Html(value)}</strong><small>{Html(small)}</small></div>\n");
        void Card(string title, string sub, string chart, string table) =>
            page.Append($"<section class=\"card\">\n<h2>{Html(title)}</h2>\n<p>{Html(sub)}</p>\n{chart}\n<details><summary>Tablo</summary>{table}</details>\n</section>\n");
    }

    private const string Empty = "<p class=\"empty\">Henüz veri yok.</p>";

    private static string Version(string text) => text.Length <= 20 && text.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '+') ? text : "?";

    private static string Table(string[] head, IEnumerable<string[]> rows) =>
        "<div class=\"scroll\"><table><thead><tr>" + string.Concat(head.Select(h => $"<th>{Html(h)}</th>")) + "</tr></thead><tbody>" +
        string.Concat(rows.Select(r => "<tr>" + string.Concat(r.Select((c, i) => i == 0 ? $"<th>{Html(c)}</th>" : $"<td>{Html(c)}</td>")) + "</tr>")) + "</tbody></table></div>";

    private static string Mark(Bar bar, string inside, double x, double y, double width, double height) =>
        $"<g class=\"mark\" tabindex=\"0\" role=\"img\" aria-label=\"{Html(bar.Label + ": " + bar.Text)}\" data-value=\"{Html(bar.Label + ": " + bar.Text)}\" data-tip=\"{Html(bar.Tip)}\">" +
        $"<rect class=\"hit\" x=\"{At(x)}\" y=\"{At(y)}\" width=\"{At(width)}\" height=\"{At(height)}\"/>{inside}</g>";

    // Horizontal bars over 0..max, the plot narrow enough that the longest value fits after a full bar. reference: a dashed line
    // across a bar's row (a target, the average).
    private static string Bars(List<Bar> bars, double max, Func<int, double>? reference = null)
    {
        if (bars.Count == 0)
            return Empty;
        const double row = 40;
        double plot = Width - bars.Max(b => b.Text.Length) * 7 - 10, height = bars.Count * row;
        var svg = new StringBuilder($"<svg viewBox=\"0 0 {At(Width)} {At(height)}\" role=\"group\">");
        for (int i = 0; i < bars.Count; i++)
        {
            double top = i * row, w = Math.Clamp(bars[i].Value / max, 0, 1) * plot, y = top + 19, r = Math.Min(4, w);
            string shape = w <= 0 ? "" : $"<path class=\"bar\" d=\"M0 {At(y)}H{At(w - r)}a{At(r)} {At(r)} 0 0 1 {At(r)} {At(r)}V{At(y + 14 - r)}a{At(r)} {At(r)} 0 0 1 {At(-r)} {At(r)}H0Z\"/>";
            string line = reference is null ? "" : $"<line class=\"ref\" x1=\"{At(reference(i) / max * plot)}\" x2=\"{At(reference(i) / max * plot)}\" y1=\"{At(y - 3)}\" y2=\"{At(y + 17)}\"/>";
            svg.Append(Mark(bars[i], $"<text x=\"0\" y=\"{At(top + 13)}\">{Html(bars[i].Label)}</text>{shape}<line class=\"axis\" x1=\"0\" x2=\"0\" y1=\"{At(y - 2)}\" y2=\"{At(y + 16)}\"/>{line}" +
                                     $"<text class=\"value\" x=\"{At(Math.Max(w, line.Length > 0 && Math.Abs(reference!(i) / max * plot - w) < 60 ? reference(i) / max * plot : 0) + 6)}\" y=\"{At(y + 12)}\">{Html(bars[i].Text)}</text>",
                0, top, Width, row));
        }
        return svg.Append("</svg>").ToString();
    }

    // Columns side by side from one baseline, each with its count on its cap.
    private static string Columns(List<Bar> bars)
    {
        const double height = 170, foot = 22, head = 18;
        double slot = Width / bars.Count, w = Math.Min(24, slot - 6), max = Math.Max(1, bars.Max(b => b.Value));
        var svg = new StringBuilder($"<svg viewBox=\"0 0 {At(Width)} {At(height)}\" role=\"group\">");
        for (int i = 0; i < bars.Count; i++)
        {
            double h = bars[i].Value / max * (height - foot - head), x = i * slot + (slot - w) / 2, y = height - foot - h, r = Math.Min(4, h), middle = i * slot + slot / 2;
            string shape = h <= 0 ? "" : $"<path class=\"bar\" d=\"M{At(x)} {At(height - foot)}V{At(y + r)}a{At(r)} {At(r)} 0 0 1 {At(r)} {At(-r)}H{At(x + w - r)}a{At(r)} {At(r)} 0 0 1 {At(r)} {At(r)}V{At(height - foot)}Z\"/>";
            svg.Append(Mark(bars[i], $"{shape}<text class=\"value\" text-anchor=\"middle\" x=\"{At(middle)}\" y=\"{At(y - 5)}\">{Html(bars[i].Text)}</text>" +
                                     $"<text class=\"tick\" text-anchor=\"middle\" x=\"{At(middle)}\" y=\"{At(height - 6)}\">{Html(bars[i].Label)}</text>", i * slot, 0, slot, height));
        }
        return svg.Append($"<line class=\"axis\" x1=\"0\" x2=\"{At(Width)}\" y1=\"{At(height - foot)}\" y2=\"{At(height - foot)}\"/></svg>").ToString();
    }

    private const string Style = """

        :root { color-scheme: light dark; --page: #f9f9f9; --card: #ffffff; --ink: #191919; --soft: #666666; --bar: #257de0; --axis: #c2c2c2; --edge: rgba(11,11,11,.10); --good: #006c10; --warn: #dc3c3d; }
        @media (prefers-color-scheme: dark) { :root { --page: #0b0b0b; --card: #191919; --ink: #efefef; --soft: #9c9c9c; --bar: #338ced; --axis: #474747; --edge: rgba(255,255,255,.10); --good: #53c556; --warn: #eb6263; } }
        * { box-sizing: border-box; }
        body { margin: 0; background: var(--page); color: var(--ink); font: 15px/1.45 system-ui, -apple-system, "Segoe UI", sans-serif; }
        main { max-width: 1240px; margin: 0 auto; padding: 16px; }
        h1 { font-size: 24px; margin: 8px 0; }
        h2 { font-size: 17px; margin: 0 0 4px; line-height: 1.3; }
        p { color: var(--soft); margin: 0 0 12px; font-size: 14px; }
        header p { max-width: 70ch; font-size: 15px; }
        .note { color: var(--ink); border: 1px solid var(--edge); border-radius: 8px; background: var(--card); padding: 8px 12px; }
        .tiles { display: flex; flex-wrap: wrap; gap: 12px; margin: 16px 0 12px; }
        .tile { flex: 1 1 140px; }
        .tile, .card { background: var(--card); border: 1px solid var(--edge); border-radius: 12px; padding: 16px; min-width: 0; }
        .tile span, .tile small { display: block; color: var(--soft); font-size: 13px; }
        .tile strong { display: block; font-size: 28px; font-weight: 600; line-height: 1.3; }
        .tile.hero { flex-basis: 100%; }
        .tile.hero strong { font-size: 52px; line-height: 1.15; }
        .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 340px), 1fr)); gap: 12px; align-items: start; }
        svg { display: block; width: 100%; height: auto; overflow: visible; }
        svg text { font-size: 13px; fill: var(--ink); }
        svg .tick { font-size: 11px; fill: var(--soft); }
        svg .value { font-variant-numeric: tabular-nums; }
        .bar { fill: var(--bar); }
        .hit { fill: transparent; }
        .axis { stroke: var(--axis); stroke-width: 1; }
        .ref { stroke: var(--ink); stroke-width: 1.5; stroke-dasharray: 4 2; }
        .mark { outline: none; }
        .mark:hover .bar, .mark:focus .bar { opacity: .8; }
        .mark:focus-visible .hit { stroke: var(--soft); }
        .empty { padding: 24px 0; }
        .health { list-style: none; margin: 0; padding: 0; }
        .health li { padding: 8px 0; border-top: 1px solid var(--edge); }
        .health li:first-child { border-top: 0; }
        .health strong { font-size: 20px; font-weight: 600; }
        .health small { color: var(--soft); }
        .health span { display: inline-block; width: 24px; font-weight: 700; }
        .good { color: var(--good); } .warn { color: var(--warn); }
        details { margin-top: 12px; }
        summary { cursor: pointer; color: var(--soft); font-size: 14px; padding: 6px 0; }
        .scroll { overflow-x: auto; }
        table { border-collapse: collapse; font-size: 13px; width: 100%; font-variant-numeric: tabular-nums; }
        th, td { text-align: left; padding: 6px 12px 6px 0; border-top: 1px solid var(--edge); vertical-align: top; }
        td { white-space: nowrap; } thead th { color: var(--soft); font-weight: 500; border-top: 0; } tbody th { font-weight: 500; }
        #tip { position: fixed; z-index: 1; max-width: 260px; background: var(--ink); color: var(--card); border-radius: 8px; padding: 8px 10px; font-size: 13px; pointer-events: none; }
        #tip b { display: block; }

        """;

    // The tooltip: a bar's value first, then what the bar does not show. Everything in it is also in the card's table.
    private const string Script = """

        (function () {
          var tip = document.getElementById('tip');
          function show(mark, x, y) {
            var value = document.createElement('b');
            value.textContent = mark.dataset.value;
            tip.replaceChildren(value, document.createTextNode(mark.dataset.tip));
            tip.hidden = false;
            var box = tip.getBoundingClientRect();
            tip.style.left = Math.max(8, Math.min(x + 12, innerWidth - box.width - 8)) + 'px';
            tip.style.top = (y + 16 + box.height > innerHeight ? y - box.height - 12 : y + 16) + 'px';
          }
          function hide() { tip.hidden = true; }
          document.querySelectorAll('.mark').forEach(function (mark) {
            mark.addEventListener('pointermove', function (e) { show(mark, e.clientX, e.clientY); });
            mark.addEventListener('pointerleave', hide);
            mark.addEventListener('focus', function () { var b = mark.getBoundingClientRect(); show(mark, b.left, b.top + b.height / 2); });
            mark.addEventListener('blur', hide);
          });
          addEventListener('scroll', hide, { passive: true });
        })();

        """;
}
