using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

partial class PanelApp
{
    Grid searchLayers;
    Grid leavingCards;
    CardDust cardDust;

    // All departing cards share one small alpha mask and one particle drawing.
    sealed class CardDust : FrameworkElement
    {
        const int WidthPx = 88, HeightPx = 64;
        readonly WriteableBitmap mask = new WriteableBitmap(WidthPx, HeightPx, 96, 96, PixelFormats.Pbgra32, null);
        readonly int[] pixels = new int[WidthPx * HeightPx];
        readonly double[] threshold = new double[WidthPx * HeightPx];
        readonly List<Speck> specks = new List<Speck>(240);
        readonly Random random = new Random(712);
        public readonly ImageBrush Brush;

        struct Speck
        {
            public double X, Y, Birth, Size, Dx, Dy;
            public Brush Color;
        }

        public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            "Progress", typeof(double), typeof(CardDust),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender,
                (sender, e) => ((CardDust)sender).PaintMask((double)e.NewValue)));

        public CardDust()
        {
            Brush = new ImageBrush(mask) { Stretch = Stretch.Fill };
            for (int y = 0; y < HeightPx; y++)
                for (int x = 0; x < WidthPx; x++)
                {
                    double wave = Math.Sin(y * .23 + x * .1) * .036;
                    threshold[y * WidthPx + x] = .04 + .43 * (1.0 - x / (double)WidthPx) +
                        .08 * y / HeightPx + wave + random.NextDouble() * .16;
                }
            PaintMask(0);
        }

        void PaintMask(double progress)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                double delta = threshold[i] - progress;
                pixels[i] = (delta <= -.07 ? 0 : delta >= 0 ? 255 : (int)(255 * (1 + delta / .07))) << 24;
            }
            mask.WritePixels(new Int32Rect(0, 0, WidthPx, HeightPx), pixels, WidthPx * 4, 0);
        }

        public void Scatter(Rect area, Brush hue)
        {
            for (int i = 0; i < 40; i++)
            {
                int x = random.Next(4, WidthPx - 4), y = random.Next(3, HeightPx - 3);
                specks.Add(new Speck
                {
                    X = area.X + area.Width * x / WidthPx,
                    Y = area.Y + area.Height * y / HeightPx,
                    Birth = threshold[y * WidthPx + x],
                    Size = 1.8 + random.NextDouble() * 3.2,
                    Dx = 14 + random.NextDouble() * 36,
                    Dy = -6 - random.NextDouble() * 30,
                    Color = i % 3 == 0 ? hue : Color(i % 3 == 1 ? "#BCA6FF" : "#A7A8BC")
                });
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double progress = (double)GetValue(ProgressProperty);
            foreach (var p in specks)
            {
                double age = (progress - p.Birth) / .26;
                if (age < 0 || age >= 1)
                    continue;
                double size = p.Size * (1 - age);
                dc.DrawRectangle(p.Color, null, new Rect(p.X + p.Dx * age, p.Y + p.Dy * age, size, size));
            }
        }
    }

    void StopCardDust()
    {
        if (cardDust == null)
            return;
        cardDust.BeginAnimation(CardDust.ProgressProperty, null);
        leavingCards.Children.Clear();
        cardDust = null;
    }

    void DissolveCards(Border[] previous, List<GameEntry> visible)
    {
        var viewport = new Rect(searchLayers.RenderSize);
        var layer = new Canvas();
        foreach (var card in previous)
        {
            var game = (GameEntry)card.Tag;
            if (visible.Contains(game) || !card.IsArrangeValid)
                continue;
            var bounds = new Rect(card.TranslatePoint(new Point(), searchLayers), card.RenderSize);
            if (!viewport.IntersectsWith(bounds) || bounds.Width < 1 || bounds.Height < 1)
                continue;
            if (cardDust == null)
                cardDust = new CardDust();
            cardDust.Scatter(bounds, GameTint(GameColors[GameTone(game)]));
            gameCards.Children.Remove(card);
            card.Margin = new Thickness(0);
            card.Width = bounds.Width;
            card.Height = bounds.Height;
            card.OpacityMask = cardDust.Brush;
            Canvas.SetLeft(card, bounds.X);
            Canvas.SetTop(card, bounds.Y);
            layer.Children.Add(card);
            if (layer.Children.Count == 6)
                break;
        }
        if (cardDust == null)
            return;
        leavingCards.Children.Add(layer);
        leavingCards.Children.Add(cardDust);
        var current = cardDust;
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(400));
        Timeline.SetDesiredFrameRate(fade, 30);
        fade.Completed += delegate
        {
            if (cardDust == current)
                StopCardDust();
        };
        current.BeginAnimation(CardDust.ProgressProperty, fade);
    }

    void UpdateGameGrid(List<GameEntry> visible, bool searching)
    {
        var previous = gameCards.Children.Cast<Border>().ToArray();
        if (searching && previous.Select(card => (GameEntry)card.Tag).SequenceEqual(visible))
            return;
        StopCardDust();
        bool animate = searching && Motion && gameScroll.IsVisible && w.WindowState != WindowState.Minimized;
        if (animate)
            DissolveCards(previous, visible);
        gameCards.Children.Clear();
        foreach (var entry in libraryGames)
            if ((entry.Icon != null || entry.Cover != null || entry.Badge != null) && !visible.Contains(entry))
            {
                entry.Badge = entry.Cover = null;
                entry.ArtworkLoaded = false;
                entry.Icon = null;
                entry.IconChecked = false;
            }
        foreach (var game in visible)
        {
            var retained = searching ? previous.FirstOrDefault(c => c.Tag == game) : null;
            var card = retained ?? GameCard(game);
            if (animate && (retained == null || Array.IndexOf(previous, retained) != gameCards.Children.Count))
                card.BeginAnimation(UIElement.OpacityProperty, Ease(.1, 1, cardDust == null ? 140 : 260));
            gameCards.Children.Add(card);
        }
    }
}
