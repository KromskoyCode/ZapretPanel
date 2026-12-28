using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

partial class PanelApp
{
    static readonly int[] gameHours = { 1, 2, 4 };
    const string GameAutomatic = "@auto";
    const string GameLaunchHelp = "Нажмите «Играть» в библиотеке. Панель проверит подключение, подготовит профиль Zapret и свернётся в трей после запуска игры.";
    const string GamePauseHelp = "Пауза автосмены профиля помогает сохранить голосовую связь во время матча. Фоновые проверки и всплывающие уведомления тоже приостановятся.";
    const string GameTimerHelp = "Когда время истечёт, Zapret продолжит работать на текущем профиле.";
    readonly DispatcherTimer gameTimer = new DispatcherTimer();
    DateTimeOffset gameUntil;
    Button gameModeButton;
    Forms.ToolStripMenuItem gameModeMenu;
    bool gamePreparing;
    bool Gaming
    {
        get
        {
            return gameUntil != default(DateTimeOffset);
        }
    }
    bool GameQuiet
    {
        get
        {
            return gamePreparing || Gaming;
        }
    }
    string GameSettingsFile
    {
        get
        {
            return AiPath("game-mode.ini");
        }
    }

    sealed class GamePreferences
    {
        public bool Enabled;
        public int Hours = 2;
        public string Classic = "", Modern = "";
    }

