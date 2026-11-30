# Contributing

**English** · [中文](#参与开发)

Thank you for helping. This page says how the code is laid out, how to build it, what a change must keep, and how
commits are written. Security problems: please do **not** open a public issue - see [SECURITY.md](SECURITY.md).

## Before you start

- Open an issue first for anything larger than a small fix, so we can agree on the way before you write it.
- **Never put real data into the repository or an issue**: no measurement files (`.pkd`, the instruments' own files,
  tables), no sample names, operators, instrument serial numbers, PC or user names. Make up an example. A pre-commit
  check on the maintainer's side refuses such files; please do not try to get around it.
- The programs run on PCs that record experiments lasting days. A change must never stop a recording, lose a reading
  or change raw data: the analysis is stored beside the raw readings, which are never rewritten.

## The code

| Where | What |
|---|---|
| `web/PlateKineticsAnalysis.html` | The analysis page - **one file**, used by the website, the desktop analysis program and the recording programs. Change it here only. |
| `web/shell.js`, `shell.css`, `live.js` | The recording program's shell around the page (overview, live plate, settings) |
| `src/Common/` | Shared C#: window (WebView2), local web server, service, tray, data folder, `.pkd` and Excel files, updater |
| `src/Bmg/` | Reading the BMG Omega software's files |
| `src/Setup/` | The installer |
| `help/` | The manual (Chinese and English) and the licence texts |

Conventions:
- C# targets the .NET Framework 4.8 (part of Windows), with **no NuGet package**: the only third-party binaries are the
  WebView2 SDK DLLs in `vendor/webview2/`. Do not add a dependency without asking first; any new one goes into
  `help/THIRD-PARTY-NOTICES.txt` with its version and licence.
- Files that start with "Pure ASCII source" stay ASCII: Chinese texts are written as `\u` escapes, each beside its
  English.
- Every text the user sees exists in Chinese and English, with the same words for the same things.
- A file the program reads from outside (an import, a `.pkd`, a workbook) is untrusted: limit its size and depth,
  never execute anything from it.
- Comments say what the code does and why, in plain words.

## Build and check

Windows 10/11 and the .NET SDK (6 or later, for building only); nothing is downloaded:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

A change is ready when:
- it builds with **no compiler warning**;
- the page and the shell still parse (`node --check web/live.js web/shell.js`), and the page works in a browser
  (open `web/PlateKineticsAnalysis.html`) and in the program's window;
- you tried what you changed in both languages, and at 100 % and 150 % display scaling when it is about the screen.

The maintainer's own tests (they use real instrument files, which stay private) and release checks run before a
change is merged; a change that needs a new test gets one there.

## Commits

One commit per finished, tested change. The message:

```
<part>: <what it does now, as the user sees it>

<optional: details - what changed and why, what was tested>
```

- `<part>` is where the change is: `Page`, `Shell`, `Live`, `Setup`, `Updater`, `BMG`, `Manual`, `Build`, `Docs`
  (several: name the main one), or a version for a release commit (`3.22.0: ...`).
- Write what is true after the change ("Save saves the dataset in front into its own file"), not "fix bug" or "update".
- English, present tense; no real data, PC or user names in the message either.
- Pull requests are reviewed by the maintainer before they are merged; the main branch is not pushed to directly by
  contributors.

A release adds its main changes to [CHANGELOG.md](CHANGELOG.md) (English and Chinese). The programs, the desktop
analysis program and the page share one version number, stamped into the page.

## License

By contributing you agree that your contribution is licensed under the [MIT License](LICENSE) of this repository.

---

## 参与开发

谢谢你帮忙。这一页说代码怎么组织、怎么编译、改动必须守住什么、提交信息怎么写。安全问题请**不要**发公开的 issue，看 [SECURITY.md](SECURITY.md)。

### 开始之前

- 比小修更大的改动，先开一个 issue，商量好做法再写。
- **绝不把真实数据放进仓库或 issue**：测量文件（`.pkd`、仪器自己的文件、表格）、样品名、操作人、仪器序列号、电脑名和用户名都不行，请编一个例子。维护者这边有提交前检查会拦这些文件，请不要绕过。
- 这些程序装在要记录好几天实验的电脑上。任何改动都不能让记录停下、丢读数或改原始数据：分析结果存在原始读数旁边，原始读数从不重写。

### 代码

- 分析页面只有一份：`web/PlateKineticsAnalysis.html`，网站、桌面分析程序和记录程序共用，只在这里改。
- C# 用 Windows 自带的 .NET Framework 4.8，**不用 NuGet 包**；唯一的第三方程序文件是 `vendor/webview2/` 里的 WebView2 SDK。加依赖先商量，新依赖写进 `help/THIRD-PARTY-NOTICES.txt`（版本和许可证）。
- 开头写着 "Pure ASCII source" 的文件只放 ASCII 字符：中文写成 `\u` 转义，和英文放在一起。
- 用户看到的每句话都有中文和英文，同一样东西用同一个词。
- 从外面读进来的文件（导入、`.pkd`、工作簿）一律不可信：限制大小和层数，绝不执行里面的东西。

### 编译和检查

装好 .NET SDK 后运行 `powershell -ExecutionPolicy Bypass -File build.ps1`，不需要联网下载。改动要做到：编译**没有警告**；页面和外壳能解析（`node --check web/live.js web/shell.js`），页面在浏览器和程序窗口里都能用；改了什么就用中英文各试一遍，涉及屏幕的再在 100% 和 150% 缩放下看一遍。维护者自己的测试（用真实仪器文件，不公开）和发布检查在合并前跑。

### 提交

每个做完、测过的改动一个提交。信息的第一行：`<部分>: <改完以后用户看到的样子>`，`<部分>` 是 `Page`、`Shell`、`Live`、`Setup`、`Updater`、`BMG`、`Manual`、`Build`、`Docs`，发布提交写版本号（`3.22.0: ...`）；写改完以后什么是对的，不写"修 bug""更新"；用英文，信息里也不能有真实数据、电脑名和用户名。需要时空一行再写细节（改了什么、为什么、测了什么）。合并请求由维护者审过才合并；贡献者不直接推送主分支。

发布时把主要变化写进 [CHANGELOG.md](CHANGELOG.md)（中英文）。记录程序、桌面分析程序和页面用同一个版本号，盖在页面上。

### 许可

提交贡献即表示同意按本仓库的 [MIT 许可证](LICENSE) 授权。
