// SPDX-License-Identifier: GPL-3.0-only
#if SMT_SMOKE
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace SMT;
public partial class Main
{
    internal static readonly MissingFeed SmokeFeed = new();
    internal sealed class MissingFeed : HttpMessageHandler
    {
        public int Requests { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        }
    }

    async Task CheckUpdateSchedule()
    {
        using var stop = new CancellationTokenSource();
        int tick = 0;
        await AutoCheckAsync((delay, token) =>
        {
            if (delay != (tick == 0 ? TimeSpan.FromSeconds(8) : TimeSpan.FromHours(6)))
                throw new Exception("Unexpected update interval");
            if (SmokeFeed.Requests != (tick switch { 0 => 0, 1 or 2 => 3, _ => 6 }))
                throw new Exception("Unexpected automatic request count");
            prefs.AutoUpdate = tick != 1;
            if (tick == 3) stop.Cancel();
            tick++;
            return Task.CompletedTask;
        }, stop.Token);
        if (updateCheck?.Results.Length != 3 || Available != null) throw new Exception("Missing feed status");
        captureInspector = _ =>
        {
            var controls = Children(root.Children[root.Children.Count - 1]).OfType<Button>().ToArray();
            controls.Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "GitHub")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        ShowUpdates();
        captureInspector = null;
        if (UpdateMode != UpdateSourceChoice.GitHub || updateCheck?.Results.Length != 1 || SmokeFeed.Requests != 7)
            throw new Exception("Manual update route");
        prefs.UpdateSource = "Automatic";
        updateCheck = null;
        updateTime = "";
    }

