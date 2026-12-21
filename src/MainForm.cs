using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Shenglu.Audio;
using Shenglu.Storage;
#if AUTOTEST
using System.Text;
#endif

namespace Shenglu
{
    public class MainForm : Form
    {
        private enum RecState { Idle, Recording, Paused }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subAppName, string subIdList);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        private readonly RecordingStore store;
        private readonly AppConfig config;
        private WaveInRecorder recorder;
        private readonly MciPlayer player = new MciPlayer();
        private RecState state = RecState.Idle;
        private RecordingRow currentRow;
        private readonly List<RecordingRow> rows = new List<RecordingRow>();

        private DarkCombo deviceCombo;
        private DarkCombo formatCombo;
        private StatusPill pill;
        private Label lblHint;
        private WaveformPanel wave;
        private Label lblTimer;
        private LevelMeter meter;
        private Label lblDb;
        private RoundButton btnToggle;
        private RoundButton btnStop;
        private BannerPanel banner;
        private Label lblLibTitle;
        private Label lblLibSub;
        private RoundButton btnFolder;
        private RoundButton btnRefresh;
        private CardPanel libCard;
        private FlowLayoutPanel listPanel;
        private Label lblEmpty;
        private Label lblFooter;
        private Timer uiTimer;
        private DateTime bannerHideAt = DateTime.MinValue;

        private static readonly int[] FormatRates = { 48000, 48000, 44100, 44100 };
        private static readonly int[] FormatChannels = { 1, 2, 1, 2 };
        private static readonly string[] FormatLabels = { "48 kHz · 单声道", "48 kHz · 立体声", "44.1 kHz · 单声道", "44.1 kHz · 立体声" };

        public MainForm()
        {
            store = new RecordingStore(AppPaths.RecordingsDir);
            config = AppConfig.Load(AppPaths.ConfigFile);
            BuildUi();
            LoadDevices();
            RefreshLibrary();
            ApplyState();
            uiTimer = new Timer();
            uiTimer.Interval = 50;
            uiTimer.Tick += OnUiTick;
            uiTimer.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int one = 1;
                DwmSetWindowAttribute(Handle, 20, ref one, 4);
                DwmSetWindowAttribute(Handle, 19, ref one, 4);
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try
            {
                if (state != RecState.Idle) StopRecording();
                StopPlayback();
                config.Save(AppPaths.ConfigFile);
            }
            catch { }
            base.OnFormClosing(e);
        }

        // ------------------------------------------------------------------ UI

        private static Label MakeLabel(string text, Font font, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = font;
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.AutoSize = true;
            return label;
        }

        private void BuildUi()
        {
            Text = "声录 · 本地录音机";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.FontBody;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Theme.S(920), Theme.S(760));
            MinimumSize = new Size(Theme.S(760), Theme.S(680));
            DoubleBuffered = true;
            Icon = AppIconHelper.Get();

            Label lblTitle = MakeLabel("声录 · 本地录音机", Theme.FontTitle, Theme.Text);
            lblTitle.Location = new Point(Theme.S(24), Theme.S(14));
            Controls.Add(lblTitle);

            Label lblSub = MakeLabel("录制外部麦克风声音 · 完全离线运行 · 录音只保存在本机", Theme.FontSmall, Theme.TextDim);
            lblSub.Location = new Point(Theme.S(27), Theme.S(46));
            Controls.Add(lblSub);

            Label lblMic = MakeLabel("麦克风", Theme.FontSmall, Theme.TextDim);
            lblMic.Location = new Point(Theme.S(26), Theme.S(83));
            Controls.Add(lblMic);

            Label lblFmt = MakeLabel("格式", Theme.FontSmall, Theme.TextDim);
            lblFmt.Location = new Point(Theme.S(424), Theme.S(83));
            Controls.Add(lblFmt);

            deviceCombo = new DarkCombo();
            deviceCombo.BackColor = Theme.Bg;
            deviceCombo.Location = new Point(Theme.S(80), Theme.S(74));
            deviceCombo.Size = new Size(Theme.S(320), Theme.S(28));
            deviceCombo.SelectedIndexChanged += delegate { SaveConfig(); };
            Controls.Add(deviceCombo);

            formatCombo = new DarkCombo();
            formatCombo.BackColor = Theme.Bg;
            formatCombo.Items.AddRange(FormatLabels);
            formatCombo.Location = new Point(Theme.S(464), Theme.S(74));
            formatCombo.Size = new Size(Theme.S(186), Theme.S(28));
            formatCombo.SelectedIndexChanged += delegate { SaveConfig(); };
            Controls.Add(formatCombo);

