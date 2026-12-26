// SPDX-License-Identifier: GPL-3.0-only
#if CONCORD_SMOKE
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Concord;
public partial class Main
{
    // Public screenshots must never read a player's actual playset or Steam profile.
    void DemoEnvironment()
    {
        prefs = new Prefs { Player = "星野", Theme = "日间" };
        string[] mods = ["星海之路 · 舰队指挥扩展", "边境哨站改良", "Orbital Archive", "环世界重建计划",
            "繁星之间 · 中文界面增强", "星云观测站", "Deep Space Signals", "行星地貌与气候", "恒星图谱", "星门远征"];
        var snapshot = new Snapshot("星野", "星海远征 · 联机示例", "12345678", mods.Select((name, i) =>
            new Mod((2000000000 + i).ToString(), name)
            {
                Version = i % 3 == 0 ? "4.6.2" : "1.0." + i,
                Updated = 1797292800 - i * 93450,
                Batch = (11234567890123346789UL + (ulong)i).ToString()
            }).ToArray())
        {
            Source = "演示数据", Time = DateTimeOffset.Parse("2026-12-19T20:32:00+08:00")
        };
        local = new Scan(snapshot, [], "", "");
        message = "示例环境    ·    所有名称、玩家和批次均为演示数据";
        Theme();
    }

    static IEnumerable<DependencyObject> Children(DependencyObject root)
    {
        yield return root;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Children(VisualTreeHelper.GetChild(root, i))) yield return child;
    }
    static IEnumerable<GlyphRun> Glyphs(Drawing? drawing)
    {
        if (drawing is GlyphRunDrawing { GlyphRun: not null } run) yield return run.GlyphRun;
        if (drawing is DrawingGroup group)
            foreach (var child in group.Children)
                foreach (var r in Glyphs(child)) yield return r;
    }

    async Task Smoke()
    {
        if (WindowStyle != WindowStyle.SingleBorderWindow || ResizeMode != ResizeMode.CanResize)
            throw new Exception("Native Windows frame is required");
        var stdout=new List<string>();
        void Shot(string name, double scale=1)
        {
            shell.UpdateLayout();
            var img=new RenderTargetBitmap((int)Math.Ceiling(shell.ActualWidth*scale),(int)Math.Ceiling(shell.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            img.Render(shell);
            var labels = Children(shell).OfType<TextBlock>().Where(t=>t.IsVisible && t.ActualWidth>0).ToArray();
            var glyphs = labels.SelectMany(t=>Glyphs(VisualTreeHelper.GetDrawing(t))).ToList();
            int embedded = glyphs.Count(r=>r.GlyphTypeface.FontUri.ToString().EndsWith("NotoSansSC-Regular.otf",StringComparison.OrdinalIgnoreCase));
            if (embedded==0)
                throw new Exception("Embedded font not used: "+string.Join(", ",glyphs.Select(r=>r.GlyphTypeface.FontUri.ToString()).Distinct()));
            if (Environment.GetEnvironmentVariable("CONCORD_FIXTURE")=="1")
            {
                foreach (var t in labels)
                {
                    if(Glyphs(VisualTreeHelper.GetDrawing(t)).Any(r=>r.GlyphIndices.Contains((ushort)0)))
                       throw new Exception("Missing glyph: "+t.Text);
                    if(t.TextWrapping==TextWrapping.Wrap && t.ActualHeight+1<t.DesiredSize.Height-t.Margin.Top-t.Margin.Bottom)
                       throw new Exception("Clipped row: "+t.Text);
                }
            }
            stdout.Add($"{name}  {img.PixelWidth}x{img.PixelHeight}  embedded font runs: {embedded}");
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
            using var file=File.Create(Path.Combine(AppContext.BaseDirectory,name+".png"));
            enc.Save(file);
        }
        if(local==null)throw new Exception(message);
        stdout.Add(message);
        if(local.Data.Mods.Length==0)throw new Exception("No mods");
        prefs.Theme="日间";Theme();Draw();await Task.Delay(200);Shot("local");
        var a=local.Data with {Player="星野"};
        var m=a.Mods[0];
        var newOne=m with {Batch="998879301187123018",Updated=m.Updated-86400};
        var others=a.Mods.Skip(1).ToArray();
        var other=a with {Player="林深",Mods=[newOne,..others.Skip(1)]};
        var paths=new List<string>();
        foreach(var s in new[]{a,a with{Player="白夜"},a with{Player="阿澈"},other})
        {
            var path=Path.Combine(AppContext.BaseDirectory,s.Player+".concord");
            File.WriteAllText(path,Exchange.FileText(s));paths.Add(path);
        }
        await Import(paths.ToArray());
        if(issues.Count!=2||!Report().Contains("多数推测"))throw new Exception("Bad comparison");
        prefs.Theme="夜间";Theme();Draw();await Task.Delay(250);Shot("comparison");
        foreach(var i in new[]{1,2}){view=i;Draw(true);await Task.Delay(75);Shot("view"+i);}
        var fixedPlayer=other with {Mods=a.Mods,Time=other.Time.AddSeconds(20)};
        if(roster.Add(fixedPlayer,true)!=Admission.Replaced)throw new Exception("Failed to replace");
        view=0;Draw(true);
        if(issues.Count!=0 || roster.Items.Count!=4 || !Summary().Contains("快查项目一致"))throw new Exception(Report());
        roster.Add(other with {Time=other.Time.AddSeconds(40)},true);
        Width=930;Height=625;view=0;Draw(true);await Task.Delay(170);Shot("small");
        if(Environment.GetEnvironmentVariable("CONCORD_FIXTURE")=="1")
        {
            Width=875; Height=580;
            roster.Clear();
            Tell("示例环境    ·    长文本与字体检查");
            var longMod=m with {Name="远征舰队联合后勤与恒星基地管理系统 · 中文扩展兼容补丁 (Stellaris Logistics & Starbase Administration)", Version="2026.12-preview.17-zh-Hans"};
            var stress = a with {Player="长昵称测试舰队指挥官",Mods=[longMod],Playset="联合远征舰队 · 长名称测试"};
            roster.Add(stress);
            roster.Add(stress with{Player="同调院成员",Mods=[newOne]});
            foreach(var mode in new[]{"日间","夜间"})
            {
                prefs.Theme=mode;Theme();Draw(true);await Task.Delay(140);
                foreach(double scale in new[]{1.0,1.25,1.5})Shot($"stress-{mode}-{scale*100:0}",scale);
            }
        }
        stdout.Add("PASS 4 player import, recheck, theme and view changes");
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"smoke.txt"),stdout);
        Application.Current.Shutdown();
    }
}
#endif
