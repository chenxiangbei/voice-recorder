using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Shenglu.Audio
{
    public class AudioException : Exception
    {
        public AudioException(string message) : base(message) { }
    }

    public class WaveInRecorder : IDisposable
    {
        private const int CALLBACK_FUNCTION = 0x00030000;
        private const uint WIM_DATA = 0x3C0;
        private const int BufferCount = 6;
        private const int BufferMs = 50;
        private const int WAVERR_STILLPLAYING = 33;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WAVEINCAPS
        {
            public ushort wMid;
            public ushort wPid;
            public uint vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint dwFormats;
            public ushort wChannels;
            public ushort wReserved1;
        }

        private delegate void WaveInProc(IntPtr hwi, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

        [DllImport("winmm.dll")]
        private static extern uint waveInGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int waveInGetDevCapsW(UIntPtr uDeviceID, out WAVEINCAPS pwic, int cbwic);
        [DllImport("winmm.dll")]
        private static extern int waveInOpen(out IntPtr phwi, IntPtr uDeviceID, ref WAVEFORMATEX pwfx, WaveInProc dwCallback, IntPtr dwInstance, int fdwOpen);
        [DllImport("winmm.dll")]
        private static extern int waveInPrepareHeader(IntPtr hwi, IntPtr pwh, int cbwh);
        [DllImport("winmm.dll")]
        private static extern int waveInUnprepareHeader(IntPtr hwi, IntPtr pwh, int cbwh);
        [DllImport("winmm.dll")]
        private static extern int waveInAddBuffer(IntPtr hwi, IntPtr pwh, int cbwh);
        [DllImport("winmm.dll")]
        private static extern int waveInStart(IntPtr hwi);
        [DllImport("winmm.dll")]
        private static extern int waveInStop(IntPtr hwi);
        [DllImport("winmm.dll")]
        private static extern int waveInReset(IntPtr hwi);
        [DllImport("winmm.dll")]
        private static extern int waveInClose(IntPtr hwi);

        private IntPtr hwi = IntPtr.Zero;
        private WaveInProc callback;
        private IntPtr[] hdrPtrs;
        private IntPtr[] dataPtrs;
        private int returnedCount;
        private volatile bool accepting;
        private volatile bool paused;
        private int bufferCount;
        private int hdrSize;
        private BlockingCollection<byte[]> queue;
        private Thread writerThread;
        private FileStream fs;
        private long dataSize;
        private double lastRms;
        private readonly object rmsLock = new object();
        private readonly Stopwatch watch = new Stopwatch();
        private long accumulatedMs;
        private string filePath;
        private int sampleRate;
        private int channels;

        public string FilePath { get { return filePath; } }
        public int SampleRate { get { return sampleRate; } }
        public int Channels { get { return channels; } }
        public bool IsPaused { get { return paused; } }
        public bool IsActive { get { return hwi != IntPtr.Zero; } }
        public event Action<string> Failed;

        public long ElapsedMs
        {
            get
            {
                if (paused) return accumulatedMs;
                return accumulatedMs + watch.ElapsedMilliseconds;
            }
        }

        public static string[] GetDeviceNames()
        {
            uint count = waveInGetNumDevs();
            List<string> names = new List<string>();
            for (uint i = 0; i < count; i++)
            {
                WAVEINCAPS caps;
                int size = Marshal.SizeOf(typeof(WAVEINCAPS));
                if (waveInGetDevCapsW(new UIntPtr(i), out caps, size) == 0 && caps.szPname != null && caps.szPname.Trim().Length > 0)
                {
                    names.Add(caps.szPname.Trim());
                }
                else
                {
                    names.Add("麦克风 " + (i + 1));
                }
            }
            return names.ToArray();
        }

        public double GetRms()
        {
            lock (rmsLock) return lastRms;
        }

        public void Start(int deviceIndex, int rate, int chan, string outputPath)
        {
            if (hwi != IntPtr.Zero) throw new AudioException("录音已在进行中");
            uint deviceCount = waveInGetNumDevs();
            if (deviceCount == 0) throw new AudioException("未检测到麦克风设备，请检查麦克风是否已连接");
            if (deviceIndex >= (int)deviceCount) deviceIndex = -1;

            int[][] candidates = new int[][]
            {
                new int[] { rate, chan },
                new int[] { rate, 1 },
                new int[] { 48000, chan },
                new int[] { 44100, chan },
                new int[] { 48000, 1 },
                new int[] { 44100, 1 }
            };
            IntPtr device = deviceIndex >= 0 ? new IntPtr(deviceIndex) : new IntPtr(-1);
            IntPtr handle = IntPtr.Zero;
            int lastResult = 0;
            int chosenRate = rate;
            int chosenChan = chan;
            List<long> tried = new List<long>();
            foreach (int[] c in candidates)
            {
                long key = (long)c[0] * 10 + c[1];
                if (tried.Contains(key)) continue;
                tried.Add(key);
                WAVEFORMATEX fmt = new WAVEFORMATEX();
                fmt.wFormatTag = 1;
                fmt.nChannels = (ushort)c[1];
                fmt.nSamplesPerSec = (uint)c[0];
                fmt.wBitsPerSample = 16;
                fmt.nBlockAlign = (ushort)(c[1] * 2);
                fmt.nAvgBytesPerSec = (uint)(c[0] * fmt.nBlockAlign);
                callback = new WaveInProc(OnWaveIn);
                int res = waveInOpen(out handle, device, ref fmt, callback, IntPtr.Zero, CALLBACK_FUNCTION);
                lastResult = res;
                if (res == 0)
                {
                    chosenRate = c[0];
                    chosenChan = c[1];
                    break;
                }
                handle = IntPtr.Zero;
                if (res == 4 || res == 5 || res == 6 || res == 7) break;
            }
            if (handle == IntPtr.Zero) throw new AudioException(DescribeOpenError(lastResult));

            filePath = outputPath;
            sampleRate = chosenRate;
            channels = chosenChan;
            dataSize = 0;
            accumulatedMs = 0;
            watch.Reset();
            lock (rmsLock) lastRms = 0;
            queue = new BlockingCollection<byte[]>(512);
            writerThread = new Thread(WriterLoop);
            writerThread.IsBackground = true;
            writerThread.Start();

            int framesPerBuffer = Math.Max(1, sampleRate * BufferMs / 1000);
            int bytesPerBuffer = framesPerBuffer * channels * 2;
            hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
            bufferCount = BufferCount;
            hdrPtrs = new IntPtr[bufferCount];
            dataPtrs = new IntPtr[bufferCount];
            returnedCount = 0;
            hwi = handle;
            accepting = true;
            paused = false;
            watch.Start();

            for (int i = 0; i < bufferCount; i++)
            {
                dataPtrs[i] = Marshal.AllocHGlobal(bytesPerBuffer);
                WAVEHDR hdr = new WAVEHDR();
                hdr.lpData = dataPtrs[i];
                hdr.dwBufferLength = (uint)bytesPerBuffer;
                hdr.dwBytesRecorded = 0;
                hdr.dwFlags = 0;
                hdrPtrs[i] = Marshal.AllocHGlobal(hdrSize);
                Marshal.StructureToPtr(hdr, hdrPtrs[i], false);
                waveInPrepareHeader(hwi, hdrPtrs[i], hdrSize);
                waveInAddBuffer(hwi, hdrPtrs[i], hdrSize);
            }
            int startRes = waveInStart(hwi);
            if (startRes != 0)
            {
                Stop();
                throw new AudioException("启动录音失败（错误码 " + startRes + "）");
            }
        }

        public void Pause()
        {
            if (hwi == IntPtr.Zero || paused) return;
            accumulatedMs += watch.ElapsedMilliseconds;
            watch.Stop();
            paused = true;
            waveInStop(hwi);
        }

        public void Resume()
        {
            if (hwi == IntPtr.Zero || !paused) return;
            paused = false;
            watch.Reset();
            watch.Start();
            waveInStart(hwi);
        }

        public long Stop()
        {
            if (hwi == IntPtr.Zero)
            {
                return (long)(dataSize / 2.0 / Math.Max(1, channels) / Math.Max(1, sampleRate) * 1000.0);
            }
            watch.Stop();
            accepting = false;
            waveInStop(hwi);
            waveInReset(hwi);
            Stopwatch wait = Stopwatch.StartNew();
            while (Interlocked.CompareExchange(ref returnedCount, 0, 0) < bufferCount && wait.ElapsedMilliseconds < 2500)
            {
                waveInReset(hwi);
                Thread.Sleep(10);
            }
            for (int i = 0; i < bufferCount; i++)
            {
                if (hdrPtrs[i] == IntPtr.Zero) continue;
                int tries = 0;
                while (waveInUnprepareHeader(hwi, hdrPtrs[i], hdrSize) == WAVERR_STILLPLAYING && tries < 60)
                {
                    Thread.Sleep(10);
                    tries++;
                }
                Marshal.FreeHGlobal(hdrPtrs[i]);
                hdrPtrs[i] = IntPtr.Zero;
                if (dataPtrs[i] != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(dataPtrs[i]);
                    dataPtrs[i] = IntPtr.Zero;
                }
            }
            waveInClose(hwi);
            hwi = IntPtr.Zero;
            try { queue.CompleteAdding(); } catch { }
            if (writerThread != null)
            {
                writerThread.Join(4000);
                writerThread = null;
            }
            return (long)Math.Round(dataSize / 2.0 / Math.Max(1, channels) / Math.Max(1, sampleRate) * 1000.0);
        }

        public void Dispose()
        {
            try
            {
                if (hwi != IntPtr.Zero) Stop();
            }
            catch { }
        }

        private void OnWaveIn(IntPtr h, uint msg, IntPtr inst, IntPtr param1, IntPtr param2)
        {
            if (msg != WIM_DATA || param1 == IntPtr.Zero) return;
            WAVEHDR hdr = (WAVEHDR)Marshal.PtrToStructure(param1, typeof(WAVEHDR));
            if (!accepting)
            {
                Interlocked.Increment(ref returnedCount);
                return;
            }
            int len = (int)hdr.dwBytesRecorded;
            if (len > 0)
            {
                byte[] copy = new byte[len];
                Marshal.Copy(hdr.lpData, copy, 0, len);
                try { queue.Add(copy); } catch { }
            }
            if (accepting && hwi != IntPtr.Zero)
            {
                hdr.dwBytesRecorded = 0;
                hdr.dwFlags &= 0x10; // 仅保留 WHDR_PREPARED，清除 WHDR_DONE / WHDR_INQUEUE
                Marshal.StructureToPtr(hdr, param1, false);
                int addRes = waveInAddBuffer(hwi, param1, hdrSize);
                if (addRes != 0)
                {
                    // 部分驱动在缓冲区完成后会清除 WHDR_PREPARED（返回 WAVERR_UNPREPARED=34），重新准备后再入队
                    waveInPrepareHeader(hwi, param1, hdrSize);
                    waveInAddBuffer(hwi, param1, hdrSize);
                }
            }
        }

        private void WriterLoop()
        {
            try
            {
                fs = new FileStream(filePath, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
                byte[] header = WavFile.BuildHeader(sampleRate, channels, 0);
                fs.Write(header, 0, WavFile.HeaderSize);
                fs.Flush();
                foreach (byte[] chunk in queue.GetConsumingEnumerable())
                {
                    fs.Write(chunk, 0, chunk.Length);
                    dataSize += chunk.Length;
                    WavFile.WriteHeader(fs, sampleRate, channels, dataSize);
                    fs.Flush();
                    UpdateRms(chunk);
                }
            }
            catch (Exception ex)
            {
                Action<string> handler = Failed;
                if (handler != null)
                {
                    try { handler("写入录音文件失败：" + ex.Message); } catch { }
                }
            }
            finally
            {
                try
                {
                    if (fs != null)
                    {
                        WavFile.WriteHeader(fs, sampleRate, channels, dataSize);
                        fs.Flush();
                        fs.Close();
                        fs.Dispose();
                        fs = null;
                    }
                }
                catch { }
            }
        }

        private void UpdateRms(byte[] chunk)
        {
            int sampleCount = chunk.Length / 2;
            if (sampleCount == 0) return;
            double sum = 0;
            for (int i = 0; i + 1 < chunk.Length; i += 2)
            {
                short s = (short)(chunk[i] | (chunk[i + 1] << 8));
                double v = s / 32768.0;
                sum += v * v;
            }
            double rms = Math.Sqrt(sum / sampleCount);
            lock (rmsLock) lastRms = rms;
        }

        private static string DescribeOpenError(int code)
        {
            switch (code)
            {
                case 2: return "未找到所选的麦克风设备，请重新选择设备";
                case 4: return "麦克风正被其他程序占用，无法打开";
                case 6:
                case 7: return "麦克风驱动不可用，请检查设备连接，以及系统「隐私和安全性 → 麦克风」是否允许本应用访问";
                case 32: return "麦克风不支持该录音格式，请更换采样率或声道后重试";
                default: return "无法打开麦克风（错误码 " + code + "），请检查系统「隐私和安全性 → 麦克风」是否允许桌面应用访问";
            }
        }
    }
}