    GamePreferences ReadGamePreferences()
    {
        var prefs = new GamePreferences();
        try
        {
            if (!File.Exists(GameSettingsFile))
                return prefs;
            var lines = File.ReadAllLines(GameSettingsFile);
            int hours;
            if (lines.Length != 4 || !Int32.TryParse(lines[1], out hours) || !gameHours.Contains(hours))
                return prefs;
            prefs.Enabled = lines[0] == "1";
            prefs.Hours = hours;
            prefs.Classic = lines[2];
            prefs.Modern = lines[3];
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return prefs;
    }

    static TextBlock GameModeHelpTip()
    {
        return new TextBlock { MaxWidth = 330, TextWrapping = TextWrapping.Wrap, LineHeight = 17 };
    }

    string GameModeHelpText()
    {
        string intro = Gaming ? "Игровой режим активен до " + gameUntil.ToLocalTime().ToString("HH:mm") + "." :
            GameLaunchHelp;
        return intro + "\n\n" + GamePauseHelp + "\n\n" + GameTimerHelp +
            " Проверки возобновятся. Если автосмена включена, она сможет подобрать другой профиль при сбое связи." +
            "\n\nДосрочно завершить сеанс можно из трея.";
    }

    void GameModeSettings()
    {
        if (switching || comparing || recovering || changingEngine || aiBusy || dialog != null || settings != null)
            return;
        var prefs = ReadGamePreferences();
        bool mainVisible = w.IsVisible && w.WindowState != WindowState.Minimized;
        var box = new Window
        {
            Owner = mainVisible ? w : null,
            Title = "Игровой режим",
            ShowInTaskbar = false,
            Width = 440,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = mainVisible ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            Background = w.Background,
            Foreground = w.Foreground,
            FontFamily = w.FontFamily,
            FontSize = 14
        };
        box.Resources.MergedDictionaries.Add(w.Resources);
        Dark(box);
        var body = new StackPanel { Margin = new Thickness(24, 22, 24, 24) };
        box.Content = body;
        var launchHelp = UiText(GameLaunchHelp, 13, "#F6F6FC");
        launchHelp.Margin = new Thickness(0, 0, 0, 12);
        launchHelp.LineHeight = 18;
        body.Children.Add(launchHelp);
        var enabled = Option("Включать по кнопке «Играть»", prefs.Enabled);
        enabled.Margin = new Thickness(0, 0, 0, 16);
        body.Children.Add(enabled);
        string[] keys = new[] { GameAutomatic }.Concat(names.OrderBy(Short, StringComparer.CurrentCultureIgnoreCase)).ToArray();
        var profile = new ComboBox
        {
            ItemsSource = keys.Select(key => key == GameAutomatic ? "Автоподбор" : Short(key)).ToArray(),
            Margin = new Thickness(0, 6, 0, 12)
        };
        profile.SelectedIndex = Array.IndexOf(keys, modern ? prefs.Modern : prefs.Classic);
        if (profile.SelectedIndex < 0)
            profile.SelectedIndex = Array.IndexOf(keys, Selected ?? saved);
        System.Windows.Automation.AutomationProperties.SetName(profile, "Профиль Zapret");
        body.Children.Add(UiText("Профиль Zapret · " + EngineName));
        body.Children.Add(profile);
        var autoHint = UiText("Перед запуском игры панель проверит до пяти профилей и, если включены SmartMix и AutoGen, до трёх сочетаний и выберет тот, с которым отвечают Discord и YouTube.");
        autoHint.LineHeight = 18;
        autoHint.Margin = new Thickness(0, 0, 0, 16);
        Action paintChoice = () => autoHint.Visibility = profile.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
        profile.SelectionChanged += delegate
        {
            paintChoice();
        };
        paintChoice();
        body.Children.Add(autoHint);
        var duration = new ComboBox
        {
            ItemsSource = new[] { "1 час", "2 часа", "4 часа" },
            SelectedIndex = Array.IndexOf(gameHours, prefs.Hours),
            Margin = new Thickness(0, 6, 0, 12)
        };
        System.Windows.Automation.AutomationProperties.SetName(duration, "Длительность паузы");
        System.Windows.Automation.AutomationProperties.SetHelpText(duration, GamePauseHelp + " " + GameTimerHelp);
        body.Children.Add(UiText("Длительность паузы"));
        body.Children.Add(duration);
        var pauseNote = UiText(GamePauseHelp);
        pauseNote.LineHeight = 18;
        body.Children.Add(pauseNote);
        var timerNote = UiText(GameTimerHelp, 13, "#F6F6FC");
        timerNote.LineHeight = 18;
        timerNote.Margin = new Thickness(0, 10, 0, 0);
        body.Children.Add(timerNote);
        var save = UiButton("Сохранить");
        save.IsDefault = true;
        Primary(save);
        var cancel = UiButton("Отмена");
        cancel.IsCancel = true;
        var actions = ActionRow(save, cancel);
        actions.Margin = new Thickness(0, 10, 0, 0);
        body.Children.Add(actions);
        if (Gaming)
        {
            var end = UiButton("Завершить сеанс");
            end.Click += delegate
            {
                EndGameSession();
                box.Close();
            };
            actions.Children.Add(end);
        }
        save.Click += delegate
        {
            if (profile.SelectedIndex < 0 || duration.SelectedIndex < 0)
                return;
            string key = keys[profile.SelectedIndex];
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(GameSettingsFile));
                File.WriteAllLines(GameSettingsFile, new[]
                {
                    enabled.IsChecked == true ? "1" : "0", gameHours[duration.SelectedIndex].ToString(),
                    modern ? prefs.Classic : key, modern ? key : prefs.Modern
                });
            }
            catch (Exception ex) { Notice(box, ex.Message, "Не удалось сохранить игровой режим"); return; }
            box.DialogResult = true;
        };
        Frame(box);
        dialog = box;
        try
        {
            box.ShowDialog();
        }
        finally { dialog = null; }
        PaintGameSession();
    }

    void PaintGameSession()
    {
        string active = "Игровой режим до " + gameUntil.ToLocalTime().ToString("HH:mm");
        if (gameModeButton != null)
        {
            bool searching = gamePreparing && autoSearch != null;
            gameModeButton.Content = searching ? "Отменить автоподбор" : Gaming ? active :
                ReadGamePreferences().Enabled ? "Игровой режим · вкл." : "Игровой режим";
            gameModeButton.IsEnabled = searching ? !autoSearch.IsCancellationRequested : !gamePreparing;
            ((TextBlock)gameModeButton.ToolTip).Text = searching ? "Остановить подбор профиля перед запуском игры." : GameModeHelpText();
        }
        if (gameModeMenu != null)
            gameModeMenu.Text = Gaming ? active + " · завершить" : "Игровой режим…";
        if (quickTray != null && quickTray.IsVisible)
            PaintTrayPanel();
    }

    void GameModeAction()
    {
        if (gamePreparing && autoSearch != null)
        {
            autoSearch.Cancel();
            GameMessage("Отменяем автоподбор…");
            PaintGameSession();
            return;
        }
        GameModeSettings();
    }

    void BeginGameSession(int hours)
    {
        gameTimer.Stop();
        gameTimer.Interval = TimeSpan.FromHours(hours);
        gameUntil = DateTimeOffset.UtcNow + gameTimer.Interval;
        gameTimer.Start();
    }

    void EndGameSession(bool refresh = true)
    {
        if (!Gaming || gamePreparing)
            return;
        gameTimer.Stop();
        gameUntil = default(DateTimeOffset);
        ResetWatch();
        PaintGameSession();
        if (networkView != null)
            networkView.Resume();
        if (refresh && !closed && !quitting)
            Update();
    }

    void SetupGameSession(Forms.ContextMenuStrip menu)
    {
        gameTimer.Tick += delegate
        {
            EndGameSession();
        };
        gameModeMenu = new Forms.ToolStripMenuItem("Игровой режим…", null, delegate
        {
            if (Gaming)
                EndGameSession();
            else if (!gamePreparing && dialog == null)
                GameModeSettings();
        });
        menu.Items.Insert(menu.Items.Count - 1, gameModeMenu);
    }

    async Task<Snapshot> GameConnection(bool starting)
    {
        var state = await Inspect();
        if (state.Vpn != VPN.Off)
            throw new InvalidOperationException("Отключите Happ или Xray перед запуском игрового режима.");
        if (starting && owned == null && state.External)
            throw new InvalidOperationException("Остановите внешний winws перед запуском игрового профиля.");
        if (!state.Route)
            throw new InvalidOperationException("Сетевой шлюз недоступен. Проверьте подключение к интернету.");
        return state;
    }

    async Task StartGameProfile(string profile, string args)
    {
        await Bounded(Task.Run(() => { RequireFree(); return true; }), 5000);
        transition = "zapret-on";
        Modes();
        StartEngine(args);
        running = profile;
        await Task.Delay(1500);
        if (owned == null || owned.HasExited)
            throw new InvalidOperationException("Zapret завершился после запуска. Проверьте драйвер и профиль.");
    }

    async Task PlayGame(GameEntry game)
    {
        if (closed || quitting || switching || comparing || recovering || changingEngine || aiBusy || dialog != null || settings != null)
            return;
        var prefs = ReadGamePreferences();
        if (!prefs.Enabled)
        {
            LaunchGame(game);
            return;
        }
        string profile = modern ? prefs.Modern : prefs.Classic;
        bool automatic = profile == GameAutomatic;
        if (!automatic && !names.Contains(profile))
        {
            GameMessage("Выберите профиль для текущего ядра в настройках игрового режима.");
            return;
        }
        if (automatic && readingReports)
        {
            GameMessage("Загружаем результаты прошлых тестов. Повторите запуск через несколько секунд.");
            return;
        }
        if (!AdminPage("game"))
            return;
        cancelLogin = true;
        gamePreparing = switching = true;
        ++revision;
        poll = null;
        ResetWatch();
        PaintGameSession();
        Modes();
        GameMessage("Готовим подключение для " + game.Title + "…");

        var original = owned;
        var previousAutoResult = autoResult;
        string previous = running, previousArgs = null;
        try
        {
            Exception failure = null;
            try
            {
                string target = GameTarget(game);
                await GameConnection(true);
                bool picked = automatic && Gaming && owned != null && !owned.HasExited && autoResult != null && running == autoResult.Name;
                if (picked)
                    profile = running;
                if (owned == null || owned.HasExited || running != profile)
                {
                    await VerifyLaunch(EnginePrefix);
                    string args = automatic ? null : Arguments(profile);
                    if (owned != null && !owned.HasExited)
                        previousArgs = Arguments(previous);
                    await StopForSwitch();
                    if (automatic)
                    {
                        transition = "zapret-on";
                        await StartAutomatic(gameProgress: message =>
                        {
                            GameMessage(message);
                            PaintGameSession();
                        });
                        profile = running;
                        PaintGameSession();
                    }
                    else
                        await StartGameProfile(profile, args);
                }
                if ((!automatic || picked) && await SmartProbe("www.microsoft.com") != Reach.Reply &&
                    !(await CheckSmartServices()).Contains(Reach.Reply))
                    throw new InvalidOperationException("Не удалось подтвердить доступ в интернет. Проверьте сеть или выберите обычный запуск в меню карточки.");
                current = await GameConnection(false);
                if (owned == null || owned.HasExited)
                    throw new InvalidOperationException("Игровой профиль остановился. Проверьте состояние Zapret.");
                OpenGame(game, target);
            }
            catch (Exception ex) { failure = ex; }
            if (failure != null)
            {
                string message = failure is OperationCanceledException ? "Автоподбор отменён." : failure.Message;
                if (owned != original)
                {
                    message += await RestoreGameProfile(previous, previousArgs);
                    autoResult = owned == null ? null : previousAutoResult;
                }
                Log("game launch " + failure.GetType().Name);
                GameMessage(message);
                return;
            }
            BeginGameSession(prefs.Hours);
            if (owned != original)
            {
                if (!automatic)
                    autoResult = null;
                RecordLaunch(profile);
            }
            GameMessage("Запуск · " + game.Title + " · " + (profile.Contains("|") ? MixSuccess(profile) : Short(profile)));
            w.Hide();
        }
        finally
        {
            gamePreparing = switching = false;
            transition = null;
            current = null;
            poll = null;
            PaintGameSession();
            Modes();
            Update();
            RefreshServices();
        }
    }

    async Task<string> RestoreGameProfile(string previous, string args)
    {
        try
        {
            await StopOwnedAsync();
            if (args == null)
                return "";
            await StartGameProfile(previous, args);
            return " Предыдущий профиль восстановлен.";
        }
        catch (Exception ex) { Log("game rollback " + ex.GetType().Name); }
        try
        {
            await StopOwnedAsync();
        }
        catch (Exception ex) { Log("game stop " + ex.GetType().Name); }
        return " Не удалось восстановить подключение. Проверьте Zapret.";
    }
}
