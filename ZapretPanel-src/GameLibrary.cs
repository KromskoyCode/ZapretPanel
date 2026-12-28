using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

partial class PanelApp
{
    sealed class GameEntry
    {
        public string Name, Target, Folder;
        public bool Valorant, Riot;
        public bool Manual
        {
            get
            {
                return Folder == null && !Riot;
            }
        }
        public string Source
        {
            get
            {
                return Riot || Valorant ? "Riot Client" : Manual ? "На компьютере" : "Steam";
            }
        }
        public string Key
        {
            get
            {
                return Valorant ? "riot:valorant" : Target;
            }
        }
        public CardLook Look = new CardLook();
        public string Title
        {
            get
            {
                return String.IsNullOrWhiteSpace(Look.Alias) ? Name : Look.Alias;
            }
        }
        public BitmapSource Cover, Badge;
        public bool ArtworkLoaded;
        public int ArtworkRevision;
        public Task ArtworkTask;
        public ImageSource Icon;
        public bool IconChecked;
    }

    readonly List<GameEntry> libraryGames = new List<GameEntry>();
    readonly HashSet<string> hiddenGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string GameFile
    {
        get
        {
            return Path.Combine(Path.GetDirectoryName(config), "games.txt");
        }
    }

    static bool LocalGamePath(string path)
    {
        return !String.IsNullOrEmpty(path) && Regex.IsMatch(path, @"^[A-Za-z]:[\\/]") &&
            (Same(Path.GetExtension(path), ".exe") || Same(Path.GetExtension(path), ".lnk"));
    }

    static GameEntry ManualGame(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        bool valorant = Same(name, "VALORANT") || Same(name, ValorantProcess);
        return new GameEntry { Name = valorant ? "VALORANT" : name, Target = path, Valorant = valorant };
    }

    const string ValorantProcess = "VALORANT-Win64-Shipping";
    const string ValorantArgs = "--launch-product=valorant --launch-patchline=live";

