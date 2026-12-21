using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Shenglu.Audio
{
    public class MciPlayer : IDisposable
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int mciSendStringW(string command, StringBuilder returnString, int returnSize, IntPtr hwndCallback);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern bool mciGetErrorStringW(int error, StringBuilder errorText, int errorTextSize);

        private const string Alias = "shenglu_rec";
        private bool opened;
        private string currentPath;
        private long lastLengthMs;
        private long fallbackPausePos = -1;

        public bool IsOpen { get { return opened; } }
        public string CurrentPath { get { return currentPath; } }

        private static void Exec(string cmd)
        {
            int err = mciSendStringW(cmd, null, 0, IntPtr.Zero);
            if (err != 0) throw new AudioException("播放控制失败：" + ErrorText(err));
        }

        private static string Query(string cmd)
        {
            StringBuilder sb = new StringBuilder(64);
            int err = mciSendStringW(cmd, sb, sb.Capacity, IntPtr.Zero);
            if (err != 0) throw new AudioException("播放控制失败：" + ErrorText(err));
            return sb.ToString().Trim();
        }

        private static string ErrorText(int code)
        {
            StringBuilder sb = new StringBuilder(256);
            if (mciGetErrorStringW(code, sb, sb.Capacity)) return sb.ToString();
            return "错误码 " + code;
        }

        public void Open(string path)
        {
            Close();
            Exec("open \"" + path + "\" type waveaudio alias " + Alias);
            Exec("set " + Alias + " time format milliseconds");
            opened = true;
            currentPath = path;
            lastLengthMs = 0;
            fallbackPausePos = -1;
            try
            {
                long v;
                if (long.TryParse(Query("status " + Alias + " length"), out v)) lastLengthMs = v;
            }
            catch { }
        }

        public void Play()
        {
            Exec("play " + Alias);
        }

        public void PlayFrom(long ms)
        {
            Exec("play " + Alias + " from " + Math.Max(0, ms));
        }

        public void Pause()
        {
            try
            {
                Exec("pause " + Alias);
            }
            catch
            {
                fallbackPausePos = PositionMs();
                Exec("stop " + Alias);
            }
        }

        public void Resume()
        {
            if (fallbackPausePos >= 0)
            {
                long pos = fallbackPausePos;
                fallbackPausePos = -1;
                PlayFrom(pos);
                return;
            }
            try
            {
                Exec("resume " + Alias);
            }
            catch
            {
                PlayFrom(PositionMs());
            }
        }

        public void SeekTo(long ms)
        {
            Exec("seek " + Alias + " to " + Math.Max(0, ms));
        }

        public string Mode()
        {
            try { return Query("status " + Alias + " mode").ToLowerInvariant(); }
            catch { return "stopped"; }
        }

        public long PositionMs()
        {
            try
            {
                long v;
                if (long.TryParse(Query("status " + Alias + " position"), out v)) return v;
            }
            catch { }
            return 0;
        }

        public long LengthMs()
        {
            try
            {
                long v;
                if (long.TryParse(Query("status " + Alias + " length"), out v))
                {
                    lastLengthMs = v;
                    return v;
                }
            }
            catch { }
            return lastLengthMs;
        }

        public void Close()
        {
            if (!opened) return;
            try { mciSendStringW("stop " + Alias, null, 0, IntPtr.Zero); } catch { }
            try { mciSendStringW("close " + Alias, null, 0, IntPtr.Zero); } catch { }
            opened = false;
            currentPath = null;
            fallbackPausePos = -1;
        }

        public void Dispose()
        {
            Close();
        }
    }
}
