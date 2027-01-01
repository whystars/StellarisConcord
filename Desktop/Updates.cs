// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;

namespace SMT;

public partial class Main
{
    readonly ReleaseUpdates updater;
    readonly CancellationTokenSource updateLifetime = new();
    CancellationTokenSource? download;
    UpdateCheck? updateCheck;
    Transfer? transfer;
    bool checkingUpdates, startingUpdate;
    string updateError = "", updateTime = "";
    bool restoredUpdate = Environment.GetEnvironmentVariable("SMT_UPDATE_ROLLBACK") == "1";
    Action? paintUpdates, paintTransfer;

    UpdateSourceChoice UpdateMode => Enum.TryParse<UpdateSourceChoice>(prefs.UpdateSource, out var source)
        && Enum.IsDefined(source) ? source : UpdateSourceChoice.Automatic;
    UpdateOffer? Available => updateCheck?.Offer is { } o && UpdateManifest.IsNewer(o.Release.Version, ProductVersion) ? o : null;
    UpdateAsset Package(UpdateOffer o) => portable ? o.Release.Portable : o.Release.Installer;

    void OnUpdateRendered(object? sender, EventArgs e)
    {
        ContentRendered -= OnUpdateRendered;
        if (UpdateHandoff.ConfirmReady())
            Tell($"SMT 已更新至 v{ProductVersion}");
    }

    async Task AutoCheckAsync(Func<TimeSpan, CancellationToken, Task> wait, CancellationToken token)
    {
        try
        {
            await wait(TimeSpan.FromSeconds(8), token);
            bool first = true;
            while (!token.IsCancellationRequested)
            {
                // Do not replace the contents of a panel the user is editing.
                if (prefs.AutoUpdate && paintUpdates == null && !restoredUpdate &&
                    (!first || updateCheck == null)) await CheckForUpdatesAsync();
                first = false;
                await wait(TimeSpan.FromHours(6), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    void PaintUpdateState()
    {
        if (updateLifetime.IsCancellationRequested) return;
        RefreshUpdateNav();
        paintUpdates?.Invoke();
    }

    async Task CheckForUpdatesAsync()
    {
        if (checkingUpdates || download != null) return;
        checkingUpdates = true;
        updateError = "";
        PaintUpdateState();
        try
        {
            updateCheck = await updater.ProbeAsync(UpdateMode, prefs.MirrorUrl, !portable, updateLifetime.Token);
            updateTime = DateTime.Now.ToString("MM-dd HH:mm");
            if (Available is { } offer && !busy && paintUpdates == null)
                Tell($"发现 SMT v{offer.Release.Version}，点击「软件更新」查看。");
        }
        catch (OperationCanceledException) when (updateLifetime.IsCancellationRequested) { }
        catch (Exception e) { updateCheck = null; updateError = e.Message; }
        finally { checkingUpdates = false; PaintUpdateState(); }
    }

    async Task DownloadAndApplyAsync(UpdateOffer offer)
    {
        if (download != null || checkingUpdates || Available != offer) return;
        if (busy || !uint.TryParse(Environment.GetEnvironmentVariable("SMT_LAUNCHER_PID"), out _))
        {
            updateError = busy ? "本机校验尚未结束，请完成后再更新。" : "请从便携版 EXE 或安装版快捷方式启动后再更新。";
            PaintUpdateState();
            return;
        }
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(updateLifetime.Token);
        var token = operation.Token;
        download = operation;
        updateError = "";
        PaintUpdateState();
        try
        {
            var asset = Package(offer);
            var updates = Directory.CreateDirectory(Path.Combine(folder, "Updates")).FullName;
            var stage = Path.Combine(updates, asset.Name);
            var progress = new Progress<Transfer>(value =>
            {
                if (operation != download || startingUpdate) return;
                transfer = value;
                paintTransfer?.Invoke();
            });
            await updater.DownloadVerifiedAsync(offer, asset, stage, token, progress);
            await UpdateHandoff.StartAsync(stage, asset.Size, asset.Sha256, () =>
            {
                startingUpdate = true;
                PaintUpdateState();
            }, token);
            startingUpdate = false;
            Close();
        }
        catch (OperationCanceledException) { updateError = "下载已取消，当前版本未更改。"; }
        catch (Exception e) { updateError = e.Message; }
        finally
        {
            download = null;
            transfer = null;
            startingUpdate = false;
            PaintUpdateState();
            if (paintUpdates == null && updateError.Length > 0 && !updateLifetime.IsCancellationRequested) Tell(updateError);
        }
    }
}
