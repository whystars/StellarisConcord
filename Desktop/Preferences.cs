// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;

namespace SMT;

public partial class Main
{
    Button Miniature(string name, bool selected, Action choose)
    {
        bool light = name == "日间";
        var example = new Grid { Height = 67, Margin = new Thickness(4) };
        var band = new Border { Width = 23, HorizontalAlignment = HorizontalAlignment.Left, Background = ColorOf(light ? "E6DEDA" : "1C1C2B"), CornerRadius = new CornerRadius(5, 0, 0, 5) };
        example.Children.Add(band);
        var sample = new Border { Background = ColorOf(light ? "FAF8F6" : "161622"), CornerRadius = new CornerRadius(0, 5, 5, 0), Margin = new Thickness(23, 0, 0, 0) };
        example.Children.Add(sample);
        var image = new ImageBrush(Asset(light ? "day" : "night")) { Stretch = Stretch.Uniform, AlignmentX = AlignmentX.Right };
        var preview = Box(new Border { Background = image, CornerRadius = new CornerRadius(4) }, ColorOf(light ? "FFF0DB" : "302440"), 0, 4);
        preview.Margin = new Thickness(30, 7, 7, 28); example.Children.Add(preview);
        var bar = ColorOf(light ? "8AA2B8" : "7188A3");
        for (int j = 0; j < 2; j++) example.Children.Add(new Border
        {
            Height = 3,
            VerticalAlignment = VerticalAlignment.Top,
            Background = bar,
            Opacity = .58,
            CornerRadius = new CornerRadius(2),
            Margin = new Thickness(31, 46 + j * 8, 12 + j * 28, 0)
        });
        if (name == "跟随系统")
        {
            example.Children.Add(new Border { Background = ColorOf("F1EAE5"), Width = 61, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(5, 0, 0, 5) });
            var split = I(IconName.Monitor, ColorOf("58445D"), 24); split.HorizontalAlignment = HorizontalAlignment.Left; example.Children.Add(M(split, 18));
        }
        var b = B("", choose, "", tip: name);
        b.Height = 111; b.Padding = new Thickness(3); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.Background = selected ? selection : soft; b.BorderBrush = Clear;
        b.Content = Col(example, M(Row(I(selected ? IconName.Tick : name == "跟随系统" ? IconName.Monitor : light ? IconName.Sun : IconName.Moon,
            selected ? selectInk : muted, 15), M(T(name, 14, selected ? selectInk : fg, selected), 7)), 8, 2, 0, 4));
        return b;
    }

    void Settings()
    {
        var theme = prefs.Theme;
        bool save = false, blessed = prefs.Blessings;
        string library = prefs.Library;
        Dialog("外观与设置", (w, p) =>
        {
            p.Children.Add(Label("主题"));
            var themes = new UniformGrid { Rows = 1, Columns = 3, Margin = new Thickness(0, 0, -6, 17) };
            static void KeepFocus(Panel owner, int index)
            {
                if (index < 0 || index >= owner.Children.Count) return;
                var control = owner.Children[index];
                control.Dispatcher.InvokeAsync(() => { if (control.IsVisible) control.Focus(); },
                    System.Windows.Threading.DispatcherPriority.Loaded);
            }
            void Themes()
            {
                int current = themes.Children.Cast<UIElement>().TakeWhile(x => !x.IsKeyboardFocused).Count();
                bool restore = keyboardNavigation && themes.IsKeyboardFocusWithin;
                themes.Children.Clear();
                foreach (var value in new[] { "跟随系统", "日间", "夜间" })
                    themes.Children.Add(Miniature(value, theme == value, () => { if (theme == value) return; theme = value; Themes(); }));
                if (restore) KeepFocus(themes, current);
            }
            Themes(); p.Children.Add(themes);
            var extras = new CheckBox { IsChecked = blessed, Content = "启用战锤 40K 彩蛋", Foreground = fg, FontSize = 14 };
            p.Children.Add(extras); p.Children.Add(M(Rule(), 0, 20, 0, 14));
            p.Children.Add(Label("Steam 游戏库"));
            var folderValue = T("", 14, fg); var reset = B("自动识别", () => { library = ""; folderValue.Text = "自动查找群星的安装位置"; }, "link");
            void SetFolder() { folderValue.Text = Val(library, "自动查找群星的安装位置"); folderValue.ToolTip = folderValue.Text; }
            SetFolder();
            var path = Block(Sides(M(folderValue, 7, 0, 6), Row(reset, B("选择目录", () =>
            {
                var dir = new OpenFolderDialog { Title = "选择包含 steamapps 的目录" };
                if (dir.ShowDialog(this) == true) { library = dir.FolderName; SetFolder(); }
            }, "", IconName.Folder))), 7);
            path.IsEnabled = !busy; p.Children.Add(path);
            p.Children.Add(M(Rule(), 0, 20, 0, 14));
            if (readOnly) p.Children.Add(Para("当前数据目录不可写，设置仅对本次运行生效。", amber));
            p.Children.Add(M(Row(B("保存设置", () =>
            {
                save = true; blessed = extras.IsChecked == true; w.Close();
            }, "primary", IconName.Tick), B("取消", w.Close, "plain")), 0, 8));
        }, 602);
        if (!save) return;
        var rescan = library != prefs.Library;
        prefs.Library = library; prefs.Blessings = blessed;
        SetMode(theme);
        if (!readOnly) Tell("设置已保存");
        if (rescan) _ = Refresh();
    }
}
