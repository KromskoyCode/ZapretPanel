using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

partial class PanelApp
{
    const double TrayWidth = 350;
    Window quickTray;
    Border quickTrayStatusPill;
    TextBlock quickTrayStatus, quickTrayProfile;
    readonly TextBlock[] quickTrayServiceStatus = new TextBlock[2];
    readonly TextBlock[] quickTrayServiceDots = new TextBlock[2];
    Button quickTrayGame, quickTrayCompare, quickTrayCheck, quickTrayOpen;
    Button quickTrayMore, quickTrayBack;
    StackPanel quickTrayMain, quickTrayMoreActions;
    DockPanel quickTrayOther;
    ScrollViewer quickTrayOtherScroll;
    System.Drawing.Point quickTrayAnchor;
    readonly Dictionary<Button, Forms.ToolStripMenuItem> quickTrayCommands = new Dictionary<Button, Forms.ToolStripMenuItem>();
    string trayStatus;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetForegroundWindow(IntPtr handle);

    sealed class TrayMeasurement
    {
        public string Result, Network;
        public long Elapsed;
        public DateTime At;
    }

    readonly TrayMeasurement[] trayMeasurements = new TrayMeasurement[2];

    void RefreshTrayFavorites(Forms.ToolStripMenuItem quick)
    {
        while (quick.DropDownItems.Count > 0)
        {
            var old = quick.DropDownItems[0];
            quick.DropDownItems.RemoveAt(0);
            old.Dispose();
        }
        foreach (string key in names.Where(n => favorites.Contains(n)))
        {
            var profile = key;
            var pick = new Forms.ToolStripMenuItem(Short(profile).Replace("&", "&&")) { Checked = Selected == profile };
            pick.Click += delegate
            {
                if (comparing || switching || recovering || aiBusy || dialog != null)
                    return;
                profiles.SelectedIndex = ProfileIndex(profile);
                Reveal();
                Show();
                if (Selected == profile)
                    Note(AutoStartProfile ? "Ручной профиль  ·  " + Short(profile) + ". Автоподбор включён." :
                        "Выбран профиль " + Short(profile) + ". Применится при следующем запуске.");
            };
            quick.DropDownItems.Add(pick);
        }
        quick.Enabled = quick.DropDownItems.Count > 0 && !switching && !comparing && dialog == null;
    }

