# 声录 VoiceRecorder（单文件版）

零依赖、纯本地的 Windows 桌面录音工具：**只有一个 `VoiceRecorder.exe`**（约 88 KB），下载后双击即可使用。

- 不需要安装 Node / npm / Python / .NET SDK，也不需要联网
- 只依赖 Windows 10 / 11 自带的 .NET Framework 4.x 运行时
- 所有录音与配置都保存在 exe 所在目录，真正的"绿色单机小工具"

![录音中](docs/screenshots/recorder-recording.png)

## 功能

- **录制外部声音**：麦克风选择（含系统默认）、格式选择（48 kHz / 44.1 kHz × 单声道 / 立体声），关闭系统音效处理，录到真实输入
- **实时反馈**：滚动波形、电平条与 dB 读数、大号计时器
- **暂停 / 继续**：暂停期间不计入录音，继续后无缝接续写入同一个 WAV 文件
- **录音库**：列表播放、暂停、进度条点击跳转、双击或点铅笔重命名、另存为、在文件夹中显示、删除（二次确认）
- **异常安全**：WAV 头每 50 ms 持续回填，即使进程被强制结束，文件依然完整可播；录音库直接扫描目录，重启后自动出现
- **深色界面**：全自绘界面（波形、进度条、下拉框、弹窗），支持系统 DPI 缩放与深色标题栏

| 录音库播放 | 录音待机 |
| --- | --- |
| ![录音库](docs/screenshots/library-playing.png) | ![待机](docs/screenshots/recorder-idle.png) |

## 使用方式

1. 下载仓库根目录的 `VoiceRecorder.exe`，放到任意文件夹，双击运行
2. 在顶部选择麦克风和录音格式，点击「开始录音」
3. 录音中可「暂停 / 继续」，点击「停止并保存」后录音出现在下方录音库
4. 录音库中每一行支持：▶ 播放/暂停（再次点击）、拖动进度条跳转、✎ 重命名、⤓ 另存为、📁 打开所在位置、🗑 删除

> 首次使用时若无法录音，请检查 Windows「设置 → 隐私和安全性 → 麦克风」中是否允许桌面应用访问麦克风。

### 数据存放位置

```
VoiceRecorder.exe        程序本体（单文件）
recordings/              录音文件（PCM 16-bit WAV），与 exe 同目录，首次运行自动创建
config.ini               记住上次选择的麦克风与录音格式
```

若 exe 所在目录不可写（例如放在 `Program Files` 下），会自动改用 `%LOCALAPPDATA%\VoiceRecorder\`。

## 从源码构建

同样**不需要 npm 或任何第三方库**，只用 Windows 自带的 C# 编译器：

```bat
build.bat
```

`build.bat` 会调用 `%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，将 `src\` 下的源码编译为 `VoiceRecorder.exe`（约 1 秒完成）。应用图标 `app.ico` 已随仓库提交，由 `scripts\gen-icon.ps1` 生成。

## 项目结构

```
voice-recorder/
├── VoiceRecorder.exe          编译好的单文件程序（可直接运行）
├── build.bat                  一键构建脚本（仅使用系统自带 csc.exe）
├── app.manifest               清单：DPI 感知、asInvoker
├── app.ico                    应用图标
├── scripts/gen-icon.ps1       图标生成脚本（PowerShell + System.Drawing）
├── src/
│   ├── Program.cs             入口、图标加载
│   ├── MainForm.cs            主窗口：布局、状态机、录音库、播放控制、自动化测试钩子
│   ├── Controls.cs            自绘控件：圆角按钮、波形、电平条、状态胶囊、提示条、列表行、深色下拉框
│   ├── Dialogs.cs             重命名输入框、删除确认框
│   ├── Theme.cs               配色、字体、DPI 缩放、绘图与格式化工具
│   ├── AppEnv.cs              数据目录解析（绿色便携）、config.ini 读写
│   ├── Audio/
│   │   ├── WaveInRecorder.cs  WinMM waveIn 录音引擎（多缓冲 + 回调入队 + 流式写盘）
│   │   ├── MciPlayer.cs       MCI 播放控制（播放/暂停/恢复/定位/状态查询）
│   │   └── WavFile.cs         WAV 头构造、回填与信息解析
│   └── Storage/
│       └── RecordingStore.cs  录音目录扫描、命名、重命名、删除
└── docs/screenshots/          界面截图
```

## 技术说明

| 模块 | 实现 |
| --- | --- |
| 录音采集 | P/Invoke 调用 `winmm.dll` 的 `waveIn*` API，6 个 50 ms 缓冲循环复用；设备不支持所选格式时自动按候选格式降级 |
| 写盘 | 独立线程从阻塞队列取块追加写入 WAV，同时回填文件头长度，内存占用恒定 |
| 播放 | `mciSendString`（`waveaudio` 设备），支持进度查询、暂停/恢复与 `seek` / `play from` 定位 |
| 界面 | WinForms + GDI+ 全自绘，无第三方 UI 库；`DwmSetWindowAttribute` 启用深色标题栏 |
| 图标 | 无需资源文件，启动时从内嵌资源加载 `app.ico` |

## 已做的自动化验证

通过 `/define:AUTOTEST` 编译测试版（生产 exe 不包含测试代码），在本机用真实麦克风自动跑通全流程：

- 录音 4.8 秒 → 落盘 463 KB（48 kHz 单声道 16-bit 数据率精确吻合），波形/电平实时更新
- 暂停时计时冻结，继续后累计时长连续
- 切换 44.1 kHz 单声道、48 kHz 立体声分别录音成功（立体声数据率为单声道 2 倍）
- MCI 播放进度推进、暂停冻结、恢复继续、点击进度条跳转到 50% 位置
- 重命名（文件实际改名）、删除（文件删除 + 列表刷新 + 空状态展示）、下拉弹窗打开与选择

## 已知限制

- 仅支持 Windows 10 / 11（依赖系统自带 .NET Framework 4.x 与 WinMM）
- 录音格式为 WAV（未内置 MP3 编码）
- 不含全局快捷键、系统托盘（可后续按需添加）

## License

[MIT](LICENSE)
