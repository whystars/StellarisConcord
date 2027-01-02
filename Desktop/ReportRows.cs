// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SMT;

public partial class Main
{
    // Items carry only the model and a way to bind it. The panel owns a small
    // recycling pool of visual containers, even for thousands of search hits.
    sealed record Line(string Id, Action<Border> Bind);

    sealed class ReportRows : ItemsControl
    {
        public ScrollViewer Viewport
        {
            get { ApplyTemplate(); return (ScrollViewer)GetTemplateChild("Viewport"); }
        }

        public IEnumerable<Border> Realized =>
            panel?.Children.OfType<Border>().Where(b => b.Child != null) ?? [];
        VirtualizingStackPanel? panel;

        protected override DependencyObject GetContainerForItemOverride() => new Border();

        protected override void PrepareContainerForItemOverride(DependencyObject container, object item)
        {
            base.PrepareContainerForItemOverride(container, item);
            var host = (Border)container;
            ((Line)item).Bind(host);
            panel = VisualTreeHelper.GetParent(host) as VirtualizingStackPanel ?? panel;
        }

        protected override void ClearContainerForItemOverride(DependencyObject container, object item)
        {
            var host = (Border)container;
            host.Child = null;
            if (host.Tag is not CatalogRow) host.Tag = null;
            base.ClearContainerForItemOverride(container, item);
        }

        public Border? Reveal(int index)
        {
            if (index < 0 || index >= Items.Count) return null;
            UpdateLayout();
            panel?.BringIndexIntoViewPublic(index);
            UpdateLayout();
            return ItemContainerGenerator.ContainerFromIndex(index) as Border;
        }
    }

    readonly ReportRows content = new();
    ScrollViewer body => content.Viewport;
    readonly List<Line> rows = [];
    int layoutVersion;

    void AddFixed(UIElement element) => rows.Add(new("", h => { h.Tag = null; h.Child = element; }));

    void RenderBody()
    {
        rows.Clear();
        if (multi) ComparePage();
        else LocalPage();
        KeyboardNavigation.SetTabNavigation(content, multi ? KeyboardNavigationMode.Continue : KeyboardNavigationMode.Once);
        content.ItemsSource = rows.ToArray();
    }

    void FocusRow(int index)
    {
        if (content.Reveal(index)?.Tag is not CatalogRow target) return;
        target.Grid.BringIntoView();
        target.Grid.Focus();
    }

    void ActivateIssue(string id, bool keyboard)
    {
        var prior = selected;
        selected = selected == id ? "-" : id;
        FrameworkElement? target = null;
        foreach (var host in content.Realized.ToArray())
        {
            if (content.ItemContainerGenerator.ItemFromContainer(host) is not Line item ||
                (item.Id != prior && item.Id != id)) continue;
            double before = host.ActualHeight;
            item.Bind(host);
            if (host.Child is FrameworkElement card) ResizeCard(card, before);
            if (item.Id == id) target = host.Tag as FrameworkElement;
        }
        if (target == null) return;
        if (keyboard) target.Focus();
        target.BringIntoView();
    }

    sealed record CatalogRow(int Layout, Border View, Grid Grid, Action<Mod, int> Bind, Action Sync);

    CatalogRow MakeRow()
    {
        var check = new CheckBox
        {
            IsEnabled = !busy,
            Focusable = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "选择后可单独检查文件    空格"
        };
        var statusText = T("", 14, muted);
        var tag = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var dot = Box(new Border { Height = 7, Width = 7 }, accent, 0, 5);
        dot.VerticalAlignment = VerticalAlignment.Center;
        DockTo(tag, M(dot, 2, 0, 9), Dock.Left); tag.Children.Add(statusText);
        var title = T("", 15, fg);
        var number = T("", 14, dim, false, true);
        var version = T("", 14, muted);
        var updated = T("", 14, muted, false, true);
        var row = Cells(Columns, [check, number, title, version, updated, tag, T("›", 20, dim)], ModRowHeight, panel);
        var wrap = Box(row, panel, 0, 0, true);
        wrap.BorderThickness = new Thickness(1, 0, 1, 1);
        Mod mod = null!;
        void Sync()
        {
            bool picked = chosen.Contains(mod.Id);
            check.IsChecked = picked;
            bool over = row.IsMouseOver || (keyboardNavigation && row.IsKeyboardFocused);
            row.Background = picked ? (over ? rowPickOver : rowPick) :
                mod.Warning != "" ? warm : over ? rowOver : panel;
        }
        void Select(bool value)
        {
            if (busy) return;
            if (value) chosen.Add(mod.Id); else chosen.Remove(mod.Id);
            Sync();
            SelectionChanged();
        }
        check.Click += (_, e) => { e.Handled = true; Select(check.IsChecked == true); };
        row.MouseEnter += (_, _) => Sync();
        row.MouseLeave += (_, _) => Sync();
        row.IsKeyboardFocusedChanged += (_, _) => Sync();
        row.Cursor = Cursors.Hand;
        row.Focusable = true;
        row.FocusVisualStyle = (Style)Application.Current.FindResource("KeyFocus");
        row.KeyDown += (_, e) =>
        {
            if (ModifiersFor(e) != ModifierKeys.None) return;
            if (e.Key == Key.Enter) { e.Handled = true; Details(mod); return; }
            if (e.Key == Key.Space) { e.Handled = true; if (!e.IsRepeat) Select(!chosen.Contains(mod.Id)); return; }
            if (e.Key is not (Key.Up or Key.Down or Key.Home or Key.End or Key.PageDown or Key.PageUp)) return;
            int index = content.ItemContainerGenerator.IndexFromContainer((Border)wrap.Parent);
            int page = Math.Max(1, (int)(body.ViewportHeight / (ModRowHeight + 1)) - 1);
            int destination = e.Key switch
            {
                Key.Home => 0,
                Key.End => content.Items.Count - 1,
                Key.Up => index - 1,
                Key.Down => index + 1,
                Key.PageUp => index - page,
                _ => index + page
            };
            e.Handled = true;
            FocusRow(Math.Clamp(destination, 0, content.Items.Count - 1));
        };
        row.MouseLeftButtonUp += (_, e) => { if (!check.IsMouseOver && !e.Handled) Details(mod); };
        void Bind(Mod value, int index)
        {
            mod = value;
            number.ToolTip = number.Text = (index + 1).ToString("D2");
            title.Text = mod.Name;
            title.ToolTip = mod.Name + "   ·   " + mod.Id;
            version.ToolTip = version.Text = Val(mod.Version, "—");
            updated.ToolTip = updated.Text = mod.Updated == 0 ? "—" : DateTimeOffset.FromUnixTimeSeconds(mod.Updated).ToLocalTime().ToString("MM-dd  HH:mm");
            statusText.Foreground = mod.Warning != "" ? amber : mod.Hash != "" ? positive : muted;
            tag.ToolTip = statusText.Text = mod.Warning != "" ? mod.Warning : mod.Hash != "" ? "已深度校验" : mod.Local ? "本地 Mod" : "正常";
            dot.Background = mod.Warning != "" ? amber : mod.Local ? dim : positive;
            System.Windows.Automation.AutomationProperties.SetName(row, $"{number.Text}  {mod.Name}  {statusText.Text}");
            System.Windows.Automation.AutomationProperties.SetName(check, "选择 " + mod.Name);
            Sync();
        }
        return new(layoutVersion, wrap, row, Bind, Sync);
    }

    void SyncChosen()
    {
        foreach (var host in content.Realized)
            if (host.Tag is CatalogRow item) item.Sync();
        SelectionChanged();
    }
}
