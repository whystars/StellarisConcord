// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace SMT;

// A single policy for template state transitions and imperative motion.
public sealed class MotionStates : VisualStateManager
{
    protected override bool GoToStateCore(FrameworkElement control, FrameworkElement root,
        string name, VisualStateGroup group, VisualState state, bool transitions) =>
        group != null && state != null && base.GoToStateCore(control, root, name, group, state, transitions && SystemParameters.ClientAreaAnimation);
}

public partial class Main
{
#if SMT_SMOKE
    bool Animate => exerciseMotion;
#else
    bool Animate => IsLoaded && SystemParameters.ClientAreaAnimation;
#endif
    bool keyboardNavigation;
    Border? fingerprintPlate;
    readonly Grid listArea = new();
    Border? listFade;
    Image? themeCover;

    void InputMode(bool keyboard)
    {
        keyboardNavigation = keyboard;
        Application.Current.Resources["KeyboardHint"] = keyboard ? Visibility.Visible : Visibility.Hidden;
    }

    void ConfigureInput()
    {
        InputMode(false);
        listArea.Loaded += (_, _) => UpdateListFade();
        root.PreviewKeyDown += (_, e) =>
        {
            if (!keyboardNavigation && e.Key is Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.PageDown or Key.PageUp)
                InputMode(true);
        };
        root.PreviewMouseDown += (_, e) =>
        {
            if (keyboardNavigation) InputMode(false);
            if (Keyboard.FocusedElement is not UIElement focus) return;
            if (focus.IsMouseOver) return;
            if (focus.IsKeyboardFocusWithin) Keyboard.ClearFocus();
        };
        root.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (!Animate || e.OriginalSource is not CheckBox check ||
                check.Template?.FindName("Mark", check) is not Grid mark) return;
            var scale = new ScaleTransform();
            mark.RenderTransform = scale;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(.72, 1, 155));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Tween(.72, 1, 155));
        }), true);
        content.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) =>
        {
            if (e.OriginalSource == body) UpdateListFade();
        }));
    }

    static DoubleAnimation Tween(double from, double to, double ms) =>
        new(from, to, TimeSpan.FromMilliseconds(ms))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };

    void MountList()
    {
        listArea.Children.Clear();
        bool table = !multi && local != null;
        int cap = table ? 9 : 0;
        listArea.Margin = new Thickness(sidePad, 0, sidePad - SystemParameters.VerticalScrollBarWidth, 0);
        var edge = new Thickness(0, 0, SystemParameters.VerticalScrollBarWidth, 0);
        if (table)
            listArea.Children.Add(new Border
            {
                Background = panel, BorderBrush = line, BorderThickness = new Thickness(1, 0, 1, 1),
                CornerRadius = new CornerRadius(0, 0, 12, 12), Margin = edge, IsHitTestVisible = false
            });
        content.Margin = new Thickness(0, 0, 0, cap);
        listArea.Children.Add(content);
        var color = ((SolidColorBrush)(table ? panel : bg)).Color;
        var clear = Color.FromArgb(0, color.R, color.G, color.B);
        var gradient = new LinearGradientBrush(clear, color, 90);
        gradient.GradientStops.Add(new(Color.FromArgb(45, color.R, color.G, color.B), .32));
        listFade = new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom, Height = compact ? 25 : 37,
            Margin = new Thickness(table ? 1 : 0, 0, edge.Right + (table ? 1 : 0), cap),
            IsHitTestVisible = false, Background = gradient, Opacity = 0
        };
        listArea.Children.Add(listFade);
        shell.Children.Add(listArea);
        UpdateListFade();
    }

    void UpdateListFade()
    {
        if (listFade != null)
            listFade.Opacity = Math.Clamp((body.ScrollableHeight - body.VerticalOffset) / 25, 0, 1);
    }

    void RevealPage()
    {
        if (!Animate) return;
        var move = new TranslateTransform();
        listArea.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.YProperty, Tween(10, 0, 210));
        listArea.BeginAnimation(OpacityProperty, Tween(.35, 1, 170));
    }

    void ResizePlate(double oldHeight)
    {
        if (!Animate || oldHeight < 1 || fingerprintPlate is not { } plate) return;
        plate.Measure(new Size(Math.Max(1, shell.ActualWidth), double.PositiveInfinity));
        var to = plate.DesiredSize.Height - plate.Margin.Top - plate.Margin.Bottom;
        plate.ClipToBounds = true;
        plate.BeginAnimation(HeightProperty, Tween(oldHeight, to, 230));
        plate.Child.BeginAnimation(OpacityProperty, Tween(.15, 1, 210));
    }

    void ResizeCard(FrameworkElement card, double from)
    {
        if (!Animate || from <= 0 || listArea.ActualWidth <= 0) return;
        card.Measure(new Size(listArea.ActualWidth - SystemParameters.VerticalScrollBarWidth, double.PositiveInfinity));
        double margins = card.Margin.Top + card.Margin.Bottom;
        card.ClipToBounds = true;
        card.BeginAnimation(HeightProperty, Tween(Math.Max(0, from - margins), Math.Max(0, card.DesiredSize.Height - margins), 195));
    }

    void RefreshTheme()
    {
        if (themeCover != null) { root.Children.Remove(themeCover); themeCover = null; }
        bool target = WantsDay();
        if (Animate && target != day && shell.ActualWidth > 0 && shell.ActualHeight > 0)
        {
            // One bounded still for the outgoing palette, never a per-frame screenshot.
            double scale = Math.Min(VisualTreeHelper.GetDpi(shell).DpiScaleX,
                Math.Sqrt(4000000 / (shell.ActualHeight * shell.ActualWidth)));
            var pixels = new RenderTargetBitmap((int)Math.Ceiling(shell.ActualWidth * scale),
                (int)Math.Ceiling(shell.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            pixels.Render(shell);
            pixels.Freeze();
            var cover = new Image { Source = pixels, Stretch = Stretch.Fill, IsHitTestVisible = false };
            themeCover = cover;
            root.Children.Add(cover);
            var fade = Tween(1, 0, 280);
            fade.Completed += (_, _) =>
            {
                root.Children.Remove(cover);
                if (themeCover == cover) themeCover = null;
            };
            cover.BeginAnimation(OpacityProperty, fade);
        }
        Theme();
        Draw();
    }
}
