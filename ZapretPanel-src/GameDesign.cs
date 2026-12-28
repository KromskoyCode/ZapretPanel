using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

partial class PanelApp
{
    sealed class CardLook
    {
        public string Alias = "", Cover = "", Badge = "";
        public int Tone = -1, Pattern = -1;
        public bool Default
        {
            get
            {
                return Alias == "" && Cover == "" && Badge == "" && Tone == -1 && Pattern == -1;
            }
        }

        public string Line(string key)
        {
            return String.Join("\t", "C", key, Alias, Tone.ToString(), Pattern.ToString(), Cover, Badge);
        }

        public static CardLook Parse(string[] parts)
        {
            int tone, pattern;
            Guid id;
            return new CardLook
            {
                Alias = parts[1],
                Tone = int.TryParse(parts[2], out tone) && tone >= 0 && tone < GameColors.Length ? tone : -1,
                Pattern = int.TryParse(parts[3], out pattern) && pattern >= 0 && pattern <= GamePatterns.Length ? pattern : -1,
                Cover = Guid.TryParseExact(parts[4], "N", out id) ? parts[4] : "",
                Badge = Guid.TryParseExact(parts[5], "N", out id) ? parts[5] : ""
            };
        }
    }

    string ArtworkPath(string id)
    {
        return Path.Combine(Path.GetDirectoryName(config), "GameArt", id + ".png");
    }

    static BitmapSource CardImage(string file, bool cover)
    {
        using (var stream = File.OpenRead(file))
        {
            if (stream.Length > 32 * 1024 * 1024)
                throw new InvalidDataException("Выберите изображение размером до 32 МБ.");
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            var frame = decoder.Frames[0];
            if (decoder is IconBitmapDecoder)
            {
                var sizes = decoder.Frames.OrderBy(f => f.PixelWidth).ToArray();
                frame = sizes.FirstOrDefault(f => f.PixelWidth >= (cover ? 720 : 96)) ?? sizes.Last();
            }
            if ((long)frame.PixelWidth * frame.PixelHeight > 50000000)
                throw new InvalidDataException("Разрешение слишком большое. Выберите изображение до 50 мегапикселей.");
            double factor = Math.Min(1, Math.Min((cover ? 720.0 : 96) / frame.PixelWidth, (cover ? 360.0 : 96) / frame.PixelHeight));
            int width = Math.Max(1, (int)(frame.PixelWidth * factor));
            int height = Math.Max(1, (int)(frame.PixelHeight * factor));
            if (decoder is IconBitmapDecoder)
            {
                BitmapSource icon = frame;
                if (factor < 1)
                    icon = new TransformedBitmap(frame, new ScaleTransform(factor, factor));
                var copy = new WriteableBitmap(icon);
                copy.Freeze();
                return copy;
            }
            stream.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.DecodePixelWidth = width;
            image.DecodePixelHeight = height;
            image.EndInit();
            image.Freeze();
            return image;
        }
    }

