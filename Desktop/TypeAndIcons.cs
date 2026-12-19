// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace Concord;

public partial class Main
{
    // Resolve the OTF from the WPF assembly, including after single-file publishing.
    private static readonly Uri FontBase = new("pack://application:,,,/StellarisConcord;component/");
    private const string EmbeddedChinese = "./Fonts/#Noto Sans SC";
    private const string Fallback = EmbeddedChinese + ", Microsoft YaHei UI, Microsoft YaHei, DengXian, Segoe UI Symbol, Global User Interface";
    private static readonly FontFamily InterfaceFont = new(FontBase, "Segoe UI, " + Fallback);
    private static readonly FontFamily NumericFont = new(FontBase, "Consolas, Courier New, " + Fallback);

    // Use geometry for controls. Private-use code points are not portable font glyphs.
    private enum IconName
    {
        None, Monitor, Players, History, Sun, Moon, Settings, Minimize, Maximize, Restore,
        Close, Paste, Upload, Plus, Edit, Copy, Download, Refresh, Scan, Globe, External
    }
    private static FrameworkElement Symbol(IconName icon, Brush stroke)
    {
        string path = icon switch
        {
            IconName.Monitor => "M2,4 H22 V17 H2 Z M8,21 H16 M12,17 V21",
            IconName.Players => "M5 8 A4 4 0 1 0 13 8 A4 4 0 1 0 5 8 M2 20 Q2 14 9 14 Q16 14 16 20 M16 4 Q23 8 16 12 M18 14 Q22 15 22 20",
            IconName.History => "M3 10 A9 9 0 1 1 5.4 18 M3 4 V10 H9 M12 7 V12 L16 14",
            IconName.Sun => "M7 12 A5 5 0 1 1 17 12 A5 5 0 1 1 7 12 M12 1 V3 M12 21 V23 M1 12 H3 M21 12 H23 M4 4 L5.5 5.5 M18.5 18.5 L20 20 M4 20 L5.5 18.5 M18.5 5.5 L20 4",
            IconName.Moon => "M21 14 A9.3 9.3 0 1 1 10 3 A7.7 7.7 0 0 0 21 14 Z",
            IconName.Settings => "M10 2 H14 L15 5 L17 6 L20 5 L22 9 L20 11 V13 L22 15 L20 19 L17 18 L15 19 L14 22 H10 L9 19 L7 18 L4 19 L2 15 L4 13 V11 L2 9 L4 5 L7 6 L9 5 Z M8.5 12 A3.5 3.5 0 1 1 15.5 12 A3.5 3.5 0 1 1 8.5 12",
            IconName.Minimize => "M4 12 H20",
            IconName.Maximize => "M4 4 H20 V20 H4 Z",
            IconName.Restore => "M4 8 H16 V20 H4 Z M8 8 V4 H20 V16 H16",
            IconName.Close => "M5 5 L19 19 M5 19 L19 5",
            IconName.Paste => "M8 5 H4 V22 H20 V5 H16 M8 2 H16 V7 H8 Z M8 12 H16 M8 16 H13",
            IconName.Upload => "M12 16 V3 M6 9 L12 3 L18 9 M3 15 V21 H21 V15",
            IconName.Plus => "M12 3 V21 M3 12 H21",
            IconName.Edit => "M4 16 L17 3 L21 7 L8 20 L3 21 Z M14 6 L18 10",
            IconName.Copy => "M8 8 H21 V21 H8 Z M15 5 V3 H3 V15 H5",
            IconName.Download => "M12 3 V16 M6 10 L12 16 L18 10 M3 15 V21 H21 V15",
            IconName.Refresh => "M3 10 A9 9 0 0 1 19 6 L21 9 M21 3 V9 H15 M21 14 A9 9 0 0 1 5 18 L3 15 M3 21 V15 H9",
            IconName.Scan => "M3 9 V3 H9 M15 3 H21 V9 M21 15 V21 H15 M9 21 H3 V15 M4 12 H20",
            IconName.Globe => "M2 12 A10 10 0 1 1 22 12 A10 10 0 1 1 2 12 M2 12 H22 M12 2 Q4 12 12 22 Q20 12 12 2",
            IconName.External => "M14 3 H21 V10 M21 3 L10 14 M10 5 H3 V21 H19 V14",
            _ => throw new ArgumentOutOfRangeException(nameof(icon))
        };
        var line = new Path
        {
            Data = Geometry.Parse(path),
            Stroke = stroke,
            StrokeThickness = 1.85,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(line);
        return new Viewbox { Child = canvas, Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Center };
    }
}