            // 录音卡片
            CardPanel card = new CardPanel();
            card.Location = new Point(Theme.S(24), Theme.S(114));
            card.Size = new Size(Theme.S(872), Theme.S(172));
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(card);

            pill = new StatusPill();
            pill.Location = new Point(Theme.S(18), Theme.S(14));
            card.Controls.Add(pill);

            lblHint = MakeLabel("点击下方按钮开始录音", Theme.FontSmall, Theme.TextFaint);
            lblHint.AutoSize = false;
            lblHint.TextAlign = ContentAlignment.MiddleRight;
            lblHint.Location = new Point(Theme.S(520), Theme.S(14));
            lblHint.Size = new Size(Theme.S(334), Theme.S(26));
            lblHint.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(lblHint);

            wave = new WaveformPanel();
            wave.Location = new Point(Theme.S(18), Theme.S(46));
            wave.Size = new Size(Theme.S(556), Theme.S(110));
            wave.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            card.Controls.Add(wave);

            lblTimer = new Label();
            lblTimer.Text = "00:00:00";
            lblTimer.Font = Theme.FontTimer;
            lblTimer.ForeColor = Theme.Text;
            lblTimer.BackColor = Theme.Card;
            lblTimer.TextAlign = ContentAlignment.MiddleRight;
            lblTimer.AutoSize = false;
            lblTimer.Location = new Point(Theme.S(590), Theme.S(44));
            lblTimer.Size = new Size(Theme.S(264), Theme.S(58));
            lblTimer.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(lblTimer);

            meter = new LevelMeter();
            meter.Location = new Point(Theme.S(592), Theme.S(124));
            meter.Size = new Size(Theme.S(196), Theme.S(7));
            meter.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(meter);

            lblDb = new Label();
            lblDb.Text = "-∞ dB";
            lblDb.Font = Theme.FontMono;
            lblDb.ForeColor = Theme.TextFaint;
            lblDb.BackColor = Theme.Card;
            lblDb.TextAlign = ContentAlignment.MiddleRight;
            lblDb.AutoSize = false;
            lblDb.Location = new Point(Theme.S(794), Theme.S(115));
            lblDb.Size = new Size(Theme.S(60), Theme.S(24));
            lblDb.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            card.Controls.Add(lblDb);

            // 控制按钮
            btnToggle = new RoundButton("开始录音", ButtonKind.Primary);
            btnToggle.Location = new Point(Theme.S(360), Theme.S(300));
            btnToggle.Size = new Size(Theme.S(200), Theme.S(52));
            btnToggle.Click += OnToggleClick;
            Controls.Add(btnToggle);

            btnStop = new RoundButton("停止并保存", ButtonKind.DangerGhost);
            btnStop.Location = new Point(Theme.S(467), Theme.S(300));
            btnStop.Size = new Size(Theme.S(170), Theme.S(52));
            btnStop.Visible = false;
            btnStop.Click += OnStopClick;
            Controls.Add(btnStop);

            // 提示条
            banner = new BannerPanel();
            banner.Location = new Point(Theme.S(24), Theme.S(362));
            banner.Size = new Size(Theme.S(872), Theme.S(34));
            banner.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            banner.Visible = false;
            banner.Click += delegate { HideBanner(); };
            Controls.Add(banner);

            // 录音库
            lblLibTitle = MakeLabel("录音库", Theme.FontSection, Theme.Text);
            lblLibTitle.Location = new Point(Theme.S(24), Theme.S(408));
            Controls.Add(lblLibTitle);

            lblLibSub = MakeLabel("", Theme.FontSmall, Theme.TextDim);
            lblLibSub.Location = new Point(Theme.S(90), Theme.S(415));
            Controls.Add(lblLibSub);

            btnFolder = new RoundButton("打开文件夹", ButtonKind.Ghost);
            btnFolder.Size = new Size(Theme.S(104), Theme.S(32));
            btnFolder.Location = new Point(Theme.S(792), Theme.S(402));
            btnFolder.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnFolder.Click += delegate { OpenFolder(store.Dir); };
            Controls.Add(btnFolder);

