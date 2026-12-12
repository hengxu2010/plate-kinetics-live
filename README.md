# Plate Kinetics Live (BMG Omega)

**English** · [中文](#中文说明)

Plate Kinetics Live is a Windows program for BMG LABTECH plate readers run by the Omega control software (verified:
FLUOstar Omega with Omega 6.20 and 6.40). While the reader measures, it **reads** (never writes or locks) the files the
Omega software writes, draws each well's kinetic curve live, and saves every run as a record (`.pkd`) and an Excel
workbook. The analysis page is the same as the website Plate Kinetics Analysis (link below).

## Links

| What | Address |
| --- | --- |
| Download the latest version (installer and portable zip) | https://github.com/hengxu2010/plate-kinetics-live/releases/latest |
| All versions and what changed | https://github.com/hengxu2010/plate-kinetics-live/releases |
| Report a problem or ask a question | https://github.com/hengxu2010/plate-kinetics-live/issues |
| The analysis website (the same analysis page, in the browser) | https://kinetics.synsaa.com/ |
| Plate Kinetics Analysis: the analysis page and its Windows desktop program | https://github.com/hengxu2010/plate-kinetics-analysis |
| Project home page | https://synsaa.com/ |

![Overview: three readers - one measuring, one idle, one interrupted by a restart of the PC - with live curves and positive wells](docs/images/overview.png)

![Analysis of a run: plate with curve thumbnails, kinetic curves and per-well parameters](docs/images/analysis.png)

<sub>Screenshots with simulated data.</sub>

## Features

- **Live curves** for every reader on the PC (Omega, Omega2, ...), updated as each cycle is read; positive wells,
  earliest rise and progress at a glance.
- **Run records**: every run is saved as a `.pkd` file and an Excel workbook in `PlateKineticsLive-data\Experiments\`,
  also when the PC restarted or the Omega software was closed during the run (gaps are filled from Omega's own files).
- **Analysis**: sample names, groups, thresholds, lag time / T50 / max fluorescence per well, group statistics, export.
- **Plate views**: each well's value at a chosen time, heat maps of lag time, T50 and the other parameters, positive
  and negative wells.
- **Background service** (installed version): records from boot without a window or a login; tray notifications when a
  run finishes, stops early or is interrupted.
- **Automatic backup** (off until a folder is chosen): experiment files, layouts and settings to another disk, a USB
  disk or a network folder, once a day and after every run; "Restore from backup" puts back a missing experiment.
- **Settings center**: every setting in one place, searchable, each with what it does; export and import.
- **Updates that put the whole earlier version back** (program and page) when the new one does not run; it goes on
  recording.
- **Safe for the instrument**: never controls the reader, never changes the Omega software's files.
- **No network use by default**: the web server listens on `127.0.0.1:47815` only; no usage statistics. The one
  outgoing connection is the update check (About > "Check for updates", automatic only when turned on): it asks
  GitHub for the latest release and runs a downloaded installer only when its SHA-256 matches the published one.
- English and Chinese interface.

> For research use only, not for diagnostic use. Developed independently; not affiliated with or endorsed by
> BMG LABTECH. This repository contains no BMG program, library, manual or data file; it needs your own licensed
> installation of the Omega software. BMG LABTECH, Omega, FLUOstar and MARS are trademarks of BMG LABTECH GmbH, used
> here only to say whose software's files the program reads. See [help/NOTICE.txt](help/NOTICE.txt).

## Download

Ready-made builds are on the [Releases](https://github.com/hengxu2010/plate-kinetics-live/releases) page:

| File | Use |
|---|---|
| `PlateKineticsLive-Setup.exe` | Installer (run as administrator). Installs to `C:\Program Files\Plate Kinetics Live (BMG)` with the background service |
| `PlateKineticsLive-portable.zip` | Portable: unzip, run `PlateKineticsLive.exe`; records while its window is open |
| `SHA256SUMS.txt` | SHA-256 of every file of the release (the in-program update checks the installer against it) |

The installer also offers "Analysis only" (no service, no tray, no data folder: the window that opens .pkd files,
older .pkproj project files too, for PCs without an instrument). The analysis page alone as a desktop program is
Plate Kinetics Analysis, released with the website's page in
[plate-kinetics-analysis](https://github.com/hengxu2010/plate-kinetics-analysis).

Requires Windows 10/11 (the .NET Framework 4.8 and the WebView2 Runtime are part of Windows).

## Use

Install it on the PC with the Omega software and open it. When a measurement starts, the program finds the run and
shows its curves. Use `--bmg-root <folder>` when the Omega software is not in its default location. The full manual
is [help/index.html](help/index.html) (also under *Help* in the program).

## Build

Needs Windows 10/11 and the [.NET SDK](https://dotnet.microsoft.com/download) (6 or later, for building only).
Nothing is downloaded: the WebView2 DLLs are in `vendor\webview2\` (signed by Microsoft, version 1.0.4370.26).

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Output in `dist\`: `PlateKineticsLive-Setup.exe` and `PlateKineticsLive-portable.zip`. Options: `-Version <a.b.c.d>`;
`-Offline` also makes an offline package (put Microsoft's .NET 4.8 and WebView2 offline installers in `redist\` first).

| Folder | Contents |
|---|---|
| `src\Bmg\` | Reading Omega's data files and databases, building the run records |
| `src\Common\` | Window (WebView2), local web server, service, tray, data folder, `.pkd` and Excel files |
| `src\Setup\` | The installer (install, update, move, uninstall) |
| `web\` | The interface: the analysis page `PlateKineticsAnalysis.html` and its shell (`shell.js`, `shell.css`, `live.js`) |
| `help\` | Manual and licence texts (installed as `Help\`) |
| `vendor\webview2\` | Microsoft WebView2 SDK DLLs and their licence |
| `tools\make-icon.ps1` | Draws the program icon `src\app.ico` |

## How to cite

When results obtained with the program go into a paper or a report, please cite it like this, with the version you
used in place of X.Y.Z (About shows it):

> hx_mao (2026). Plate Kinetics Analysis (Version X.Y.Z) [Computer software]. https://doi.org/10.13140/RG.2.2.10226.06081

Plate Kinetics Analysis is the analysis page that all the programs share.

## License

MIT, see [LICENSE](LICENSE). Third-party components (Microsoft WebView2 SDK, SheetJS) keep their own licences, see
[help/THIRD-PARTY-NOTICES.txt](help/THIRD-PARTY-NOTICES.txt).

---

## 中文说明

Plate Kinetics Live 是 Windows 程序，给用 Omega 控制软件的 BMG LABTECH 读板仪用（已验证 FLUOstar Omega，Omega 6.20 和 6.40）。
测量时它**只读** Omega 写下的数据文件，实时画出每个孔的动力学曲线，并把每次实验自动存成 `.pkd` 记录和 Excel 表。
界面有中文和英文。

### 链接

| 是什么 | 网址 |
| --- | --- |
| 下载最新版（安装版和便携版） | https://github.com/hengxu2010/plate-kinetics-live/releases/latest |
| 所有版本和每版改了什么 | https://github.com/hengxu2010/plate-kinetics-live/releases |
| 报告问题、提问 | https://github.com/hengxu2010/plate-kinetics-live/issues |
| 分析网站（同一个分析页面，在浏览器里用） | https://kinetics.synsaa.com/ |
| Plate Kinetics Analysis：分析页面和它的 Windows 桌面程序 | https://github.com/hengxu2010/plate-kinetics-analysis |
| 项目总页面 | https://synsaa.com/ |

![总览（中文界面）：三台读板仪，一台测量中、一台空闲、一台因电脑重启而中断，实时曲线和阳性孔](docs/images/overview-zh.png)

<sub>截图为模拟数据。</sub>

### 功能

- **实时曲线**：这台电脑上的每台读板仪（Omega、Omega2……）都有，每读完一轮就更新；阳性孔、最早起峰和进度一眼看到。
- **实验记录**：每个实验存成一个 `.pkd` 文件和一个 Excel 表，放在 `PlateKineticsLive-data\Experiments\` 里；测量中电脑重启或
  Omega 软件被关掉也一样（缺的读数从 Omega 自己的文件里补回）。
- **分析**：样品名称、分组、阈值，每孔的起峰时间 / T50 / 最大荧光，分组统计，导出。
- **孔板的几种看法**：每个孔在某一时间的数值，起峰时间、T50 等参数的热图，阳性 / 阴性。
- **后台服务**（安装版）：开机就记录，不用开窗口，不用登录；实验完成、提前停止或中断时托盘弹出通知。
- **自动备份**（选了备份文件夹才开始）：实验文件、孔板布局和设置备份到另一块硬盘、U 盘或网络文件夹，每天一次，每个实验结束后
  再备一次；“从备份恢复”把丢失的实验放回来。
- **设置中心**：所有设置在一个地方，可以搜索，每一项都写着是做什么的；可以导出和导入。
- **更新失败时整套换回原来的版本**（程序和页面），照常记录。
- **对仪器安全**：不控制仪器，不改 Omega 软件的文件。
- **默认不联网**：网页服务只开在本机 `127.0.0.1:47815`，没有使用统计。唯一的外连是检查更新（“关于”里点“检查更新”，或自己打开了
  自动检查）：向 GitHub 查询最新版本，下载的安装程序和发布页公布的 SHA-256 一致才运行。
- 中文和英文界面。

### 下载、使用、编译

- **下载**：在 [Releases](https://github.com/hengxu2010/plate-kinetics-live/releases) 页面。`PlateKineticsLive-Setup.exe`
  是安装版（管理员权限，带开机自动记录的后台服务）；`PlateKineticsLive-portable.zip` 是便携版（解压运行，窗口开着时记录）。
- **使用**：装在有 Omega 软件的电脑上，开始测量后程序自动找到实验并显示曲线。Omega 不在默认位置时用 `--bmg-root <文件夹>`。
  详细说明见程序里的"帮助"或 [help/index.html](help/index.html)。
- **编译**：装好 .NET SDK 后运行 `powershell -ExecutionPolicy Bypass -File build.ps1`，成品在 `dist\`。不需要联网下载任何包。

### 怎么引用

用本程序得到的结果写进论文或报告时，请这样引用，把 X.Y.Z 换成你用的版本号（“关于”里有）：

> hx_mao (2026). Plate Kinetics Analysis (Version X.Y.Z) [Computer software]. https://doi.org/10.13140/RG.2.2.10226.06081

Plate Kinetics Analysis 是所有程序共用的分析页面。

> 仅供科研使用，不用于临床诊断。本项目独立开发，与 BMG LABTECH 无关，也没有得到它的认可。本仓库不含 BMG 的任何程序、
> 库文件、说明书或数据文件，使用时需要你自己合法安装的 Omega 软件。BMG LABTECH、Omega、FLUOstar、MARS 是 BMG LABTECH GmbH
> 的商标，这里只用来说明本程序读取哪个软件的文件。许可证：MIT。
