using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class PanelApp
{
    void TestCardLayout(Border canvas)
    {
        var originals = libraryGames.ToArray();
        libraryGames.Clear();
        foreach (int count in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 23, 24, 25, 48, 49, 100 })
        {
            while (libraryGames.Count < count)
            {
                int i = libraryGames.Count;
                var entry = new GameEntry { Name = "Game " + i, Target = "demo" + i, IconChecked = true };
                if (i == 0)
                    entry.Look.Alias = new string('Ш', 60);
                libraryGames.Add(entry);
            }
            RenderGames();
            if (gameCards.Children.Count != Math.Min(GamePageSize, count) ||
                (emptyGames.Visibility == Visibility.Visible) != (count == 0) ||
                (nextGames.Visibility == Visibility.Visible) != (count > GamePageSize))
                throw new Exception("Wrong library state for " + count);
            foreach (int width in new[] { 600, 653, 654, 720, 875, 884, 1210, 720 })
            {
                canvas.Measure(new Size(width + 40, 598));
                canvas.Arrange(new Rect(0, 0, width + 40, 598));
                canvas.UpdateLayout();
                int columns = Math.Max(1, (width + 12) / 222);
                if (count > 0 && gameSearch.ActualWidth < 190)
                    throw new Exception("Search field clipped");
                for (int i = 0; i < gameCards.Children.Count; i++)
                {
                    var card = (Border)gameCards.Children[i];
                    var point = card.TranslatePoint(new Point(), gameCards);
                    if (card.ActualWidth < 185 || point.X < 0 || point.X + card.ActualWidth > gameCards.ActualWidth + 1 ||
                        Math.Abs(point.X - (6 + (i % columns) * gameCards.ItemWidth)) > 1)
                        throw new Exception("Card layout at width " + width + ", count " + count + ", item " + i);
                }
                if (count <= columns * 2 && gameScroll.ScrollableHeight > 1)
                    throw new Exception("Unnecessary scrolling at width " + width + ", count " + count);
            }
        }
        libraryGames.RemoveRange(25, libraryGames.Count - 25);
        nextGames.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (gamePage != 1 || gameCards.Children.Count != 1 || nextGames.IsEnabled || !prevGames.IsEnabled)
            throw new Exception("Last card on second page");
        var menu = GameActions(libraryGames[24], new Button());
        ((MenuItem)menu.Items[2]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if (gamePage != 0 || gameCards.Children.Count != 24 || nextGames.Visibility != Visibility.Collapsed)
            throw new Exception("Removing the last card on a page");
        foreach (var game in libraryGames)
            hiddenGames.Add(game.Key);
        RenderGames();
        if (emptyGames.Visibility != Visibility.Visible || restoreGames.Visibility != Visibility.Visible)
            throw new Exception("All cards hidden");
        canvas.UpdateLayout();
        double gap = restoreGames.TranslatePoint(new Point(), gameSearch).X - gameSearch.ActualWidth;
        if (gap < 15 || gameSearch.Template.FindName("PART_ContentHost", gameSearch) == null)
            throw new Exception("Game search field or restore button spacing");
        gameSearch.Text = "unmatched";
        restoreGames.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (gameSearch.Text.Length != 0 || hiddenGames.Count != 0 || gameCards.Children.Count != 24)
            throw new Exception("Restore hidden cards");
        libraryGames.Clear();
        libraryGames.AddRange(originals);
        RenderGames();
        canvas.UpdateLayout();
        Console.WriteLine("Card layout: 14 library sizes, 7 widths, deletion, filters and restore OK");
    }

    void TestGameModeSettings()
    {
        Exception failure = null;
        w.Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                var framed = (DockPanel)dialog.Content;
                var body = (StackPanel)framed.Children[1];
                var close = ((DockPanel)framed.Children[0]).Children.OfType<Button>().Single();
                foreach (var caption in new[] { Btn("close"), close })
                    if (caption.Style != w.Resources["captionClose"] ||
                        caption.ReadLocalValue(Control.BackgroundProperty) != DependencyProperty.UnsetValue ||
                        !caption.Style.Triggers.OfType<Trigger>().Any(trigger => trigger.Property == UIElement.IsMouseOverProperty &&
                            trigger.Setters.OfType<Setter>().Any(setter => setter.Property == Control.BackgroundProperty)))
                        throw new Exception("Close button hover styling");
                var enabled = body.Children.OfType<CheckBox>().Single();
                if (((SolidColorBrush)enabled.Foreground).Color != ((SolidColorBrush)Color("#D7D7E5")).Color)
                    throw new Exception("Game mode checkbox foreground");
                var profile = body.Children.OfType<ComboBox>().First();
                if (!Equals(profile.Items[0], "Автоподбор"))
                    throw new Exception("Automatic game profile missing");
                profile.SelectedIndex = 0;
                dialog.UpdateLayout();
                var hint = body.Children.OfType<TextBlock>().Single(text => text.Text.StartsWith("Перед запуском игры"));
                var durationLabel = body.Children.OfType<TextBlock>().Single(text => text.Text == "Длительность паузы");
                if (hint.Visibility != Visibility.Visible || durationLabel.TranslatePoint(new Point(), hint).Y - hint.ActualHeight < 12)
                    throw new Exception("Automatic profile hint spacing");
                if (!body.Children.OfType<TextBlock>().Any(text => text.Text == GameTimerHelp && text.IsVisible) ||
                    !((TextBlock)gameModeButton.ToolTip).Text.Contains(GameTimerHelp))
                    throw new Exception("Game timer behavior is missing from settings or the library tooltip");
                if (!body.Children.OfType<TextBlock>().Any(text => text.Text == GameLaunchHelp && text.IsVisible) ||
                    !body.Children.OfType<TextBlock>().Any(text => text.Text == GamePauseHelp && text.IsVisible))
                    throw new Exception("The game mode settings do not explain its benefits");
                var launchHelp = body.Children.OfType<TextBlock>().Single(text => text.Text == GameLaunchHelp);
                var timerNote = body.Children.OfType<TextBlock>().Single(text => text.Text == GameTimerHelp);
                var footer = body.Children.OfType<WrapPanel>().Single();
                if (enabled.TranslatePoint(new Point(), launchHelp).Y - launchHelp.ActualHeight < 10 ||
                    footer.TranslatePoint(new Point(), timerNote).Y - timerNote.ActualHeight < 8)
                    throw new Exception("Game settings section spacing");
                string preview = Environment.GetEnvironmentVariable("ZP_GAME_SETTINGS_PREVIEW");
                if (!String.IsNullOrEmpty(preview))
                    SaveUiPreview(framed, preview);
                enabled.IsChecked = true;
                var save = footer.Children.OfType<Button>().Single(button => button.IsDefault);
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            catch (Exception ex) { failure = ex; }
            finally
            {
                if (dialog != null && dialog.IsVisible)
                    dialog.Close();
            }
        }));
        GameModeSettings();
        if (failure != null)
            throw new InvalidOperationException("Game mode settings", failure);
        var savedGame = ReadGamePreferences();
        if (!savedGame.Enabled || (modern ? savedGame.Modern : savedGame.Classic) != GameAutomatic)
            throw new Exception("Automatic game profile was not saved");
        File.Delete(GameSettingsFile);
        PaintGameSession();
        Console.WriteLine("Game mode checkbox, automatic profile and settings persistence OK");
    }

    async Task TestGameSearch()
    {
        Navigate("game");
        for (int i = 0; i < 100 && !gameSearch.IsEnabled; i++)
            await Task.Delay(50);
        if (!gameSearch.IsEnabled)
            throw new Exception("Game library did not load");
        TestGameModeSettings();
        var original = libraryGames.ToArray();
        bool savedMotion = reduceMotion;
        try
        {
            libraryGames.Clear();
            for (int i = 0; i < 12; i++)
                libraryGames.Add(new GameEntry { Name = "Sample " + i, Target = "test" + i, IconChecked = true });
            var sample = libraryGames[0];
            sample.Look.Cover = StoreArtwork(new WriteableBitmap(16, 8, 96, 96, PixelFormats.Bgra32, null));
            RenderGames();
            w.UpdateLayout();
            await LoadArtwork(sample);
            if (sample.Cover == null || !sample.Cover.IsFrozen)
                throw new Exception("Asynchronous cover decoding");
            ReleaseLibraryArtwork();
            if (sample.Cover != null || gameCards.Children.Count != 0)
                throw new Exception("Hidden library retained artwork");
            TrackGameArtwork();
            w.UpdateLayout();
            await LoadArtwork(sample);
            if (sample.Cover == null || gameCards.Children.Count != 12)
                throw new Exception("Library did not restore released artwork");
            foreach (int hours in gameHours)
            {
                BeginGameSession(hours);
                PaintGameSession();
                if (!GameQuiet || !gameTimer.IsEnabled || gameTimer.Interval != TimeSpan.FromHours(hours) ||
                    !gameModeMenu.Text.Contains("завершить"))
                    throw new Exception("Game session timer and tray");
            }
            gameModeMenu.PerformClick();
            if (GameQuiet || gameTimer.IsEnabled)
                throw new Exception("Game session did not finish from the tray");
            BeginGameSession(1);
            gameUntil = DateTimeOffset.UtcNow - TimeSpan.FromSeconds(1);
            Update();
            if (GameQuiet || gameTimer.IsEnabled)
                throw new Exception("Expired game session remained active");
            reduceMotion = true;
            gameSearch.Text = "Sample 9";
            if (gameCards.Children.Count != 12)
                throw new Exception("Search rebuilt before the typing delay");
            await Task.Delay(250);
            if (cardDust != null || gameCards.Children.Count != 1)
                throw new Exception("Reduced motion search");
            gameSearch.Clear();
            RenderGames();
            w.UpdateLayout();
            reduceMotion = false;
            gameSearch.Text = "Sample 1";
            await Task.Delay(250);
            if (gameCards.Children.Count != 3 || (Motion && gameScroll.IsVisible && cardDust == null))
                throw new Exception("Game search transition");
            var prior = cardDust;
            gameSearch.Text = "Sample 1 ";
            if (cardDust != prior)
                throw new Exception("Unchanged results restarted the animation");
            gameSearch.Text = "Sample 11";
            gameSearch.Clear();
            w.UpdateLayout();
            gameSearch.Text = "Sample 5";
            for (int i = 0; i < 40 && (gameSearchTimer.IsEnabled || cardDust != null); i++)
                await Task.Delay(50);
            if (cardDust != null || leavingCards.Children.Count != 0 || gameCards.Children.Count != 1)
                throw new Exception("Dissolve cleanup: animation " + (cardDust != null) + ", layers " +
                    leavingCards.Children.Count + ", results " + gameCards.Children.Count);
            gameSearch.Clear();
            RenderGames();
            w.UpdateLayout();
            gameSearch.Text = "Missing game";
            for (int i = 0; i < 40 && gameSearchTimer.IsEnabled; i++)
                await Task.Delay(50);
            Navigate("home");
            w.UpdateLayout();
            if (cardDust != null || gameCards.Children.Count != 0)
                throw new Exception("Game page exit");
            Console.WriteLine("Game search, reduced motion, fast typing and dissolve cleanup OK. Motion " + Motion);
        }
        finally
        {
            reduceMotion = savedMotion;
            libraryGames.Clear();
            libraryGames.AddRange(original);
            gameSearch.Clear();
        }
    }

    void PreviewDashboard()
    {
        // Synthetic data stays inside the offline screenshot test.
        TestQuality();
        Label("uptimeMode").Text = "Happ";
        Label("uptime").Text = "0:24:11";
        for (int i = 0; i < serviceIds.Length; i++)
        {
            var result = HttpStatus(i == 2 ? 403 : 200);
            Label(serviceIds[i]).Text = ShortProbe(result, new[] { 42, 68, 115, 57 }[i]);
            Label(serviceIds[i]).Foreground = Color(ProbeColor(result));
        }
        Label("probeInfo").Text = "Проверено в 14:32:08   ·   403 · Сайт отклонил запрос панели. Проверьте в браузере.";
    }

    void TestQuality()
    {
        Action<string, int[]> check = (expected, samples) =>
        {
            ResetQuality();
            for (int i = 0; i < samples.Length; i++)
                AddQualitySample(samples[i], 2 * i);
            RenderQuality();
            if (Label("qualityTitle").Text != expected)
                throw new Exception("Quality rating: " + expected);
        };
        check("Качество связи", new[] { 18, 23 });
        check("Нет данных", new[] { -1, -1, -1 });
        check("Нет данных", new[] { 31, 32, 33, -1, -1, -1 });
        check("Плохое соединение", new[] { 202, 231, 210 });
        check("Плохое соединение", new[] { -1, 34, -1 });
        check("Нестабильное соединение", new[] { 20, 95, 22 });
        check("Нестабильное соединение", new[] { 20, -1, 22, 20 });
        if (Label("qualityLoss").Text != "25%")
            throw new Exception("Missing pings");
        check("Среднее качество связи", new[] { 110, 120, 114 });
        check("Хорошее соединение", new[] { 60, 61, 63 });
        check("Отличное соединение", new[] { -1, 29, 30, 34, 31, 32, 33, 30, 32, 34, 33 });
        if (qualitySamples.Count != QualityWindow || Label("qualityDelay").Text != "32 мс" || Label("qualityLoss").Text != "0%")
            throw new Exception("Quality window");
        Console.WriteLine("Quality ratings, jitter, missing responses and sample window OK");
    }

    void TestProfileFilters()
    {
        var find = Ui<TextBox>("findProfile");
        var sort = Ui<ComboBox>("sortProfiles");
        var stars = Ui<CheckBox>("onlyStars");
        string selected = Selected, manual = saved;
        var order = names.ToArray();
        find.Text = "no such profile";
        if (Label("count").Text != "0" || Selected != selected)
            throw new Exception("Empty search changed selection");
        find.Text = "ALT";
        if (!profiles.Items.Cast<ProfileRow>().Any(row => row.Shown == Visibility.Visible))
            throw new Exception("Search failed");
        stars.IsChecked = true;
        FilterRows();
        if (profiles.Items.Cast<ProfileRow>().Any(row => row.Shown == Visibility.Visible && !row.Favorite))
            throw new Exception("Favorites filter");
        Btn("clearSearch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        RecordLaunch(names.Last());
        foreach (int index in new[] { 1, 2, 3, 0 })
        {
            sort.SelectedIndex = index;
            if (index == 2 && ProfileIndex(names.Last()) != 0)
                throw new Exception("Recent sort");
            if (Selected != selected || manual != saved || !names.SequenceEqual(order))
                throw new Exception("View changed selection or fallback order");
        }
        Console.WriteLine("Profile search, favorites and independent sort OK");
    }

    void TestDesign()
    {
        bool before = light;
        Btn("railToggle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.UpdateLayout();
        if (Label("railCaption").Visibility != Visibility.Collapsed || !Btn("railToggle").IsVisible)
            throw new Exception("Collapsed menu caption");
        SaveSettingsPreview("collapsed");
        var options = Ui<ComboBox>("accentChoice");
        options.SelectedIndex = 2;
        w.UpdateLayout();
        if (!narrow || accent != 2 || Ui<ColumnDefinition>("rail").ActualWidth != 72 || light != before)
            throw new Exception("Rail or accent");
        Notify("Оформление сохранено", Feedback.Success);
        w.UpdateLayout();
        if (!Ui<Border>("toast").IsVisible)
            throw new Exception("Notification failed");
        Btn("closeToast").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (toastTimer.IsEnabled)
            throw new Exception("Notification timer leaked");
        options.SelectedIndex = 0;
        Btn("railToggle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.UpdateLayout();
        var caption = Label("railCaption");
        double right = caption.TranslatePoint(new Point(caption.ActualWidth, 0), Ui<Grid>("shell")).X;
        if (!caption.IsVisible || right > Ui<ColumnDefinition>("rail").ActualWidth)
            throw new Exception("Expanded menu caption");
        Console.WriteLine("Navigation caption, accent and dismissible notifications OK");
    }

    static bool SameConnection(Snapshot first, Snapshot second)
    {
        return first.Vpn == second.Vpn && first.External == second.External && first.Route == second.Route &&
            first.Network == second.Network && first.Key == second.Key;
    }

    static partial class ProcessNames
    {
        internal static void TestNames()
        {
            var entry = new char[entrySize / sizeof(char)];
            foreach (string name in new[] { "WinWS2.exe", "winws.EXE", "Xray.exe" })
            {
                (name + "\0").CopyTo(0, entry, nameStart, name.Length + 1);
                if (!MatchesName(entry, name.ToUpperInvariant()))
                    throw new Exception("Process name mismatch");
                entry[nameStart + name.Length] = '.';
                if (MatchesName(entry, name.ToUpperInvariant()))
                    throw new Exception("Process name prefix matched");
            }
        }
    }

    async Task TestTrayPoll()
    {
        ProcessNames.TestNames();
        var before = await Inspect();
        var fast = await Inspect(periodic: true);
        bool external, tunnel;
        ReadMeasurementMode(false, out external, out tunnel);
        // A full check must never consume a pending lightweight status poll.
        poll = new TaskCompletionSource<Snapshot>().Task;
        periodicPoll = true;
        var after = await Inspect();
        if (SameConnection(before, after))
        {
            if (!SameConnection(fast, after))
                throw new Exception("Periodic poll differs from full inspection");
            if (external != after.External || tunnel != (after.Vpn == VPN.On))
                throw new Exception("Measurement mode differs from full inspection");
        }
        Console.WriteLine("Periodic poll, measurement mode and full inspection OK");
    }

    async Task TestSettingsLayout()
    {
        TestThemes();
        if (SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast && themeOverlay == null)
            throw new Exception("Missing fade");
        await Task.Delay(ThemeFadeMs + 300);
        if (themeOverlay != null)
            throw new Exception("Theme overlay was not released");
        SaveSettingsPreview("appearance");
        TestProfileFilters();
        var actions = Ui<WrapPanel>("releaseActions");
        var parent = (StackPanel)actions.Parent;
        int index = parent.Children.IndexOf(actions);
        var description = (TextBlock)parent.Children[index - 1];
        var first = (Button)actions.Children[0];
        var result = (TextBlock)parent.Children[index + 1];
        var viewer = Ui<ScrollViewer>("settingsScroll");
        viewer.ScrollToVerticalOffset(actions.TranslatePoint(new Point(), Ui<StackPanel>("settingsList")).Y - 220);
        w.UpdateLayout();
        double gap = first.TranslatePoint(new Point(), description).Y - description.ActualHeight;
        double after = result.TranslatePoint(new Point(), first).Y - first.ActualHeight;
        if (gap < 12 || after < 10)
            throw new Exception("Update controls too close");
        Console.WriteLine("Update row spacing: " + gap + " / " + after);
        SaveSettingsPreview("updates");
        Btn("mixLink").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.UpdateLayout();
        if (page != "preferences" || !Ui<CheckBox>("mixChoice").IsVisible)
            throw new Exception("SmartMix recommendation link");
        var choice = Ui<CheckBox>("mixChoice");
        if (choice.Foreground != Color("#D7D7E5") || !Btn("mixDetails").IsVisible)
            throw new Exception("Mix label or help link");
        var help = MixDetailsCard();
        help.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (help.DesiredSize.Height > 560)
            throw new Exception("Mix help too tall");
        SaveSettingsPreview("smartmix");
        TestMixHistoryCard();
        Navigate("home");
        Btn("engineLink").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.UpdateLayout();
        var card = Ui<Border>("engineCard");
        double top = card.TranslatePoint(new Point(), viewer).Y;
        if (top < -1 || top + card.ActualHeight > viewer.ActualHeight + 1)
            throw new Exception("Engine card is outside the viewport");
        TestDesign();
        await Task.Delay(ThemeFadeMs + 100);
        reduceMotion = true;
        var tabs = Ui<WrapPanel>("settingsTabs");
        TestLogin(tabs);
        ((Button)tabs.Children[5]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.UpdateLayout();
        double offset = actions.TranslatePoint(new Point(), viewer).Y;
        if (offset < 0 || offset + actions.ActualHeight > viewer.ActualHeight)
            throw new Exception("Updates jump");
        reduceMotion = false;
    }

    void TestLogin(WrapPanel tabs)
    {
        int mode, delay;
        const string oldPath = @"C:\Старая папка\ZapretPanel.exe";
        const string oldExe = "\"" + oldPath + "\" ";
        foreach (int action in new[] { 0, 1, 2 })
            foreach (int seconds in LoginDelays)
            {
                string current = LoginCommand(action, seconds);
                string previous = oldExe + current.Substring(LoginExe.Length);
                if (ReadLogin(previous, out mode, out delay) ||
                    PreviousLogin(previous, out mode, out delay) != oldPath ||
                    LoginCommand(mode, delay) != current)
                    throw new Exception("Login migration");
            }
        foreach (object invalid in new object[] { null, 42, "\"another.exe\" --tray",
            "\"C:\\Other.exe\" --tray", oldExe + "--tray --restore 99", oldExe + "--tray extra" })
            if (PreviousLogin(invalid, out mode, out delay) != null)
                throw new Exception("Invalid login migration");
        foreach (int action in new[] { 0, 1, 2 })
            foreach (int seconds in LoginDelays)
                if (!ReadLogin(LoginCommand(action, seconds), out mode, out delay) ||
                    mode != action || delay != (action == 0 ? 0 : seconds))
                    throw new Exception("Login command");
        if (ReadLogin(TrayCommand + " --zapret -1", out mode, out delay) ||
            ReadLogin("another.exe --tray", out mode, out delay) ||
            LoginAvailable(new Snapshot { External = true }) || LoginAvailable(new Snapshot { Vpn = VPN.Pending }) ||
            LoginAvailable(new Snapshot { Vpn = VPN.On }) || !LoginAvailable(new Snapshot { Vpn = VPN.Off }))
            throw new Exception("Login guard");
        if (LoginTarget(0, "Zapret", false) != "" || LoginTarget(1, "Happ", false) != "Zapret" ||
            LoginTarget(2, "Happ", false) != "Happ" || LoginTarget(2, "", false) != "" ||
            LoginTarget(2, "Zapret", true) != "Zapret" || LoginTarget(2, "Happ", true) != "")
            throw new Exception("Login target");
        var enabled = Ui<CheckBox>("loginEnabled");
        var actionBox = Ui<ComboBox>("loginAction");
        var wait = Ui<ComboBox>("loginWait");
        if (enabled.IsChecked != false || actionBox.IsVisible)
            throw new Exception("Login defaults");
        enabled.IsChecked = true;
        enabled.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (wait.IsVisible || !actionBox.IsVisible)
            throw new Exception("Tray only");
        RememberConnection("Happ");
        if (LastConnection() != "Happ")
            throw new Exception("Happ restore");
        RememberConnection("");
        if (LastConnection() != "")
            throw new Exception("Manual stop");
        RememberConnection("Zapret");
        actionBox.SelectedIndex = 2;
        wait.SelectedIndex = 2;
        w.UpdateLayout();
        ((Button)tabs.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        w.UpdateLayout();
        if (!wait.IsVisible || LastConnection() != "Zapret")
            throw new Exception("Login restore");
        SaveSettingsPreview("startup");
        Console.WriteLine("Login modes, delays, restore and guards OK");
    }

    void TestMixHistoryCard()
    {
        var old = reportCache;
        var before = current;
        try
        {
            current = new Snapshot { Key = "TEST" };
            reportCache = new System.Collections.Generic.List<SavedComparison>();
            if (((StackPanel)MixHistoryCard().Child).Children.Count != 3)
                throw new Exception("Empty history");
            for (int i = 0; i < 6; i++)
            {
                var report = new SavedComparison
                {
                    Utc = DateTime.Today.ToUniversalTime().AddHours(18).AddMinutes(-i * 12),
                    Rows = new System.Collections.Generic.List<Score>()
                };
                report.Mixed.Add(new Score
                {
                    Name = (i == 0 ? "SmartMix" : "AutoGen") + "|" + wsMode +
                    "|general (ALT3)|general (ALT" + (7 + i) + ")",
                    Discord = 4,
                    Youtube = i == 0 ? 3 : 0,
                    Network = CurrentNetwork
                });
                reportCache.Add(report);
            }
            var card = MixHistoryCard();
            card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            card.Arrange(new Rect(card.DesiredSize));
            card.UpdateLayout();
            var scroll = (ScrollViewer)((StackPanel)card.Child).Children[3];
            if (scroll.ScrollableHeight <= 0 || card.ActualHeight > 500 || MixHistory(CurrentNetwork).Count() != 6)
                throw new Exception("Mix history scroll");
            string folder = Environment.GetEnvironmentVariable("ZP_UI_PREVIEW");
            if (!String.IsNullOrEmpty(folder))
            {
                var image = new RenderTargetBitmap((int)card.ActualWidth, (int)card.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(card);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using (var output = File.Create(Path.Combine(folder, light ? "pairs-light.png" : "pairs-dark.png")))
                    png.Save(output);
            }
        }
        finally { reportCache = old; current = before; }
    }

    void SaveSettingsPreview(string section)
    {
        string folder = Environment.GetEnvironmentVariable("ZP_UI_PREVIEW");
        if (String.IsNullOrEmpty(folder))
            return;
        var shell = Ui<Grid>("shell");
        var image = new RenderTargetBitmap((int)shell.ActualWidth, (int)shell.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(shell);
        foreach (double scale in new[] { 1.25, 1.5, 1.75 })
        {
            var scaled = new RenderTargetBitmap((int)Math.Ceiling(shell.ActualWidth * scale), (int)Math.Ceiling(shell.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            scaled.Render(shell);
            // Compare the rendered centre of the selected navigation marker against the palette.
            var nav = Btn("preferences");
            var marker = (Border)nav.Template.FindName("activeTab", nav);
            var at = marker.TranslatePoint(new Point(marker.ActualWidth / 2, marker.ActualHeight / 2), shell);
            var sample = new byte[4];
            scaled.CopyPixels(new Int32Rect((int)(at.X * scale), (int)(at.Y * scale), 1, 1), sample, 4, 0);
            var expected = Palette("#BCA6FF");
            if (Math.Abs(sample[0] - expected.B) > 8 || Math.Abs(sample[1] - expected.G) > 8 || Math.Abs(sample[2] - expected.R) > 8)
                throw new Exception("Navigation marker at scale " + scale);
        }
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var output = File.Create(Path.Combine(folder, section + (light ? "-light.png" : "-dark.png"))))
            png.Save(output);
    }
    void TestThemes()
    {
        var first = w.Background;
        string original = theme;
        bool wasLight = light;
        for (int i = 0; i < 4; i++)
        {
            var buttons = Ui<WrapPanel>("themeOptions");
            var target = (Button)buttons.Children[light ? 0 : 1];
            bool before = light;
            target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (before == light || File.ReadAllLines(AiPath("appearance.ini"))[0] != theme)
                throw new Exception("Theme selection was not applied or saved");
            w.UpdateLayout();
            if (w.Background.ToString() != Palette("#101116").ToString() || w.Foreground.ToString() != Palette("#F6F6FC").ToString())
                throw new Exception("Theme mismatch");
        }
        theme = original;
        ApplyTheme();
        if (light != wasLight || first.ToString() != w.Background.ToString())
            throw new Exception("Theme reset");
        Console.WriteLine("Live theme OK");
    }
    async Task TestTrayStartup(System.Windows.Forms.ContextMenuStrip menu)
    {
        try
        {
            for (int i = 0; i < 50 && (current == null || readingReports); i++)
                await Task.Delay(100);
            if (current == null || readingReports || w.IsVisible || settingsReady || shellHandle == IntPtr.Zero)
                throw new Exception("Hidden startup failed");
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
                Console.WriteLine("Hidden startup: {0:F1} MiB working set", process.WorkingSet64 / 1048576d);
            CreateTrayPanel(menu);
            quickTray.Opacity = 0;
            var screen = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            ShowTrayPanel(new System.Drawing.Point(screen.Right - 1, screen.Bottom - 1), menu);
            if (w.IsVisible || !quickTray.IsVisible || quickTrayStatus.Text.Length == 0)
                throw new Exception("Tray panel did not open independently");
            var liveState = current;
            current = new Snapshot { Key = "TEST", Route = true };
            trayMeasurements[0] = new TrayMeasurement { Result = HttpStatus(200), Elapsed = 42, Network = CurrentNetwork, At = DateTime.Now };
            trayMeasurements[1] = new TrayMeasurement { Result = HttpStatus(200), Elapsed = 68, Network = CurrentNetwork, At = DateTime.Now };
            PaintTrayPanel();
            quickTray.UpdateLayout();
            if (quickTrayServiceStatus[0].Text != "42 мс" || quickTrayServiceStatus[1].Text != "68 мс" ||
                quickTrayCheck.ActualWidth < 250 || quickTrayOpen.ActualWidth < 130)
                throw new Exception("Tray panel layout or service measurements");
            string previewFile = Environment.GetEnvironmentVariable("ZP_TRAY_PREVIEW");
            if (!String.IsNullOrEmpty(previewFile))
                SaveUiPreview((FrameworkElement)quickTray.Content, previewFile);
            current.Route = false;
            PaintTrayPanel();
            if (quickTrayServiceStatus[0].Text != "Нет сети")
                throw new Exception("Stale tray measurement while offline");
            current = liveState;
            PaintTrayPanel();
            bool addedFavorite = favorites.Add(saved);
            quickTrayMore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            quickTray.UpdateLayout();
            if (!quickTray.IsVisible || !quickTrayOther.IsVisible || quickTrayMain.IsVisible || menu.Visible ||
                !quickTrayCommands.Values.Contains(toggle) || !quickTrayCommands.Values.Contains(happMenu) ||
                !quickTrayCommands.Values.Any(item => item.Checked) || !quickTrayCommands.Keys.Any(button => button.IsEnabled))
                throw new Exception("Tray overflow did not open inside the quick panel");
            if (!String.IsNullOrEmpty(previewFile))
                SaveUiPreview((FrameworkElement)quickTray.Content, Path.Combine(Path.GetDirectoryName(previewFile), "quick-tray-actions.png"));
            quickTrayBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (!quickTrayMain.IsVisible || quickTrayOther.IsVisible || !quickTray.IsVisible)
                throw new Exception("Tray overflow did not return to the quick panel");
            if (addedFavorite)
                favorites.Remove(saved);
            BeginGameSession(1);
            PaintGameSession();
            if (!((TextBlock)quickTrayGame.ToolTip).Text.Contains(GameTimerHelp))
                throw new Exception("Tray game timer explanation");
            quickTrayGame.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (Gaming || quickTray.IsVisible || w.IsVisible)
                throw new Exception("Tray action did not end the game session");
            bool gameSettingsOpened = false;
            var inspectGameSettings = w.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (dialog == null)
                    return;
                gameSettingsOpened = dialog.IsVisible && dialog.Owner == null && !w.IsVisible;
                dialog.Close();
            }));
            quickTrayGame.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await inspectGameSettings;
            if (!gameSettingsOpened || w.IsVisible)
                throw new Exception("Game settings opened the main window");
            Array.Clear(trayMeasurements, 0, trayMeasurements.Length);
            Console.WriteLine("Quick tray panel, in-panel actions, live status and game action OK");
            Show();
            await Task.Delay(450);
            if (!w.IsVisible || !w.IsLoaded || settingsReady)
                throw new Exception("First open failed");
            Navigate("preferences");
            Navigate("home");
            Navigate("preferences");
            if (!settingsReady || Ui<StackPanel>("settingsList").Children.Count != 9)
                throw new Exception("Deferred settings");
            Console.WriteLine("Tray startup, first open and settings reuse OK");
        }
        catch (Exception e) { Console.WriteLine(e); Environment.ExitCode = 1; }
        quitting = true;
        w.Close();
    }

    static void SaveUiPreview(FrameworkElement content, string previewFile)
    {
        var image = new RenderTargetBitmap((int)content.ActualWidth * 2, (int)content.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
        image.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var stream = File.Create(previewFile))
            encoder.Save(stream);
    }
    void TestProfileAccents()
    {
        var tones = Ui<ComboBox>("accentChoice");
        int original = tones.SelectedIndex;
        var selected = AutoStartProfile ? autoStartProfile : manualStartProfile;
        try
        {
            foreach (var option in new[] { manualStartProfile, autoStartProfile })
            {
                option.IsChecked = true;
                option.ApplyTemplate();
                var segment = (Border)option.Template.FindName("segment", option);
                foreach (int index in new[] { 1, 2, 0 })
                {
                    tones.SelectedIndex = index;
                    if (segment.Background.ToString() != Palette("#413761").ToString() ||
                        option.Foreground.ToString() != Palette("#D8CBFF").ToString())
                        throw new Exception("Profile accent mismatch: " + option.Name + " / " + tones.SelectedItem);
                }
            }
        }
        finally
        {
            selected.IsChecked = true;
            tones.SelectedIndex = original;
        }
        Console.WriteLine("Live profile accents OK");
    }
    void TestUpdates()
    {
        SettingsPage();
        TestSmartLink();
        PreviewSmartLink();
        TestReleases();
        TestThemes();
        TestProfileAccents();
        string archive = Environment.GetEnvironmentVariable("ZP_TEST_ZIP");
        if (String.IsNullOrEmpty(archive))
            return;
        string tag = Path.GetFileName(archive).Replace("ZapretPanel-", "").Replace("-Windows-x64.zip", "");
        var asset = new Asset { name = Path.GetFileName(archive), digest = "sha256:" + Digest(archive) };
        var release = new Release { tag_name = tag, assets = new[] { asset } };
        if (Package(release) != asset)
            throw new Exception("Package selection");
        using (var input = File.OpenRead(archive))
        {
            byte[] bytes = ExtractPanel(input, asset, tag);
            try
            {
                ExtractPanel(input, asset, "v0.0.0");
                throw new Exception("Wrong version accepted");
            }
            catch (InvalidDataException) { }
            asset.digest = "sha256:" + new string('0', 64);
            try
            {
                ExtractPanel(input, asset, tag);
                throw new Exception("Wrong hash accepted");
            }
            catch (InvalidDataException) { }
            string target = Path.Combine(Path.GetDirectoryName(config), PanelFile);
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            File.WriteAllText(target, "old");
            ReplacePanel(target, bytes);
            if (File.ReadAllText(target + ".previous.bak") != "old" || !File.ReadAllBytes(target).SequenceEqual(bytes))
                throw new Exception("Replace failed");
            Console.WriteLine("Archive, version, components, hash rejection and backup OK");
        }
    }
    void PreviewSmartLink()
    {
        string folder = Environment.GetEnvironmentVariable("ZP_UI_PREVIEW");
        if (String.IsNullOrEmpty(folder))
            return;
        var old = smartMode;
        try
        {
            smartMode = SmartMode.Auto;
            var card = SmartCard();
            card.Resources = w.Resources;
            System.Windows.Documents.TextElement.SetFontFamily(card, w.FontFamily);
            System.Windows.Documents.TextElement.SetFontSize(card, 14);
            card.Measure(new Size(400, double.PositiveInfinity));
            card.Arrange(new Rect(card.DesiredSize));
            card.UpdateLayout();
            var image = new RenderTargetBitmap((int)Math.Ceiling(card.ActualWidth * 2),
                (int)Math.Ceiling(card.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            image.Render(card);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using (var file = File.Create(Path.Combine(folder, light ? "smart-light.png" : "smart-dark.png")))
                png.Save(file);
        }
        finally { smartMode = old; }
    }
}
