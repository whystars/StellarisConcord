// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace Concord;

public partial class Main
{
    async Task CheckForUpdatesLaterAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(5));
        if (IsVisible) await CheckForUpdatesAsync(false);
    }

    async Task CheckForUpdatesAsync(bool manual)
    {
        try
        {
            var choice = Enum.TryParse<UpdateSourceChoice>(prefs.UpdateSource, out var source)
                ? source : UpdateSourceChoice.Automatic;
            if (manual) Tell("正在验证更新来源…");
            var offer = await new ReleaseUpdates().CheckAsync(choice, prefs.MirrorUrl, !portable);
            if (!UpdateManifest.IsNewer(offer.Release.Version, ProductVersion))
            {
                if (manual) Dialog("检查更新", (w, p) =>
                {
                    p.Children.Add(T("已是最新版本", 18, fg, true));
                    p.Children.Add(Para($"当前版本 v{ProductVersion}。{offer.RouteSummary}。"));
                    p.Children.Add(B("关闭", w.Close, "primary"));
                }, 430);
                return;
            }
            Dialog("发现同调院更新", (w, p) =>
            {
                p.Children.Add(T($"v{offer.Release.Version}", 20, accent, true));
                p.Children.Add(Para(offer.Release.Notes));
                p.Children.Add(Para($"来源　{offer.SourceName}　·　{offer.RouteSummary}　·　ECDSA 签名有效", muted));
                var asset = portable ? offer.Release.Portable : offer.Release.Installer;
                p.Children.Add(Para($"下载　{asset.Size / 1024d / 1024d:N1} MiB　·　SHA-256 校验后才会应用", muted));
                var controls = Row(
                    B("下载并更新", async () => { w.Close(); await DownloadAndApplyAsync(offer); }, "primary", IconName.Download),
                    B("稍后", w.Close));
                controls.Margin = new Thickness(0, 12, 0, 0);
                p.Children.Add(controls);
            }, 550);
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            if (manual) Dialog("检查更新失败", (w, p) =>
            {
                p.Children.Add(Para(e.Message, amber));
                p.Children.Add(B("关闭", w.Close, "primary"));
            }, 470);
            else Tell("自动检查更新失败 · 打开设置并点「检查更新」查看线路诊断");
        }
    }

    async Task DownloadAndApplyAsync(UpdateOffer offer)
    {
        try
        {
            var asset = portable ? offer.Release.Portable : offer.Release.Installer;
            var updates = Path.Combine(folder, "Updates");
            Directory.CreateDirectory(updates);
            var stage = Path.Combine(updates, asset.Name);
            Tell("正在下载并校验更新…");
            await new ReleaseUpdates().DownloadVerifiedAsync(offer, asset, stage);
            if (portable)
            {
                string launcher = Environment.GetEnvironmentVariable("CONCORD_LAUNCHER_PATH") ?? "";
                if (string.IsNullOrWhiteSpace(launcher) || !File.Exists(launcher)) throw new InvalidOperationException("找不到便携版启动程序，无法安全替换。");
                if (!uint.TryParse(Environment.GetEnvironmentVariable("CONCORD_LAUNCHER_PID"), out var processId))
                    throw new InvalidOperationException("无法等待便携版启动程序安全退出。");
                var start = new ProcessStartInfo(stage, $"--apply-update \"{launcher}\" {processId}")
                { UseShellExecute = true, WorkingDirectory = updates };
                _ = Process.Start(start) ?? throw new IOException("无法启动更新替换程序。");
            }
            else
            {
                _ = Process.Start(new ProcessStartInfo(stage) { UseShellExecute = true, WorkingDirectory = updates })
                    ?? throw new IOException("无法启动安装程序。");
            }
            Application.Current.Shutdown();
        }
        catch (Exception e)
        {
            Dialog("更新未应用", (w, p) =>
            {
                p.Children.Add(Para(e.Message, amber));
                p.Children.Add(Para("当前程序保持不变。可检查网络和文件夹权限后重新检查更新。", muted));
                p.Children.Add(B("关闭", w.Close, "primary"));
            }, 480);
        }
    }
}