            btnRefresh = new RoundButton("刷新", ButtonKind.Ghost);
            btnRefresh.Size = new Size(Theme.S(64), Theme.S(32));
            btnRefresh.Location = new Point(Theme.S(722), Theme.S(402));
            btnRefresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRefresh.Click += delegate { RefreshLibrary(); };
            Controls.Add(btnRefresh);

            libCard = new CardPanel();
            libCard.Location = new Point(Theme.S(24), Theme.S(444));
            libCard.Size = new Size(Theme.S(872), Theme.S(280));
            libCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            libCard.Padding = new Padding(Theme.S(8));
            Controls.Add(libCard);

            listPanel = new FlowLayoutPanel();
            listPanel.Dock = DockStyle.Fill;
            listPanel.BackColor = Theme.Card;
            listPanel.FlowDirection = FlowDirection.TopDown;
            listPanel.WrapContents = false;
            listPanel.AutoScroll = true;
            listPanel.Padding = new Padding(Theme.S(4), Theme.S(4), Theme.S(4), Theme.S(4));
            listPanel.Resize += delegate { AdjustRowWidths(); };
            listPanel.HandleCreated += delegate
            {
                try { SetWindowTheme(listPanel.Handle, "DarkMode_Explorer", null); } catch { }
            };
            libCard.Controls.Add(listPanel);

            lblEmpty = MakeLabel("还没有录音\r\n点击上方「开始录音」，录音会自动保存到这里", Theme.FontBody, Theme.TextFaint);
            lblEmpty.AutoSize = false;
            lblEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblEmpty.BackColor = Theme.Card;
            lblEmpty.Dock = DockStyle.Fill;
            lblEmpty.Visible = false;
            libCard.Controls.Add(lblEmpty);

