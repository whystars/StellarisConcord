// SPDX-License-Identifier: GPL-3.0-only
#if SMT_SMOKE
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SMT;
public partial class Main
{
    static Snapshot LargeSample(int size)
    {
        var template = Examples()[0];
        return template with { Mods = Enumerable.Range(0,size).Select(i =>
            template.Mods[i % template.Mods.Length] with
            {
                Id = (2100000000+i).ToString(CultureInfo.InvariantCulture),
                Name = $"{template.Mods[i % template.Mods.Length].Name} · {i+1:D4}"
            }).ToArray() };
    }
    void ArrangeSample()
    {
        root.Measure(new Size(Width,Height));
        root.Arrange(new Rect(0,0,Width,Height));
        root.UpdateLayout();
    }
    async Task Benchmark(string mode)
    {
        var log = new List<string>();
        void Log(string line)
        {
            log.Add(line);
            File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, "timing.txt"),log);
        }
        Width=1250;Height=795;
        DemoEnvironment();
        var sample = LargeSample(100);
        void ShowSample(Snapshot data)
        {
            local=local! with {Data=data}; measured=data;
            Draw(true); ArrangeSample();
        }
        ShowSample(sample);
        var image = new RenderTargetBitmap(1250,795,96,96,PixelFormats.Pbgra32);
        image.Render(root);
        var testBox = Children(content).OfType<CheckBox>().First();
        testBox.IsChecked=true;testBox.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if (!chosen.Contains(sample.Mods[0].Id)) throw new Exception("startup toggle failed");
        if (long.TryParse(Environment.GetEnvironmentVariable("SMT_START_TICKS"),out var ticks))
            Log($"start_ms={Stopwatch.GetElapsedTime(ticks).TotalMilliseconds:F1}");
        if (mode=="startup") return;
        chosen.Clear();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var big=LargeSample(1000);
        var watch=Stopwatch.StartNew();
        long before=GC.GetAllocatedBytesForCurrentThread();
        ShowSample(big);
        var elapsed=watch.Elapsed.TotalMilliseconds;
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        int rows=Children(content).OfType<CheckBox>().Count();
        Log($"local1000 layout_ms={elapsed:F1} allocated_mib={allocated/1048576d:F1} realized={rows}");
        watch.Restart();
        searchField!.Text = "Archive"; ArrangeSample();
        double filter=watch.Elapsed.TotalMilliseconds;
        watch.Restart();
        searchField.Text = ""; ArrangeSample();
        Log($"search_ms={filter:F1} clear_ms={watch.Elapsed.TotalMilliseconds:F1}");
        var times=new List<double>();
        for(int i=0;i<50;i++)
        {
            watch.Restart();
            body.ScrollToVerticalOffset(i*147);
            ArrangeSample();
            await Dispatcher.Yield(DispatcherPriority.Background);
            ArrangeSample();
            times.Add(watch.Elapsed.TotalMilliseconds);
        }
        if(body.VerticalOffset<6000)throw new Exception("scroll did not advance");
        times.Sort();
        Log($"scroll50 median_ms={times[25]:F1} p95_ms={times[47]:F1} max_ms={times[^1]:F1}");
        roster.Add(big);roster.Add(big with {Player="B"});
        view=2;
        watch.Restart();
        Switch(true); ArrangeSample();
        Log($"party1000 layout_ms={watch.Elapsed.TotalMilliseconds:F1}");
        if (rows > 50 || rows < 1) throw new Exception("List virtualization failed");
        var ten = Enumerable.Range(0,10).Select(i => sample with { Player = "玩家"+i }).ToArray();
        watch.Restart();
        var result = Comparison.Run(ten);
        Log($"party10x100 comparison_ms={watch.Elapsed.TotalMilliseconds:F1}");
        if (result.Count != 0) throw new Exception("Identical reports differ");
        Log("PASS desktop benchmark");
    }
}
#endif
