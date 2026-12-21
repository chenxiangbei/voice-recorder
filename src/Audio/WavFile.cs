using System;
using System.IO;
using System.Text;

namespace Shenglu.Audio
{
    public class WavInfo
    {
        public int SampleRate;
        public int Channels;
        public long DataSize;
        public long DurationMs;
    }

    public static class WavFile
    {
        public const int HeaderSize = 44;

        public static byte[] BuildHeader(int sampleRate, int channels, long dataSize)
        {
            byte[] header = new byte[HeaderSize];
            int bitsPerSample = 16;
            int blockAlign = channels * (bitsPerSample / 8);
            int byteRate = sampleRate * blockAlign;
            uint dataSize32 = (uint)Math.Min(dataSize, 0xFFFFFFFFL);

            WriteAscii(header, 0, "RIFF");
            WriteUInt32(header, 4, 36u + dataSize32);
            WriteAscii(header, 8, "WAVE");
            WriteAscii(header, 12, "fmt ");
            WriteUInt32(header, 16, 16u);
            WriteUInt16(header, 20, 1);
            WriteUInt16(header, 22, (ushort)channels);
            WriteUInt32(header, 24, (uint)sampleRate);
            WriteUInt32(header, 28, (uint)byteRate);
            WriteUInt16(header, 32, (ushort)blockAlign);
            WriteUInt16(header, 34, (ushort)bitsPerSample);
            WriteAscii(header, 36, "data");
            WriteUInt32(header, 40, dataSize32);
            return header;
        }

        public static void WriteHeader(FileStream fs, int sampleRate, int channels, long dataSize)
        {
            byte[] header = BuildHeader(sampleRate, channels, dataSize);
            long end = fs.Length;
            fs.Seek(0, SeekOrigin.Begin);
            fs.Write(header, 0, HeaderSize);
            fs.Seek(end, SeekOrigin.Begin);
        }

        public static WavInfo TryReadInfo(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Length < HeaderSize) return null;
                    byte[] header = new byte[HeaderSize];
                    int read = fs.Read(header, 0, HeaderSize);
                    if (read < HeaderSize) return null;
                    if (header[0] != 'R' || header[1] != 'I' || header[2] != 'F' || header[3] != 'F') return null;
                    if (header[8] != 'W' || header[9] != 'A' || header[10] != 'V' || header[11] != 'E') return null;
                    int channels = header[22] | (header[23] << 8);
                    int sampleRate = header[24] | (header[25] << 8) | (header[26] << 16) | (header[27] << 24);
                    long dataSize = (uint)(header[40] | (header[41] << 8) | (header[42] << 16) | (header[43] << 24));
                    if (channels <= 0 || sampleRate <= 0) return null;
                    long available = fs.Length - HeaderSize;
                    if (dataSize > available) dataSize = available;
                    WavInfo info = new WavInfo();
                    info.SampleRate = sampleRate;
                    info.Channels = channels;
                    info.DataSize = dataSize;
                    info.DurationMs = (long)Math.Round(dataSize / 2.0 / channels / sampleRate * 1000.0);
                    return info;
                }
            }
            catch
            {
                return null;
            }
        }

        private static void WriteAscii(byte[] buf, int offset, string text)
        {
            for (int i = 0; i < text.Length; i++) buf[offset + i] = (byte)text[i];
        }

        private static void WriteUInt16(byte[] buf, int offset, ushort value)
        {
            buf[offset] = (byte)(value & 0xFF);
            buf[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        private static void WriteUInt32(byte[] buf, int offset, uint value)
        {
            buf[offset] = (byte)(value & 0xFF);
            buf[offset + 1] = (byte)((value >> 8) & 0xFF);
            buf[offset + 2] = (byte)((value >> 16) & 0xFF);
            buf[offset + 3] = (byte)((value >> 24) & 0xFF);
        }
    }
}
