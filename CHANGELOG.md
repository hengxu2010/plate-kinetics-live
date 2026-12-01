# Changelog

**English** · [中文](#更新记录)

The main changes of each released version, newest first. Since 3.21.1 the recording program (Plate Kinetics Live),
the desktop analysis program (Plate Kinetics Analysis) and the analysis page share **one version number**; before,
the programs counted 2.x and the page 3.x (both are given below). Downloads: the
[Releases](https://github.com/hengxu2010/plate-kinetics-live/releases) page, each with its `SHA256SUMS.txt`.

## 3.23.1 - not released yet

- **A narrow window** (for example a laptop at 200 %): the list of datasets stays a narrow strip at the left and opens
  over the page, so the plate and the curves stay side by side; it closes when a dataset is picked, on a click
  elsewhere or with Escape. In a wide window the list stays open beside the page as before.

## 3.23.0 - 2026-12-01

- **Settings center**: every setting in one place, searchable, each with what it does, a mark when changed and Reset;
  export and import. Instrument programs: move the data folder, archive of old experiments, notifications by kind with
  quiet hours, proxy and offline mode. A start page; the Fluent look in light, dark and high contrast; find (Ctrl+F),
  print (Ctrl+P), right-click menus and keys you can change.
- **Automatic backup** (off until a folder is chosen): experiment files, layouts and settings to another disk, a USB
  disk or a network folder, once a day and after every run; every copy read back and compared; earlier copies kept 14
  days; "Restore from backup" puts back a missing experiment.
- **Updates put back the whole earlier version** (program, libraries and page) when the new one does not run - never
  the old program with the new page.
- **Desktop saving** asks when a project or experiment file was changed elsewhere since it was opened; projects are
  written power-safely with the version before kept.
- **Missing readings** of the CFX program are named in the experiment file, its workbook and on the instrument's card.
- **Support file** without experiments: experiment names, operators, users and serial numbers replaced by marks.
- **Tray**: its icon shows the state (measuring, warning, error); a line per instrument; Settings, About, updates and
  the log folder in its menu.
- Page: a stray click never overwrites or drops anything; command palette (Ctrl+K), F1, Ctrl+comma, Ctrl+Tab, 100
  steps of undo; easier to read and to hit (contrast 4.5:1, 24 px targets, high contrast, "Loading" at the start); a
  short tour the first time; About lists what changed by version.

## 3.22.0 - 2026-11-30

- Save saves the dataset in front into its own file; the arrow beside Save: Save as…, Save all, Save all in one
  project file….
- "●" marks every dataset holding something that is in no file; closing asks only when something would be lost.
- A project is never saved over an experiment file, and one too large to be opened again is not made.

## 3.21.1 - 2026-11-30

- One version number for the page, the desktop program and the instrument programs (the build takes it from the page;
  never a date).
- In the instrument programs the list of datasets is the page's own: close all or the others, file names or the names
  saved inside; the page's Analysis settings; .pkd opened from the import too.

## Page 3.21.0 - 2026-11-29

- "Skip empty wells" and "Data range only" for picking wells and showing the plate.
- Save says whether everything is saved; plate layouts exported to a file and imported from one; all datasets closed
  at once.
- The shared code knows a third recording program, for Bio-Rad CFX Manager (released separately).

## 2.11.0 (page 3.20.0, Plate Kinetics Analysis 3.20.0) - 2026-11-29

- **One file type, `.pkd`**, for experiments and projects (was `.pk`, `.json`, `.pkproj`): at their first start the
  recording programs rename the `.pk` files of their Experiments folder in place (only the name changes); older project
  files still open and are saved as `.pkd`.
- An experiment opened alone saves its analysis into its own file (the raw data byte for byte).
- New plate layout: a plate without data that keeps names, groups and every grouping layer; saved layouts keep every
  layer and go to the next experiment of an instrument.
- The datasets are listed in a side bar (drag to sort).

## 2.10.0 (page 3.19.0, Plate Kinetics Analysis 3.19.0) - 2026-11-29

A safety and reliability round:
- Updates: only the release's own installer, from GitHub, with its published SHA-256, held from the check until it
  runs; the automatic check is off by default for the recording program.
- Installer: never switches a measuring PC to analysis only; puts the service back on any failure.
- Files and local server: limits for JSON, zip and XML input; a failed final save is retried; connection and header
  limits.
- Recording: a run open when the PC or the instrument software crashed ends as interrupted; the watchdog forgives
  standby.
- Page: a stray click moves nothing; exports follow the wells and layers chosen; formulas in CSV exports are made
  harmless.

## 2.9.0 (Plate Kinetics Analysis 3.18.0) - 2026-11-28

- **Plate Kinetics Analysis**, the analysis page as a desktop program of its own, updated from GitHub.
- The installer offers "Analysis only" (no service, no data folder).

## Page 3.17.0 - 3.17.1 - 2026-11-28

- Plate layouts exported as SVG, PNG, PDF and Excel; a PDF report; spliced runs as one curve; a better notes editor.

## 2.7.0 - 2.7.2 (page 3.15.0 - 3.16.1) - 2026-11-27

- Analysis page: split plate, comparison subdivision, cross table with mean ± SD and chosen parameters.

## 2.6.0 (page 3.13.0) - 2026-11-27

- Grouping layers; a save of the analysis is refused when it was made on an older revision (two people never overwrite
  each other silently).

## 2.2.1 - 2026-11-25

- First public release of Plate Kinetics Live (BMG Omega): live curves and run records for BMG plate readers run by
  the Omega software, the background service, the installer and the manual. Then: protocol details, splicing runs of
  one plate (page 3.11.0), saving back to the same file (page 3.12.0).

Versions before 2.2.1 were named SAAControl and not published.

---

## 更新记录

每个发布版本的主要变化，新的在前。从 3.21.1 起，记录程序（Plate Kinetics Live）、桌面分析程序（Plate Kinetics Analysis）和分析页面用**同一个版本号**；以前程序是 2.x、页面是 3.x（下面两个都写）。下载：[Releases](https://github.com/hengxu2010/plate-kinetics-live/releases) 页面，每个版本附 `SHA256SUMS.txt`。

### 3.23.1（还没发布）

- **窗口较窄时**（比如笔记本 200% 缩放）：数据集列表收成左边一条窄边，点开时浮在页面上面，孔板和曲线保持左右并排；选好数据集、
  点别处或按 Esc 就收回。宽窗口照旧，列表一直展开在左边。

### 3.23.0 - 2026-12-01

- **设置中心**：所有设置集中在一处，能搜索，每项写明作用，改过的有标记、能恢复默认；能导出和导入。仪器程序：能搬数据文件夹、
  归档旧实验、按类别通知并可设免打扰时段、代理和离线模式。开始页；Fluent 风格的浅色、深色和高对比度；查找（Ctrl+F）、打印
  （Ctrl+P）、右键菜单、可以改的快捷键。
- **自动备份**（选了文件夹才开）：实验文件、布局和设置每天一次、每个实验结束后备份到另一块盘、U 盘或网络文件夹；每份读回核对；旧的副本留 14 天；"从备份恢复"能找回缺了的实验。
- **更新失败时整套退回旧版**（程序、库和页面），不会出现旧程序配新页面。
- **桌面版保存**：文件打开以后被别处改过时先问；项目文件防断电写入，保留上一版。
- CFX 程序**漏掉的读数**写进实验文件、Excel 和仪器卡片。
- **支持文件**不含实验时，实验名、操作人、用户名和序列号换成记号。
- **托盘**：图标显示状态（在测、提醒、出错），每台仪器一行，菜单里有设置、关于、检查更新、日志文件夹。
- 页面：误点不会覆盖或丢东西；命令面板（Ctrl+K）、F1、Ctrl+逗号、Ctrl+Tab，撤销 100 步；更好认、更好点（对比度 4.5:1、24 像素点击区、高对比度、启动时"正在加载"）；第一次使用有简短引导；"关于"里按版本列出变化。

### 3.22.0 - 2026-11-30

- "保存"只把当前数据集存进它自己的文件；保存旁边的箭头：另存为…、全部保存、全部存成一个项目文件…。
- 有没存内容的数据集前面有"●"；关闭时只有真会丢东西才问。
- 不会用项目覆盖实验文件，也不会存出打不开的大项目。

### 3.21.1 - 2026-11-30

- 页面、桌面程序和仪器程序用同一个版本号（打包时取页面上的号，从不用日期）。
- 仪器程序里的数据集列表就是页面自己的：全部关闭或关闭其他、显示文件名或文件里存的名字；页面自己的分析设置；导入也能打开 .pkd。

### 页面 3.21.0 - 2026-11-29

- 选孔和显示孔板时可以"跳过空孔"、"只显示有数据的范围"。
- "保存"会说是不是全都存好了；布局能导出到文件、从文件导入；一次关闭所有数据集。
- 共用代码认识第三个记录程序（Bio-Rad CFX Manager 用，单独发布）。

### 2.11.0（页面 3.20.0，Plate Kinetics Analysis 3.20.0）- 2026-11-29

- **只用一种文件 `.pkd`**，实验和项目都是（以前是 `.pk`、`.json`、`.pkproj`）：记录程序第一次启动时把 Experiments 里的 `.pk` 原地改名（只改名字）；旧项目文件照样能打开，保存成 `.pkd`。
- 单独打开的实验把分析存回它自己的文件（原始数据一个字节都不动）。
- 新建孔板布局：没有数据的孔板，保留名字、分组和所有分组层；存下的布局保留所有分组层，可以用于仪器的下一个实验。
- 数据集列在左边栏里（可以拖动排序）。

### 2.10.0（页面 3.19.0，Plate Kinetics Analysis 3.19.0）- 2026-11-29

一轮安全和可靠性改进：
- 更新：只装 GitHub 上这个发布自己的安装程序，SHA-256 要和发布公布的一致，从核对到运行一直锁住文件；记录程序默认不自动检查。
- 安装程序：不会把正在测量的电脑改成"只分析"；任何失败都把服务恢复。
- 文件和本机服务：JSON、zip、XML 输入有上限；最后一次保存失败会重试；连接数和请求头有上限。
- 记录：电脑或仪器软件崩溃时没结束的实验记为"中断"；看门狗不把睡眠当成卡死。
- 页面：误点不会移动东西；导出按选中的孔和分组层；CSV 导出里的公式会被处理成普通文字。

### 2.9.0（Plate Kinetics Analysis 3.18.0）- 2026-11-28

- **Plate Kinetics Analysis**：分析页面单独做成桌面程序，从 GitHub 更新。
- 安装程序可以选"只分析"（没有服务、没有数据文件夹）。

### 页面 3.17.0 - 3.17.1 - 2026-11-28

- 孔板布局导出成 SVG、PNG、PDF 和 Excel；PDF 报告；拼接的实验画成一条曲线；更好的备注编辑器。

### 2.7.0 - 2.7.2（页面 3.15.0 - 3.16.1）- 2026-11-27

- 分析页面：拆分孔板、比较的细分、交叉表（均值 ± SD 和选定的参数）。

### 2.6.0（页面 3.13.0）- 2026-11-27

- 分组层；基于旧版本做的分析保存会被拒绝（两个人不会悄悄覆盖对方）。

### 2.2.1 - 2026-11-25

- Plate Kinetics Live（BMG Omega）第一次公开发布：给用 Omega 软件的 BMG 读板仪实时画曲线、记录实验，后台服务、安装程序和说明书。之后加了：方案详情、同一块板的多次实验拼接（页面 3.11.0）、保存回同一个文件（页面 3.12.0）。

2.2.1 以前的版本叫 SAAControl，没有公开。
