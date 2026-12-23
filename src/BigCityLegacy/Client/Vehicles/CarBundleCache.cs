using System;
using System.IO;
using System.IO.Compression;

namespace LegacyCarBundles
{
    internal static class CarBundleCache
    {
        internal static string ArchiveDirectory(string vehiclesDirectory, string platform, Stream archive)
        {
            long position = archive.Position;
            try
            {
                archive.Position = 0;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                {
                    string key = BitConverter.ToString(sha.ComputeHash(archive)).Replace("-", "");
                    return Path.Combine(vehiclesDirectory, ".cache", "bundles", platform, key);
                }
            }
            finally { archive.Position = position; }
        }

        internal static string Extract(string directory, string model, ZipArchiveEntry entry)
        {
            if (entry.Length > 1073741824L) throw new IOException("Vehicle bundle too large");
            string path = Path.Combine(directory, model + ".carbundle");
            if (IsComplete(path, entry.Length)) return path;
            Directory.CreateDirectory(directory);
            string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var input = entry.Open())
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    input.CopyTo(output);
                    if (output.Length != entry.Length) throw new InvalidDataException("Incomplete vehicle bundle");
                }
                // Other game processes may already have published and loaded the same bundle.
                // Publish only completed, immutable files so Unity can keep streaming from them.
                try { File.Move(temporary, path); }
                catch (IOException) when (IsComplete(path, entry.Length)) { }
                return path;
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        private static bool IsComplete(string path, long length)
        {
            var file = new FileInfo(path);
            return file.Exists && file.Length == length;
        }
    }
}