            lblFooter = new Label();
            lblFooter.Text = "录音保存在：" + AppPaths.RecordingsDir;
            lblFooter.Font = Theme.FontSmall;
            lblFooter.ForeColor = Theme.TextFaint;
            lblFooter.BackColor = Color.Transparent;
            lblFooter.AutoSize = false;
            lblFooter.AutoEllipsis = true;
            lblFooter.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lblFooter.Location = new Point(Theme.S(26), ClientSize.Height - Theme.S(24));
            lblFooter.Size = new Size(Theme.S(868), Theme.S(18));
            Controls.Add(lblFooter);
        }

        // ------------------------------------------------------------------ 设备与配置

        private void LoadDevices()
        {
            deviceCombo.Items.Clear();
            deviceCombo.Items.Add("系统默认麦克风");
            string[] names = WaveInRecorder.GetDeviceNames();
            for (int i = 0; i < names.Length; i++)
            {
                string label = names[i];
                if (deviceCombo.Items.Contains(label)) label = label + " (" + (i + 1) + ")";
                deviceCombo.Items.Add(label);
            }
            int idx = config.DeviceIndex;
            if (idx < 0 || idx >= deviceCombo.Items.Count) idx = 0;
            deviceCombo.SelectedIndex = idx;
            int fi = config.FormatIndex;
            if (fi < 0 || fi >= FormatLabels.Length) fi = 0;
            formatCombo.SelectedIndex = fi;
        }

        private void SaveConfig()
        {
            if (deviceCombo == null || formatCombo == null) return;
            if (deviceCombo.SelectedIndex < 0 || formatCombo.SelectedIndex < 0) return;
            config.DeviceIndex = deviceCombo.SelectedIndex;
            config.FormatIndex = formatCombo.SelectedIndex;
            config.Save(AppPaths.ConfigFile);
        }

        // ------------------------------------------------------------------ 录音控制

        private void OnToggleClick(object sender, EventArgs e)
        {
            if (state == RecState.Idle)
            {
                StartRecording();
            }
            else if (state == RecState.Recording)
            {
                if (recorder == null) return;
                recorder.Pause();
                state = RecState.Paused;
                ApplyState();
            }
            else if (state == RecState.Paused)
            {
                if (recorder == null) return;
                recorder.Resume();
                state = RecState.Recording;
                ApplyState();
            }
        }

        private void OnStopClick(object sender, EventArgs e)
        {
            StopRecording();
        }

        private void StartRecording()
        {
            HideBanner();
            StopPlayback();
            string path = store.NextRecordingPath();
            int devIdx = deviceCombo.SelectedIndex - 1;
            int fi = formatCombo.SelectedIndex < 0 ? 0 : formatCombo.SelectedIndex;
            WaveInRecorder rec = new WaveInRecorder();
            rec.Failed += OnRecorderFailed;
            try
            {
                rec.Start(devIdx, FormatRates[fi], FormatChannels[fi], path);
            }
            catch (AudioException ex)
            {
                rec.Dispose();
                ShowBanner(ex.Message, BannerKind.Error, 0);
                return;
            }
            catch (Exception ex)
            {
                rec.Dispose();
                ShowBanner("启动录音失败：" + ex.Message, BannerKind.Error, 0);
                return;
            }
            recorder = rec;
            state = RecState.Recording;
            wave.Clear();
            lblTimer.Text = "00:00:00";
            ApplyState();
        }

        private void OnRecorderFailed(string message)
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (state != RecState.Idle && recorder != null)
                    {
                        StopRecording();
                    }
                    ShowBanner(message, BannerKind.Error, 0);
                }));
            }
            catch { }
        }

        private void StopRecording()
        {
            if (recorder == null || state == RecState.Idle) return;
            WaveInRecorder rec = recorder;
            recorder = null;
            state = RecState.Idle;
            string path = rec.FilePath;
            long durationMs = 0;
            try
            {
                durationMs = rec.Stop();
            }
            catch (Exception ex)
            {
                ShowBanner("保存录音时出现问题：" + ex.Message, BannerKind.Error, 0);
            }
            try { rec.Dispose(); } catch { }
            RefreshLibrary();
            ApplyState();
            if (File.Exists(path))
            {
                try
                {
                    long size = new FileInfo(path).Length;
                    string name = Path.GetFileNameWithoutExtension(path);
                    ShowBanner(string.Format("录音已保存：{0}（{1}，{2}）", name, Theme.FormatDuration(durationMs, false), Theme.FormatBytes(size)), BannerKind.Success, 4500);
                }
                catch { }
            }
        }

        private void ApplyState()
        {
            if (state == RecState.Idle)
            {
                pill.SetState("待机中", PillState.Idle);
                lblHint.Text = "点击下方按钮开始录音";
                btnToggle.Text = "开始录音";
                btnToggle.Kind = ButtonKind.Primary;
                btnToggle.Size = new Size(Theme.S(200), Theme.S(52));
                btnToggle.Location = new Point(Theme.S(360), Theme.S(300));
                btnStop.Visible = false;
                deviceCombo.Enabled = true;
                formatCombo.Enabled = true;
                meter.Level = 0;
                lblDb.Text = "-∞ dB";
                lblTimer.ForeColor = Theme.Text;
            }
            else
            {
                bool rec = state == RecState.Recording;
                pill.SetState(rec ? "正在录音" : "已暂停", rec ? PillState.Recording : PillState.Paused);
                lblHint.Text = rec ? "实时采集麦克风输入" : "继续后将接续写入同一文件";
                btnToggle.Text = rec ? "暂停" : "继续";
                btnToggle.Kind = rec ? ButtonKind.Normal : ButtonKind.Primary;
                btnToggle.Size = new Size(Theme.S(170), Theme.S(52));
                btnToggle.Location = new Point(Theme.S(283), Theme.S(300));
                btnStop.Visible = true;
                btnStop.Location = new Point(Theme.S(467), Theme.S(300));
                deviceCombo.Enabled = false;
                formatCombo.Enabled = false;
                lblTimer.ForeColor = rec ? Color.White : Theme.TextDim;
            }
            wave.Invalidate();
        }

        private void OnUiTick(object sender, EventArgs e)
        {
            if (banner.Visible && bannerHideAt != DateTime.MinValue && DateTime.Now >= bannerHideAt)
            {
                HideBanner();
            }
            if (state != RecState.Idle && recorder != null)
            {
                lblTimer.Text = Theme.FormatDuration(recorder.ElapsedMs, true);
                if (state == RecState.Recording)
                {
                    double rms = recorder.GetRms();
                    meter.Level = Math.Min(1.0, Math.Pow(Math.Min(1.0, rms * 6.0), 0.6));
                    lblDb.Text = rms > 0.00001 ? FormatDb(20.0 * Math.Log10(Math.Max(rms, 1e-6))) : "-∞ dB";
                    wave.PushLevel(rms);
                    pill.Tick();
                }
                else
                {
                    meter.Level = 0;
                    lblDb.Text = "-∞ dB";
                }
                wave.Tick(true);
            }
            else
            {
                wave.Tick(false);
            }
            TickPlayback();
        }

        private static string FormatDb(double db)
        {
            if (db < -60) db = -60;
            if (db > 0) db = 0;
            return string.Format("{0:0} dB", db);
        }

        private void ShowBanner(string message, BannerKind kind, int autoHideMs)
        {
            banner.SetMessage(message, kind);
            banner.Visible = true;
            bannerHideAt = autoHideMs > 0 ? DateTime.Now.AddMilliseconds(autoHideMs) : DateTime.MinValue;
        }

        private void HideBanner()
        {
            banner.Visible = false;
            bannerHideAt = DateTime.MinValue;
        }

        // ------------------------------------------------------------------ 录音库

        private void RefreshLibrary()
        {
            string keepPath = currentRow != null ? currentRow.Item.FilePath : null;
            bool keepCurrent = currentRow != null;
            bool keepPlaying = currentRow != null && currentRow.IsPlaying;

            listPanel.SuspendLayout();
            foreach (RecordingRow r in rows)
            {
                listPanel.Controls.Remove(r);
                r.Dispose();
            }
            rows.Clear();
            currentRow = null;

            List<RecordingItem> items = store.List();
            long totalMs = 0;
            long totalBytes = 0;
            foreach (RecordingItem item in items)
            {
                RecordingRow row = new RecordingRow(item);
                row.PlayClicked += delegate { OnRowPlay(row); };
                row.RenameClicked += delegate { OnRowRename(row); };
                row.SaveAsClicked += delegate { OnRowSaveAs(row); };
                row.RevealClicked += delegate { OnRowReveal(row); };
                row.DeleteClicked += delegate { OnRowDelete(row); };
                row.SeekRequested += delegate(double ratio) { OnRowSeek(row, ratio); };
                if (keepCurrent && keepPath != null && string.Equals(keepPath, item.FilePath, StringComparison.OrdinalIgnoreCase))
                {
                    row.IsCurrent = true;
                    row.IsPlaying = keepPlaying;
                    row.PositionMs = player.IsOpen ? player.PositionMs() : 0;
                    currentRow = row;
                }
                rows.Add(row);
                listPanel.Controls.Add(row);
                totalMs += item.DurationMs;
                totalBytes += item.SizeBytes;
            }
            listPanel.ResumeLayout(true);

            if (items.Count > 0)
            {
                lblLibSub.Text = string.Format("{0} 条录音 · 总时长 {1} · {2}", items.Count, Theme.FormatDuration(totalMs, true), Theme.FormatBytes(totalBytes));
            }
            else
            {
                lblLibSub.Text = "所有录音都保存在本机磁盘中";
            }
            lblLibSub.Left = lblLibTitle.Right + Theme.S(10);
            lblEmpty.Visible = items.Count == 0;
            if (lblEmpty.Visible) lblEmpty.BringToFront();
            listPanel.PerformLayout();
            AdjustRowWidths();
        }

        private void AdjustRowWidths()
        {
            if (listPanel == null || rows.Count == 0) return;
            int sb = listPanel.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
            int w = listPanel.ClientSize.Width - listPanel.Padding.Horizontal - sb - Theme.S(2);
            if (w < Theme.S(300)) w = Theme.S(300);
            foreach (RecordingRow r in rows) r.Width = w;
        }

        private void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                ShowBanner("无法打开文件夹：" + ex.Message, BannerKind.Error, 0);
            }
        }

        // ------------------------------------------------------------------ 播放

        private void OnRowPlay(RecordingRow row)
        {
            HideBanner();
            if (currentRow == row && player.IsOpen)
            {
                string mode = player.Mode();
                try
                {
                    if (mode == "playing" || mode == "seeking")
                    {
                        player.Pause();
                        row.IsPlaying = false;
                    }
                    else if (mode == "paused")
                    {
                        player.Resume();
                        row.IsPlaying = true;
                    }
                    else
                    {
                        player.PlayFrom(0);
                        row.IsPlaying = true;
                        row.PositionMs = 0;
                        row.Progress = 0;
                    }
                }
                catch (Exception ex)
                {
                    ShowBanner("播放控制失败：" + ex.Message, BannerKind.Error, 0);
                }
                row.Invalidate();
                return;
            }
            StopPlayback();
            try
            {
                player.Open(row.Item.FilePath);
                player.Play();
            }
            catch (Exception ex)
            {
                player.Close();
                ShowBanner("无法播放该录音：" + ex.Message, BannerKind.Error, 0);
                return;
            }
            currentRow = row;
            row.IsCurrent = true;
            row.IsPlaying = true;
            row.PositionMs = 0;
            row.Progress = 0;
            row.Invalidate();
        }

        private void TickPlayback()
        {
            if (currentRow == null || !player.IsOpen) return;
            string mode;
            long pos;
            try
            {
                mode = player.Mode();
                pos = player.PositionMs();
            }
            catch { return; }
            RecordingRow row = currentRow;
            bool playing = mode == "playing" || mode == "seeking";
            bool pausedMode = mode == "paused";
            if (mode == "stopped" && row.IsPlaying)
            {
                row.IsPlaying = false;
                row.PositionMs = 0;
                row.Progress = 0;
                row.Invalidate();
                return;
            }
            long total = row.Item.DurationMs > 0 ? row.Item.DurationMs : Math.Max(1, player.LengthMs());
            row.IsPlaying = playing;
            row.PositionMs = playing || pausedMode ? pos : 0;
            row.Progress = total > 0 ? Math.Min(1.0, (double)row.PositionMs / total) : 0;
            row.Invalidate();
        }

        private void OnRowSeek(RecordingRow row, double ratio)
        {
            if (row != currentRow || !player.IsOpen) return;
            long total = row.Item.DurationMs > 0 ? row.Item.DurationMs : Math.Max(1, player.LengthMs());
            long ms = (long)(ratio * total);
            try
            {
                string mode = player.Mode();
                if (mode == "playing" || mode == "seeking")
                {
                    player.PlayFrom(ms);
                    row.IsPlaying = true;
                }
                else
                {
                    player.SeekTo(ms);
                }
            }
            catch (Exception ex)
            {
                ShowBanner("定位播放进度失败：" + ex.Message, BannerKind.Error, 0);
                return;
            }
            row.PositionMs = ms;
            row.Progress = ratio;
            row.Invalidate();
        }

        private void StopPlayback()
        {
            try { player.Close(); } catch { }
            if (currentRow != null && !currentRow.IsDisposed)
            {
                currentRow.IsCurrent = false;
                currentRow.IsPlaying = false;
                currentRow.PositionMs = 0;
                currentRow.Progress = 0;
                currentRow.Invalidate();
            }
            currentRow = null;
        }

        // ------------------------------------------------------------------ 行操作

        private void OnRowRename(RecordingRow row)
        {
            using (InputDialog dlg = new InputDialog("重命名录音", "输入新的录音名称：", row.Item.Name))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string name = dlg.Value;
                if (name.Length == 0 || name == row.Item.Name) return;
                if (row == currentRow) StopPlayback();
                try
                {
                    store.Rename(row.Item, name);
                }
                catch (Exception ex)
                {
                    ShowBanner("重命名失败：" + ex.Message, BannerKind.Error, 0);
                    return;
                }
                row.Invalidate();
                ShowBanner("已重命名为「" + row.Item.Name + "」", BannerKind.Success, 3000);
            }
        }

        private void OnRowSaveAs(RecordingRow row)
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "导出录音";
                dlg.Filter = "WAV 音频 (*.wav)|*.wav";
                dlg.FileName = RecordingStore.SanitizeName(row.Item.Name) + ".wav";
                dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (!string.Equals(Path.GetFullPath(dlg.FileName), Path.GetFullPath(row.Item.FilePath), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(row.Item.FilePath, dlg.FileName, true);
                    }
                    ShowBanner("已导出到：" + dlg.FileName, BannerKind.Success, 4500);
                }
                catch (Exception ex)
                {
                    ShowBanner("导出失败：" + ex.Message, BannerKind.Error, 0);
                }
            }
        }

        private void OnRowReveal(RecordingRow row)
        {
            try
            {
                if (File.Exists(row.Item.FilePath))
                {
                    Process.Start("explorer.exe", "/select,\"" + row.Item.FilePath + "\"");
                }
                else
                {
                    OpenFolder(store.Dir);
                }
            }
            catch (Exception ex)
            {
                ShowBanner("无法打开文件夹：" + ex.Message, BannerKind.Error, 0);
            }
        }

        private void OnRowDelete(RecordingRow row)
        {
            using (ConfirmDialog dlg = new ConfirmDialog("删除录音",
                "确定要删除「" + row.Item.Name + "」吗？\r\n音频文件将从磁盘永久删除，无法恢复。", "删除"))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }
            if (row == currentRow) StopPlayback();
            try
            {
                store.Delete(row.Item);
            }
            catch (Exception ex)
            {
                ShowBanner("删除失败：" + ex.Message, BannerKind.Error, 0);
                return;
            }
            RefreshLibrary();
            ShowBanner("录音已删除", BannerKind.Success, 2500);
        }

        // ------------------------------------------------------------------ 自动化测试钩子（仅 /define:AUTOTEST 编译时存在）

