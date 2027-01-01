// SPDX-License-Identifier: GPL-3.0-only
using System.Text;
using SMT;

static class ProfileChecks
{
    public static void Run(Action<bool, string> check)
    {
        var root = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "profile-" + Guid.NewGuid()));
        try
        {
            var file = Path.Combine(root.FullName, "settings.txt");
            var store = Path.Combine(root.FullName, "备份");
            void Write(string text) => File.WriteAllBytes(file, Encoding.UTF8.GetBytes(text));
            bool Exact(string text) => File.ReadAllBytes(file).SequenceEqual(Encoding.UTF8.GetBytes(text));
            bool Reject(Action action)
            {
                try { action(); return false; }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return true; }
            }
            const string original = "\uFEFF# name=\"注释\"\r\nvideo={\r\nname=\"{显示器#1}\"\r\n}\r\n  name = \"Noob\"  # }\r\nvolume=70\r\n";
            Write(original);
            var initial = new NameSetting(file);
            initial.Save("Noob", store);
            check(initial.Name == "Noob" && Exact(original) && !Directory.Exists(store), "root nickname only, no-op creates no backup");
            initial.Save("星野", store);
            check(Exact(original.Replace("Noob", "星野")) && File.ReadAllBytes(Directory.GetFiles(store).Single())
                .SequenceEqual(Encoding.UTF8.GetBytes(original)), "nickname preserves BOM, CRLF, nested names and byte-exact backup");
            check(Reject(() => initial.Save("过期", store)) && Directory.GetFiles(store).Length == 1, "refuse concurrent settings changes before backup");
            Write("name=\"星野\"\nvolume=30\n");
            new NameSetting(file).Save("阿澈", store);
            var backups = NameSetting.Backups(store);
            check(backups.Select(b => b.Name).SequenceEqual(["星野", "Noob"]), "nickname backups ordered by recorded time");
            new NameSetting(file).Save(backups.Last().Name!, store);
            check(Exact("name=\"Noob\"\nvolume=30\n") && NameSetting.Backups(store)[0].Name == "阿澈",
                "restore only the selected nickname and save a new undo point");
            File.WriteAllText(Path.Combine(store, "unrelated.txt"), "name=\"忽略\"");
            File.WriteAllText(Path.Combine(store, "20991231-123456-1234567.txt"), "not settings");
            check(NameSetting.Backups(store).Length == 4 && NameSetting.Backups(store)[0].Name == null &&
                NameSetting.Backups(store, 1, 1).Single().Name == "阿澈", "skip unrelated files and isolate unreadable backups");
            check(new[] { "", " ", "a\"b", "c\\d", "a\nb", new string('a', 49), "\uD800" }.All(n => Reject(() => NameSetting.Check(n))),
                "reject unsafe or malformed nicknames");
            foreach (var invalid in new[] { "name=\"one\"\n name=\"two\"", "name=Noob", "video={\nname=\"nested\"\n}", "name=\"N\"\n{", "user_name=\"guest\"" })
            {
                Write(invalid);
                check(Reject(() => new NameSetting(file).Save("拒绝", store)) && Exact(invalid), "reject ambiguous, missing or malformed name field");
            }
            File.WriteAllBytes(file, [0xff, 0xfe, 1, 0]);
            check(Reject(() => new NameSetting(file)), "unsupported settings encoding refused");
            Write("name=\"Noob\"\n");
            var current = new NameSetting(file);
            using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
                check(Reject(() => current.Save("锁定", store)), "settings open for writing are not overwritten");
            check(Reject(() => current.Save("失败", file)) && Exact("name=\"Noob\"\n") && !root.EnumerateFiles("*.tmp").Any(),
                "unavailable backup destination leaves configuration intact");
        }
        finally { root.Delete(true); }
    }
}
