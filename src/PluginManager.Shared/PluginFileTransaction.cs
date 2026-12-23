using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Xml;
using System.Linq;

internal static class PluginFileTransaction
{
    internal static string Hash(string file)
    {
        if (!File.Exists(file))
            return "missing";
        using (var s = File.OpenRead(file))
        using (var h = SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "");
    }

    internal static string Resolve(string root, string path, bool coreMigration = false)
    {
        path = (path ?? "").Replace('\\', '/');
        if (path.Length == 0 || path.Split('/').Any(x => x == ".." || x == "." || x.Contains(":") || x.EndsWith(".") || x.EndsWith(" ")) || Path.IsPathRooted(path))
            throw new IOException("Invalid relative path: " + path);
        if (!(path.StartsWith("BepInEx/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("BigCityLegacy/", StringComparison.OrdinalIgnoreCase)))
            throw new IOException("Path outside plugin roots: " + path);
        if (path.Equals("BepInEx/patchers/BigCityLegacy.PluginManager.Preloader.dll", StringComparison.OrdinalIgnoreCase) || (!coreMigration && path.StartsWith("BepInEx/plugins/BigCityLegacy/", StringComparison.OrdinalIgnoreCase)) || path.StartsWith("BigCityLegacy/plugin-manager/", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Reserved manager path.");
        string result = Path.GetFullPath(Path.Combine(root, path));
        string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!result.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Path escaped root.");
        for (string s = result; s != null && s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase); s = Path.GetDirectoryName(s))
            if ((File.Exists(s) || Directory.Exists(s)) && (File.GetAttributes(s) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Symbolic links are not allowed: " + s);
        return result;
    }

    internal static void Apply(string root) => ApplyAt(root, Path.Combine(root, "BigCityLegacy/plugin-manager"));

    internal static void ApplyAt(string root, string state, bool coreMigration = false)
    {
        string plan = Path.Combine(state, "apply.xml"), backup = Path.Combine(state, "rollback");
        if (!File.Exists(plan))
        {
            if (!File.Exists(Path.Combine(backup, "prepared")))
                Cleanup(state);
            return;
        }
        var xml = new XmlDocument
        {
            XmlResolver = null
        };
        using (var r = XmlReader.Create(plan, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16000000 }))
            xml.Load(r);
        var files = xml.DocumentElement.ChildNodes.Cast<XmlElement>().ToArray();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<string>();
        foreach (var f in files)
        {
            string target = Resolve(root, f.GetAttribute("path"), coreMigration);
            if (!seen.Add(target))
                throw new IOException("Duplicate target.");
            string id = f.GetAttribute("id");
            if (!int.TryParse(id, out int n) || n < 0 || !ids.Add(id))
                throw new IOException("Invalid operation id.");
        }

        Action rollback = () =>
        {
            foreach (var f in files)
            {
                string target = Resolve(root, f.GetAttribute("path"), coreMigration), saved = Path.Combine(backup, f.GetAttribute("id"));
                if (f.GetAttribute("old") == "missing")
                {
                    if (File.Exists(target))
                        File.Delete(target);
                }
                else
                {
                    if (!File.Exists(saved) || Hash(saved) != f.GetAttribute("old"))
                        throw new IOException("Invalid rollback data.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(saved, target, true);
                }
            }
        };
        string prepared = Path.Combine(backup, "prepared"), complete = Path.Combine(backup, "complete");
        if (File.Exists(complete))
        {
            Finish(state, plan);
            return;
        }

        if (File.Exists(prepared))
        {
            rollback();
            File.Delete(prepared);
        }

        foreach (var f in files)
        {
            string target = Resolve(root, f.GetAttribute("path"), coreMigration);
            if (Hash(target) != f.GetAttribute("old"))
                throw new IOException("File changed since queue preparation: " + target);
            if (File.Exists(target))
            {
                if ((File.GetAttributes(target) & FileAttributes.ReadOnly) != 0) throw new IOException("Read-only target: " + target);
                using (File.Open(target, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) { }
            }
            string source = f.GetAttribute("source");
            if (source != "")
            {
                source = Path.GetFullPath(Path.Combine(state, "staging", source));
                string prefix = Path.GetFullPath(Path.Combine(state, "staging")) + Path.DirectorySeparatorChar;
                if (!source.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || Hash(source) != f.GetAttribute("sha"))
                    throw new IOException("Invalid staged file.");
            }
        }

        Directory.CreateDirectory(backup);
        foreach (var f in files)
        {
            string target = Resolve(root, f.GetAttribute("path"), coreMigration);
            if (File.Exists(target))
                File.Copy(target, Path.Combine(backup, f.GetAttribute("id")), true);
        }

        File.WriteAllText(prepared, "ready");
        try
        {
            foreach (var f in files)
            {
                string target = Resolve(root, f.GetAttribute("path"), coreMigration);
                if (f.GetAttribute("source") == "")
                {
                    if (File.Exists(target))
                        File.Delete(target);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(Path.Combine(state, "staging", f.GetAttribute("source")), target, true);
                }
            }

            string commit = complete + ".tmp";
            using (var stream = new FileStream(commit, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] marker = System.Text.Encoding.ASCII.GetBytes("ok");
                stream.Write(marker, 0, marker.Length);
                stream.Flush(true);
            }
            File.Move(commit, complete);
        }
        catch
        {
            rollback();
            File.Delete(prepared);
            throw;
        }
        Finish(state, plan);
    }

    internal static void WritePlan(string root, string state, Dictionary<string, string> changes, bool coreMigration = false)
    {
        string staging = Path.Combine(state, "staging") + Path.DirectorySeparatorChar;
        var xml = new XmlDocument();
        var operations = xml.CreateElement("operations");
        xml.AppendChild(operations);
        int id = 0;
        foreach (var change in changes)
        {
            var file = xml.CreateElement("file");
            file.SetAttribute("id", (id++).ToString());
            file.SetAttribute("path", change.Key);
            file.SetAttribute("old", Hash(Resolve(root, change.Key, coreMigration)));
            file.SetAttribute("source", change.Value == null ? "" : change.Value.Substring(staging.Length));
            file.SetAttribute("sha", change.Value == null ? "" : Hash(change.Value));
            operations.AppendChild(file);
        }
        string temp = Path.Combine(state, "apply.xml.tmp");
        xml.Save(temp);
        File.Move(temp, Path.Combine(state, "apply.xml"));
    }
    private static void Finish(string state, string plan)
    {
        // A cleanup failure cannot undo an already committed transaction.
        try
        {
            File.Delete(plan);
            File.Delete(Path.Combine(state, "queue.json"));
            Cleanup(state);
        }
        catch (Exception error) { Console.Error.WriteLine("[BCL Plugin Manager] Deferred cleanup: " + error.Message); }
    }
    private static void Cleanup(string state)
    {
        foreach (string name in new[] { "staging", "rollback" })
        {
            string path = Path.Combine(state, name);
            if (Directory.Exists(path)) RemoveTree(path);
        }
    }
    private static void RemoveTree(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        { Directory.Delete(path); return; }
        foreach (string file in Directory.GetFiles(path)) File.Delete(file);
        foreach (string directory in Directory.GetDirectories(path)) RemoveTree(directory);
        Directory.Delete(path);
    }
}
