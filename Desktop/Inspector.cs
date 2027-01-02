// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;
namespace SMT;

public partial class Main
{
    readonly Grid root = new();
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int flag, int size);
    void MatchFrame()
    {
        if (!IsLoaded || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763)) return;
        int dark = day ? 0 : 1;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        DwmSetWindowAttribute(handle, OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18985) ? 20 : 19, ref dark, 4);
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            static int Bgr(Brush paint) { var color = ((SolidColorBrush)paint).Color; return color.R | color.G << 8 | color.B << 16; }
            int corners = 2, caption = Bgr(bg), text = Bgr(muted), border = Bgr(line);
            DwmSetWindowAttribute(handle, 33, ref corners, 4);
            DwmSetWindowAttribute(handle, 34, ref border, 4);
            DwmSetWindowAttribute(handle, 35, ref caption, 4);
            DwmSetWindowAttribute(handle, 36, ref text, 4);
        }
    }
    sealed class Inspector
    {
        public readonly DispatcherFrame Frame = new();
        public Grid Mask { get; } = new();
        public event EventHandler? ContentRendered;
        public void FocusFirst() => ContentRendered?.Invoke(this, EventArgs.Empty);
        public void Close() => Frame.Continue = false;
    }
    readonly Stack<Inspector> inspectors = [];
#if SMT_SMOKE
    Action<string>? captureInspector;
#endif
    void Dialog(string title, Action<Inspector, StackPanel> build, double width = 560, Inspector? owner = null)
    {
        var pane = new Inspector();
        var previous = Keyboard.FocusedElement as UIElement;
        var mask = pane.Mask;
        mask.Background = new SolidColorBrush(Color.FromArgb(day ? (byte)80 : (byte)142, 15, 11, 27));
        var drawer = width >= 600 || title is "联机昵称" or "Mod 详情" or "外观与设置" or "校验历史";
        var s = new StackPanel { Margin = new Thickness(25, 18, 25, 26) };
        var close = B("", pane.Close, "plain", IconName.Close, "关闭   Esc"); close.Margin = new Thickness(0);
        var t = T(title, 21, fg, true); t.ToolTip = title;
        var kind = title switch
        {
            "关于群星联机工具箱" => IconName.Info, "创意工坊更新 · 仅供参考" => IconName.Globe,
            "软件更新" => IconName.Download, "校验历史" => IconName.History, "联机昵称" => IconName.Card,
            "外观与设置" => IconName.Settings, "Mod 详情" => IconName.Layers,
            "分享详细报告" => IconName.Upload, "核对环境指纹" => IconName.Finger, _ => IconName.Info
        };
        var head = new DockPanel();
        DockTo(head, M(Box(I(kind, accent, 20), active, 9, 13), 0, 0, 12), Dock.Left);
        head.Children.Add(t);
        var titleRow = Sides(head, close);
        var page = new DockPanel();
        DockTo(page, M(titleRow, 25, drawer ? 21 : 16, 13, drawer ? 17 : 9), Dock.Top);
        DockTo(page, Rule(), Dock.Top);
        var scroll = new ScrollViewer { Content = s, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        page.Children.Add(scroll);
        var edge = Box(page, panel, 0, 20, true);
        edge.Width = width;
        if (drawer)
        {
            edge.VerticalAlignment = VerticalAlignment.Stretch;
            edge.HorizontalAlignment = HorizontalAlignment.Right;
            edge.Margin = new Thickness(12);
        }
        else
        {
            edge.HorizontalAlignment = HorizontalAlignment.Center;
            edge.VerticalAlignment = VerticalAlignment.Center;
            edge.Margin = new Thickness(14);
        }
        void Constrain() => edge.MaxWidth = Math.Max(300, (root.ActualWidth > 0 ? root.ActualWidth : WidthNow) - (drawer ? 24 : 32));
        Constrain();
        mask.SizeChanged += (_, _) => Constrain();
        mask.Children.Add(edge);
        KeyboardNavigation.SetTabNavigation(mask, KeyboardNavigationMode.Cycle);
        mask.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; pane.Close(); } };
        mask.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource == mask) { e.Handled = true; pane.Close(); } };
        build(pane, s);
        UIElement under = inspectors.TryPeek(out var parent) ? parent.Mask : shell;
        var oldTabMode = KeyboardNavigation.GetTabNavigation(under);
        under.IsHitTestVisible = false; KeyboardNavigation.SetTabNavigation(under, KeyboardNavigationMode.None);
        if (under.IsKeyboardFocusWithin) Keyboard.ClearFocus();
        inspectors.Push(pane);
        root.Children.Add(mask);
        var slide = new TranslateTransform();
        edge.RenderTransform = slide;
        var axis = drawer ? TranslateTransform.XProperty : TranslateTransform.YProperty;
        try
        {
            if (Animate)
            {
                slide.BeginAnimation(axis, Tween(drawer ? 54 : 16, 0, 245));
                mask.BeginAnimation(OpacityProperty, Tween(0, 1, 195));
            }
#if SMT_SMOKE
            var capture=Dispatcher.InvokeAsync(()=>{
                try{captureInspector?.Invoke(title);}
                finally{pane.Close();}
            },DispatcherPriority.Background);
#else
            Dispatcher.InvokeAsync(() =>
            {
                if (!pane.Frame.Continue) return;
                if (!s.MoveFocus(new TraversalRequest(FocusNavigationDirection.First))) close.Focus();
                pane.FocusFirst();
            }, DispatcherPriority.Loaded);
#endif
            Dispatcher.PushFrame(pane.Frame);
#if SMT_SMOKE
            capture.Task.GetAwaiter().GetResult();
#endif
        }
        finally
        {
            if (Animate && !Dispatcher.HasShutdownStarted)
            {
                mask.IsHitTestVisible = false;
                KeyboardNavigation.SetTabNavigation(mask, KeyboardNavigationMode.None);
                KeyboardNavigation.SetDirectionalNavigation(mask, KeyboardNavigationMode.None);
                var leave = Tween(mask.Opacity, 0, 148);
                leave.Completed += (_, _) => root.Children.Remove(mask);
                slide.BeginAnimation(axis, Tween(drawer ? slide.X : slide.Y, drawer ? 42 : 12, 155));
                mask.BeginAnimation(OpacityProperty, leave);
            }
            else root.Children.Remove(mask);
            inspectors.Pop();
            under.IsHitTestVisible = true; KeyboardNavigation.SetTabNavigation(under, oldTabMode);
            if (keyboardNavigation && previous?.IsVisible == true) previous.Focus();
            else if (mask.IsKeyboardFocusWithin) Keyboard.ClearFocus();
            if (inspectors.Count == 0) ApplySystemTheme();
        }
    }
    Border Block(UIElement content, double padding = 17) => Box(content, soft, padding, 11);
    FrameworkElement Field(string label, string val, bool mono = false)
    {
        var t = T(val, 14, fg, false, mono); t.TextTrimming = TextTrimming.None; t.TextWrapping = TextWrapping.Wrap; t.ToolTip = val;
        var bar = new DockPanel();
        var name = T(label, 14, muted); name.Width = 112;
        DockTo(bar, name, Dock.Left); bar.Children.Add(t); return M(bar, 0, 8, 0, 8);
    }
    FrameworkElement Label(string title) => M(T(title, 15, fg, true), 0, 4, 0, 12);
    void SetMode(string mode)
    {
        prefs.Theme = mode; SavePrefs(); RefreshTheme();
    }
}
