using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Shenglu.Audio;

namespace Shenglu.Storage
{
    public class RecordingItem
    {
        public string FilePath;
        public string Name;
        public long SizeBytes;
        public int SampleRate;
        public int Channels;
        public long DurationMs;
        public DateTime Created;
    }

    public class RecordingStore
    {
        public string Dir { get; private set; }

        public RecordingStore(string dir)
        {
            Dir = dir;
            try { Directory.CreateDirectory(dir); } catch { }
        }

        public List<RecordingItem> List()
        {
            List<RecordingItem> items = new List<RecordingItem>();
            if (!Directory.Exists(Dir)) return items;
            foreach (string file in Directory.GetFiles(Dir, "*.wav"))
            {
                try
                {
                    FileInfo fi = new FileInfo(file);
                    WavInfo info = WavFile.TryReadInfo(file);
                    RecordingItem item = new RecordingItem();
                    item.FilePath = file;
                    item.Name = Path.GetFileNameWithoutExtension(file);
                    item.SizeBytes = fi.Length;
                    item.Created = fi.LastWriteTime;
                    item.SampleRate = info != null ? info.SampleRate : 48000;
                    item.Channels = info != null ? info.Channels : 1;
                    item.DurationMs = info != null ? info.DurationMs : 0;
                    items.Add(item);
                }
                catch { }
            }
            items.Sort(delegate(RecordingItem a, RecordingItem b) { return b.Created.CompareTo(a.Created); });
            return items;
        }

        public string NextRecordingPath()
        {
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
            string baseName = "录音 " + stamp;
            string path = Path.Combine(Dir, baseName + ".wav");
            int n = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(Dir, baseName + " (" + n + ").wav");
                n++;
            }
            return path;
        }

        public static string SanitizeName(string name)
        {
            if (name == null) return "";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            foreach (char c in name.Trim())
            {
                bool bad = false;
                foreach (char ic in invalid)
                {
                    if (c == ic) { bad = true; break; }
                }
                if (!bad) sb.Append(c);
            }
            string result = sb.ToString().Trim().TrimEnd('.');
            if (result.Length > 80) result = result.Substring(0, 80).Trim();
            return result;
        }

        public RecordingItem Rename(RecordingItem item, string newName)
        {
            string clean = SanitizeName(newName);
            if (clean.Length == 0) throw new AudioException("名称不能为空");
            string dest = Path.Combine(Dir, clean + ".wav");
            if (string.Equals(Path.GetFullPath(dest), Path.GetFullPath(item.FilePath), StringComparison.OrdinalIgnoreCase))
            {
                item.Name = clean;
                return item;
            }
            if (File.Exists(dest)) throw new AudioException("已存在同名录音，请换一个名称");
            File.Move(item.FilePath, dest);
            item.FilePath = dest;
            item.Name = clean;
            return item;
        }

        public void Delete(RecordingItem item)
        {
            if (File.Exists(item.FilePath)) File.Delete(item.FilePath);
        }
    }
}
