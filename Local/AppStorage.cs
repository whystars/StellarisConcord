// SPDX-License-Identifier: GPL-3.0-only
namespace SMT;

public static class AppStorage
{
    // The native portable launcher expands the managed app below Data/SMT/App/<version>.
    // Standalone dotnet publish output has no launcher. Its own directory is the base.
    public static (bool Portable, string Folder) Resolve(string appDirectory, string localAppData, string? portableData)
    {
        if (File.Exists(Path.Combine(appDirectory, "installed.mode")))
        {
            if (!Path.IsPathFullyQualified(localAppData))
                throw new IOException("无法定位当前用户的本地数据目录。");
            return (false, Path.Combine(localAppData, "SMT"));
        }
        if (!string.IsNullOrWhiteSpace(portableData) && Path.IsPathFullyQualified(portableData))
        {
            var root = new DirectoryInfo(portableData);
            var app = new DirectoryInfo(appDirectory);
            if (root.Name == "SMT" && root.Parent?.Name == "Data" &&
                app.Parent?.Name == "App" &&
                string.Equals(app.Parent.Parent?.FullName, root.FullName, StringComparison.OrdinalIgnoreCase))
                return (true, root.FullName);
        }
        return (true, Path.Combine(appDirectory, "Data", "SMT"));
    }
}