    void AttachTrayPanel(Forms.ContextMenuStrip menu)
    {
        tray.MouseUp += (sender, e) =>
        {
            if (e.Button != Forms.MouseButtons.Right || closed || quitting)
                return;
            var anchor = Forms.Cursor.Position;
            w.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (closed || quitting)
                    return;
                try
                {
                    ShowTrayPanel(anchor, menu);
                }
                catch (Exception ex)
                {
                    Log("tray panel " + ex.GetType().Name);
                    HideTrayPanel();
                    menu.Show(anchor);
                }
            }));
        };
        tray.MouseDoubleClick += (sender, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                Show();
        };
    }

    Button TrayButton(string label, Action click)
    {
        var button = UiButton(label);
        button.MinHeight = 32;
        button.Template = (ControlTemplate)w.Resources["trayButton"];
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.Padding = new Thickness(10, 5, 10, 5);
        button.Margin = new Thickness(0);
        button.Click += delegate
        {
            click();
        };
        return button;
    }

    Button TrayAction(string label, string glyph, Action click)
    {
        var button = TrayButton(label, click);
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        System.Windows.Automation.AutomationProperties.SetName(button, label);
        var row = new DockPanel();
        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
            Foreground = Color("#C5AEFF"),
            Width = 25,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(icon);
        row.Children.Add(UiText(label, 13, "#F6F6FC"));
        button.Content = row;
        return button;
    }

    void CreateTrayPanel(Forms.ContextMenuStrip menu)
    {
        var window = new Window
        {
            Title = "ZapretPanel · Быстрые действия",
            Width = TrayWidth,
            ShowInTaskbar = false,
            Topmost = true,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = System.Windows.Media.Brushes.Transparent,
            FontFamily = w.FontFamily,
            FontSize = 13
        };
        window.Resources.MergedDictionaries.Add(w.Resources);
        var pages = new Grid();
        var body = new StackPanel();
        quickTrayMain = body;
        pages.Children.Add(body);
        window.Content = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = Color("#1A1B23"),
            BorderBrush = Color("#464858"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Child = pages
        };
        var heading = new DockPanel();
        quickTrayStatus = UiText("", 12);
        quickTrayStatusPill = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(8, 4, 8, 4),
            Child = quickTrayStatus
        };
        DockPanel.SetDock(quickTrayStatusPill, Dock.Right);
        heading.Children.Add(quickTrayStatusPill);
        var mark = new Image { Width = 22, Height = 22, Source = brand.Value, Margin = new Thickness(0, 0, 8, 0) };
        heading.Children.Add(mark);
        var name = UiText("ZapretPanel", 17, "#F6F6FC");
        name.FontWeight = FontWeights.SemiBold;
        heading.Children.Add(name);
        body.Children.Add(heading);
        quickTrayProfile = UiText("");
        quickTrayProfile.TextWrapping = TextWrapping.NoWrap;
        quickTrayProfile.TextTrimming = TextTrimming.CharacterEllipsis;
        quickTrayProfile.Margin = new Thickness(0, 5, 0, 12);
        body.Children.Add(quickTrayProfile);

        var services = new StackPanel();
        for (int i = 0; i < quickTrayServiceStatus.Length; i++)
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            quickTrayServiceStatus[i] = UiText("", 12);
            DockPanel.SetDock(quickTrayServiceStatus[i], Dock.Right);
            row.Children.Add(quickTrayServiceStatus[i]);
            quickTrayServiceDots[i] = UiText("●", 10);
            quickTrayServiceDots[i].Width = 18;
            row.Children.Add(quickTrayServiceDots[i]);
            row.Children.Add(UiText(defaultsTitles[i], 13, "#F6F6FC"));
            services.Children.Add(row);
        }
        body.Children.Add(new Border
        {
            Child = services,
            Background = Color("#232431"),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 0, 0, 10)
        });

        quickTrayGame = TrayAction("Игровой режим", "\uE7FC", () =>
        {
            HideTrayPanel();
            gameModeMenu.PerformClick();
        });
        quickTrayGame.ToolTip = GameModeHelpTip();
        ToolTipService.SetShowDuration(quickTrayGame, 20000);
        quickTrayCompare = TrayAction("Подобрать профиль", "\uE895", () =>
        {
            HideTrayPanel();
            Show();
            Navigate("library");
            CompareWindow();
        });
        quickTrayCheck = TrayAction("Проверить соединение", "\uE72C", () => Observe(Probe(true)));
        foreach (var action in new[] { quickTrayGame, quickTrayCompare, quickTrayCheck })
        {
            action.Margin = new Thickness(0, 0, 0, 4);
            body.Children.Add(action);
        }
        body.Children.Add(new Border
        {
            Height = 1,
            Background = Color("#343541"),
            Margin = new Thickness(0, 6, 0, 10)
        });
        var footer = new DockPanel();
        var exit = TrayButton("Выход", () =>
        {
            HideTrayPanel();
            quitting = true;
            w.Close();
        });
        DockPanel.SetDock(exit, Dock.Right);
        footer.Children.Add(exit);
        quickTrayMore = TrayButton("···", () => ShowTrayActions(menu));
        quickTrayMore.Margin = new Thickness(8, 0, 8, 0);
        quickTrayMore.ToolTip = "Другие действия";
        System.Windows.Automation.AutomationProperties.SetName(quickTrayMore, "Другие действия");
        DockPanel.SetDock(quickTrayMore, Dock.Right);
        footer.Children.Add(quickTrayMore);
        quickTrayOpen = TrayButton("Открыть панель", Show);
        Primary(quickTrayOpen);
        footer.Children.Add(quickTrayOpen);
        body.Children.Add(footer);

        quickTrayOther = new DockPanel { Visibility = Visibility.Collapsed };
        pages.Children.Add(quickTrayOther);
        var otherHeading = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(otherHeading, Dock.Top);
        quickTrayOther.Children.Add(otherHeading);
        quickTrayBack = TrayButton("←", ShowTrayHome);
        quickTrayBack.Margin = new Thickness(0, 0, 10, 0);
        quickTrayBack.ToolTip = "Назад";
        System.Windows.Automation.AutomationProperties.SetName(quickTrayBack, "Назад");
        otherHeading.Children.Add(quickTrayBack);
        var otherTitle = UiText("Другие действия", 17, "#F6F6FC");
        otherTitle.FontWeight = FontWeights.SemiBold;
        otherHeading.Children.Add(otherTitle);
        quickTrayMoreActions = new StackPanel();
        quickTrayOtherScroll = Scroll(quickTrayMoreActions);
        quickTrayOther.Children.Add(quickTrayOtherScroll);

        window.Deactivated += delegate
        {
            HideTrayPanel();
        };
        window.PreviewKeyDown += (sender, e) =>
        {
            if (e.Key != Key.Escape)
                return;
            e.Handled = true;
            if (quickTrayOther.Visibility == Visibility.Visible)
                ShowTrayHome();
            else
                HideTrayPanel();
        };
        quickTray = window;
    }

    void AddTrayCommand(Forms.ToolStripMenuItem item, string glyph)
    {
        var button = TrayAction(item.Text, glyph, () =>
        {
            HideTrayPanel();
            item.PerformClick();
        });
        button.Margin = new Thickness(0, 0, 0, 4);
        quickTrayCommands.Add(button, item);
        quickTrayMoreActions.Children.Add(button);
    }

    void ShowTrayActions(Forms.ContextMenuStrip menu)
    {
        quickTrayCommands.Clear();
        quickTrayMoreActions.Children.Clear();
        foreach (var item in menu.Items.OfType<Forms.ToolStripMenuItem>().Where(item => item.Tag is string))
            AddTrayCommand(item, (string)item.Tag);
        var quick = (Forms.ToolStripMenuItem)menu.Items["favoriteProfiles"];
        RefreshTrayFavorites(quick);
        if (quick.HasDropDownItems)
        {
            var title = UiText(quick.Text);
            title.Margin = new Thickness(0, 8, 0, 8);
            quickTrayMoreActions.Children.Add(title);
            foreach (var item in quick.DropDownItems.OfType<Forms.ToolStripMenuItem>())
                AddTrayCommand(item, item.Checked ? "\uE735" : "\uE734");
        }
        quickTrayMain.Visibility = Visibility.Collapsed;
        quickTrayOther.Visibility = Visibility.Visible;
        PaintTrayPanel();
        PlaceTrayPanel();
        quickTrayOtherScroll.ScrollToTop();
        quickTrayBack.Focus();
    }

    void ShowTrayHome()
    {
        quickTrayOther.Visibility = Visibility.Collapsed;
        quickTrayMain.Visibility = Visibility.Visible;
        PlaceTrayPanel();
        quickTrayMore.Focus();
    }

    void ShowTrayPanel(System.Drawing.Point anchor, Forms.ContextMenuStrip menu)
    {
        if (quickTray != null && quickTray.IsVisible)
        {
            HideTrayPanel();
            return;
        }
        if (quickTray == null)
            CreateTrayPanel(menu);
        quickTrayAnchor = anchor;
        quickTrayOther.Visibility = Visibility.Collapsed;
        quickTrayMain.Visibility = Visibility.Visible;
        PaintTrayPanel();
        PlaceTrayPanel();
        quickTray.Show();
        SetForegroundWindow(new WindowInteropHelper(quickTray).Handle);
        quickTray.Focus();
        quickTrayOpen.Focus();
        if (!comparing)
            Update();
    }

    void PlaceTrayPanel()
    {
        var helper = new WindowInteropHelper(quickTray);
        var source = HwndSource.FromHwnd(helper.EnsureHandle());
        var scale = source.CompositionTarget.TransformFromDevice;
        var screen = Forms.Screen.FromPoint(quickTrayAnchor).WorkingArea;
        var wa = new Rect(scale.Transform(new Point(screen.Left, screen.Top)), scale.Transform(new Point(screen.Right, screen.Bottom)));
        var position = scale.Transform(new Point(quickTrayAnchor.X, quickTrayAnchor.Y));
        var content = (FrameworkElement)quickTray.Content;
        quickTrayOtherScroll.MaxHeight = Math.Max(0, Math.Min(292, wa.Height - 84));
        quickTray.Width = Math.Min(TrayWidth, wa.Width);
        content.Measure(new Size(quickTray.Width, Double.PositiveInfinity));
        quickTray.Height = Math.Min(content.DesiredSize.Height, wa.Height);
        quickTray.Left = Math.Max(wa.Left, Math.Min(position.X - quickTray.Width + 16, wa.Right - quickTray.Width));
        quickTray.Top = Math.Max(wa.Top, Math.Min(position.Y - quickTray.Height - 8, wa.Bottom - quickTray.Height));
    }

    void HideTrayPanel()
    {
        if (quickTray != null && quickTray.IsVisible)
            quickTray.Hide();
    }

    void PaintTrayPanel()
    {
        if (quickTray == null)
            return;
        bool active = owned != null || (current != null && (current.External || current.Vpn == VPN.On));
        bool busy = switching || comparing || recovering || changingEngine || aiBusy || dialog != null || settings != null;
        quickTrayStatus.Text = trayStatus ?? "Проверяем сеть";
        quickTrayStatus.Foreground = Color(active ? "#7CE5C6" : "#B5B6CE");
        quickTrayStatusPill.Background = Color(active ? "#152E2C" : "#292A35");
        string profile = owned != null ? running : Selected ?? saved;
        string details = owned == null && current != null && current.External ? "Внешний winws" :
            owned == null && current != null && current.Vpn == VPN.On ? "Подключение через Happ" :
            owned == null && AutoStartProfile ? "При запуске · Автоподбор" : "Профиль · " + Short(profile ?? "general");
        quickTrayProfile.Text = details;
        quickTrayProfile.ToolTip = details;

        for (int i = 0; i < trayMeasurements.Length; i++)
        {
            var sample = trayMeasurements[i];
            bool measured = current != null && current.Route && sample != null && sample.Network == CurrentNetwork;
            string value = checkingServices ? "Проверяем…" : measured ?
                sample.Result.Contains("HTTP 2") ? sample.Elapsed + " мс" : ShortProbe(sample.Result, sample.Elapsed) :
                current != null && !current.Route ? "Нет сети" : "Нет замера";
            string color = measured && !checkingServices ? ProbeColor(sample.Result) : "#B5B6CE";
            quickTrayServiceStatus[i].Text = value;
            quickTrayServiceStatus[i].Foreground = quickTrayServiceDots[i].Foreground = Color(color);
            quickTrayServiceStatus[i].ToolTip = measured ? sample.Result + " · " + sample.At.ToString("HH:mm:ss") : null;
        }
        var gameText = (TextBlock)((DockPanel)quickTrayGame.Content).Children[1];
        gameText.Text = Gaming ? "Завершить игровой режим" : "Игровой режим";
        ((TextBlock)quickTrayGame.ToolTip).Text = GameModeHelpText();
        System.Windows.Automation.AutomationProperties.SetName(quickTrayGame, gameText.Text);
        quickTrayGame.IsEnabled = Gaming ? !gamePreparing : !busy;
        quickTrayCompare.IsEnabled = !busy && !readingReports;
        quickTrayCheck.IsEnabled = !busy && !checkingServices;
        if (quickTrayOther.Visibility == Visibility.Visible)
            foreach (var command in quickTrayCommands)
            {
                var button = command.Key;
                var item = command.Value;
                var text = (TextBlock)((DockPanel)button.Content).Children[1];
                text.Text = item.Text.Replace("&&", "&");
                System.Windows.Automation.AutomationProperties.SetName(button, text.Text);
                button.IsEnabled = item.Enabled && (!busy || (item == toggle && autoSearch != null));
            }
    }
}
