using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Reflection;

partial class PanelApp
{
    bool modern;
    string wsMode = "ws-disorder";
    static readonly string[] wsModes = { "disabled", "ws-disorder", "ws-disorder2", "ws-fake" };
    readonly Dictionary<string, string> componentHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    string EngineName
    {
        get
        {
            return modern ? "zapret2 1.0.7" : "zapret";
        }
    }
    string EngineExe
    {
        get
        {
            return modern ? "winws2.exe" : "winws.exe";
        }
    }
    string EngineRoot
    {
        get
        {
            return modern ? PathOf("zapret2") : root;
        }
    }
    string EnginePath(string name)
    {
        return Path.Combine(EngineRoot, name);
    }
    string EngineBin
    {
        get
        {
            return EnginePath("bin");
        }
    }
    string EngineProgram
    {
        get
        {
            return Path.Combine(EngineBin, EngineExe);
        }
    }
    string EnginePrefix
    {
        get
        {
            return modern ? @"zapret2\" : @"bin\";
        }
    }
    string EngineSettings
    {
        get
        {
            return AiPath("engine.ini");
        }
    }
    string ProfileSettings
    {
        get
        {
            return modern ? AiPath("settings-v2.ini") : config;
        }
    }
    string[] EngineNames(bool v2)
    {
        string dir = v2 ? PathOf("zapret2") : root;
        if (!Directory.Exists(dir))
            return new string[0];
        return Directory.GetFiles(dir, "general*.bat").Select(Path.GetFileNameWithoutExtension)
         .Where(n => !v2 || componentHashes.ContainsKey(@"zapret2\" + n + ".bat"))
         .OrderBy(x => Regex.Replace(x, @"\d+", m => m.Value.PadLeft(5, '0'))).ToArray();
    }
    void ReadEngine()
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("components.sha256"))
        using (var reader = new StreamReader(stream))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                int sep = line.LastIndexOf(' ');
                if (sep <= 0 || line.Length - sep != 65)
                    throw new InvalidDataException("Проверьте список компонентов.");
                componentHashes.Add(line.Substring(0, sep), line.Substring(sep + 1));
            }
        }
        modern = File.Exists(PathOf(@"zapret2\bin\winws2.exe"));
        try
        {
            if (File.Exists(EngineSettings))
            {
                var a = File.ReadAllLines(EngineSettings);
                if (a.Length == 2 || a.Length == 3)
                {
                    mixEnabled = a.Length == 3 && a[2] == "mix";
                    if (a[0] == "1" && File.Exists(PathOf(@"bin\winws.exe")))
                        modern = false;
                    if (wsModes.Contains(a[1]))
                        wsMode = a[1];
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    void StoreEngine(bool v2, string mode, bool mix)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(config));
        string temp = EngineSettings + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllLines(temp, new[] { v2 ? "2" : "1", mode, mix ? "mix" : "off" });
            if (File.Exists(EngineSettings))
                File.Replace(temp, EngineSettings, null);
            else
                File.Move(temp, EngineSettings);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    static Border MixDetailsCard()
    {
        var body = new StackPanel { Width = 360 };
        body.Children.Add(CardTitle("Когда это пригодится?"));
        body.Children.Add(UiText("Бывает, что на одном профиле открывается Discord, а на другом — YouTube. Чтобы не переключаться между ними вручную, можно попробовать объединить их настройки."));
        Action<string, string> explain = (title, text) =>
        {
            var heading = UiText(title, 14, "#C5AEFF");
            heading.FontWeight = FontWeights.SemiBold;
            heading.Margin = new Thickness(0, 10, 0, 3);
            body.Children.Add(heading);
            body.Children.Add(UiText(text));
        };
        explain("SmartMix", "Допустим, Discord работает на ALT 3, а YouTube — на ALT 7. Панель возьмёт ALT 3 за основу и заменит в нём только настройки YouTube на те, что сработали в ALT 7.");
        explain("AutoGen", "Панель попробует и другие сочетания, даже если вы ещё не проверяли профили. Исходные профили останутся как есть.");
        explain("Как включить", "Остановите Zapret, выберите zapret2, поставьте галочку и нажмите «Применить». На главной выберите «Автоподбор» и запустите Zapret.");
        var note = UiText("Если в этой сети уже помогла пара, панель проверит её первой. Всего за запуск — до пяти профилей и трёх пар. В «Истории пар» на главной видны результаты за 48 часов. Видео и голосовой чат проверьте отдельно.");
        note.Margin = new Thickness(0, 10, 0, 0);
        body.Children.Add(note);
        return DetailsFrame(body);
    }

    void EnginePanel(StackPanel list)
    {
        var box = new StackPanel();
        box.Children.Add(CardTitle("Ядро Zapret"));
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 12) };
        box.Children.Add(row);
        var pick = new ComboBox { ItemsSource = new[] { "zapret2 1.0.7   ·   Flowseal 2.0.0", "zapret   ·   Flowseal 1.10.4" }, SelectedIndex = modern ? 0 : 1, Padding = new Thickness(10, 8, 10, 8) };
        var ws = new ComboBox { ItemsSource = new[] { "Выкл.", "ws-disorder", "ws-disorder2", "ws-fake" }, SelectedIndex = Array.IndexOf(wsModes, wsMode), Padding = new Thickness(10, 8, 10, 8), Width = 145, IsEnabled = modern };
        var apply = UiButton("Применить");
        Primary(apply);
        apply.Margin = new Thickness(12, 0, 0, 0);
        w.RegisterName("engineChoice", pick);
        w.RegisterName("wsChoice", ws);
        w.RegisterName("engineApply", apply);
        DockPanel.SetDock(apply, Dock.Right);
        row.Children.Add(apply);
        DockPanel.SetDock(ws, Dock.Right);
        row.Children.Add(ws);
        var caption = UiText("YouTube WS");
        caption.Margin = new Thickness(12, 0, 8, 0);
        DockPanel.SetDock(caption, Dock.Right);
        row.Children.Add(caption);
        row.Children.Add(pick);
        var info = UiText("Смена ядра доступна после остановки Zapret. У каждого ядра свои профили и история.");
        var mix = Option("SmartMix и AutoGen для Discord и YouTube", mixEnabled);
        mix.IsEnabled = modern;
        mix.ToolTip = "Если для Discord и YouTube нужны разные профили, панель попробует их объединить.";
        var details = new Button
        {
            Content = new TextBlock { Text = "Как это работает?", TextDecorations = TextDecorations.Underline },
            Background = System.Windows.Media.Brushes.Transparent,
            Foreground = Color("#C5AEFF"),
            Padding = new Thickness(4, 0, 4, 0),
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        };
        w.RegisterName("mixChoice", mix);
        w.RegisterName("mixDetails", details);
        AttachDetails(details, MixDetailsCard);
        var mixRow = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        DockPanel.SetDock(details, Dock.Right);
        mixRow.Children.Add(details);
        mixRow.Children.Add(mix);
        box.Children.Add(mixRow);
        box.Children.Add(info);
        pick.SelectionChanged += delegate
        {
            mix.IsEnabled = ws.IsEnabled = pick.SelectedIndex == 0;
            info.Text = "Для смены ядра нажмите «Применить».";
        };
        apply.Click += async delegate
        {
            if (owned != null || switching || comparing || recovering || aiBusy || changingEngine)
            {
                info.Text = "Остановите Zapret и дождитесь завершения активных операций.";
                return;
            }
            bool next = pick.SelectedIndex == 0;
            string mode = wsModes[ws.SelectedIndex];
            changingEngine = true;
            apply.IsEnabled = pick.IsEnabled = mix.IsEnabled = ws.IsEnabled = false;
            Modes();
            try
            {
                if (await Bounded(System.Threading.Tasks.Task.Run((Func<bool>)External), 4000))
                    throw new Exception("Сначала остановите внешний winws или winws2.");
                await VerifyLaunch(next ? @"zapret2\" : @"bin\");
                var files = EngineNames(next);
                if (files.Length == 0)
                    throw new IOException("Нет профилей выбранного ядра. Распакуйте полный архив.");
                if (modern != next && Selected != saved && !Notice(w, "Несохранённый выбор будет сброшен. Сменить ядро?", "Смена ядра", "Сменить"))
                    return;
                StoreEngine(next, mode, mix.IsChecked == true);
                mixEnabled = mix.IsChecked == true;
                wsMode = mode;
                if (modern != next)
                {
                    modern = next;
                    archive = false;
                    profiles.Items.Clear();
                    names.Clear();
                    names.AddRange(files);
                    Label("count").Text = names.Count.ToString();
                    Load();
                    nextCleanup = DateTime.MinValue;
                    ApplyReports(new List<SavedComparison>());
                    await RefreshReports();
                }
                info.Text = EngineName + "   ·   " + names.Count + " профиля" + (modern ? "   ·   YouTube WS   " + wsMode : "");
                Note("Настройки сохранены. Выбранное ядро запустится с главной страницы.");
            }
            catch (Exception e) { info.Text = e.Message; }
            finally { changingEngine = false; apply.IsEnabled = pick.IsEnabled = true; mix.IsEnabled = ws.IsEnabled = pick.SelectedIndex == 0; Modes(); Update(); }
        };
        var card = PanelCard(box);
        w.RegisterName("engineCard", card);
        list.Children.Add(card);
    }
    bool changingEngine;
    void StartEngine(string args)
    {
        StartProcess(EngineProgram, args, EngineBin);
    }
    string[] VerifiedLines(string relative)
    {
        string key = @"zapret2\" + relative, expected;
        var bytes = File.ReadAllBytes(PathOf(key));
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            if (!componentHashes.TryGetValue(key, out expected) || BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "") != expected)
                throw new IOException("Проверьте файл " + key + ". Он отличается от релиза Flowseal.");
        }
        return Encoding.UTF8.GetString(bytes).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
    }
    string ExpandWS(string args)
    {
        string options = "", profile = "";
        if (wsMode != "disabled")
        {
            // Read only the three data declarations from the pinned upstream script. Never run cmd.exe.
            var lines = VerifiedLines("service.bat");
            var mode = lines.Single(s => s.StartsWith("call :youtube_ws_mode " + wsMode + " "));
            var values = Regex.Matches(mode, "\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToArray();
            Func<string, string> setting = key =>
            {
                string prefix = "set \"" + key + "=";
                string s = lines.Single(row => row.StartsWith(prefix) && row.Length > prefix.Length + 1);
                return s.Substring(prefix.Length, s.Length - prefix.Length - 1);
            };
            options = setting("YoutubeWSOptions") + (values.Length == 2 ? " " + values[1] : "");
            profile = setting("YoutubeWSProfile").Replace("%YoutubeWSActions%", values[0]);
        }
        return args.Replace("%YoutubeWSOptions%", options).Replace("%YoutubeWSProfile%", profile);
    }
    async System.Threading.Tasks.Task TestSwitchEngines()
    {
        Navigate("preferences");
        var pick = Ui<ComboBox>("engineChoice");
        var ws = Ui<ComboBox>("wsChoice");
        var mix = Ui<CheckBox>("mixChoice");
        if (!modern || names.Count != 24)
            throw new Exception("Initial engine");
        profiles.SelectedIndex = ProfileIndex("general (ALT14)");
        Save();
        foreach (bool next in new[] { false, true })
        {
            pick.SelectedIndex = next ? 0 : 1;
            ws.SelectedIndex = 2;
            if (mix.IsEnabled != next)
                throw new Exception("Mix engine availability");
            mix.IsChecked = next;
            Btn("engineApply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (int i = 0; i < 200 && changingEngine; i++)
                await System.Threading.Tasks.Task.Delay(100);
            if (changingEngine || modern != next || names.Count != (next ? 24 : 22) || File.ReadAllLines(EngineSettings)[0] != (next ? "2" : "1") ||
               ReportDir.EndsWith("Tests-v2") != next || !names.Contains(Selected) || EngineExe != (next ? "winws2.exe" : "winws.exe"))
                throw new Exception("Switch failed");
            if (CanMix != next || File.ReadAllLines(EngineSettings)[2] != (next ? "mix" : "off"))
                throw new Exception("Mix settings");
            if (next && (Selected != "general (ALT14)" || wsMode != "ws-disorder2"))
                throw new Exception("Profile restore failed");
        }
        Console.WriteLine("UI engine switch, independent settings and ALT14 restore OK");
    }
    void TestEngines(bool execute)
    {
        bool initial = modern;
        string initialMode = wsMode;
        var previous = names.ToArray();
        try
        {
            foreach (bool v2 in new[] { false, true })
            {
                modern = v2;
                names.Clear();
                names.AddRange(EngineNames(v2));
                if (names.Count != (v2 ? 24 : 22))
                    throw new Exception("Missing profiles " + EngineName);
                int total = 0;
                foreach (var mode in v2 ? wsModes : new[] { "disabled" })
                {
                    wsMode = mode;
                    foreach (string name in names)
                    {
                        var args = Arguments(name);
                        if (args.Contains("GooglevideoWS") != (v2 && mode != "disabled") || args.Contains("%Youtube") || args.Contains("%LUA%"))
                            throw new Exception(name + " WS");
                        if (execute)
                        {
                            using (var process = Process.Start(new ProcessStartInfo(EngineProgram, "--dry-run " + args) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = EngineBin }))
                            {
                                if (!process.WaitForExit(7000))
                                {
                                    process.Kill();
                                    throw new TimeoutException(name);
                                }
                                if (process.ExitCode != 0)
                                    throw new Exception(EngineName + " " + mode + " " + name + " " + process.ExitCode);
                            }
                        }
                        total++;
                    }
                }
                Console.WriteLine(EngineName + " validated " + total + " configurations");
            }
        }
        finally { modern = initial; wsMode = initialMode; names.Clear(); names.AddRange(previous); }
    }
}