#if AUTOTEST
        private string autoDir;
        private readonly List<int> autoDelays = new List<int>();
        private readonly List<Action> autoActions = new List<Action>();
        private Timer autoTimer;
        private int autoIndex;
        private int autoRemain;
        private readonly StringBuilder autoLog = new StringBuilder();

        internal void EnableAutoTest(string dir)
        {
            autoDir = dir;
            Directory.CreateDirectory(dir);
            QueueStep(1300, delegate
            {
                Shot("01-idle");
                Log("devices=" + (deviceCombo.Items.Count - 1) + " selectedDevice=" + deviceCombo.SelectedIndex + " format=" + formatCombo.SelectedIndex + " state=" + state);
            });
            QueueStep(100, delegate
            {
                Form p = formatCombo.DebugOpenPopupForTest();
                Application.DoEvents();
                Log("popup-open=" + (p != null && !p.IsDisposed));
                formatCombo.SelectFromPopup(1);
                Application.DoEvents();
                Log("fmt-after-select=" + formatCombo.SelectedIndex + " label=" + formatCombo.SelectedItem);
                formatCombo.SelectedIndex = 0;
            });
            QueueStep(100, delegate
            {
                StartRecording();
                Log("after-start state=" + state + " banner=" + (banner.Visible ? banner.Text : "-"));
            });
            QueueStep(2600, delegate
            {
                Shot("02-recording");
                Log("recording state=" + state + " elapsed=" + (recorder != null ? recorder.ElapsedMs : -1) + " rms=" + (recorder != null ? recorder.GetRms() : -1) + " timer=" + lblTimer.Text + " rate=" + (recorder != null ? recorder.SampleRate : -1) + " ch=" + (recorder != null ? recorder.Channels : -1));
            });
            QueueStep(100, delegate
            {
                OnToggleClick(null, EventArgs.Empty);
                Log("paused state=" + state + " elapsed=" + (recorder != null ? recorder.ElapsedMs : -1));
            });
            QueueStep(900, delegate
            {
                Log("paused-t1 elapsed=" + (recorder != null ? recorder.ElapsedMs : -1));
                Shot("03-paused");
            });
            QueueStep(700, delegate
            {
                Log("paused-t2 elapsed=" + (recorder != null ? recorder.ElapsedMs : -1));
                OnToggleClick(null, EventArgs.Empty);
                Log("resumed state=" + state);
            });
            QueueStep(1500, delegate
            {
                Log("before-stop elapsed=" + (recorder != null ? recorder.ElapsedMs : -1));
                OnStopClick(null, EventArgs.Empty);
                string info = "stopped state=" + state + " rows=" + rows.Count;
                if (rows.Count > 0)
                {
                    RecordingItem it = rows[0].Item;
                    info += " name=" + it.Name + " dur=" + it.DurationMs + " bytes=" + it.SizeBytes + " rate=" + it.SampleRate + " ch=" + it.Channels;
                }
                Log(info);
            });
            QueueStep(600, delegate
            {
                Shot("04-saved");
                if (rows.Count > 0) OnRowPlay(rows[0]);
            });
            QueueStep(1800, delegate
            {
                Shot("05-playing");
                Log("play mode=" + (player.IsOpen ? player.Mode() : "closed") + " pos=" + (player.IsOpen ? player.PositionMs() : -1) + " rowPlaying=" + (rows.Count > 0 && rows[0].IsPlaying));
            });
            QueueStep(100, delegate
            {
                if (rows.Count > 0) OnRowPlay(rows[0]);
            });
            QueueStep(500, delegate
            {
                Log("play-paused mode=" + (player.IsOpen ? player.Mode() : "closed") + " pos=" + (player.IsOpen ? player.PositionMs() : -1));
                Shot("06-play-paused");
            });
            QueueStep(600, delegate
            {
                Log("play-paused-later pos=" + (player.IsOpen ? player.PositionMs() : -1));
                if (rows.Count > 0) OnRowPlay(rows[0]);
            });
            QueueStep(600, delegate
            {
                Log("play-resumed mode=" + (player.IsOpen ? player.Mode() : "closed") + " pos=" + (player.IsOpen ? player.PositionMs() : -1));
                if (rows.Count > 0) OnRowSeek(rows[0], 0.5);
            });
            QueueStep(600, delegate
            {
                Log("after-seek mode=" + (player.IsOpen ? player.Mode() : "closed") + " pos=" + (player.IsOpen ? player.PositionMs() : -1));
                AutoRenameFirst("产品访谈录音");
                Shot("07-library");
            });
            QueueStep(200, delegate
            {
                StopPlayback();
                formatCombo.SelectedIndex = 1;
                StartRecording();
                Log("second-start state=" + state + " rate=" + (recorder != null ? recorder.SampleRate : -1) + " ch=" + (recorder != null ? recorder.Channels : -1));
            });
            QueueStep(1400, delegate
            {
                OnStopClick(null, EventArgs.Empty);
                string info = "second-stopped rows=" + rows.Count;
                if (rows.Count > 0)
                {
                    RecordingItem it = rows[0].Item;
                    info += " top=" + it.Name + " dur=" + it.DurationMs + " rate=" + it.SampleRate + " ch=" + it.Channels + " bytes=" + it.SizeBytes;
                }
                Log(info);
                AutoDeleteRow(0);
                formatCombo.SelectedIndex = 0;
                Log("after-delete rows=" + rows.Count + " first=" + (rows.Count > 0 ? rows[0].Item.Name : "-"));
            });
            QueueStep(500, delegate
            {
                Shot("08-library-renamed");
                // 边界检查：清空后空状态
                AutoDeleteAll();
                Log("after-delete-all rows=" + rows.Count + " emptyVisible=" + lblEmpty.Visible);
                Shot("09-empty");
            });
            QueueStep(400, delegate
            {
                FinishAutoTest();
            });
        }

        private void QueueStep(int delayMs, Action action)
        {
            autoDelays.Add(delayMs);
            autoActions.Add(action);
        }

        private void AutoRenameFirst(string newName)
        {
            if (rows.Count == 0) return;
            RecordingRow row = rows[0];
            if (row == currentRow) StopPlayback();
            try
            {
                store.Rename(row.Item, newName);
                row.Invalidate();
                Log("renamed -> " + row.Item.Name + " exists=" + File.Exists(row.Item.FilePath));
            }
            catch (Exception ex)
            {
                Log("rename-error " + ex.Message);
            }
        }

        private void AutoDeleteRow(int index)
        {
            if (index < 0 || index >= rows.Count) return;
            RecordingRow row = rows[index];
            if (row == currentRow) StopPlayback();
            try
            {
                store.Delete(row.Item);
                RefreshLibrary();
            }
            catch (Exception ex)
            {
                Log("delete-error " + ex.Message);
            }
        }

        private void AutoDeleteAll()
        {
            StopPlayback();
            foreach (RecordingRow row in new List<RecordingRow>(rows))
            {
                try { store.Delete(row.Item); } catch { }
            }
            RefreshLibrary();
        }

        private void Log(string line)
        {
            autoLog.AppendLine(line);
        }

        private void Shot(string name)
        {
            try
            {
                Invalidate(true);
                Application.DoEvents();
                using (Bitmap bmp = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    bmp.Save(Path.Combine(autoDir, name + ".png"));
                }
                Log("shot=" + name);
            }
            catch (Exception ex)
            {
                Log("shot-error " + name + " " + ex.Message);
            }
        }

        private void FinishAutoTest()
        {
            try { File.WriteAllText(Path.Combine(autoDir, "autotest.log"), autoLog.ToString(), Encoding.UTF8); } catch { }
            Close();
        }

#endif

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                int one = 1;
                DwmSetWindowAttribute(Handle, 20, ref one, 4);
            }
            catch { }
#if AUTOTEST
            if (autoDir == null) return;
            autoTimer = new Timer();
            autoTimer.Interval = 100;
            autoTimer.Tick += delegate
            {
                if (autoIndex >= autoActions.Count) { autoTimer.Stop(); return; }
                if (autoRemain > 0) { autoRemain -= 100; return; }
                Action act = autoActions[autoIndex];
                autoIndex++;
                if (autoIndex < autoDelays.Count) autoRemain = autoDelays[autoIndex];
                try { act(); }
                catch (Exception ex) { Log("step-error " + ex.Message); }
            };
            autoRemain = autoDelays[0];
            autoTimer.Start();
#endif
        }
    }
}
