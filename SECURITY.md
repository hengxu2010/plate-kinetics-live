# Security

**English** · [中文](#安全说明)

## Reporting a security problem

Please report it **privately**, not in a public issue:

- on GitHub: this repository's **Security** tab → **Report a vulnerability** (private vulnerability reporting);
- if that is not offered, open an issue that only says you have a security report and asks for a private way to send
  it - no details, no files.

Please tell us the program and version (About shows it, e.g. 3.24.3), what an attacker can do, and the steps to see
it. **Do not attach real measurement data, sample names, instrument serial numbers or a support file** of a real lab:
a made-up example is enough. We answer as soon as we can; problems that can lose or change recorded data, or run code
on an instrument PC, come first. Once a fix is released, the release notes say what was fixed.

## Supported versions

| Version | Security fixes |
|---|---|
| the latest release (3.24.x) | yes |
| anything older | no: update to the latest release (the installer keeps the data folder and every experiment file) |

The programs, the desktop analysis program and the analysis page share one version number since 3.21.1.

## What the programs connect to

- **The local web server** of Plate Kinetics Live listens on `127.0.0.1` only (port 47815; the other editions built
  from this code use their own port), never on the network. It checks the `Host` header and every data request needs
  a token made for that installation. Plate Kinetics Analysis (the desktop analysis program) opens no port at all.
- **The update check** is the only outgoing connection: it asks `api.github.com` for the latest release of the
  program's own repository (https; a fixed user agent; nothing about you, your PC or your data is sent). An update is
  downloaded from that release (github.com and GitHub's download hosts only) and started only when its SHA-256 matches
  the one the release publishes (`SHA256SUMS.txt`). Plate Kinetics Live, which runs on instrument PCs, checks only
  when you click "Check for updates" (or turn the automatic check on); the desktop analysis program checks at its start
  unless you turn that off.
- **Nothing else**: no usage statistics, no crash upload, no account. A support file is saved on the PC; you decide
  whom to give it to. Since 3.23.0 a support file without its experiments shows marks instead of the experiments'
  names, operators, users and the instruments' serial numbers (up to 3.22.0 it still listed them).
- The programs **never control the instrument** and only read the instrument software's files (shared, read-only).

## Known limits

- The installers and programs are **not code-signed**: Windows shows an unknown publisher. Check a download
  against the release's `SHA256SUMS.txt` (`Get-FileHash <file> -Algorithm SHA256` in PowerShell).
- The recording service runs as the Windows **LocalSystem** account: from the PC's start, before anyone signs in, it
  must read the instrument software's files wherever they lie, a user's folders included. Install it only from a
  release of this repository.
- The local token is stored in a file on that PC: anyone who can sign in to the PC can use the local server, as they
  can open the data folder. The name in "saved by" is what the page says, not a signature: the run records are not a
  regulated (e.g. GxP / 21 CFR Part 11) record system.

---

## 安全说明

### 报告安全问题

请**私下**报告，不要发在公开的 issue 里：

- 在 GitHub 上：本仓库的 **Security** 页 → **Report a vulnerability**（私下报告漏洞）；
- 如果没有这个入口，开一个 issue，只写"有一个安全问题要报告，请给一个私下联系的方式"，不写细节、不附文件。

请写明程序和版本（"关于"里有，比如 3.24.3）、别人能利用它做什么、怎么重现。**不要附真实的测量数据、样品名、仪器序列号或真实实验室的支持文件**，编一个例子就够了。我们会尽快回复；可能丢失或改动已记录数据、或者能在仪器电脑上运行代码的问题最先处理。修好发布后，发布说明里会写修了什么。

### 支持哪些版本

| 版本 | 修安全问题 |
|---|---|
| 最新发布的版本（3.24.x） | 修 |
| 更早的 | 不修：请更新到最新版（安装程序保留数据文件夹和所有实验文件） |

从 3.21.1 起，记录程序、桌面分析程序和分析页面用同一个版本号。

### 程序会联网做什么

- **本机网页服务**：Plate Kinetics Live 的网页服务只开在 `127.0.0.1`（端口 47815；用这份代码做的其他版本用自己的端口），不对网络开放；检查 `Host`，每个数据请求都要这台安装自己的口令。Plate Kinetics Analysis（桌面分析程序）不开任何端口。
- **检查更新**是唯一的外连：向 `api.github.com` 查询本程序仓库的最新版本（https，固定的程序标识，不发送任何关于你、你的电脑或数据的信息）。更新只从那个发布下载（只认 github.com 和 GitHub 的下载服务器），SHA-256 和发布里公布的（`SHA256SUMS.txt`）一致才运行。装在仪器电脑上的 Plate Kinetics Live 只在你点"检查更新"（或自己打开自动检查）时才查；桌面分析程序默认启动时查，可以关掉。
- **别的都不做**：没有使用统计，不上传崩溃信息，不要账号。支持文件存在本机，给谁由你决定。从 3.23.0 起，不含实验的支持文件里，实验名、操作人、用户和仪器序列号都换成了记号（到 3.22.0 为止还列着）。
- 程序**从不控制仪器**，对仪器软件的文件只读（共享方式打开）。

### 已知的限制

- 安装程序和程序**没有代码签名**：Windows 会显示"未知发布者"。下载后请对照发布里的 `SHA256SUMS.txt` 核对（PowerShell：`Get-FileHash <文件> -Algorithm SHA256`）。
- 记录服务以 Windows 的 **LocalSystem** 账户运行：电脑一开机、还没人登录时，它就要读仪器软件的文件，不管文件放在哪里（包括某个用户的文件夹）。只装本仓库发布的版本。
- 本机口令存在那台电脑的一个文件里：能登录这台电脑的人都能用本机网页服务，就像他们能打开数据文件夹一样。"保存人"是页面填的名字，不是签名：实验记录不是受监管的（比如 GxP / 21 CFR Part 11）电子记录系统。
