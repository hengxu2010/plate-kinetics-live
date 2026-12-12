# Changelog

**English** · [中文](#更新记录)

The main changes of each released version, newest first. Since 3.21.1 the recording program (Plate Kinetics Live),
the desktop analysis program (Plate Kinetics Analysis) and the analysis page share **one version number**; before,
the programs counted 2.x and the page 3.x (both are given below). Downloads: the
[Releases](https://github.com/hengxu2010/plate-kinetics-live/releases) page, each with its `SHA256SUMS.txt`.

## 3.25.0 - 2026-12-13

A round of improvements to the whole program: the analysis, the statistics, the import, the plate, the charts, the
exports and reports, the recording program, the backup, the installer and the online view.

**Analysis**
- **No call for a well above the threshold from its first reading** (a fixed or negative-control threshold): it reads
  "Above threshold from the start", has no lag time and is left out of the positive rates, the group statistics and
  the tests (before: Positive, with the first reading as its lag time). Projects with such wells get other calls.
- **T50 lies on the rise to the maximum** (going back from the maximum): an early spike or a first reading above the
  level no longer gives a T50 at the first reading. A curve that crosses the level once keeps its T50.
- **"!" on numbers to read with care**: still rising when the run ended (Fmax, ΔF, T50, time to plateau), a baseline
  that is not flat, a lag time before the first reading, "Baseline × factor" without a baseline, a time window with
  fewer than 3 readings. The analysis settings name the wells and say what to change; exports have a column
  "Analysis notes".
- **Controls**: the negative and the positive control are chosen in the analysis settings (a group of any layer); the
  "Run check" line says how many control wells are positive and selects them. Choosing a negative control no longer
  changes the threshold method.
- **Inconclusive** (optional, off at first): a group with some positive replicates, but too few, is called
  Inconclusive instead of Negative.
- **Analysis presets**: named sets of analysis settings, applied in one step with Undo, kept in the settings file.
  "Use as defaults" no longer takes the time window or the cut-off time.

**Statistics**
- **"n too small" instead of "ns"** where the test could not reach 0.05 with these replicates and comparisons,
  whatever the values.
- Welch's t-test gives the **95% confidence interval** of the difference; copied and exported results name the test
  (exact or normal approximation) and the adjustment; a test without a result says why.
- **Comparison plot**: mean ± SD, mean ± SEM or median [range]; "Copy values" and CSV as one column per group (for
  Prism or Excel); a dot lights up its well; group statistics exports add CV, median, minimum and maximum.
- **Cross table: log SD50** (Spearman–Kärber) of a dilution series named by its groups, with its standard error.
- The Definitions and the manual describe the smoothing and the tests in full, in the same words.

**Import**
- Clock times like 0:30 are checked (hours:minutes or minutes:seconds); "Time unit" offers only what fits the column.
- **Import notes stay with the data**: saved with the project, written into exports and reports, shown again under
  "Import notes…"; the export notes give the file's date and size, the time of import and how the times were read.
- Each file says what it still needs; "Use for all files read the same way"; Ctrl+V adds a copied table or files;
  manual mapping shows the source sheet; a file that is no table says what it is.

**Plate and groups**
- **Paste layout** reads a list of wells copied from another plate (Ctrl+C) and can start at the selected well.
- Quick groups name a dilution series (1e-3, 1e-4 …); deleting a group, excluding, ungrouping, applying or pasting a
  layout have Undo in their message; "Ungrouped: n wells" selects them; the 96 / 384 switch can be undone.

**Charts, exports and reports**
- The chart's controls are under one **"Display options"** button; axis numbers are written alike.
- Figures: the export size in cm or px, the text size in pt, the title switched off or your own.
- **All datasets in one table** with several datasets; exports say whether curve values are raw or as plotted and
  carry the Name column where names say more than groups.
- Reports: the dataset and "page / pages" on every page, an optional "Organisation / laboratory" line, wide cross
  tables in blocks that fit the paper.

**The page everywhere**
- "Find a command" (Ctrl+K) in the gear menu and on the start page, finding more; keys on the start page no longer
  change the datasets behind it.
- Menus work with the keyboard; notes at 12 px; the Windows accent colour and contrast themes stay readable.
- A failure is said in plain words with what to do; in the programs the zip for whoever helps you is the
  **support file** everywhere.
- About says **how to cite** the program, with "Copy citation"; on the website Help and F1 open the manual's chapter.

**Plate Kinetics Live**
- The tile shows the last and the next reading and the next experiment planned; looking back is framed, with
  "Back to live"; a banner leads to where its problem is dealt with.
- When the background program does not answer, no advice to restart the PC: since when, that the instrument goes on,
  and "Restart the service…".
- **Backup**: the archived months too, only changed files read again, every copy checked once a week ("Check the
  backup now"); workbooks that waited for disk room are made once there is room.
- A file that cannot be opened, or a save that fails, says which file and why, in both languages.
- CFX and Archimed: a run whose readings cannot be read is said on its card; curves named by the channel's own dye.
- Laptops: a warning when closing the lid would stop the recording, and while a run measures on battery.

**Installing and updating**
- The installer and the uninstaller speak one language; uninstall never cuts a measuring run short; the desktop
  program can go back to the version before; a failed update says why; an update on a nearly full disk is refused
  before the recording pauses.

**Online view**
- "Sign out" asks first; the tab title and the app icon count the instruments that need a look; a PC that has not
  answered for a few minutes says "Delayed"; clearer messages for a busy network and for pages that are not ready.

**Wording**
- Chinese uses one word for one thing (数据集, 共享房间, 时间窗, 振幅 …); clearer English in settings and messages.

## 3.24.3 - 2026-12-04

- **Numbers in small wells**: in a heat map or "Wells: value at a time" on a 96-well plate the number fits its well;
  a low well (a laptop's window, layers stacked) shows the number alone, without the well's name above it.
- **The value at a time is kept** also when the time was typed, moved with the arrow keys or set by Replay (before:
  only a drag of the line was kept after a reload).
- **The white plate with stacked layers** keeps the switch "frames of every layer" under the plate.
- **Full screen** (F11 in the programs): a note with "Leave full screen (F11)" shows when it begins, and the program
  no longer starts in full screen because it was closed in it.

## 3.24.2 - 2026-12-04

- **The website has a new address**: https://kinetics.synsaa.com/ (and the home page https://synsaa.com/). The old
  address (tools.fow.mobi/kinetics/) was switched off the same day. The links in the programs, the manual and exported
  files point to the new one.

## 3.24.1 - 2026-12-04

(3.24.0 was on the website only, for a few hours; what it changed is part of this version.)

- **A new cover** while nothing is open: four ways to start (import, open, a new plate layout, the example), a picture of
  a plate, a place to drop files, the recent files, the first steps and what is new. The example opens only when it is
  chosen: four samples and two controls, four wells each, two layers. Until it is changed it is nobody's work: it is
  never saved by itself, and unsaved work that comes back takes its place.
- **The value at a time**: "Wells: value at a time" writes each well's value at one time into the well and colours it
  (one scale over the whole run, on the y-axis of the chart). Drag the line on the chart, type the time under the plate,
  or let "Replay" run it through the run. Also in the picture of the plate and in reports.
- **A white plate**: without "Group colours" the wells are white and their curves grey, so that the positive wells stand
  out. The screen only: groups, chart and exports keep their colours.
- **Heat maps**: the number of a well no longer lies over its name.
- **Selecting wells**: a drag that starts, passes or ends in the gap between two wells takes the well beside it; it no
  longer gets stuck (96, 384 and split plates).
- **"Skip empty wells"** is off at first; the choice is kept once it is made.
- **The analysis page**: "Import data" is the main button (the instrument programs keep "Export data"); the example says
  in one line that it is an example, with "Import my data" and "Clear example".

## 3.23.1 - 2026-12-01

- **A narrow window** (for example a laptop at 200 %): the list of datasets stays a narrow strip at the left and opens
  over the page, so the plate and the curves stay side by side; it closes when a dataset is picked, on a click
  elsewhere or with Escape. In a wide window the list stays open beside the page as before.
- **Fixes** (every setting and path checked):
  - Results: a well with fewer than 3 readings in the time window has no result ("Too few readings") instead of
    counting as negative in positive rates and tests; with two groups of the same name the control of the tests is the
    one chosen; the smoothing window is always odd, as it is calculated.
  - Exports and reports: PDF follows the paper size and orientation of the settings (also the plate layout and the
    print preview); reports draw groups hidden in the chart unless "Groups shown in the chart" is chosen, have their
    significance tests whenever ticked, and the group statistics of a plate without groups; the analysis settings say
    what was worked out (a threshold fallback, a blank not subtracted); printing the raw data keeps its note; the file
    name of the settings for every export; the plate layout in Excel without a legend when it is off; the Export window
    starts as its format is; the PNG labels say the resolution set; the comparison plot with Fisher's test exports.
  - Saving: saving a project file over datasets closed since it was read, and saving a multichannel experiment, ask
    first instead of dropping data;
    an edit made while saving stays unsaved; "Save all" in the instrument programs no longer skips an experiment in
    conflict; "Save as" after a conflict names and keeps the new file; the question before overwriting says whether the
    version before is kept ("Keep the version before");
    an experiment file dropped onto the desktop program can be saved; the page checks the checksum of the measured data;
    "Exported" only once the file was saved.
  - The page and the programs: Select all (menu, Ctrl+A) skips empty wells as the button does; Cut leaves the colours;
    the side bar's room decides the columns (also 1146-1240 px); the right-click menu in shared rooms; group numbers on
    the swatches; the keys shown are the keys set; the desktop program's own windows in the page's language.
  - Also: a manual proxy can be set; "Save as" with "All files" gives .pkd; clearing the recent files keeps the pinned
    ones; after a restart the desktop program still saves to the project's file (and F5 reads it again); "Save a copy
    of this dataset" never overwrites an open project file; "Bring back" of an archived month counts the experiments;
    skipped versions offered again are offered again; the log folder and the settings file open from a browser;
    "Last checked" of updates in the instrument programs; notes over 50,000 characters are said, not cut silently;
    "Colours…" Cancel puts the palette back; "New plate layout…" in the import window asks before dropping the files;
    a double-click in the list of datasets over the page renames; the experiment's own name for an experiment file.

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

### 3.25.0 - 2026-12-13

对整个程序的一轮改进：分析、统计、导入、孔板、图、导出和报告、记录程序、备份、安装和在线查看。

**分析**
- **从第一个读数起就高于阈值的孔不再给判定**（固定值或阴性对照阈值）：显示“一开始就高于阈值”，没有起峰时间，不计入阳性率、
  分组统计和检验（以前判为阳性，起峰时间是第一个读数）。有这种孔的旧项目，判定会变。
- **T50 取在升到最大值的那一段上**（从最大值往回找）：开头的尖峰或第一个读数偏高，不会再让 T50 落在第一个读数上。只穿过一次
  的曲线 T50 不变。
- **需要留意的数值标“!”**：实验结束时还在上升（Fmax、ΔF、T50、达到平台期时间）、基线不平稳、起峰时间早于第一个读数、
  “每孔基线 × 倍数”没有基线、时间窗里不到 3 个读数。分析设置里列出这些孔并说明该改什么；导出多一列“分析提示”。
- **对照**：在分析设置里选阴性对照和阳性对照（任一分组层的分组）；“对照检查”一行列出对照孔有几孔阳性，点一下选中它们。
  选阴性对照不再自动改阈值方式。
- **不确定**（可选，默认关闭）：有阳性复孔但不够判为阳性的组，判为“不确定”而不是阴性。
- **分析预设**：有名字的一套分析设置，一步套用、可撤销，保存在设置文件里。“设为默认值”不再带上时间窗和截止时间。

**统计**
- 复孔和比较次数使检验无论数值如何都达不到 0.05 时，写**“复孔太少”而不是“ns”**。
- Welch t 检验给出差值的 **95% 置信区间**；复制和导出的结果写明检验方法（精确值还是正态近似）和校正方法；没有结果的检验写明原因。
- **参数对比图**：可选均值 ± SD、均值 ± SEM 或中位数 [范围]；“复制数值”和 CSV 按每组一列（可直接用于 Prism 或 Excel）；
  指向点时对应的孔会高亮；导出的分组统计多了 CV、中位数、最小值和最大值。
- **交叉表：log SD50**（Spearman–Kärber 法），稀释系列按分组名读取，带标准误。
- “参数定义”和说明书用同样的文字写全了平滑方法和检验方法。

**导入**
- 会核对“0:30”这样的时间（时:分还是分:秒）；“时间单位”只列出适用的选项。
- **导入说明随数据保留**：存进项目文件，写进导出和报告，可以在“导入说明…”里再看；导出说明写出文件的日期和大小、导入时间和
  时间的读法。
- 每个文件标明还缺什么；“用于所有读法相同的文件”；Ctrl+V 加入复制的表格或文件；手动映射显示原表；不是表格的文件会说明是什么。

**孔板和分组**
- **粘贴孔板布局**能读取从另一块板复制（Ctrl+C）的孔列表，也可以从选中的孔开始放。
- 快速分组可按稀释梯度命名（1e-3、1e-4 …）；删除分组、排除、移出分组、套用或粘贴布局后提示里有“撤销”；“未分组：n 个孔”
  点一下即选中；96 / 384 切换可撤销。

**图、导出和报告**
- 图上方的控件收进一个**“显示选项”**按钮；同一根轴上的数字写法一致。
- 导出图片：尺寸可用 cm 或 px，文字大小按 pt，标题可关掉或自己填。
- 多个数据集可导出成**一张合并的表**；导出注明曲线数值是原始读数还是与图一致；孔名称比分组名多信息时带“名称”列。
- 报告：每页有数据集名称和“页码 / 总页数”，可加一行“单位 / 实验室”，太宽的交叉表分块排在纸上。

**页面通用**
- 齿轮菜单和开始页上有“查找命令”（Ctrl+K），能找到的更多；在开始页按键不再改动后面打开的数据集。
- 菜单可以用键盘操作；说明文字 12 px；Windows 强调色和对比度主题下都看得清。
- 出错时用平常话说明该怎么做；在程序里，给帮你的人的 zip 统一叫**支持文件**。
- “关于”里写了**怎样引用**本程序，并有“复制引用”；在网站上，“帮助”和 F1 打开说明书里对应的章节。

**Plate Kinetics Live**
- 仪器卡片显示上次和下次读数、下一个实验的安排；回看时有边框和“回到实时”；顶部提示条能直接打开处理问题的地方。
- 后台程序没有响应时不再建议重启电脑：说明从几点起、仪器照常测量，并提供“重启服务…”。
- **备份**：已归档的月份也备份，只重读改过的文件，每周核对一遍每一份（“立即核对备份”）；磁盘腾出空间后自动补上 Excel 文件。
- 打不开的文件、保存失败，都会用中英文说明是哪个文件、为什么。
- CFX 和 Archimed：读不了读数的实验在卡片上直接说明；曲线按实际通道的染料命名。
- 笔记本电脑：合上盖子会停止记录时提醒，实验测量时用电池也提醒。

**安装和更新**
- 安装和卸载只用一种语言；有仪器在测量时不会卸载；桌面程序也能退回上一个版本；更新失败会说明原因；磁盘快满时，更新在暂停记录之前就停下。

**在线查看**
- “退出”会先问一句；标签页标题和 App 图标显示需注意的台数；几分钟没有回应的电脑显示“数据延迟”；网络忙、页面没准备好时说明更清楚。

**用词**
- 中文一个东西只用一个词（数据集、共享房间、时间窗、振幅 …）；英文的设置和提示更自然。

### 3.24.3 - 2026-12-04

- **孔较小时的数字**：96 孔板的热图和“某一时间的数值”，数字按孔的大小调整；孔很矮时（笔记本窗口、分组层叠加）只显示数字，
  不再显示上面的孔名，也不会被切掉。
- **某一时间的数值会记住**：用输入、方向键或回放改的时间，刷新后也还在（以前只有拖动那条线才记住）。
- **白板加叠加**：孔板下面“显示所有分组层的框线”开关照常显示。
- **全屏**（程序里按 F11）：进入全屏时会提示，并有“退出全屏（F11）”按钮；程序启动时也不再因为上次是全屏而自动全屏。

### 3.24.2 - 2026-12-04

- **网站换了新网址**：https://kinetics.synsaa.com/（总页面 https://synsaa.com/）。旧网址（tools.fow.mobi/kinetics/）当天已停用。
  程序、说明书和导出文件里的链接都改成了新网址。

### 3.24.1 - 2026-12-04

（3.24.0 只在网站上放了几个小时，它的改动都并在这一版里。）

- **新的封面**（没有打开数据时）：四种开始方式（导入、打开、新建孔板布局、看示例）、一块孔板的图、拖放文件的地方、最近打开的文件、
  入门和新功能。示例只在选它时打开：四个样品和两个对照，各四个孔，两个分组层。没改过的示例不算任何人的工作：不会自动保存，
  找回没保存的工作时会让位。
- **某一时间的数值**：“孔内：某一时间的数值”把每个孔在某一时间的数值写在孔里，并按数值上色（整个实验用同一个色标，数值按曲线图
  的纵轴）。拖曲线图上的竖线、在孔板下面输入时间，或点“回放”让时间自动走。孔板图片和报告里也一样。
- **白板**：不勾“分组颜色”，孔是白的、曲线是灰的，阳性孔更容易看出来。只影响屏幕：分组、曲线图和导出的颜色不变。
- **热图**：孔里的数字不再和孔名叠在一起。
- **圈选孔**：拖动时从两个孔之间的缝开始、经过或停在缝里，算作旁边的孔，不再卡住（96、384 和分板）。
- **“跳过空孔”** 开始时不勾；自己选过以后会记住。
- **分析页**：“导入数据”是主按钮（仪器程序仍是“导出数据”）；示例用一行话说明自己是示例，旁边有“导入我的数据”和“清除示例”。

### 3.23.1 - 2026-12-01

- **窗口较窄时**（比如笔记本 200% 缩放）：数据集列表收成左边一条窄边，点开时浮在页面上面，孔板和曲线保持左右并排；选好数据集、
  点别处或按 Esc 就收回。宽窗口照旧，列表一直展开在左边。
- **修正**（逐项核对了每个设置和每条路径）：
  - 结果：时间窗口内不到 3 个读数的孔不再算作阴性（显示"读数太少"，不计入阳性率和检验）；两个同名分组时统计对照就是选中的那个；
    平滑窗口始终是奇数，和计算一致。
  - 导出和报告：PDF 按设置的纸张大小和方向（孔板布局和打印预览也一样）；报告除非选"图中显示的分组"，否则也画隐藏的分组，勾选了
    就带显著性检验，没有分组的孔板也有统计表；分析设置写实际用的方法（阈值退回、空白没扣）；打印原始数据保留说明；所有导出都用
    设置里的文件名；孔板 Excel 不要图例时就没有图例；导出窗口一打开就和格式对应；PNG 标注写实际分辨率；Fisher 检验时比较图能导出。
  - 保存：项目文件里有已关掉的数据集时，保存前先问；保存多通道实验文件前先问；不再悄悄丢数据；保存过程中的修改仍算未保存；仪器程序"全部保存"不再漏掉
    有冲突的实验；冲突后"另存为"写对并记住新文件；覆盖前的提示如实说明是否保留上一版（按"保留上一版"设置）；拖进桌面程序的实验文件能保存；网页检查测量数据的
    校验和；真正存好了才提示"已导出"。
  - 页面和程序：菜单和 Ctrl+A 的"全选"跳过空孔；剪切保留颜色；侧栏旁的空间决定两栏还是一栏（1146–1240 宽也并排）；协作房间里的
    右键菜单；分组色块带编号；显示的快捷键是设置的快捷键；桌面程序自己的窗口跟随页面语言。
  - 另外：能设置手动代理；"另存为"选"所有文件"也存成 .pkd；清除最近文件保留固定的；桌面程序重启后仍保存到项目原来的文件
    （F5 也能重新读取）；"保存数据集副本"不会覆盖打开着的项目文件；取回归档月份显示实际取回的实验数；重新提示跳过的版本真的会
    提示；浏览器里能打开日志文件夹和设置文件；仪器程序显示"上次检查更新"时间；备注超过 5 万字会提示，不再悄悄截掉；"颜色…"
    取消时配色恢复；导入窗口点"新建孔板布局…"前先问；浮动数据集列表里双击能改名；实验文件用实验自己的名字。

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