    // Public screenshots must never read a player's actual playset or Steam profile.
    void DemoEnvironment()
    {
        prefs = new Prefs { Player = "星野", Theme = "夜间" };
        var snapshot=Examples()[0] with {Source="启动器与游戏清单一致"};
        local = new Scan(snapshot, [], "", "");
        message = "模拟数据    ·    启动器与游戏清单一致";
        environment=new EnvironmentFingerprint(2364,0,1028,0,EnvironmentToken.KeyFor(snapshot)!,15,1);
        measured=snapshot;
        local=local with {Data=measured};seconds=0.64;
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

    internal async Task Smoke()
    {
        try {await Verify(); Application.Current.Shutdown(0);}
        catch(Exception e) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"failure.txt"),e.ToString());Application.Current.Shutdown(2);}
    }
    async Task Verify()
    {
        if (Environment.GetEnvironmentVariable("SMT_BENCHMARK") is "startup" or "list")
        {
            await Benchmark(Environment.GetEnvironmentVariable("SMT_BENCHMARK")!);
            return;
        }
        if (WindowStyle != WindowStyle.SingleBorderWindow || ResizeMode != ResizeMode.CanResize)
            throw new Exception("Native Windows frame is required");
        var stdout=new List<string>();
        void Shot(string name, double scale=1)
        {
            root.Measure(new Size(Width,Height));
            root.Arrange(new Rect(0,0,Width,Height));
            root.UpdateLayout();
            var img=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*scale),(int)Math.Ceiling(root.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            img.Render(root);
            var labels = Children(root).OfType<TextBlock>().Where(t=>t.ActualWidth>0).ToArray();
            var glyphs = labels.SelectMany(t=>Glyphs(VisualTreeHelper.GetDrawing(t))).ToList();
            int embedded = glyphs.Count(r=>r.GlyphTypeface.FontUri.ToString().EndsWith("NotoSansSC-Regular.otf",StringComparison.OrdinalIgnoreCase));
            if (embedded==0)
                throw new Exception("Embedded font not used: "+string.Join(", ",glyphs.Select(r=>r.GlyphTypeface.FontUri.ToString()).Distinct()));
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
        var temp = Directory.CreateDirectory(Path.Combine(folder, "settings-" + Guid.NewGuid()));
        try
        {
            var nameFile=Path.Combine(temp.FullName,"settings.txt");
            const string original="\uFEFFname=\"Noob\"\r\nlanguage=\"l_simp_chinese\"\r\n";
            File.WriteAllText(nameFile,original);
            var name=new NameSetting(nameFile);
            var store=Path.Combine(temp.FullName,"backups");
            name.Save("星野",store);
            var backup=new NameSetting(Directory.GetFiles(store).Single());
            if(backup.Name!="Noob")throw new Exception("bad backup");
            new NameSetting(nameFile).Save(backup.Name,store);
            if(!File.ReadAllBytes(nameFile).SequenceEqual(System.Text.Encoding.UTF8.GetBytes(original)))throw new Exception("bad round trip");
            File.AppendAllText(nameFile,"x=1");
            try{ name.Save("甲",store);throw new Exception("stale file accepted"); }catch(IOException){}
            stdout.Add("PASS nickname backup, restore, stale settings");
        }
        finally{temp.Delete(true);}
        DemoEnvironment();
        Width=1250;Height=795;
        Draw(true);ArrangeSample();UpdateListFade();Shot("local");
        await TestMotion(Shot,stdout);
        foreach (bool lightTaskbar in new[] { true, false })
        {
            SetWindowMark(lightTaskbar);
            var (top, bottom) = lightTaskbar ? (72, 50) : (82, 62);
            if (Icon is not BitmapFrame frame || frame.Decoder?.Frames.Count!=20 ||
                !frame.Decoder.Frames.Any(f=>f.PixelWidth==20) || !frame.Decoder.Frames.Any(f=>f.PixelWidth==256))
                throw new Exception("The multi-size icon resource is missing.");
            foreach (var source in frame.Decoder.Frames)
            {
                var icon = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
                var pixels = new byte[icon.PixelWidth * icon.PixelHeight * 4];
                icon.CopyPixels(pixels, icon.PixelWidth * 4, 0);
                int edges = 0, highlights = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    var alpha = pixels[i+3];
                    bool Matches(Color color) =>
                        Math.Abs(pixels[i] - color.B * alpha / 255d) <= 1 &&
                        Math.Abs(pixels[i+1] - color.G * alpha / 255d) <= 1 &&
                        Math.Abs(pixels[i+2] - color.R * alpha / 255d) <= 1;
                    if (alpha is > 0 and < 255)
                    {
                        edges++;
                        int row = i / 4 / icon.PixelWidth;
                        byte gray = (byte)Math.Round(top + (bottom - top) * row / (icon.PixelHeight - 1d));
                        var tile = Color.FromRgb(gray, gray, (byte)(gray + 6));
                        if (!Matches(tile)) throw new Exception($"Fringe on icon corner at {icon.PixelWidth}px");
                    }
                    if (alpha == 255 && Matches(Colors.White)) highlights++;
                }
                if (edges == 0 || highlights == 0 || pixels[3] != 0 || pixels[icon.PixelWidth / 2 * 4 + 3] != 255)
                    throw new Exception($"Missing star, tile or corner transparency at {icon.PixelWidth}px");
            }
        }
        SetWindowMark(TaskbarLight());
        stdout.Add("PASS window icon decoded all 20 frames (16 to 256px), white star and clean corners on both graphite tiles");
        async Task TestSelection(bool light)
        {
            var row=Children(content).OfType<CheckBox>().First();
            void Toggle(CheckBox cb,bool selected)
            {
                cb.IsChecked=selected;
                cb.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            }
            Toggle(row,true);
            var check=Children(content).OfType<CheckBox>().First();
            if(!ReferenceEquals(row,check)||chosen.Count!=1||allCheck!.IsChecked!=null)throw new Exception("Lost checkbox state");
            var hover=Children(shell).OfType<Button>().Single(b=>b.ToolTip?.ToString()=="多人对比");
            var secondary=Children(shell).OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="分享报告");
            var targets=new[]{hover,secondary};
            foreach(var b in targets)
            {
                if(!VisualStateManager.GoToState(b,"MouseOver",true))throw new Exception("Hover state missing");
            }
            await Task.Delay(180);
            Shot(light?"states-light":"states");
            foreach(var b in targets)
            {
                var wash=(Border)b.Template.FindName("Wash",b);
                if(wash.ActualWidth!=b.ActualWidth||wash.ActualHeight!=b.ActualHeight||wash.Opacity<.95||b.FocusVisualStyle==null)
                    throw new Exception($"Invalid hover/focus {wash.ActualWidth}/{b.ActualWidth}, {wash.ActualHeight}/{b.ActualHeight}, {wash.Opacity}");
                if(!VisualStateManager.GoToState(b,"Pressed",false))throw new Exception("Pressed state missing");
                VisualStateManager.GoToState(b,"Normal",false);
            }
            Toggle(allCheck!,true);
            if(chosen.Count!=12||allCheck!.IsChecked!=true)throw new Exception("Select all failed");
            Toggle(allCheck,false);
            if(chosen.Count!=0||allCheck.IsChecked!=false)throw new Exception("Clear selection failed");
            stdout.Add("PASS hover extent, press, selection, mixed, all, clear, no row rebuild: "+(light?"day":"night"));
        }
        await TestSelection(false);
        captureInspector=title=>Shot(title switch{
            "Mod 详情"=>"details","联机昵称"=>"nickname","核对环境指纹"=>"verify","外观与设置"=>"settings",_=>"info"});
        VerifyPrint(EnvironmentToken.Encode(local!.Data.Build,"4A3EB9602F88C316"+"63CE260A077982A8B4D01164810B229695ACDCE97A062132"));
        Details(local.Data.Mods[0]);
        Settings();
        GameName();
        captureInspector=title=>
        {
            if (title=="联机昵称") Click("恢复此昵称",1);
            else if(title=="恢复联机昵称") Click("确认恢复");
        };
        GameName();
        if(!message.Contains("阿澈") || prefs.Player!="星野") throw new Exception("nickname restore or alias");
        stdout.Add("PASS select older nickname, confirm restore and preserve report alias");
        captureInspector=null;
        string oldTheme=prefs.Theme;
        bool clicked=false;
        captureInspector=title=>{
            var controls=Children(root.Children[root.Children.Count-1]).OfType<Button>().ToArray();
            controls.Single(b=>b.ToolTip?.ToString()=="日间").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var save=controls.Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="保存设置");
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            clicked=true;
        };
        Settings();captureInspector=null;
        if(!clicked||!day||prefs.Theme!="日间"||root.Children.Count!=1)throw new Exception($"Settings test: clicked={clicked},day={day},theme={prefs.Theme},layers={root.Children.Count}");
        SetMode(oldTheme);stdout.Add("PASS theme controls, panel dismissal");
        await CheckUpdateSchedule();
        stdout.Add("PASS update schedule, opt-out, manual route, missing manifest");
        var preview = new VerifiedUpdate("0.2.0-beta.3","v0.2.0-beta.3","演示数据 · 此版本和线路状态仅用于预览更新流程。",
            new("SMT-Portable-x64.exe",11980288,""), new("SMT-Setup-x64.exe",11100672,""));
        var feeds = ReleaseUpdates.BuiltIns;
        updateTime = "12-19 21:08";
        updateCheck = new(new(preview, [],feeds[1].Name,""),
            [new(feeds[0], preview,RouteState.Verified,"v"+preview.Version,756),
            new(feeds[1],preview,RouteState.Verified,"v"+preview.Version,214),
            new(feeds[2],null,RouteState.Error,"连接超时",7000)],"");
        RefreshUpdateNav();
        captureInspector=_=>Shot("updates");ShowUpdates();captureInspector=null;
        prefs.Theme="日间";Theme();Draw();
        transfer = new(feeds[1].Name, 7350000, preview.Portable.Size, 1);
        download = new();
        captureInspector=_=>Shot("download-light");ShowUpdates();captureInspector=null;
        download.Dispose();download=null;transfer=null;
        updateCheck = null; updateTime = "";
        SetMode(oldTheme);
        if(!CanUse||EnvironmentToken.Compare(Token,measured!.Build,environment!.Key).Match!=true ||
            EnvironmentToken.Compare(Token,"1",environment.Key).Match!=null || EnvironmentToken.Compare("1234",measured.Build,environment.Key).Match!=null ||
            EnvironmentToken.Compare(Token,measured.Build,new string('A',64)).Match!=false) throw new Exception("fingerprint compare");
        prefs.Theme="日间";Theme();Draw();Shot("local-light");
        await TestSelection(true);
        captureInspector=title=>Shot("day-settings");Settings();captureInspector=null;
        searchField!.Text="Archive";Shot("search");
        searchField.Text="";
        if(Comparison.Run([aTest(),aTest() with{Player="alt",Mods=aTest().Mods.Select(m=>m with{Batch="1000",Updated=m.Updated-86400}).ToArray()}]).Any(x=>x.Actions.Length>0))
            throw new Exception("identical fingerprint received a batch-only repair");
        Snapshot aTest()=>local!.Data;
        query="";
        var a=local!.Data;
        var m=a.Mods[0];
        var older=Examples()[3].Mods[0];
        var other=a with {Player="林深",EnvironmentToken=EnvironmentToken.Encode(a.Build,"4A3EB9602F88C316"+"63CE260A077982A8B4D01164810B229695ACDCE97A062132"),Mods=[older,..a.Mods.Skip(2)]};
        var paths=new List<string>();
        var historyFixture=Directory.CreateDirectory(Path.Combine(folder, "history-" + Guid.NewGuid()));
        history=new History(historyFixture.FullName);
        history.Save((a with{Time=a.Time.AddDays(-2),Playset="舰队演习",Mods=a.Mods.Skip(1).ToArray()}).WithoutEnvironment());
        history.Save(other with{Time=a.Time.AddDays(-1), Player=a.Player});
        history.SetPinned(history.List().First().Id,true);
        history.Save(a);
        var database = Path.Combine(historyFixture.FullName, "history.db");
        var attributes = File.GetAttributes(database);
        var beforeReadOnly = message;
        try
        {
            File.SetAttributes(database, attributes | FileAttributes.ReadOnly);
            await Record("校验完成");
            if (!CanUse || local?.Data != a || !message.Contains("历史记录只读") || message.Contains("SQLite"))
                throw new Exception("Read-only history must keep the fingerprint and explain the failed save: " + message);
        }
        finally { File.SetAttributes(database, attributes); }
        await Record("校验完成");
        if (message != "校验完成") throw new Exception("History did not recover after write access was restored");
        Tell(beforeReadOnly);
        stdout.Add("PASS read-only history keeps fingerprint and retries saving after access returns");
        Button ActionButton(string name, int index=0) => Children(root.Children[^1]).OfType<Button>()
            .Where(x=>System.Windows.Automation.AutomationProperties.GetName(x)==name).ElementAt(index);
        void Click(string name, int index=0) => ActionButton(name,index).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        bool comparedLocal=false, comparedHistory=false;
        captureInspector=title=>
        {
            if (title=="校验历史")
            {
                Shot("example-history");
                Click("与本机对比");
                Click("选作对照",1);
                Click("对比两次",0);
            }
            else if(title=="历史变化")
            {
                var texts = Children(root.Children[^1]).OfType<TextBlock>().Select(t=>t.Text).ToArray();
                if(!texts.Any(t=>t.Contains("新增启用")) || !texts.Any(t=>t.Contains("安装批次变化")))
                    throw new Exception("Missing historical changes");
                if (!comparedLocal) { Shot("history-changes"); comparedLocal=true; }
                else comparedHistory=true;
            }
        };
        await ShowHistory();captureInspector=null;
        if (!comparedLocal || !comparedHistory) throw new Exception("History flow failed: "+message);
        stdout.Add("PASS latest success and two selected scans compared independently");
        Width=890;Height=560;Draw(true);
        captureInspector=_=>Shot("history-small"); await ShowHistory();
        captureInspector=_=>Shot("nickname-small"); GameName(); captureInspector=null;
        Width=1250;Height=795;Draw(true);
        history=null;historyFixture.Delete(true);
        Switch(true);Shot("empty");
        UseExample();Shot("demo");captureInspector=title=>Shot("player");PlayerSheet(roster.Items.Last());captureInspector=null;
        EndExample();
        Switch(false);
        foreach(var s in new[]{a,a with{Player="白夜"},a with{Player="阿澈"},other})
        {
            var path=Path.Combine(AppContext.BaseDirectory,s.Player+".smt");
            File.WriteAllText(path,Exchange.FileText(s));paths.Add(path);
        }
        await Import(paths.ToArray());
        if(issues.Count!=2||!Report().Contains("多数推测"))throw new Exception("Bad comparison");
        if (issues[0].Evidence.Length != 2 || !Report().Contains("18 个生效文件"))
            throw new Exception("Missing group evidence");
        Shot("comparison-light");
        prefs.Theme="夜间";Theme();Draw();Shot("comparison");
        foreach(var i in new[]{1,2}){view=i;Draw(true);Shot("view"+i);}
        if(EnvironmentToken.Summarize(roster.Items).Match!=false || EnvironmentToken.KeyFor(Exchange.Decode(Exchange.Encode(other)))==EnvironmentToken.KeyFor(a))throw new Exception("fingerprint exchange mismatch");
        if(EnvironmentToken.Summarize([a,other with{EnvironmentToken=null}]).Match!=null)throw new Exception("unmeasured snapshot treated as measured");
        var fixedPlayer=other with {Mods=a.Mods,EnvironmentToken=a.EnvironmentToken,Time=other.Time.AddSeconds(20)};
        if(roster.Add(fixedPlayer,true)!=Admission.Replaced)throw new Exception("Failed to replace");
        view=0;Draw(true);
        if(EnvironmentToken.Summarize(roster.Items).Match!=true || issues.Count!=0 || roster.Items.Count!=4 || !Summary().Contains("快查项目一致"))throw new Exception(Report());
        roster.Add(other with {Time=other.Time.AddSeconds(40)},true);
        Width=890;Height=560;view=0;Draw(true);Shot("small");
        Switch(false); Shot("small-local");
        captureInspector=_=>Shot("small-settings"); Settings();captureInspector=null;
        updateCheck = new(null,feeds.Select(r=>new RouteResult(r,null,RouteState.Missing,"未找到清单",680)).ToArray(),
            "所选线路未找到 SMT 发布清单。请稍后重试或切换线路。");
        updateTime="12-19 21:10";
        captureInspector=_=>Shot("updates-small");ShowUpdates();captureInspector=null;
        updateCheck=null;updateTime="";
        Shot("highdpi",1.5);
        Switch(true);
        roster.Clear();
        roster.Add(a);
        var sameBatch = other with { Mods = [m with { Effective = older.Effective }, .. a.Mods.Skip(1)] };
        roster.Add(sameBatch);
        selected = ""; Draw(true);
        if (issues.Count != 1 || issues[0].Reason != "生效内容不同" || issues[0].Actions.Length != 0 ||
            !SharedChecks(issues, a.Player).Any()) throw new Exception("Same-batch diagnosis missing");
        Shot("same-batch");
        roster.Clear();
        var longMod=m with {Name="远征舰队联合后勤与恒星基地管理系统 · 中文扩展兼容补丁 (Stellaris Logistics & Starbase Administration)", Version="2026.12-preview.17-zh-Hans"};
        var stress = a with {Player="长昵称测试舰队指挥官",Mods=[longMod],Playset="联合远征舰队 · 长名称测试"};
        roster.Add(stress);
        roster.Add(stress with{Player="另一位玩家",Mods=[older]});
        Draw(true); Shot("stress",1.25);
        roster.Clear();
        Width=1250;Height=795;
        Switch(false);
        await TestLists(Shot,stdout);
        prefs.Player="";local=null;
        if(Environment.GetEnvironmentVariable("SMT_READ_ONLY")=="1")
        {
            var live=await Task.Run(()=>Scanner.Read("Test"));
            local=live;await CalculateEnvironment(live,CancellationToken.None);
            if(!CanUse)throw new Exception(environmentNote);
            var shared = Exchange.Decode(Exchange.Encode(local!.Data));
            if (EnvironmentToken.KeyFor(shared) != environment!.Key) throw new Exception("live fingerprint exchange failed");
            stdout.Add($"Live: {live.Data.Mods.Length} mods, key {GroupKey(environment.Key)}, {seconds:F2}s");
            var isolated = Directory.CreateDirectory(Path.Combine(folder, "cancel-" + Guid.NewGuid()));
            try
            {
                history = new History(isolated.FullName);
                var refresh = Refresh();
                while (!refresh.IsCompleted && cancellation == null) await Task.Delay(5);
                cancellation?.Cancel();
                await refresh;
                if (CanUse || local != null || busy || cancellation != null || history.List().Count != 0)
                    throw new Exception("Cancelled scan published data");
                history = null;
                await Refresh();
                if (!CanUse || local!.Data.EnvironmentToken != shared.EnvironmentToken)
                    throw new Exception("Retry did not restore the same fingerprint");
                stdout.Add("PASS cancelled desktop refresh leaves no history, retry restores fingerprint");
            }
            finally
            {
                history = null;
                isolated.Delete(true);
            }
            Draw(true);
            root.Measure(new Size(Width,Height));
            root.Arrange(new Rect(0,0,Width,Height)); root.UpdateLayout();
        }
        stdout.Add("PASS 4 player import, recheck, theme and view changes, environment comparisons");
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"smoke.txt"),stdout);

    }
}
#endif