    static string RiotData
    {
        get
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games");
        }
    }

    static Dictionary<string, object> RiotSettings()
    {
        string file = Path.Combine(RiotData, "RiotClientInstalls.json");
        if (File.Exists(file))
            return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(file));
        return null;
    }

    static void AddRiotInstalls(List<GameEntry> games, IEnumerable<string> directories)
    {
        foreach (string dir in directories)
        {
            if (!Regex.IsMatch(dir, @"^[A-Za-z]:[\\/]"))
                continue;
            string path = Path.GetFullPath(Path.Combine(dir, "VALORANT.exe"));
            if (File.Exists(path) && !games.Any(g => g.Valorant))
                games.Add(new GameEntry { Name = "VALORANT", Target = path, Valorant = true, Riot = true });
        }
    }

    static List<GameEntry> RiotGames()
    {
        var result = new List<GameEntry>();
        try
        {
            var settings = RiotSettings();
            object clients;
            if (settings != null && settings.TryGetValue("associated_client", out clients) && clients is Dictionary<string, object>)
                AddRiotInstalls(result, ((Dictionary<string, object>)clients).Keys);
        }
        catch (Exception ex) { Debug.WriteLine(ex.Message); }

        // Use the installed launcher's own shortcuts for other Riot products.
        foreach (var location in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs })
        {
            string dir = Path.Combine(Environment.GetFolderPath(location), "Riot Games");
            if (!Directory.Exists(dir))
                continue;
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                foreach (string path in Directory.EnumerateFiles(dir, "*.lnk"))
                {
                    try
                    {
                        dynamic shortcut = shell.CreateShortcut(path);
                        string client = shortcut.TargetPath;
                        string args = shortcut.Arguments;
                        if (!LocalGamePath(client) || !Same(Path.GetFileName(client), "RiotClientServices.exe") || !File.Exists(client))
                            continue;
                        var product = Regex.Match(args ?? "", @"(?:^|\s)--launch-product=([a-z0-9_]+)(?:\s|$)", RegexOptions.IgnoreCase);
                        if (!product.Success || !Regex.IsMatch(args, @"(?:^|\s)--launch-patchline=live(?:\s|$)", RegexOptions.IgnoreCase))
                            continue;
                        var entry = ManualGame(path);
                        entry.Riot = true;
                        entry.Valorant = Same(product.Groups[1].Value, "valorant");
                        if (!result.Any(g => SameGame(g, entry)))
                            result.Add(entry);
                    }
                    catch (Exception ex) { Debug.WriteLine(ex.Message); }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }
        return result;
    }

    static bool SameGame(GameEntry a, GameEntry b)
    {
        return Same(a.Target, b.Target) || (a.Valorant && b.Valorant) ||
            (a.Riot && b.Riot && Same(a.Name, b.Name));
    }

    static string RiotClientPath()
    {
        try
        {
            var settings = RiotSettings();
            if (settings != null)
            {
                foreach (string key in new[] { "rc_live", "rc_default" })
                {
                    object value;
                    if (!settings.TryGetValue(key, out value))
                        continue;
                    string path = value as string;
                    if (LocalGamePath(path) && Same(Path.GetFileName(path), "RiotClientServices.exe") && File.Exists(path))
                        return Path.GetFullPath(path);
                }
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex.Message); }
        foreach (var location in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs })
        {
            string shortcut = Path.Combine(Environment.GetFolderPath(location), "Riot Games", "VALORANT.lnk");
            if (!File.Exists(shortcut))
                continue;
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                string path = shell.CreateShortcut(shortcut).TargetPath;
                if (LocalGamePath(path) && Same(Path.GetFileName(path), "RiotClientServices.exe") && File.Exists(path))
                    return path;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }
        return null;
    }

    static string SteamField(string line, string key)
    {
        string[] fields = line.Split('"');
        return fields.Length == 5 && Same(fields[1], key) ? fields[3].Replace(@"\\", @"\") : null;
    }

    static GameEntry SteamGame(string manifest)
    {
        string id = null, title = null, dir = null;
        foreach (string line in File.ReadLines(manifest).Take(100))
        {
            id = id ?? SteamField(line, "appid");
            title = title ?? SteamField(line, "name");
            dir = dir ?? SteamField(line, "installdir");
            if (id != null && title != null && dir != null)
                break;
        }
        if (!Regex.IsMatch(id ?? "", "^[0-9]{1,10}$") || id == "228980" || String.IsNullOrWhiteSpace(title)
            || String.IsNullOrWhiteSpace(dir) || dir == "." || dir == ".." || dir.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return null;
        string folder = Path.Combine(Path.GetDirectoryName(manifest), "common", dir);
        return Directory.Exists(folder) ? new GameEntry { Name = title, Target = "steam://rungameid/" + id, Folder = folder + "\\" } : null;
    }

    static List<GameEntry> SteamGames()
    {
        var result = new List<GameEntry>();
        try
        {
            string rootPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (String.IsNullOrEmpty(rootPath))
                return result;
            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(rootPath) };
            string index = Path.Combine(rootPath, "steamapps", "libraryfolders.vdf");
            if (File.Exists(index))
                foreach (string line in File.ReadLines(index).Take(20000))
                {
                    string path = SteamField(line, "path");
                    if (path != null && Regex.IsMatch(path, @"^[A-Za-z]:[\\/]"))
                        roots.Add(Path.GetFullPath(path));
                }
            foreach (string folder in roots)
            {
                string dir = Path.Combine(folder, "steamapps");
                if (!Directory.Exists(dir))
                    continue;
                foreach (string manifest in Directory.EnumerateFiles(dir, "appmanifest_*.acf"))
                {
                    try
                    {
                        var entry = SteamGame(manifest);
                        if (entry != null)
                            result.Add(entry);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex.Message); }
        return result;
    }

    const string CardFormat = "ZapretPanel games v2";
    // A launcher or library drive may be offline when the list is refreshed.
    sealed class MissingCard
    {
        public int Position;
        public string Key;
        public CardLook Look;
    }
    readonly List<MissingCard> missingCards = new List<MissingCard>();

    void LoadCards(string[] lines, IEnumerable<GameEntry> installed)
    {
        missingCards.Clear();
        hiddenGames.Clear();
        var order = new List<string>();
        var looks = new Dictionary<string, CardLook>(StringComparer.OrdinalIgnoreCase);
        bool cards = lines.FirstOrDefault() == CardFormat;
        foreach (string line in lines.Skip(cards ? 1 : 2))
        {
            if (cards && (line.Length < 3 || line[1] != '\t'))
                continue;
            string value = cards ? line.Substring(2) : line;
            if (cards && line[0] == 'C')
            {
                var parts = value.Split('\t');
                if (parts.Length == 6)
                    looks[parts[0]] = CardLook.Parse(parts);
            }
            else if (cards && line[0] == 'H')
                hiddenGames.Add(value);
            else if (cards && line[0] == 'A')
                order.Add(value);
            else if (LocalGamePath(value))
            {
                var game = ManualGame(value);
                order.Add(game.Key);
                if (!libraryGames.Any(g => SameGame(g, game)))
                    libraryGames.Add(game);
            }
        }
        var keys = new HashSet<string>(libraryGames.Select(g => g.Key), StringComparer.OrdinalIgnoreCase);
        foreach (var game in installed.OrderBy(g => g.Name))
            if (keys.Add(game.Key))
                libraryGames.Add(game);
        var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < order.Count; i++)
        {
            if (!keys.Contains(order[i]) && !ranks.ContainsKey(order[i]))
            {
                CardLook look;
                looks.TryGetValue(order[i], out look);
                missingCards.Add(new MissingCard { Position = i, Key = order[i], Look = look });
            }
            ranks[order[i]] = i;
        }
        var sorted = libraryGames.OrderBy(g => ranks.ContainsKey(g.Key) ? ranks[g.Key] : int.MaxValue).ToArray();
        libraryGames.Clear();
        libraryGames.AddRange(sorted);
        foreach (var game in libraryGames)
        {
            CardLook look;
            if (looks.TryGetValue(game.Key, out look))
                game.Look = look;
        }
    }

    async void ReadGames()
    {
        try
        {
            var installed = await Task.Run(() => RiotGames().Concat(SteamGames()).ToList());
            if (closed)
                return;
            LoadCards(File.Exists(GameFile) ? File.ReadAllLines(GameFile) : new string[0], installed);
            GameMessage("");
            addGame.IsEnabled = gameSearch.IsEnabled = true;
            RenderGames();
        }
        catch (Exception e) { gameGuide.Text = "Не удалось открыть библиотеку."; GameMessage(e.Message); }
    }

    IEnumerable<string> GameLines()
    {
        yield return CardFormat;
        int available = 0, missing = 0;
        while (available < libraryGames.Count || missing < missingCards.Count)
        {
            if (missing < missingCards.Count && (available == libraryGames.Count ||
                missingCards[missing].Position <= available + missing))
            {
                var saved = missingCards[missing++];
                yield return "A\t" + saved.Key;
                if (saved.Look != null)
                    yield return saved.Look.Line(saved.Key);
                continue;
            }
            var game = libraryGames[available++];
            yield return game.Manual ? "M\t" + game.Target : "A\t" + game.Key;
            if (!game.Look.Default)
                yield return game.Look.Line(game.Key);
        }
        foreach (string key in hiddenGames)
            yield return "H\t" + key;
    }

    void WriteGameFile()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(config));
        string temp = GameFile + ".tmp";
        File.WriteAllLines(temp, GameLines());
        if (File.Exists(GameFile))
            File.Replace(temp, GameFile, null);
        else
            File.Move(temp, GameFile);
    }

    void SaveGames()
    {
        try
        {
            WriteGameFile();
        }
        catch (Exception e) { GameMessage("Не удалось сохранить библиотеку. " + e.Message); }
    }

    void AddGame()
    {
        var dialog = new OpenFileDialog { Filter = "Игры и ярлыки|*.exe;*.lnk", DereferenceLinks = false, Title = "Добавить игры", Multiselect = true };
        if (dialog.ShowDialog(w) != true)
            return;
        GameMessage("");
        foreach (var path in dialog.FileNames.Reverse())
        {
            if (!LocalGamePath(path))
            {
                GameMessage("Выберите EXE или ярлык на локальном диске.");
                continue;
            }
            var entry = ManualGame(path);
            var game = libraryGames.FirstOrDefault(g => SameGame(g, entry)) ?? entry;
            var saved = missingCards.FirstOrDefault(g => Same(g.Key, game.Key));
            if (saved != null)
            {
                if (saved.Look != null)
                    game.Look = saved.Look;
                missingCards.Remove(saved);
            }
            hiddenGames.Remove(game.Key);
            libraryGames.Remove(game);
            libraryGames.Insert(0, game);
        }
        gameSearch.Clear();
        gamePage = 0;
        SaveGames();
        RenderGames();
        gameScroll.ScrollToTop();
    }

    void LaunchGame(GameEntry game)
    {
        try
        {
            OpenGame(game, GameTarget(game));
            GameMessage("Запуск · " + game.Title);
        }
        catch (FileNotFoundException ex) { GameMessage(ex.Message); }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
            GameMessage("Не удалось открыть игру. Попробуйте запустить её через лаунчер или добавить ярлык.");
        }
    }

    static string GameTarget(GameEntry game)
    {
        string target = game.Valorant ? RiotClientPath() : game.Target;
        if (game.Folder == null && !File.Exists(target))
            throw new FileNotFoundException(game.Valorant ? "Не найден Riot Client. Запустите игру через его ярлык." :
                "Файл игры не найден. Добавьте её заново из новой папки.");
        return target;
    }

    static void OpenGame(GameEntry game, string target)
    {
        DesktopShell().ShellExecute(target, game.Valorant ? ValorantArgs : "", game.Folder ?? Path.GetDirectoryName(target), "open", 1);
    }

    static ImageSource ReadGameIcon(string target, bool steamGame)
    {
        try
        {
            if (steamGame)
            {
                string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (String.IsNullOrEmpty(steam))
                    return null;
                string path = Path.Combine(steam, "appcache", "librarycache", target.Split('/').Last() + "_icon.jpg");
                if (!File.Exists(path))
                    return null;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 48;
                image.UriSource = new Uri(Path.GetFullPath(path));
                image.EndInit();
                image.Freeze();
                return image;
            }
            if (File.Exists(target))
            {
                using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(target))
                    if (icon != null)
                    {
                        var image = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(40, 40));
                        image.Freeze();
                        return image;
                    }
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex.Message); }
        return null;
    }
}
