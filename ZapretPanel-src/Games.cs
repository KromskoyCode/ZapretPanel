using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class PanelApp
{
    const int GamePageSize = 24;
    WrapPanel gameCards;
    ScrollViewer gameScroll;
    TextBlock gameNotice, gameCount, gameGuide, emptyTitle, emptyText, emptySymbol;
    StackPanel emptyGames;
    DockPanel gameBar;
    TextBox gameSearch;
    Button addGame, restoreGames, nextGames, prevGames;
    GameEntry draggedGame;
    int gamePage;
    readonly DispatcherTimer gameSearchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
    readonly DispatcherTimer gameArtworkTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
    bool gameArtworkReleased;
    double gameScrollOffset;

    void TrackGameArtwork()
    {
        if (searchLayers == null || closed)
            return;
        if (!searchLayers.IsVisible || !w.IsVisible || w.WindowState == WindowState.Minimized)
        {
            StopCardDust();
            if (!gameArtworkReleased && !gameArtworkTimer.IsEnabled)
                gameArtworkTimer.Start();
            return;
        }
        gameArtworkTimer.Stop();
        if (gameArtworkReleased)
        {
            gameArtworkReleased = false;
            RenderGames();
            gameScroll.ScrollToVerticalOffset(gameScrollOffset);
        }
    }

    void ReleaseLibraryArtwork()
    {
        gameArtworkTimer.Stop();
        gameArtworkReleased = true;
        StopCardDust();
        gameScrollOffset = gameScroll.VerticalOffset;
        gameCards.Children.Clear();
        foreach (var game in libraryGames)
            ReleaseArtwork(game);
    }

    void GameMessage(string message)
    {
        gameNotice.Text = message;
        gameNotice.Visibility = String.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    void MoveGame(GameEntry game, int index)
    {
        if (index < 0 || index >= libraryGames.Count || !libraryGames.Remove(game))
            return;
        libraryGames.Insert(index, game);
    }

    void UpdateCards()
    {
        GameMessage("");
        SaveGames();
        RenderGames();
    }

    void WireCardDrag(Border card, GameEntry game, FrameworkElement handle)
    {
        Point start = new Point();
        handle.Cursor = Cursors.SizeAll;
        handle.ToolTip = "Перетащите на другую карточку, чтобы поменять порядок";
        handle.MouseLeftButtonDown += (s, e) =>
        {
            start = e.GetPosition(handle);
            handle.CaptureMouse();
        };
        handle.MouseLeftButtonUp += delegate
        {
            handle.ReleaseMouseCapture();
        };
        handle.MouseMove += (s, e) =>
        {
            if (!handle.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed)
                return;
            var delta = e.GetPosition(handle) - start;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;
            handle.ReleaseMouseCapture();
            draggedGame = game;
            card.Opacity = .5;
            try
            {
                DragDrop.DoDragDrop(card, new DataObject("ZapretPanel.GameCard", "move"), DragDropEffects.Move);
            }
            finally { draggedGame = null; card.Opacity = 1; }
        };
        card.AllowDrop = true;
        card.DragOver += (s, e) =>
        {
            bool valid = draggedGame != null && draggedGame != game;
            e.Effects = valid ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
            if (valid)
                card.BorderBrush = Color("#BCA6FF");
            if (draggedGame != null)
            {
                double y = e.GetPosition(gameScroll).Y;
                if (y < 36)
                    gameScroll.LineUp();
                else if (y > gameScroll.ActualHeight - 36)
                    gameScroll.LineDown();
            }
        };
        card.DragLeave += delegate
        {
            card.BorderBrush = Color("#343541");
        };
        card.Drop += (s, e) =>
        {
            card.BorderBrush = Color("#343541");
            if (draggedGame == null || draggedGame == game)
                return;
            e.Handled = true;
            e.Effects = DragDropEffects.Move;
            MoveGame(draggedGame, libraryGames.IndexOf(game));
            UpdateCards();
        };
    }

    static readonly string[] GameColors = { "#734BCD", "#B1415E", "#226AAC", "#187F79", "#854DC1", "#BD6330", "#5258BC" };
    static readonly string[] GamePatterns = {
        "M0,82 L68,0 H94 L26,82 Z M44,82 L112,0 H121 L53,82 Z M72,82 L140,0 H184 L116,82 Z",
        "M0,76 V55 H30 V30 H60 V5 H86 V31 H116 V56 H146 V76 Z M96,21 V0 H116 V21 Z M13,31 V10 H34 V31 Z",
        "M0,0 H38 L76,38 L38,76 H0 L38,38 Z M55,0 H72 L110,38 L72,76 H55 L93,38 Z M88,0 H115 L153,38 L115,76 H88 L126,38 Z",
        "M0,76 Q65,-50 148,28 L148,46 Q68,-18 24,76 Z M33,76 Q74,1 148,55 V76 Q87,26 55,76 Z"
    };

    static SolidColorBrush GameTint(string hex)
    {
        var brush = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    static int GameHash(GameEntry game)
    {
        int hash = 0;
        foreach (char ch in game.Name)
            hash = (hash * 31 + ch) & 65535;
        return hash;
    }

    static int GameTone(GameEntry game)
    {
        return game.Look.Tone < 0 ? (game.Valorant ? 1 : GameHash(game) % GameColors.Length) : game.Look.Tone;
    }

    Border GameCard(GameEntry game, bool preview = false)
    {
        var body = new StackPanel();
        var card = new Border
        {
            Child = body,
            Tag = game,
            Background = Color("#1B1C25"),
            BorderBrush = Color("#343541"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Margin = new Thickness(6)
        };
        int pattern = game.Look.Pattern < 0 ? (GameHash(game) >> 3) % GamePatterns.Length : game.Look.Pattern;
        var hue = GameTint(GameColors[GameTone(game)]);
        var art = new Grid { Height = 76, ClipToBounds = true };
        var band = new Border
        {
            Child = art,
            CornerRadius = new CornerRadius(15, 15, 0, 0),
            Background = new LinearGradientBrush(GameTint("#1B1933").Color, hue.Color, 8)
        };
        body.Children.Add(band);
        FrameworkElement motif = null;
        if (pattern < GamePatterns.Length)
        {
            motif = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(GamePatterns[pattern]),
                Fill = Brushes.White,
                Opacity = .12,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 12, 0)
            };
            art.Children.Add(motif);
        }
        string initials = String.Concat(game.Title.Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(x => System.Globalization.StringInfo.GetNextTextElement(x))).ToUpperInvariant();
        var monogram = new TextBlock
        {
            Text = initials,
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var iconFrame = new Border
        {
            Background = GameTint("#40101116"),
            BorderBrush = GameTint("#45FFFFFF"),
            BorderThickness = new Thickness(1),
            Width = 48,
            Height = 48,
            CornerRadius = new CornerRadius(13),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(14, 0, 0, 0),
            Child = monogram
        };
        art.Children.Add(iconFrame);
        Action paintArtwork = delegate
        {
            if (game.Cover != null)
            {
                band.Background = new ImageBrush(game.Cover) { Stretch = Stretch.UniformToFill };
                if (motif != null)
                    motif.Visibility = Visibility.Collapsed;
            }
            var icon = game.Badge ?? game.Icon;
            if (icon != null)
                iconFrame.Child = new Image { Source = icon, Width = 32, Height = 32 };
        };
        paintArtwork();
        if (!preview && !game.ArtworkLoaded)
        {
            RoutedEventHandler loadArtwork = null;
            loadArtwork = async delegate
            {
                card.Loaded -= loadArtwork;
                int revision = game.ArtworkRevision;
                await LoadArtwork(game);
                if (card.Parent == gameCards && revision == game.ArtworkRevision)
                    paintArtwork();
            };
            card.Loaded += loadArtwork;
        }
        art.Children.Add(new TextBlock
        {
            Text = "\uE700",
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            Foreground = Brushes.White,
            Opacity = .8,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            FontSize = 18,
            Margin = new Thickness(0, 0, 18, 0)
        });
        if (!preview)
            WireCardDrag(card, game, band);
        var content = new StackPanel { Margin = new Thickness(14, 11, 14, 14) };
        body.Children.Add(content);
        var title = CardTitle(game.Title);
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.ToolTip = new TextBlock { Text = game.Title + "\n" + (game.Folder ?? game.Target), MaxWidth = 410, TextWrapping = TextWrapping.Wrap };
        title.Margin = new Thickness(0, 0, 0, 2);
        content.Children.Add(title);
        content.Children.Add(UiText(game.Source));
        var actions = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        content.Children.Add(actions);
        var more = UiButton("•••");
        more.Padding = new Thickness(9, 4, 9, 4);
        more.Margin = new Thickness(8, 0, 0, 0);
        more.ToolTip = "Действия с карточкой";
        System.Windows.Automation.AutomationProperties.SetName(more, "Действия с карточкой " + game.Title);
        DockPanel.SetDock(more, Dock.Right);
        actions.Children.Add(more);
        var play = UiButton("▶   Играть");
        System.Windows.Automation.AutomationProperties.SetName(play, "Играть · " + game.Title);
        play.Margin = new Thickness(0);
        play.ToolTip = "Если игра не открылась, запустите её через лаунчер или добавьте ярлык.";
        Primary(play);
        play.Click += async delegate
        {
            await PlayGame(game);
        };
        actions.Children.Add(play);
        if (preview)
        {
            card.IsHitTestVisible = false;
            play.Focusable = more.Focusable = false;
            return card;
        }
        more.Click += delegate
        {
            GameActions(game, more).IsOpen = true;
        };
        card.MouseEnter += delegate
        {
            card.BorderBrush = Color("#BCA6FF");
            if (Motion && draggedGame == null)
                band.BeginAnimation(UIElement.OpacityProperty, Ease(.78, 1, 160));
        };
        card.MouseLeave += delegate
        {
            card.BorderBrush = Color("#343541");
        };
        return card;
    }

    ContextMenu GameActions(GameEntry game, Button more)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = more,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            VerticalOffset = 5,
            Style = (Style)w.Resources["gameActions"],
            ItemContainerStyle = (Style)w.Resources["gameAction"]
        };
        menu.Resources.MergedDictionaries.Add(w.Resources);
        if (ReadGamePreferences().Enabled)
        {
            var normal = new MenuItem { Header = "Играть без игрового режима", IsEnabled = !gamePreparing };
            normal.Click += delegate
            {
                if (!gamePreparing)
                    LaunchGame(game);
            };
            menu.Items.Add(normal);
        }
        var customize = new MenuItem { Header = "Настроить карточку", Icon = "\uE70F" };
        customize.Click += delegate
        {
            EditGameCard(game);
        };
        menu.Items.Add(customize);
        var first = new MenuItem { Header = "В начало списка", Icon = "\uE74A", IsEnabled = libraryGames.FirstOrDefault() != game };
        first.Click += delegate
        {
            MoveGame(game, 0);
            gamePage = 0;
            UpdateCards();
            gameScroll.ScrollToTop();
        };
        menu.Items.Add(first);
        var remove = new MenuItem
        {
            Header = game.Manual ? "Убрать из библиотеки" : "Скрыть игру",
            Icon = game.Manual ? "\uE711" : null,
            Tag = game.Manual ? "remove" : "hide"
        };
        remove.Click += delegate
        {
            if (game.Manual)
            {
                int position = libraryGames.IndexOf(game);
                libraryGames.RemoveAt(position);
                try
                {
                    WriteGameFile();
                }
                catch (Exception ex)
                {
                    libraryGames.Insert(position, game);
                    GameMessage("Не удалось убрать карточку. " + ex.Message);
                    return;
                }
                DiscardArtwork(game.Look.Cover);
                DiscardArtwork(game.Look.Badge);
                ReleaseArtwork(game);
                GameMessage("");
                RenderGames();
            }
            else
            {
                hiddenGames.Add(game.Key);
                UpdateCards();
            }
        };
        menu.Items.Add(remove);
        return menu;
    }

    GameEntry[] MatchingGames()
    {
        string query = gameSearch.Text.Trim();
        return libraryGames.Where(g => !hiddenGames.Contains(g.Key) &&
            (g.Name + " " + g.Title + " " + g.Source).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToArray();
    }

    void WirePageDrop(Button button, int direction)
    {
        button.AllowDrop = true;
        button.DragOver += (s, e) =>
        {
            e.Effects = draggedGame != null && button.IsEnabled ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        button.Drop += (s, e) =>
        {
            if (draggedGame == null || !button.IsEnabled)
                return;
            var first = MatchingGames().ElementAtOrDefault((gamePage + direction) * GamePageSize);
            if (first == null)
                return;
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            MoveGame(draggedGame, libraryGames.IndexOf(first));
            gamePage += direction;
            UpdateCards();
            gameScroll.ScrollToTop();
        };
    }

    void RenderGames(bool searching = false)
    {
        gameSearchTimer.Stop();
        var matches = MatchingGames();
        int pages = Math.Max(1, (matches.Length + GamePageSize - 1) / GamePageSize);
        if (gamePage >= pages)
            gameScroll.ScrollToTop();
        gamePage = Math.Max(0, Math.Min(gamePage, pages - 1));
        prevGames.Visibility = nextGames.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
        prevGames.IsEnabled = gamePage > 0;
        nextGames.IsEnabled = gamePage + 1 < pages;
        int start = gamePage * GamePageSize;
        int end = Math.Min(start + GamePageSize, matches.Length);
        bool query = !String.IsNullOrWhiteSpace(gameSearch.Text);
        bool hidden = libraryGames.Any(g => hiddenGames.Contains(g.Key));
        gameCount.Text = pages > 1 ? (start + 1 == end ? end.ToString() : (start + 1) + "–" + end) + " из " + matches.Length :
            (query ? "Найдено · " : "Игр в списке · ") + matches.Length;
        gameCount.ToolTip = pages > 1 ? "Страница " + (gamePage + 1) + " из " + pages : null;
        restoreGames.Visibility = hidden ? Visibility.Visible : Visibility.Collapsed;
        gameBar.Visibility = libraryGames.Count == 0 && !query ? Visibility.Collapsed : Visibility.Visible;
        gameGuide.Text = matches.Length > 1 ? "Чтобы изменить порядок, перетащите карточку за цветную часть." :
            "Добавляйте игры и запускайте их прямо из панели.";
        emptyTitle.Text = query ? "Ничего не найдено" : hidden ? "Все игры скрыты" : "Добавьте первую игру";
        emptyText.Text = query ? "Попробуйте другое название или очистите поиск." :
            hidden ? "Нажмите «Вернуть скрытые», чтобы снова увидеть карточки." :
            "Нажмите «Добавить игру» и выберите один или несколько ярлыков или файлов EXE.";
        emptySymbol.Text = query ? "\uE721" : "\uE7FC";
        emptyGames.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var visible = matches.Skip(start).Take(GamePageSize).ToList();
        if (!gameArtworkReleased)
            UpdateGameGrid(visible, searching);
    }

    void SizeGameGrid()
    {
        // Choose the column count before accounting for the vertical scroll bar.
        double width = gameCards.ActualWidth;
        if (width > 0 && gameScroll.ActualWidth > 0)
        {
            int columns = Math.Max(1, (int)((gameScroll.ActualWidth + 12) / 222));
            gameCards.ItemWidth = Math.Max(1, Math.Floor(width / columns));
        }
    }

    void Games(bool preview = false)
    {
        if (gamesBody != null)
        {
            workspace.Content = gamesBody;
            return;
        }
        var body = new DockPanel();
        gamesBody = body;
        var top = new StackPanel();
        DockPanel.SetDock(top, Dock.Top);
        body.Children.Add(top);
        var header = new DockPanel();
        top.Children.Add(header);
        addGame = UiButton("+  Добавить игру");
        addGame.Margin = new Thickness(0, 0, 0, 10);
        addGame.VerticalAlignment = VerticalAlignment.Center;
        addGame.IsEnabled = preview;
        Primary(addGame);
        addGame.Click += delegate
        {
            AddGame();
        };
        DockPanel.SetDock(addGame, Dock.Right);
        header.Children.Add(addGame);
        gameModeButton = UiButton("Игровой режим");
        gameModeButton.ToolTip = GameModeHelpTip();
        ToolTipService.SetShowDuration(gameModeButton, 20000);
        gameModeButton.Margin = new Thickness(0, 0, 8, 10);
        gameModeButton.VerticalAlignment = VerticalAlignment.Center;
        gameModeButton.Click += delegate
        {
            GameModeAction();
        };
        DockPanel.SetDock(gameModeButton, Dock.Right);
        header.Children.Add(gameModeButton);
        PaintGameSession();
        var help = UiButton("?");
        help.ToolTip = "Помощь по библиотеке игр";
        help.VerticalAlignment = VerticalAlignment.Center;
        help.Margin = new Thickness(0, 0, 8, 10);
        help.Click += delegate
        {
            Notice(w, "Как добавить игру?\nНажмите «Добавить игру» и выберите ярлык или файл EXE. Можно выбрать сразу несколько игр.\n\n" +
                "Игра не запускается?\nОткройте её через лаунчер. Попробуйте добавить в панель ярлык, который создал лаунчер.\n\n" +
                "Как изменить карточку?\nНажмите «•••» → «Настроить карточку». Для перемещения потяните за цветную часть.", "Библиотека игр");
        };
        DockPanel.SetDock(help, Dock.Right);
        header.Children.Add(help);
        var heading = Section("Игры", "Ищем игры Steam и Riot Client…");
        gameGuide = (TextBlock)heading.Children[1];
        header.Children.Add(heading);
        var bar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        gameBar = bar;
        top.Children.Add(bar);
        prevGames = UiButton("←");
        nextGames = UiButton("→");
        prevGames.ToolTip = "Предыдущая страница · перетащите сюда карточку для переноса";
        nextGames.ToolTip = "Следующая страница · перетащите сюда карточку для переноса";
        WirePageDrop(prevGames, -1);
        WirePageDrop(nextGames, 1);
        prevGames.Click += delegate
        {
            gamePage--;
            RenderGames();
            gameScroll.ScrollToTop();
        };
        nextGames.Click += delegate
        {
            gamePage++;
            RenderGames();
            gameScroll.ScrollToTop();
        };
        gameCount = UiText("");
        gameCount.Margin = new Thickness(12, 0, 12, 0);
        restoreGames = UiButton("Вернуть скрытые");
        restoreGames.Margin = new Thickness(4, 0, 8, 0);
        restoreGames.Click += delegate
        {
            hiddenGames.Clear();
            gameSearch.Clear();
            gamePage = 0;
            UpdateCards();
            gameScroll.ScrollToTop();
        };
        foreach (var item in new FrameworkElement[] { nextGames, gameCount, prevGames, restoreGames })
        {
            item.Visibility = Visibility.Collapsed;
            DockPanel.SetDock(item, Dock.Right);
            bar.Children.Add(item);
        }
        gameCount.Visibility = Visibility.Visible;
        gameSearch = UiInput("Поиск по названию игры или лаунчера");
        gameSearch.Template = (ControlTemplate)w.Resources["gameSearchField"];
        gameSearch.Padding = new Thickness(10, 6, 34, 6);
        gameSearch.IsEnabled = preview;
        var field = new Grid { Height = 36, Margin = new Thickness(0, 0, 12, 0) };
        field.Children.Add(gameSearch);
        var hint = UiText("Поиск по названию или лаунчеру");
        hint.Margin = new Thickness(12, 0, 0, 0);
        hint.IsHitTestVisible = false;
        hint.TextWrapping = TextWrapping.NoWrap;
        hint.TextTrimming = TextTrimming.CharacterEllipsis;
        field.Children.Add(hint);
        var clear = new Button
        {
            Content = "✕",
            ToolTip = "Очистить поиск (Esc)",
            Width = 32,
            Padding = new Thickness(0),
            Margin = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = Brushes.Transparent,
            Visibility = Visibility.Collapsed
        };
        clear.Click += delegate
        {
            gameSearch.Clear();
            gameSearch.Focus();
        };
        gameSearch.PreviewKeyDown += (s, e) =>
        {
            if (e.Key != Key.Escape || gameSearch.Text.Length == 0)
                return;
            gameSearch.Clear();
            e.Handled = true;
        };
        field.Children.Add(clear);
        bar.Children.Add(field);
        gameSearch.TextChanged += delegate
        {
            hint.Visibility = gameSearch.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = gameSearch.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            gamePage = 0;
            gameSearchTimer.Stop();
            gameSearchTimer.Start();
        };
        gameSearchTimer.Tick += delegate
        {
            RenderGames(true);
            gameScroll.ScrollToTop();
        };
        gameNotice = UiText("");
        gameNotice.Visibility = Visibility.Collapsed;
        gameNotice.Margin = new Thickness(0, 0, 0, 6);
        top.Children.Add(gameNotice);
        emptyGames = new StackPanel
        {
            Visibility = Visibility.Collapsed,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            MaxWidth = 360
        };
        emptySymbol = UiText("", 32, "#BCA6FF");
        emptySymbol.FontFamily = new FontFamily("Segoe MDL2 Assets");
        emptySymbol.Margin = new Thickness(0, 0, 0, 14);
        emptyTitle = CardTitle("");
        emptyText = UiText("");
        foreach (var text in new[] { emptySymbol, emptyTitle, emptyText })
        {
            text.TextAlignment = TextAlignment.Center;
            emptyGames.Children.Add(text);
        }
        gameCards = new WrapPanel { Margin = new Thickness(-6, 0, -6, 0) };
        gameScroll = Scroll(gameCards);
        gameCards.SizeChanged += delegate
        {
            SizeGameGrid();
        };
        gameScroll.SizeChanged += delegate
        {
            SizeGameGrid();
        };
        searchLayers = new Grid { ClipToBounds = true };
        leavingCards = new Grid { IsHitTestVisible = false };
        searchLayers.Children.Add(leavingCards);
        searchLayers.Children.Add(gameScroll);
        searchLayers.Children.Add(emptyGames);
        searchLayers.IsVisibleChanged += delegate
        {
            TrackGameArtwork();
        };
        gameArtworkTimer.Tick += delegate
        {
            ReleaseLibraryArtwork();
        };
        body.Children.Add(searchLayers);
        if (!preview)
        {
            workspace.Content = body;
            ReadGames();
            return;
        }
        PreviewGames(body);
    }

    void PreviewGames(DockPanel body)
    {
        string rootPath = Path.Combine(Path.GetDirectoryName(config), "Тестовая библиотека");
        string dir = Path.Combine(rootPath, "Steam", "steamapps");
        Directory.CreateDirectory(Path.Combine(dir, "common", "Demo"));
        string fixture = Path.Combine(dir, "appmanifest_123.acf");
        File.WriteAllLines(fixture, new[] { "\"appid\" \"123\"", "\"name\" \"Test game\"", "\"installdir\" \"Demo\"" });
        var steam = SteamGame(fixture);
        string riotDir = Path.Combine(rootPath, "Игры", "Live");
        Directory.CreateDirectory(riotDir);
        string riotExe = Path.Combine(riotDir, "VALORANT.exe");
        File.WriteAllText(riotExe, "");
        var found = new System.Collections.Generic.List<GameEntry>();
        AddRiotInstalls(found, new[] { dir, riotDir.Replace('\\', '/'), riotDir });
        if (found.Count != 1 || steam == null || LocalGamePath(Path.ChangeExtension(riotExe, ".cmd")))
            throw new Exception("Discovery");
        found.Add(steam);
        var link = Path.Combine(rootPath, "Ярлыки", "VALORANT.lnk");
        LoadCards(new[] { link, "1", link }, found);
        if (libraryGames.Count != 2 || !libraryGames[0].Valorant)
            throw new Exception("Legacy import and duplicate");
        MoveGame(steam, 0);
        hiddenGames.Add(steam.Key);
        SaveGames();
        libraryGames.Clear();
        hiddenGames.Clear();
        LoadCards(File.ReadAllLines(GameFile), found);
        if (libraryGames[0] != steam || !hiddenGames.Contains(steam.Key) || libraryGames[1].Target != link)
            throw new Exception("Saved game order");
        TestGameLook(found, link);
        steam.Look.Alias = "My Steam game";
        WriteGameFile();
        libraryGames.Clear();
        LoadCards(File.ReadAllLines(GameFile), new GameEntry[0]);
        if (libraryGames.Count != 1 || missingCards.Count != 1)
            throw new Exception("Offline library");
        libraryGames[0].Look.Tone = 1;
        WriteGameFile();
        libraryGames.Clear();
        var rediscovered = SteamGame(fixture);
        LoadCards(File.ReadAllLines(GameFile), new[] { rediscovered });
        if (missingCards.Count != 0 || libraryGames[0] != rediscovered || rediscovered.Title != "My Steam game" ||
            !hiddenGames.Contains(rediscovered.Key) || libraryGames[1].Look.Tone != 1)
            throw new Exception("Restoring offline library metadata");
        Console.WriteLine("Offline game library and metadata recovery OK");
        hiddenGames.Clear();
        libraryGames.Clear();
        foreach (var name in new[] { "VALORANT", "Counter-Strike 2", "Minecraft", "Dota 2", "Rocket League", "Terraria" })
            libraryGames.Add(new GameEntry { Name = name, Target = name, Valorant = name == "VALORANT", Folder = name == "Minecraft" || name == "VALORANT" ? null : "demo", IconChecked = true });
        gameSearch.Text = "Steam";
        RenderGames(true);
        if (gameCards.Children.Count != 4)
            throw new Exception("Game search");
        gameSearch.Clear();
        for (int i = 0; i < GamePageSize; i++)
            libraryGames.Add(new GameEntry { Name = "Demo " + i, Target = "test" + i, IconChecked = true });
        RenderGames();
        if (gameCards.Children.Count != GamePageSize || !nextGames.IsEnabled)
            throw new Exception("Game page size");
        gamePage++;
        RenderGames();
        if (gameCards.Children.Count != 6 || nextGames.IsEnabled)
            throw new Exception("Last game page");
        libraryGames.RemoveRange(6, GamePageSize);
        RenderGames();
        Console.WriteLine("Game discovery, migration, duplicate, order, hiding and search OK");
        body.Resources = w.Resources;
        var canvas = new Border { Background = w.Background, Padding = new Thickness(20), Child = gamesBody };
        System.Windows.Documents.TextElement.SetForeground(body, w.Foreground);
        System.Windows.Documents.TextElement.SetFontSize(body, 14);
        canvas.Measure(new Size(640, 490));
        canvas.Arrange(new Rect(0, 0, 640, 490));
        canvas.UpdateLayout();
        if (gameCards.ItemWidth < 220 || gameCards.ItemWidth > 310)
            throw new Exception("Compact game grid");
        canvas.Measure(new Size(840, 608));
        canvas.Arrange(new Rect(0, 0, 840, 608));
        canvas.UpdateLayout();
        var image = new System.Windows.Media.Imaging.RenderTargetBitmap(840, 608, 96, 96, PixelFormats.Pbgra32);
        image.Render(canvas);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using (var f = File.Create("game.png"))
            encoder.Save(f);
        if (gameCards.Children.Count != 6 || gameCards.Children[0].RenderSize.Width < 180)
            throw new Exception("Card layout");
        TestCardLayout(canvas);
        libraryGames.Clear();
        gamesBody = null;
    }
}