    BitmapSource ReadArtwork(string id, bool cover)
    {
        if (String.IsNullOrEmpty(id))
            return null;
        try
        {
            return CardImage(ArtworkPath(id), cover);
        }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e.Message); return null; }
    }

    readonly System.Threading.SemaphoreSlim artworkWorkers = new System.Threading.SemaphoreSlim(2);
    bool editingGameCard;

    Task LoadArtwork(GameEntry game)
    {
        if (game.ArtworkLoaded || (game.IconChecked && game.Look.Cover == "" && game.Look.Badge == ""))
            return Task.FromResult(true);
        return game.ArtworkTask ?? (game.ArtworkTask = DecodeArtwork(game));
    }

    async Task DecodeArtwork(GameEntry game)
    {
        int revision = game.ArtworkRevision;
        string cover = game.Look.Cover, badge = game.Look.Badge, target = game.Target;
        bool readIcon = !game.IconChecked, steamGame = game.Folder != null;
        await artworkWorkers.WaitAsync();
        try
        {
            if (revision != game.ArtworkRevision || closed)
                return;
            var pictures = await Task.Run(() => Tuple.Create(ReadArtwork(cover, true), ReadArtwork(badge, false),
                readIcon ? ReadGameIcon(target, steamGame) : null));
            if (revision != game.ArtworkRevision || closed)
                return;
            game.Cover = pictures.Item1;
            game.Badge = pictures.Item2;
            if (readIcon)
            {
                game.Icon = pictures.Item3;
                game.IconChecked = true;
            }
            game.ArtworkLoaded = true;
        }
        finally
        {
            if (revision == game.ArtworkRevision)
                game.ArtworkTask = null;
            artworkWorkers.Release();
        }
    }

    static void ReleaseArtwork(GameEntry game)
    {
        ++game.ArtworkRevision;
        game.ArtworkTask = null;
        game.Cover = game.Badge = null;
        game.Icon = null;
        game.ArtworkLoaded = game.IconChecked = false;
    }

    string StoreArtwork(BitmapSource image)
    {
        if (image == null)
            return "";
        string id = Guid.NewGuid().ToString("N");
        string file = ArtworkPath(id);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
            encoder.Save(stream);
        return id;
    }

    void DiscardArtwork(string id)
    {
        if (String.IsNullOrEmpty(id) || libraryGames.Any(g => g.Look.Cover == id || g.Look.Badge == id) ||
            missingCards.Any(g => g.Look != null && (g.Look.Cover == id || g.Look.Badge == id)))
            return;
        try
        {
            File.Delete(ArtworkPath(id));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void SaveCardLook(GameEntry game, GameEntry draft)
    {
        var original = game.Look;
        try
        {
            draft.Look.Cover = draft.Cover != null && draft.Cover == game.Cover ? original.Cover : StoreArtwork(draft.Cover);
            draft.Look.Badge = draft.Badge != null && draft.Badge == game.Badge ? original.Badge : StoreArtwork(draft.Badge);
            game.Look = draft.Look;
            WriteGameFile();
        }
        catch
        {
            game.Look = original;
            DiscardArtwork(draft.Look.Cover);
            DiscardArtwork(draft.Look.Badge);
            throw;
        }
        game.Cover = draft.Cover;
        game.Badge = draft.Badge;
        DiscardArtwork(original.Cover);
        DiscardArtwork(original.Badge);
    }

    GameEntry CardDraft(GameEntry game)
    {
        return new GameEntry
        {
            Name = game.Name,
            Target = game.Target,
            Folder = game.Folder,
            Valorant = game.Valorant,
            Riot = game.Riot,
            Look = new CardLook { Tone = game.Look.Tone, Pattern = game.Look.Pattern, Alias = game.Look.Alias },
            Cover = game.Cover,
            Badge = game.Badge,
            ArtworkLoaded = true,
            Icon = game.Icon,
            IconChecked = game.IconChecked
        };
    }

    Window GameEditor(GameEntry game)
    {
        var draft = CardDraft(game);
        var box = new Window
        {
            Title = "Настроить карточку",
            Width = 730,
            Height = 461,
            ResizeMode = ResizeMode.NoResize,
            Background = w.Background,
            Foreground = w.Foreground,
            FontFamily = w.FontFamily,
            FontSize = 14,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        Dark(box);
        box.Resources.MergedDictionaries.Add(w.Resources);
        var layout = new DockPanel { Margin = new Thickness(22) };
        box.Content = layout;
        var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);
        var save = UiButton("Сохранить");
        Primary(save);
        save.IsDefault = true;
        save.Margin = new Thickness(0);
        var cancel = UiButton("Отмена");
        cancel.IsCancel = true;
        var reset = UiButton("Сбросить оформление");
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        foreach (var b in new[] { save, cancel })
        {
            DockPanel.SetDock(b, Dock.Right);
            footer.Children.Add(b);
        }
        footer.Children.Add(reset);
        var left = new StackPanel { Width = 276, Margin = new Thickness(0, 0, 24, 0) };
        layout.Children.Add(left);
        left.Children.Add(CardTitle("Предпросмотр"));
        var preview = new Border { Margin = new Thickness(-6, -6, -6, 0) };
        left.Children.Add(preview);
        var shuffle = UiButton("Случайный стиль");
        shuffle.Margin = new Thickness(0, 6, 0, 0);
        left.Children.Add(shuffle);
        left.Children.Add(StatusLine("Изменения видны только в панели. Файлы игры останутся без изменений."));
        var right = new StackPanel();
        layout.Children.Add(right);
        right.Children.Add(CardTitle("Название"));
        var name = UiInput(game.Name);
        name.MaxLength = 60;
        name.Text = game.Title;
        right.Children.Add(name);
        var label = CardTitle("Фон");
        label.Margin = new Thickness(0, 14, 0, 6);
        right.Children.Add(label);
        var palette = new WrapPanel();
        right.Children.Add(palette);
        var patterns = new ComboBox
        {
            ItemsSource = new[] { "Автоматический узор", "Полосы", "Пиксели", "Стрелки", "Волны", "Без узора" },
            SelectedIndex = draft.Look.Pattern + 1,
            Margin = new Thickness(0, 6, 0, 0)
        };
        right.Children.Add(patterns);
        var cover = UiButton("Своя обложка");
        var clearCover = UiButton("Убрать обложку");
        var badge = UiButton("Своя иконка");
        var clearBadge = UiButton("Вернуть иконку");
        right.Children.Add(ActionRow(cover, clearCover));
        right.Children.Add(ActionRow(badge, clearBadge));
        right.Children.Add(StatusLine("PNG, JPG или ICO. Для обложки лучше подойдёт широкое изображение."));
        Action refresh = delegate
        {
            string title = name.Text.Trim().Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
            draft.Look.Alias = title == game.Name ? "" : title;
            clearCover.IsEnabled = draft.Cover != null;
            clearBadge.IsEnabled = draft.Badge != null;
            patterns.IsEnabled = draft.Cover == null;
            foreach (Button color in palette.Children)
                color.Content = draft.Cover == null && GameTone(draft) == (int)color.Tag ? "✓" : "";
            preview.Child = GameCard(draft, true);
        };
        string[] names = { "Лаванда", "Роза", "Синий", "Бирюза", "Фиолетовый", "Апельсин", "Индиго" };
        for (int i = 0; i < GameColors.Length; i++)
        {
            int tone = i;
            var swatch = new Button
            {
                Tag = tone,
                ToolTip = names[i],
                Width = 36,
                Height = 30,
                Margin = new Thickness(0, 0, 8, 0),
                Padding = new Thickness(0),
                Background = GameTint(GameColors[i]),
                Foreground = Brushes.White
            };
            System.Windows.Automation.AutomationProperties.SetName(swatch, names[i]);
            swatch.Click += delegate
            {
                draft.Cover = null;
                draft.Look.Tone = tone;
                refresh();
            };
            palette.Children.Add(swatch);
        }
        Action<bool> choose = async isCover =>
        {
            var dialog = new OpenFileDialog { Title = isCover ? "Выберите обложку" : "Выберите иконку", Filter = "Изображения|*.png;*.jpg;*.jpeg;*.ico" };
            if (dialog.ShowDialog(box) != true)
                return;
            layout.IsEnabled = false;
            try
            {
                var image = await Task.Run(() => CardImage(dialog.FileName, isCover));
                if (!box.IsVisible)
                    return;
                if (isCover)
                    draft.Cover = image;
                else
                    draft.Badge = image;
                refresh();
            }
            catch (Exception ex)
            {
                if (box.IsVisible)
                    Notice(box, "Выберите другой файл. " + ex.Message, "Не удалось открыть изображение");
            }
            finally { layout.IsEnabled = true; }
        };
        cover.Click += delegate
        {
            choose(true);
        };
        badge.Click += delegate
        {
            choose(false);
        };
        clearCover.Click += delegate
        {
            draft.Cover = null;
            refresh();
        };
        clearBadge.Click += delegate
        {
            draft.Badge = null;
            refresh();
        };
        name.TextChanged += delegate
        {
            refresh();
        };
        patterns.SelectionChanged += delegate
        {
            draft.Look.Pattern = patterns.SelectedIndex - 1;
            refresh();
        };
        var random = new Random();
        shuffle.Click += delegate
        {
            draft.Cover = null;
            draft.Look.Tone = (GameTone(draft) + random.Next(1, GameColors.Length)) % GameColors.Length;
            patterns.SelectedIndex = random.Next(1, GamePatterns.Length + 1);
            refresh();
        };
        reset.Click += delegate
        {
            draft.Look = new CardLook();
            draft.Cover = draft.Badge = null;
            name.Text = game.Name;
            patterns.SelectedIndex = 0;
            refresh();
        };
        save.Click += delegate
        {
            try
            {
                SaveCardLook(game, draft);
            }
            catch (Exception ex) { Notice(box, ex.Message, "Не удалось сохранить карточку"); return; }
            box.DialogResult = true;
        };
        refresh();
        Frame(box);
        return box;
    }

    void TestGameLook(System.Collections.Generic.List<GameEntry> installed, string target)
    {
        var game = libraryGames[1];
        var draft = CardDraft(game);
        draft.Look.Tone = 3;
        draft.Look.Pattern = 2;
        draft.Look.Alias = "Моя игра";
        if (!game.Look.Default)
            throw new Exception("Editor changed the original");
        string sample = Path.Combine(Path.GetDirectoryName(config), "art-test.png");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(new WriteableBitmap(960, 480, 96, 96, PixelFormats.Bgra32, null)));
        using (var stream = File.Create(sample))
            encoder.Save(stream);
        draft.Cover = CardImage(sample, true);
        draft.Badge = CardImage(sample, false);
        SaveCardLook(game, draft);
        string cover = ArtworkPath(game.Look.Cover), badge = ArtworkPath(game.Look.Badge);
        libraryGames.Clear();
        LoadCards(File.ReadAllLines(GameFile), installed);
        game = libraryGames[1];
        if (game.Title != "Моя игра" || game.Target != target || game.Look.Tone != 3 || game.Look.Pattern != 2 ||
            game.Cover != null || game.Badge != null)
            throw new Exception("Appearance round trip");
        game.Cover = ReadArtwork(game.Look.Cover, true);
        game.Badge = ReadArtwork(game.Look.Badge, false);
        if (game.Cover == null || game.Badge == null || game.Cover.PixelWidth > 720 || game.Cover.PixelHeight > 360 ||
            game.Badge.PixelWidth > 96 || game.Badge.PixelHeight > 96)
            throw new Exception("Artwork sizing");
        SaveCardLook(game, new GameEntry());
        if (File.Exists(cover) || File.Exists(badge) || game.Title != game.Name || !game.Look.Default)
            throw new Exception("Appearance reset");
        Console.WriteLine("Game artwork, title, storage, thumbnail sizing and reset OK");
    }

    async void EditGameCard(GameEntry game)
    {
        if (editingGameCard)
            return;
        editingGameCard = true;
        try
        {
            await LoadArtwork(game);
            if (closed || gameArtworkReleased || !gamesBody.IsVisible || !libraryGames.Contains(game))
                return;
            var box = GameEditor(game);
            box.Owner = w;
            if (box.ShowDialog() == true)
            {
                GameMessage("");
                RenderGames();
            }
        }
        finally { editingGameCard = false; }
    }
}
