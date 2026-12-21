using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Shenglu
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(15, 15, 17);
        public static readonly Color Card = Color.FromArgb(23, 23, 27);
        public static readonly Color Row = Color.FromArgb(28, 28, 33);
        public static readonly Color RowHover = Color.FromArgb(35, 35, 42);
        public static readonly Color Elevated = Color.FromArgb(38, 38, 46);
        public static readonly Color ElevatedHover = Color.FromArgb(52, 52, 62);
        public static readonly Color Border = Color.FromArgb(40, 40, 48);
        public static readonly Color BorderStrong = Color.FromArgb(64, 64, 76);
        public static readonly Color Text = Color.FromArgb(244, 244, 245);
        public static readonly Color TextDim = Color.FromArgb(161, 161, 170);
        public static readonly Color TextFaint = Color.FromArgb(113, 113, 122);
        public static readonly Color Accent = Color.FromArgb(255, 107, 61);
        public static readonly Color AccentHot = Color.FromArgb(255, 134, 86);
        public static readonly Color Danger = Color.FromArgb(248, 113, 113);
        public static readonly Color Success = Color.FromArgb(52, 211, 153);
        public static readonly Color Warn = Color.FromArgb(251, 191, 36);

        public static readonly Font FontBody = new Font("Microsoft YaHei UI", 9f);
        public static readonly Font FontSmall = new Font("Microsoft YaHei UI", 8.5f);
        public static readonly Font FontBold = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        public static readonly Font FontRowTitle = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        public static readonly Font FontButton = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        public static readonly Font FontTitle = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold);
        public static readonly Font FontSection = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold);
        public static readonly Font FontTimer = new Font("Consolas", 30f, FontStyle.Bold);
        public static readonly Font FontMono = new Font("Consolas", 8.5f);

        public static float Dpi = 1f;

        public static int S(float v)
        {
            return (int)Math.Round(v * Dpi);
        }

        public static float F(float v)
        {
            return v * Dpi;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d <= 0.5f)
            {
                path.AddRectangle(r);
                return path;
            }
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static string FormatDuration(long ms, bool forceHours)
        {
            if (ms < 0) ms = 0;
            long totalSeconds = ms / 1000;
            long h = totalSeconds / 3600;
            long m = (totalSeconds % 3600) / 60;
            long s = totalSeconds % 60;
            if (h > 0 || forceHours) return string.Format("{0:00}:{1:00}:{2:00}", h, m, s);
            return string.Format("{0:00}:{1:00}", m, s);
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024L * 1024L) return (bytes / 1024.0).ToString("0.0") + " KB";
            if (bytes < 1024L * 1024L * 1024L) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB";
            return (bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.00") + " GB";
        }

        public static string FormatRate(int rate)
        {
            if (rate % 1000 == 0) return (rate / 1000) + " kHz";
            return (rate / 1000.0).ToString("0.0") + " kHz";
        }
    }
}
