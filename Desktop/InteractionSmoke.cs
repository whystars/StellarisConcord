// SPDX-License-Identifier: GPL-3.0-only
#if SMT_SMOKE
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SMT;
public partial class Main
{
    // Route input directly through the offscreen tree. No desktop key injection
    // or foreground window is required.
    sealed class InputSource : PresentationSource
    {
        public ModifierKeys Modifiers { get; init; }
        public override Visual RootVisual { get; set; } = null!;
        public override bool IsDisposed => false;
        protected override CompositionTarget GetCompositionTargetCore() => null!;
    }

    bool exerciseMotion;
    async Task TestMotion(Action<string,double> shot, List<string> log)
    {
        if (new Prefs().Theme != "跟随系统") throw new Exception("First-run theme should follow Windows");
        var input = new InputSource { RootVisual = root };
        var focus = new Control { Style = (Style)FindResource("KeyFocus"), IsHitTestVisible = false };
        root.Children.Add(focus);
        focus.ApplyTemplate();
        var ring = (Border)VisualTreeHelper.GetChild(focus,0);
        if (ring.Visibility == Visibility.Visible) throw new Exception("Pointer focus ring");
        root.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,input,0,Key.Tab) { RoutedEvent=Keyboard.PreviewKeyDownEvent });
        if (ring.Visibility != Visibility.Visible) throw new Exception("Missing Tab ring");
        root.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left) { RoutedEvent=Mouse.PreviewMouseDownEvent });
        if (ring.Visibility == Visibility.Visible) throw new Exception("Retained ring after background click");
        root.Children.Remove(focus);
        exerciseMotion=true;
        try
        {
            var planet = Children(fingerprintPlate!).OfType<Image>().Single(i=>i.RenderTransform is TransformGroup);
            var offset = (TranslateTransform)((TransformGroup)planet.RenderTransform).Children[1];
            var pos = new Point(476,52);
            previewOrbit!(pos,false);
            if (!offset.HasAnimatedProperties) throw new Exception("Missing planet motion");
            await Task.Delay(245);
            if (offset.X<4 || offset.Y>=0) throw new Exception("Planet tracking failed");
            shot("planet-hover",1);
            previewOrbit(null,false);
            await Task.Delay(405);
            if (Math.Abs(offset.X)+Math.Abs(offset.Y)>.01) throw new Exception("Planet reset failed");
            var plateHeight=fingerprintPlate!.ActualHeight;
            foldButton!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));ArrangeSample();
            if (!fingerprintPlate!.HasAnimatedProperties) throw new Exception("Missing fold animation");
            await Task.Delay(265);ArrangeSample();
            if(fingerprintPlate.ActualHeight>=plateHeight)throw new Exception("Plate didn't fold");
            foldButton!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            await Task.Delay(265);ArrangeSample();
            prefs.Theme="日间";RefreshTheme();ArrangeSample();
            if(themeCover==null || !day)throw new Exception("Missing theme transition");
            await Task.Delay(380);
            if(root.Children.Count!=1 || themeCover!=null)throw new Exception("Stale theme visual");
            bool entered=false;
            captureInspector=_=>entered=inspectors.Peek().Mask.HasAnimatedProperties;
            Settings();captureInspector=null;
            if(!entered || root.Children.Count!=2 || root.Children[1].IsHitTestVisible)
                throw new Exception("Drawer failed to animate or intercepts clicks during dismissal");
            await Task.Delay(240);
            if(root.Children.Count!=1 || !shell.IsHitTestVisible)throw new Exception("Drawer left a stale layer");
            prefs.Theme="夜间";Theme();Draw();ArrangeSample();
        }
        finally { exerciseMotion=false; }
        log.Add("PASS first-run theme, keyboard ring, pointer dismissal, orbit tracking, return, fold, theme and drawer transitions");
    }

    async Task TestLists(Action<string,double> shot, List<string> log)
    {
        var input = new InputSource { RootVisual = root };
        void Press(UIElement element,Key key,bool preview=false)
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice,input,0,key)
                { RoutedEvent=preview ? Keyboard.PreviewKeyDownEvent : Keyboard.KeyDownEvent };
            element.RaiseEvent(args);
            if (!args.Handled) throw new Exception("Unhandled keyboard action " + key);
        }
        async Task Layout()
        {
            ArrangeSample();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            ArrangeSample();
        }
        static void ClickButton(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        CatalogRow At(int index)
        {
            var box = content.ItemContainerGenerator.ContainerFromIndex(index) as Border;
            if (box?.Tag is not CatalogRow result || box.Child != result.View)
                throw new Exception($"Missing row {index} of {content.Items.Count}, offset {body.VerticalOffset}");
            return result;
        }
        void CheckVisible()
        {
            int count=0;
            foreach (var host in content.Realized)
            {
                if (host.Tag is not CatalogRow row) throw new Exception("Unexpected content in catalog");
                int i=content.ItemContainerGenerator.IndexFromContainer(host);
                var mod=local!.Data.Mods.Single(x=>x.Id==rows[i].Id);
                var cb=(CheckBox)row.Grid.Children[0];
                if (cb.IsChecked!=chosen.Contains(mod.Id) || ((TextBlock)row.Grid.Children[2]).Text!=mod.Name)
                    throw new Exception("Recycled checkbox or title drifted at "+i);
                count++;
            }
            if (count<1 || count>45) throw new Exception("Unexpected realized row count: "+count);
        }

        var sample=LargeSample(1000);
        prefs.Theme="跟随系统";Theme();
        if (day!=SystemLight()) throw new Exception("System theme mismatch");
        prefs.Theme="夜间";Theme();
        local=local! with {Data=sample};measured=sample;
        sortIndex=0;descending=false;query="";chosen.Clear();Draw(true);
        await Layout(); CheckVisible();
        if (listFade is not {Opacity: > .9} || listFade.IsHitTestVisible) throw new Exception("List should fade when scrollable");
        var modified = new InputSource { RootVisual = root, Modifiers = ModifierKeys.Control };
        At(0).Grid.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,modified,0,Key.Space)
            { RoutedEvent = Keyboard.KeyDownEvent });
        if (chosen.Count != 0) throw new Exception("Ctrl+Space toggled a row");
        Press(At(0).Grid,Key.Space);
        if (chosen.Count!=1 || !chosen.Contains(sample.Mods[0].Id)) throw new Exception("Space toggled wrong row");
        Press(At(0).Grid,Key.End);
        await Layout(); CheckVisible();
        var last=At(999);
        if(body.VerticalOffset < 47000) throw new Exception("End did not reach final page");
        if (listFade.Opacity>.01) throw new Exception("Last row obscured");
        shot("list-end",1);
        log.Add("PASS list fades only above the final scroll position");
        Press(last.Grid,Key.Space);
        bool detail=false;
        captureInspector=title =>
        {
            detail = title=="Mod 详情" && Children(root.Children[^1]).OfType<TextBlock>().Any(t=>t.Text==sample.Mods[999].Id);
        };
        Press(last.Grid,Key.Enter);captureInspector=null;
        if(!detail) throw new Exception("Recycled details did not open last mod");
        Press(last.Grid,Key.PageUp);await Layout();CheckVisible();
        Press(At(994).Grid,Key.PageDown);await Layout();CheckVisible();
        Press(At(999).Grid,Key.Home);await Layout();CheckVisible();
        if(body.VerticalOffset>1) throw new Exception("Home did not return to start");
        Press(At(0).Grid,Key.Down);Press(At(1).Grid,Key.Up);
        searchField!.Text="Archive"; await Layout();
        Press(searchField,Key.Down,true);
        if (content.Items.Count!=84 || resultCount?.Text!="84 / 1000") throw new Exception("Filter or count failed");
        allCheck!.IsChecked=true; ClickButton(allCheck); CheckVisible();
        if(chosen.Count!=85 || allCheck.IsChecked!=true) throw new Exception("Filtered select-all missed hidden items");
        allCheck.IsChecked=false; ClickButton(allCheck); CheckVisible();
        if(!chosen.SetEquals([sample.Mods[999].Id])) throw new Exception("Filtered clear lost unrelated selection");
        Press(searchField,Key.Escape,true); await Layout();
        if (query!="" || content.Items.Count!=1000 || allCheck.IsChecked!=null) throw new Exception("Clearing filter");
        Press(sortLabels[0]!,Key.Enter);await Layout();CheckVisible();
        if(rows.First().Id!=sample.Mods.Last().Id) throw new Exception("Order sort failed");
        ClickButton(foldButton!);await Layout();CheckVisible();
        if (!prefs.FoldFingerprint || body.ViewportHeight<440) throw new Exception("Folded view too short");
        shot("long-list",1);
        ClickButton(foldButton!); ClickButton(clearButton!); await Layout();CheckVisible();
        if(chosen.Count!=0 || prefs.FoldFingerprint) throw new Exception("Restore layout and deselect");
        sortIndex=0;descending=false;
        busy=true;Draw();Tell("正在核对生效文件  512 / 1,000");await Layout();
        if (busyDetail?.Text!=message || allCheck!.IsEnabled || deepButton!.IsEnabled ||
            ((CheckBox)At(0).Grid.Children[0]).IsEnabled) throw new Exception("Scan state");
        searchField!.Text = "Archive";await Layout();CheckVisible();
        if (content.Items.Count!=84) throw new Exception("Search during scan");
        busy=false;query="";Tell("模拟数据    ·    启动器与游戏清单一致");Draw(true);
        log.Add("PASS virtual selection, End/Home, Space, Enter details, filter, Esc, sort, fold, busy search");
        foreach (var light in new[]{false,true})
        {
            prefs.Theme=light?"日间":"夜间";Theme();
            Width=890;Height=560;
            foreach(var scale in new[]{1d,1.25,1.5})
            {
                Draw(true);await Layout();
                VisualTreeHelper.SetRootDpi(root,new DpiScale(scale,scale));
                await Layout();
                if(Math.Abs(VisualTreeHelper.GetDpi(At(0).Grid).DpiScaleX-scale)>.001)
                    throw new Exception($"Expected {scale}, root={VisualTreeHelper.GetDpi(root).DpiScaleX}, row={VisualTreeHelper.GetDpi(At(0).Grid).DpiScaleX}");
                CheckVisible();
                shot($"dpi-{(light?"light":"dark")}-{(int)(scale*100)}",scale);
            }
        }
        Width=800;Height=450;
        searchField!.Text="Archive";
        chosen.UnionWith(sample.Mods.Select(m=>m.Id));
        Draw(true);await Layout();
        VisualTreeHelper.SetRootDpi(root,new DpiScale(1.5,1.5));await Layout();
        shot("narrow-filter",1.5);
        query="";chosen.Clear();
        VisualTreeHelper.SetRootDpi(root,new DpiScale(1,1));
        Width=1250; Height=795;
        prefs.Theme="夜间";Theme();
        log.Add("PASS system theme and local rows at 100/125/150 percent DPI in both palettes");
        roster.Add(sample);roster.Add(sample with {Player="白夜"});
        view=2;selected="-";Switch(true);await Layout();
        if(content.Items.Count!=1000 || content.Realized.Count()>45) throw new Exception("Multiplayer list not virtualized");
        var final=content.Reveal(999)??throw new Exception("Last issue not realized");
        await Layout();
        var id=rows.Last().Id;
        Press((Grid)final.Tag,Key.Enter);
        await Layout();
        if (selected!=id || !Children(final).OfType<TextBlock>().Any(t=>t.Text=="白夜"))
            throw new Exception("Wrong multiplayer details");
        Press((Grid)final.Tag,Key.Space);await Layout();
        if (selected!="-" || Children(final).OfType<TextBlock>().Any(t=>t.Text=="白夜"))
            throw new Exception("Collapse issue failed");
        roster.Clear();
        var empty = sample.WithoutEnvironment() with { Mods=[],Player="缺少项" };
        roster.Add(sample);roster.Add(sample with {Player="白夜"});roster.Add(empty);
        view=1;Draw(true);await Layout();
        if (content.Items.Count < 1000 || content.Realized.Count()>55) throw new Exception("Player checklist eagerly materialized");
        content.Reveal(content.Items.Count-1);await Layout();
        if (!Children(content).OfType<TextBlock>().Any(t=>t.Text.Contains(sample.Mods.Last().Name)))
            throw new Exception("Checklist did not retain the last recommendation");
        roster.Clear();Switch(false);view=0;selected="";
        log.Add("PASS 1000 multiplayer entries, scroll to last, expand and collapse, player checklist");
    }
}
#endif
