using System;
using System.IO;

namespace Shenglu
{
    internal static class AppPaths
    {
        public static readonly string RootDir;
        public static readonly string RecordingsDir;
        public static readonly string ConfigFile;

        static AppPaths()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string rec = Path.Combine(baseDir, "recordings");
            if (!CanWrite(rec))
            {
                baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoiceRecorder");
                rec = Path.Combine(baseDir, "recordings");
                try { Directory.CreateDirectory(rec); } catch { }
            }
            RootDir = baseDir;
            RecordingsDir = rec;
            ConfigFile = Path.Combine(baseDir, "config.ini");
        }

        private static bool CanWrite(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".write-test");
                File.WriteAllText(probe, "x");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    internal class AppConfig
    {
        public int DeviceIndex = 0;
        public int FormatIndex = 0;

        public static AppConfig Load(string path)
        {
            AppConfig cfg = new AppConfig();
            try
            {
                if (!File.Exists(path)) return cfg;
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] kv = line.Split(new char[] { '=' }, 2);
                    if (kv.Length != 2) continue;
                    string key = kv[0].Trim();
                    int n;
                    if (!int.TryParse(kv[1].Trim(), out n)) continue;
                    if (key == "device") cfg.DeviceIndex = n;
                    else if (key == "format") cfg.FormatIndex = n;
                }
            }
            catch { }
            return cfg;
        }

        public void Save(string path)
        {
            try
            {
                File.WriteAllLines(path, new string[]
                {
                    "device=" + DeviceIndex,
                    "format=" + FormatIndex
                });
            }
            catch { }
        }
    }
}
