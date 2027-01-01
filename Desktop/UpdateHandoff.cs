// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

namespace SMT;

internal static class UpdateHandoff
{
    public static bool ConfirmReady()
    {
        string? id = Environment.GetEnvironmentVariable("SMT_UPDATE_READY");
        Environment.SetEnvironmentVariable("SMT_UPDATE_READY", null);
        Environment.SetEnvironmentVariable("SMT_UPDATE_ROLLBACK", null);
        if (Guid.TryParseExact(id, "N", out _) &&
            EventWaitHandle.TryOpenExisting(@"Local\SMT.Ready." + id, out var ready))
        {
            using (ready) ready.Set();
            return true;
        }
        return false;
    }

    public static async Task StartAsync(string stage, long size, string sha256, Action onStarting, CancellationToken token)
    {
        // Keep the exact bytes read-only through the handoff to the verified package.
        await using var file = new FileStream(stage, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
        if (file.Length != size || Convert.ToHexStringLower(await SHA256.HashDataAsync(file, token)) != sha256)
            throw new InvalidDataException("下载文件已变化，请重新下载。");
        token.ThrowIfCancellationRequested();
        onStarting();
        var nonce = Guid.NewGuid().ToString("N");
        using var accepted = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\SMT.Accept." + nonce);
        using var process = Process.Start(new ProcessStartInfo(stage)
        {
            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(stage)!, ArgumentList = { "--smt-update", nonce }
        }) ?? throw new IOException("无法启动更新程序。");
        if (!await Task.Run(() =>
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < TimeSpan.FromSeconds(15) && !process.HasExited)
                if (accepted.WaitOne(100)) return true;
            return false;
        })) throw new IOException("更新程序未能接管，当前版本仍在运行。请重试。");
    }
}
