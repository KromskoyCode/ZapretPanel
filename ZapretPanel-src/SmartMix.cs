using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class PanelApp
{
    void TestMix()
    {
        bool initial = mixEnabled;
        string mode = wsMode;
        var samples = new List<Score> {
            new Score { Name = "general", Discord = 4 },
            new Score { Name = "general (ALT)", Youtube = 4 }
        };
        try
        {
            mixEnabled = true;
            foreach (var ws in wsModes)
            {
                wsMode = ws;
                var plan = MixCandidates(samples, "Сеть TEST", null);
                if (plan.Count != 3 || plan[0].Name != "SmartMix|" + ws + "|general|general (ALT)" ||
                    plan.Skip(1).Any(p => !p.Name.StartsWith("AutoGen|")))
                    throw new Exception("Mix plan");
                var basis = Blocks(Arguments("general"));
                var donor = Blocks(Arguments("general (ALT)"));
                var mixed = Blocks(Arguments(plan[0].Name));
                if (!mixed.SequenceEqual(basis.Select(b => b.StartsWith(YoutubeRule) ?
                    donor.Single(d => d.StartsWith(YoutubeRule)) : b)) ||
                    plan.Select(p => Arguments(p.Name)).Concat(names.Select(Arguments)).Distinct().Count() != names.Select(Arguments).Distinct().Count() + 3 ||
                    MixCandidates(samples, "Сеть TEST", plan[0].Name).Any(p => p.Name == plan[0].Name))
                    throw new Exception("Mix rules or deduplication");
                if (Recipe("SmartMix|" + ws + "|general|../bad", names) != null ||
                    CombineRules(basis, Blocks(Arguments("general (ALT5)"))) != null)
                    throw new Exception("Invalid donor accepted");
            }
            var empty = new List<Score>();
            var fallback = MixCandidates(empty, "Сеть TEST", null);
            if (fallback.Count != 3 || fallback.Any(p => !p.Name.StartsWith("AutoGen|")))
                throw new Exception("AutoGen cold start");
            var winner = fallback.Last().Name;
            var old = reportCache;
            var file = Path.GetTempFileName();
            try
            {
                File.WriteAllLines(file, new[] { Header, "general;0;0;0;False;Сеть TEST",
                    winner + ";4;4;100;False;Сеть TEST", "AutoGen|ws-fake|general|bad;4;4;1;False;Сеть TEST" });
                var report = new SavedComparison { Utc = DateTime.UtcNow };
                report.Rows = ReadScores(file, new HashSet<string>(names), report.Mixed);
                reportCache = new List<SavedComparison> { report };
                if (report.Rows.Count != 1 || report.Mixed.Count != 1 ||
                    MixCandidates(empty, "Сеть TEST", null)[0].Name != winner ||
                    MixCandidates(empty, "Сеть OTHER", null)[0].Name == winner)
                    throw new Exception("Mix history or network isolation");
                TestQuickMix(winner, fallback[0].Name);
            }
            finally { reportCache = old; File.Delete(file); }
            mixEnabled = false;
            if (MixCandidates(samples, "Сеть TEST", null).Count != 0)
                throw new Exception("Mix opt-out");
            Console.WriteLine("SmartMix and AutoGen OK for all WS modes");
        }
        finally { mixEnabled = initial; wsMode = mode; }
    }

    void TestQuickMix(string winner, string older)
    {
        const string network = "Сеть TEST";
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Mix-" + Guid.NewGuid())).FullName;
        var path = Path.Combine(dir, "20261201-093000.csv");
        try
        {
            File.WriteAllLines(path, new[] { Header, winner + ";3;4;100;False;" + network });
            reportCache = LoadReports(dir, new HashSet<string>(names));
            if (reportCache.Count != 1 || reportCache[0].Rows.Count != 0 || Aggregate(0).Any())
                throw new Exception("Pair-only report lost or ranked");
            var latest = reportCache[0];
            var prior = new SavedComparison { Utc = DateTime.UtcNow.AddMinutes(-10), Rows = new List<Score>() };
            prior.Mixed.Add(new Score { Name = older, Discord = 4, Youtube = 4, Network = network });
            reportCache.Add(prior);
            var plan = AutoCandidates(network);
            if (plan.Count != 6 || plan[0].Name != winner || plan.Skip(1).Any(p => !names.Contains(p.Name)) ||
                QuickMix(network, winner).Row.Name != older || QuickMix("Сеть OTHER") != null ||
                QuickMix("Без привязки") != null || !MixSuccess(winner).Contains("YouTube"))
                throw new Exception("Quick mix priority");
            var original = wsMode;
            wsMode = "disabled";
            if (QuickMix(network) != null)
                throw new Exception("WS isolation");
            wsMode = original;
            var results = new List<Score>();
            var picked = FindWorkingProfile(plan.Select(p => p.Name).ToList(), results,
                key => System.Threading.Tasks.Task.FromResult(latest.Mixed[0]),
                () => { throw new Exception("Working pair stopped"); }, System.Threading.CancellationToken.None).GetAwaiter().GetResult();
            if (picked.Name != winner || results.Count != 1)
                throw new Exception("Quick mix did not stop");
            var fresh = plan.Select(p => new Score { Name = p.Name, Failed = true }).ToList();
            var extra = MixCandidates(fresh, network, null);
            if (extra.Count != 2 || extra.Any(p => Arguments(p.Name) == Arguments(winner)))
                throw new Exception("Quick mix budget or duplicate");
            latest.Mixed[0].Failed = true;
            if (QuickMix(network).Row.Name != older)
                throw new Exception("Failed pair retried");
            prior.Utc = DateTime.UtcNow.AddHours(-49);
            if (QuickMix(network) != null)
                throw new Exception("Expired pair");
            Console.WriteLine("Quick mix, saved pairs, network, WS, expiry and fallback budget OK");
        }
        finally { File.Delete(path); Directory.Delete(dir); }
    }

    bool mixEnabled;
    bool CanMix
    {
        get
        {
            return modern && mixEnabled;
        }
    }
    const string Separator = " --new ";
    const string YoutubeRule = "--name=\"Youtube\" ";

    // A report may only reference two installed profiles. Never load command lines from it.
    static string[] Recipe(string key, ICollection<string> allowed)
    {
        var fields = key.Split('|');
        return fields.Length == 4 && (fields[0] == "SmartMix" || fields[0] == "AutoGen") &&
            wsModes.Contains(fields[1]) && fields[2] != fields[3] &&
            allowed.Contains(fields[2]) && allowed.Contains(fields[3]) ? fields : null;
    }

    static string[] Blocks(string args)
    {
        return args.Split(new[] { Separator }, StringSplitOptions.None);
    }

    static string CombineRules(string[] basis, string[] donor)
    {
        // Keep global settings, templates, WS and the other rule groups intact.
        if (basis.Length < 3 || donor.Length < 3 || basis[0] != donor[0] || basis[1] != donor[1])
            return null;
        var from = donor.Where(b => b.StartsWith(YoutubeRule, StringComparison.Ordinal)).ToArray();
        int index = Array.FindIndex(basis, b => b.StartsWith(YoutubeRule, StringComparison.Ordinal));
        if (index < 2 || from.Length != 1 || basis[index] == from[0] ||
            basis.Count(b => b.StartsWith(YoutubeRule, StringComparison.Ordinal)) != 1)
            return null;
        var result = (string[])basis.Clone();
        result[index] = from[0];
        return String.Join(Separator, result);
    }

    string MixedArguments(string key)
    {
        var recipe = Recipe(key, names);
        if (!modern || recipe == null || recipe[1] != wsMode)
            throw new InvalidDataException("Профиль недоступен для текущего ядра или режима WS.");
        var args = CombineRules(Blocks(Arguments(recipe[2])), Blocks(Arguments(recipe[3])));
        if (args == null)
            throw new InvalidDataException("Несовместимые правила YouTube.");
        return args;
    }

    static string MixSources(string[] parts)
    {
        return "Discord — " + Original(parts[2]) + "   ·   YouTube — " + Original(parts[3]);
    }

    static string MixSuccess(string key)
    {
        var parts = key.Split('|');
        return parts[0] + " нашёл рабочую пару\n" + MixSources(parts);
    }

    void ShowMixStatus()
    {
        var advice = Label("mixAdvice");
        var active = CanMix && owned != null && !comparing && autoSearch == null && running != null
            ? Recipe(running, names) : null;
        var quick = CanMix && AutoStartProfile && owned == null && autoSearch == null && !readingReports
            ? QuickMix(CurrentNetwork) : null;
        Btn("mixHistory").Visibility = CanMix ? Visibility.Visible : Visibility.Collapsed;
        advice.Foreground = Color(active == null ? "#D7D7E5" : "#79EBC8");
        advice.Text = active != null ? "●  " + active[0] + "   ·   " + MixSources(active) :
            !modern ? "Discord и YouTube работают по отдельности? В zapret2 есть SmartMix." :
            !CanMix ? "Для Discord и YouTube нужны разные профили? Попробуйте SmartMix и AutoGen." :
            autoSearch != null ? "Проверяем, отвечают ли Discord и YouTube." :
            !AutoStartProfile ? "Для SmartMix и AutoGen выберите «Автоподбор»." :
            quick != null ? "Сначала проверим " + Short(quick.Row.Name) :
            owned != null ? "Сейчас используется обычный профиль." :
            "SmartMix и AutoGen включены  ·  до трёх сочетаний";
        advice.ToolTip = advice.Text;
    }

    static DockPanel MixResultLine(string service, string score, string profile)
    {
        var line = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        var label = UiText(service);
        label.Width = 78;
        var count = UiText(score, 13, "#F6F6FC");
        count.Width = 42;
        line.Children.Add(label);
        line.Children.Add(count);
        line.Children.Add(UiText(Original(profile), 13, "#F6F6FC"));
        return line;
    }

    Border MixHistoryCard()
    {
        var body = new StackPanel { Width = 382 };
        body.Children.Add(CardTitle("История пар"));
        body.Children.Add(UiText("Эта сеть   ·   48 часов   ·   YouTube WS " + (wsMode == "disabled" ? "выкл." : wsMode)));
        var entries = MixHistory(CurrentNetwork).ToList();
        var summary = UiText(readingReports ? "Загружаем результаты…" :
            !CurrentNetwork.StartsWith("Сеть ") ? "Подключитесь к сети, чтобы увидеть её историю." :
            entries.Count == 0 ? "Здесь появятся результаты, когда автоподбор попробует объединить два профиля." :
            "Оба сайта ответили   ·   " + entries.Count(x => BothServices(x.Row)) + " из " + entries.Count +
            " проверок. Например, 3/4 означает, что сайт ответил на три запроса из четырёх.", 13, "#C5AEFF");
        summary.Margin = new Thickness(0, 7, 0, 0);
        body.Children.Add(summary);
        if (entries.Count == 0)
            return DetailsFrame(body);

        var list = new StackPanel();
        var quick = QuickMix(CurrentNetwork);
        foreach (var entry in entries)
        {
            var row = entry.Row;
            var item = new StackPanel();
            var header = new DockPanel();
            var time = UiText(entry.Utc.ToLocalTime().ToString("dd.MM   HH:mm"));
            DockPanel.SetDock(time, Dock.Right);
            header.Children.Add(time);
            bool ok = BothServices(row);
            string state = row.Failed ? "Ошибка проверки" : ok ? "Оба сайта ответили" :
                row.Discord > 0 ? "Только Discord" : row.Youtube > 0 ? "Только YouTube" : "Нет ответа";
            var title = UiText(entry.Parts[0] + "   ·   " + state, 13, ok ? "#79EBC8" : "#FFCA80");
            title.FontWeight = FontWeights.SemiBold;
            header.Children.Add(title);
            item.Children.Add(header);
            item.Children.Add(MixResultLine("Discord", row.Ds, entry.Parts[2]));
            item.Children.Add(MixResultLine("YouTube", row.Yt, entry.Parts[3]));
            if (quick != null && row == quick.Row)
            {
                var next = UiText("Следующий автоподбор начнётся с этой пары", 12, "#C5AEFF");
                next.Margin = new Thickness(0, 5, 0, 0);
                item.Children.Add(next);
            }
            list.Children.Add(new Border
            {
                Child = item,
                Background = Color("#232431"),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 7, 5, 0),
                CornerRadius = new CornerRadius(9)
            });
        }
        var viewer = new ScrollViewer
        {
            Content = list,
            MaxHeight = 310,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        viewer.Resources[typeof(ScrollBar)] = w.FindResource(typeof(ScrollBar));
        body.Children.Add(viewer);
        return DetailsFrame(body);
    }

    sealed class MixEntry
    {
        public DateTime Utc;
        public Score Row;
        public string[] Parts;
        public string Pair
        {
            get
            {
                return Parts[2] + "|" + Parts[3];
            }
        }
    }

    IEnumerable<MixEntry> MixHistory(string network)
    {
        if (!modern || !network.StartsWith("Сеть "))
            yield break;
        foreach (var report in RecentReports().Take(100))
            foreach (var row in report.Mixed)
            {
                if (row.Network != network)
                    continue;
                var parts = Recipe(row.Name, names);
                if (parts != null && parts[1] == wsMode)
                    yield return new MixEntry { Row = row, Parts = parts, Utc = report.Utc };
            }
    }

    IEnumerable<MixEntry> LatestPairs(string network)
    {
        var seen = new HashSet<string>();
        foreach (var entry in MixHistory(network))
            if (seen.Add(entry.Pair))
                yield return entry;
    }

    MixEntry QuickMix(string network, string exclude = null)
    {
        if (!CanMix)
            return null;
        var skip = exclude == null ? null : Recipe(exclude, names);
        return LatestPairs(network).FirstOrDefault(x => BothServices(x.Row) &&
            (skip == null || skip[2] != x.Parts[2] || skip[3] != x.Parts[3]));
    }

    List<AutoPick> MixCandidates(List<Score> fresh, string network, string exclude)
    {
        var picks = new List<AutoPick>();
        if (!CanMix)
            return picks;
        var attempted = fresh.Where(r => !names.Contains(r.Name)).ToList();
        if (attempted.Count >= 3)
            return picks;
        var rows = fresh.Where(r => names.Contains(r.Name)).Concat(RecentReports().Take(100)
            .SelectMany(r => r.Rows).Where(s => network.StartsWith("Сеть ") && s.Network == network)).ToList();
        var discord = Rank(rows, 2).Where(r => r.Discord > 0).Select(r => r.Name).ToList();
        var youtube = Rank(rows, 3).Where(r => r.Youtube > 0).Select(r => r.Name).ToList();
        var previous = LatestPairs(network).ToList();
        var profiles = new Dictionary<string, string[]>();
        var seen = new HashSet<string>();
        foreach (var name in names)
        {
            string args = Arguments(name);
            profiles.Add(name, Blocks(args));
            seen.Add(args);
        }
        if (exclude != null && Recipe(exclude, names) != null)
            seen.Add(MixedArguments(exclude));
        foreach (var attempt in attempted)
        {
            var fields = Recipe(attempt.Name, names);
            if (fields != null)
                seen.Add(CombineRules(profiles[fields[2]], profiles[fields[3]]));
        }
        var pairs = (from d in discord from y in youtube select new[] { d, y }).ToList();
        var untested = names.Where(n => !fresh.Any(r => r.Name == n)).ToList();
        var bases = discord.Concat(untested).Concat(names).Distinct().ToList();
        var donors = youtube.Concat(untested).Concat(names).Distinct().ToList();
        // Explore different bases and donors before repeating one side.
        var generated = from offset in Enumerable.Range(0, donors.Count)
                        from i in Enumerable.Range(0, bases.Count)
                        select new[] { bases[i], donors[(i + offset) % donors.Count] };
        var cached = previous.Where(x => BothServices(x.Row)).OrderByDescending(x => x.Row.Ok)
            .ThenBy(x => x.Row.Median).Select(x => x.Parts.Skip(2).ToArray()).ToList();
        var failed = new HashSet<string>(previous.Where(x => !BothServices(x.Row))
            .Select(x => x.Parts[2] + "|" + x.Parts[3]));
        var candidates = cached.Concat(pairs).Concat(generated).ToList();
        foreach (var pair in candidates.OrderBy(p => failed.Contains(p[0] + "|" + p[1])))
        {
            string args = CombineRules(profiles[pair[0]], profiles[pair[1]]);
            if (args == null || !seen.Add(args))
                continue;
            bool proven = discord.Contains(pair[0]) && youtube.Contains(pair[1]);
            string kind = proven ? "SmartMix" : "AutoGen";
            string key = String.Join("|", kind, wsMode, pair[0], pair[1]);
            bool reused = cached.Any(p => p.SequenceEqual(pair));
            picks.Add(new AutoPick(key, reused ? "Из истории" : proven ? "По замерам" : "Пробная пара"));
            if (picks.Count + attempted.Count == 3)
                break;
        }
        return picks;
    }
}
