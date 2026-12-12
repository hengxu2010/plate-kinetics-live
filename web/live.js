/* Plate Kinetics Live - the logic behind the shell (web/shell.js): the feed of live curves into the analysis page, the
   texts of the instrument tiles and the numbers of the overview, and what the views of the shell show: experiments,
   problems, notifications, plate layouts, settings. Nothing here touches the DOM, so all of it runs under Node
   (tests/frontend); in the browser it is handed to the shell as window.SAALogic.

   One file for both programs: the Archimed program's web\live.js is made from this one (make-web.ps1), the same but for the line PROGRAM below,
   and web/shell.js and web/shell.css are the same in both (tests/frontend/test_page_contract.js checks it).

   The page's own code is reached only through window.PKApp, a line the server inserts before the page's boot().

   Languages work as in the page itself: every text is written in English, made with say() when it is made from data
   and marked with en() when it is a fixed label or a text of a table here. ZH holds the Chinese of these words; the
   shell adds it to the page's own Chinese pack (addChinese) and makes say() the page's translator (useWords), so
   every text comes out in the language the page is in. ZH also has the Chinese of the messages of both backends
   (the C# program's Runs.cs and Archimed.cs), which the shell shows through the page's tr(). */
(function () {
'use strict';

/** Which program this copy belongs to: 'bmg' (BMG Omega plate readers), 'archimed' (the RocGene Archimed PCR) or 'cfx' (the
    Bio-Rad CFX PCR). */
const PROGRAM = 'bmg';

/* ---------- words: every text is written in English; ZH is their Chinese, added to the page's own pack ---------- */
const ZH = {
  text: {
    // an instrument and its run (tiles, side bar, lists)
    'Idle. Start a run in the {0} software: its curves appear here by themselves.': '空闲。在 {0} 软件里开始实验后，曲线会自动出现在这里。',
    'Idle': '空闲',
    'Measuring': '测量中',
    'Finished': '已结束',
    'Cannot be read': '无法读取',
    'Ended early': '提前结束',
    'Completed': '已完成',
    'Stopped early': '提前停止',
    'Interrupted': '中断',
    'End not seen': '没看到结束',
    'Reader {0}': '读板仪 {0}',
    'PCR instrument': 'PCR 仪',
    'Experiment': '实验',
    'Channel {0}': '通道 {0}',
    '{0} reading time (s)': '{0} 读数时间 (s)',
    'Instrument': '仪器',
    'Protocol': '方案',
    'Start time': '开始时间',
    'Record ID': '记录编号',
    'Cycle {0}': '第 {0} 轮',
    'Cycle {0} / {1}': '第 {0} / {1} 轮',
    '{0:cycle}': '{0} 轮',
    '{0} / {1} cycles': '{0} / {1} 轮',
    'Cycles done: {0}': '已完成 {0} 轮',
    'Cycles done: {0} / {1}': '已完成 {0} / {1} 轮',
    'Completed {0:cycle}': '共完成 {0} 轮',
    'Completed {0} / {1} cycles': '共完成 {0} / {1} 轮',
    'Only {0} / {1} cycles completed': '只完成 {0} / {1} 轮',
    '{0} / {1} wells read in this cycle': '本轮已读 {0} / {1} 孔',
    'Waiting for the next cycle': '等待下一轮',
    '{0}, waiting for the next cycle': '{0}，等待下一轮',
    'Waiting for cycle 1 to begin': '等待第 1 轮开始',
    'Target {0}': '目标 {0}',
    'Last target {0} °C': '上次目标 {0} °C',
    'in progress, data up to cycle {0} of {1}': '测量中，数据到第 {0}/{1} 轮',
    'in progress, data up to cycle {0}': '测量中，数据到第 {0} 轮',
    // times
    '{0} min': '{0} 分钟',
    '{0} h': '{0} 小时',
    '{0} d': '{0} 天',
    '{0} h {1} min': '{0} 小时 {1} 分',
    '{0} d {1} h': '{0} 天 {1} 小时',
    'under 1 min': '不到 1 分钟',
    'Running for {0}': '已运行 {0}',
    'Took {0}': '历时 {0}',
    'Expected end {0} (about {1} left)': '预计 {0} 结束（还剩约 {1}）',
    'Ended {0}': '结束于 {0}',
    'Last reading {0} ({1} ago)': '上次读数 {0}（{1}前）',
    'Last reading {0}': '上次读数 {0}',
    'next about {0}': '下次约 {0}',
    'Not known since {0}': '{0} 起状态未知',
    // the curves of a run (the feed)
    'Could not read the curve data: {0}': '读取曲线数据失败：{0}',
    'Curves loaded: {0}': '已载入曲线：{0}',
    'Curves are shown for 96- and 384-well plates only': '曲线只支持 96 孔和 384 孔板',
    'This run has fewer than 2 cycles: no curves can be shown': '这次实验还不满 2 轮，不能显示曲线',
    'Reload': '重新载入',
    'Load the latest curves': '载入最新曲线',
    'Loading the curves…': '正在载入曲线…',
    'Curves loaded: {0} cycles': '曲线已载入 {0} 轮',
    'Curves loaded: {0} cycles (automatic loading is off)': '曲线已载入 {0} 轮（自动载入已关闭）',
    'The curves tab has been closed': '曲线标签页已关闭',
    'Automatic loading is off': '自动载入已关闭',
    'Curves are loaded once 2 cycles are complete': '测满 2 轮后载入曲线',
    'New data: the curves are updated once the mouse button is released': '有新数据，等鼠标松开后刷新曲线',
    'New data: the curves are updated once the dialog is closed': '有新数据，等对话框关闭后刷新曲线',
    'New data: the curves are updated once you have finished typing': '有新数据，输入完后刷新曲线',
    'This page cannot show curves': '当前页面不能显示曲线',
    // the shell: fixed labels (the page translates them where they stand)
    'Views': '视图',
    'Overview': '总览',
    'Analysis': '分析',
    'Instruments': '仪器',
    'Data': '数据',
    'Import a data file': '导入数据文件',
    'History': '历史记录',
    'Show the curves of this instrument': '看这台仪器的曲线',
    'Wells positive': '阳性孔',
    'Look back in this run: drag the dot; at the right end it is live again': '回看这个实验：拖动圆点；拖到最右边就回到实时',
    'Look back in this run': '回看这个实验',
    'Looking back: {0}': '回看 {0}',
    'Back to live': '回到实时',
    'Groups positive': '阳性分组',
    'Earliest rise': '最早起峰',
    'Open the curves of this run in Analysis': '在分析里打开这次实验的曲线',
    'Open in Analysis': '在分析里打开',
    'Positive': '阳性',
    'No rise': '未起峰',
    'No data': '无数据',
    'View analysis': '查看分析',
    'When this is off, new data of this instrument does not go into the analysis page by itself': '关掉后，这台仪器的新数据不会自动进入分析页面',
    'Load curves automatically': '自动载入曲线',
    'Recent runs': '最近的实验',
    'Last run': '上一次实验',
    'Open': '打开',
    'Close': '关闭',
    'Cancel': '取消',
    // the shell: texts made from data
    'The Plate Kinetics Live background program does not answer': '孔板动力学·实时（Plate Kinetics Live）的后台程序没有响应',
    'The background program refused the request: close the window and start the program again': '后台拒绝了请求，请关闭窗口后重新打开程序',
    'The background program does not have this data': '后台没有这项数据',
    'The request failed ({0})': '请求失败（{0}）',
    // the online view: an experiment's files to download, and what needs a sign-in
    'Download the experiment file (.pkd)': '下载实验文件（.pkd）',
    'Download the Excel file': '下载 Excel 文件',
    'The file could not be downloaded: {0}': '文件没能下载：{0}',
    'The file did not arrive in full: please try again': '文件没有完整下载下来，请再试一次',
    'Sign in to see this': '登录后才能查看',
    'The request was refused: please reload the page': '请求被拒绝，请重新载入页面',
    'No data yet': '还没有数据',
    '{0:instrument}': '{0} 台仪器',
    '{0} measuring': '{0} 台测量中',
    'No run in progress': '没有实验在运行',
    '{0}; what is shown below is the state before the connection was lost.': '{0}，下面显示的是断开前的状态。',
    '{0} was not found on this PC: only imported data can be analysed.': '这台电脑上没有找到 {0}，只能分析导入的数据。',
    'Live curves need the analysis page that comes with this program: this page cannot load them. The instrument status is shown as usual.': '实时曲线需要本程序自带的分析页面，当前页面不能载入曲线；仪器状态照常可用。',
    '{0} software version {1}': '{0} 软件版本 {1}',
    'Gain {0}': '增益 {0}',
    'Latest data: {0}': '最新数据：{0}',
    'No new data for {0}: please check the instrument and the {1} software.': '已经 {0}没有新数据了，请看一下仪器和 {1} 软件。',
    '+{0} this cycle': '本轮新增 {0} 孔',
    'No groups yet': '还没有分组',
    'No rise yet': '还没有孔起峰',
    'Select replicate wells in “Analysis” and group them (or click “Group by name”): the groups that turned positive are then shown here.': '在“分析”里框选复孔并分组（或点“按名称分组”），这里就会按分组显示哪些转阳了。',
    '{0}: {1} / {2} wells positive': '{0}：{1} / {2} 孔阳性',
    'Unnamed': '未命名',
    'Latest positive groups': '最近转阳的分组',
    'Positive at ({0})': '转阳 {0}',
    'No group has turned positive yet': '还没有分组转阳',
    '{0} more: see all of them in Analysis': '还有 {0} 组，在分析里看全部',
    'All {0} runs': '全部 {0} 条',
    'Loading…': '正在读取…',
    'No run has been recorded yet': '还没有记录过实验',
    // the Experiments folder, Omega's own databases and the data folder (views of the shell, the red bar)
    'Experiments': '实验',
    'All BMG experiments': '全部 BMG 实验',
    'Open data folder': '打开数据文件夹',
    'Show in folder': '在文件夹中显示',
    'Save': '保存',
    'Refresh': '刷新',
    'Data folder': '数据文件夹',
    'Verified with Omega 6.20 and 6.40, plate-mode kinetics, 96 and 384 wells. Runs of other versions or modes are listed too, but they may not open correctly.':
      '已验证：Omega 6.20 和 6.40 的板模式动力学，96 孔和 384 孔板。其他版本或模式的实验也会列出，但不保证能正确打开。',
    '{0:experiment}': '{0} 个实验',
    '{0} wells': '{0} 孔',
    'User {0}': '用户 {0}',
    'No experiment file has been saved yet': '还没有实验文件',
    'No run was found in the Omega databases': '在 Omega 数据库里没有找到实验',
    'No experiment matches the search': '没有符合搜索条件的实验',
    '{0} more: search to find them': '还有 {0} 个，可用搜索找到',
    'No curves were found in {0}': '{0} 里没有找到曲线',
    'Saved: {0}': '已保存：{0}',
    'Saving failed: {0}': '保存失败：{0}',
    'The folder could not be opened: {0}': '无法打开文件夹：{0}',
    'Explorer cannot be opened from here. The location is:': '这里无法打开资源管理器，位置是：',
    'The data could not be saved: please check the disk of the data folder.': '数据无法保存，请检查数据文件夹所在的磁盘。',
    'Only {0} free on the disk of the data folder: new data may not be saved.': '数据文件夹所在的磁盘只剩 {0}，新的数据可能无法保存。',
    // why a run ended early (the words of the C# program's Interruptions.Text)
    'the PC lost power or stopped unexpectedly': '电脑断电或意外停止',
    'the PC restarted for a Windows update': '电脑因 Windows 更新重启',
    'the PC was restarted': '电脑重启',
    'the PC was shut down': '电脑关机',
    'the PC went to sleep': '电脑进入睡眠',
    'the instrument software stopped with an error': '仪器软件出错退出',
    'the instrument software was closed': '仪器软件被关闭',
    'the recording program was stopped': '记录程序被停止',
    'reason unknown': '原因不明',
    '{0} ({1})': '{0}（{1}）',
    'Ended early: {0}': '提前结束：{0}',
    '{0}: {1}': '{0}：{1}',
    // problems, notifications, the side bar
    'Close this message': '关闭这条提示',
    'No new data': '长时间没有新数据',
    'Could not be saved': '没能保存',
    '{0} could not be opened: {1}': '无法打开 {0}：{1}',
    'This PC is kept awake while an experiment is measuring': '测量期间这台电脑不会进入睡眠',
    'Show {0:older experiment}': '显示 {0} 个较早的实验',
    'Hide older experiments': '收起较早的实验',
    'Experiments that ended more than a week ago and were not opened since': '一周前就已结束、之后也没有打开过的实验',
    'Plate layouts': '孔板布局',
    'Settings': '设置',
    'Help': '帮助',
    'About': '关于',
    '{0:layout}': '{0} 个布局',
    'Change': '更改',
    'Next experiment: {0}': '下一个实验：{0}',
    'Plan the next experiment…': '安排下一个实验…',
    'layout {0}': '布局 {0}',
    // the experiment in the analysis view: its status, operator, Save
    'Operator': '操作人',
    'not given': '未填写',
    'Export current data': '导出当前数据',
    'An Excel file of the data measured so far': '把目前已测到的数据导出为 Excel 文件',
    'Save the names, groups, notes and settings into the experiment file (Ctrl+S)': '把样品名、分组、备注和设置保存到实验文件里（Ctrl+S）',
    'Saving…': '正在保存…',
    'Saved {0}': '已保存 {0}',
    'Saved to the experiment': '已保存到实验',
    'Saved into {0}': '已保存到 {0}',
    'Saved into this program\'s own file of the experiment: {0}': '已保存到本程序自己的实验文件：{0}',
    'Not saved: {0}': '没有保存：{0}',
    'This version of the analysis page cannot save into the experiment': '这个版本的分析页面不能保存到实验',
    'This file lies outside the Experiments folder and was not recorded on this PC: it can only be saved into in the program\'s window':
      '这个文件不在 Experiments 文件夹里，也不是这台电脑记录的实验，只能在程序窗口里保存',
    'this experiment was not recorded by this program': '这个实验不是本程序记录的',
    'The window could not save the file': '窗口没能保存这个文件',
    'Only the program\'s window can do this': '只有程序窗口能做这件事',
    'The window did not answer': '窗口没有响应',
    'The saved analysis could not be put back: {0}': '保存的分析没能恢复：{0}',
    'This experiment is open already: {0}': '这个实验已经打开了：{0}',
    'The Excel file was open or had been changed, so a new one was made: {0}': 'Excel 文件正被打开或已被改动，所以另存了一个新文件：{0}',
    'The Excel file could not be made: {0}': '没能生成 Excel 文件：{0}',
    'The Excel file was made again: {0}': 'Excel 文件已重新生成：{0}',
    // the annotation shared with every device that shows the experiment (the status chip, automatic saving)
    'Same as the instrument': '与仪器端一致',
    'Changes only on this device': '有改动只在这台设备上',
    'Newer on the instrument': '仪器端有更新',
    'Restore from instrument': '恢复到仪器端',
    'Undo last save': '退回上一版',
    'Sign in': '登录',
    'Sign in to save them on the instrument PC': '登录后才能保存到仪器电脑',
    'The instrument PC cannot be reached: trying again every 30 s': '暂时连不上仪器电脑，每 30 秒重试一次',
    'The background program does not answer: trying again every 30 s': '后台程序没有响应，每 30 秒重试一次',
    'Drop the changes on this device and load the annotation saved in the experiment': '丢掉这台设备上的改动，载入实验里保存的标注',
    'Bring the annotation back to how it was before the last save': '把标注退回到最后一次保存之前的样子',
    'The annotation goes back to how it was before the last save ({0}).': '标注会退回到最后一次保存（{0}）之前的样子。',
    'The annotation saved in the experiment is shown again': '已恢复为实验里保存的标注',
    'The annotation is back to the version before the last save': '标注已退回上一版',
    'The annotation could not be loaded: {0}': '标注没能载入：{0}',
    'The last save could not be undone: {0}': '没能退回上一版：{0}',
    '{0} saved a newer annotation: it is shown now': '{0} 保存了新的标注，已自动载入',
    '{0} saved a newer annotation: it is shown now (your earlier steps cannot be undone over it)': '{0} 保存了新的标注，已自动载入（之前的操作已无法撤销）',
    'Save over it': '覆盖保存',
    '{0} saved a newer annotation at {1}.': '{0} 在 {1} 保存了新的标注。',
    '{0} saved a newer annotation.': '{0} 保存了新的标注。',
    'A newer annotation was saved at {0}.': '实验里在 {0} 保存了新的标注。',
    'A newer annotation was saved.': '实验里保存了新的标注。',
    '{0} saved a different annotation at {1}.': '{0} 在 {1} 保存了另一个标注。',
    '{0} saved a different annotation.': '{0} 保存了另一个标注。',
    'A different annotation was saved at {0}.': '实验里在 {0} 保存了另一个标注。',
    'A different annotation was saved.': '实验里保存了另一个标注。',
    'Saved over the newer version.': '已覆盖较新的版本。',
    'Save puts yours over it.': '保存会用你的标注覆盖它。',
    'Save puts yours over it: this cannot be undone.': '保存会用你的标注覆盖它，覆盖后不能撤销。',
    'Saved over the version of {0}.': '已覆盖 {0} 的版本。',
    'Undo last save brings theirs back.': '点“退回上一版”可以换回对方的版本。',
    'Your changes to {0} are replaced by the version saved in the experiment ({1}).': '你对 {0} 的改动会被实验里保存的版本（{1}）替换。',
    'Your changes to {0} are replaced by what it showed when it was opened.': '你对 {0} 的改动会被替换成打开时的样子。',
    '{0:channel}': '{0} 个通道',
    'Close dataset': '关闭数据集',
    '{0} has changes that are not saved to the experiment ({1}): they are lost when it is closed. Close it anyway?': '{0} 有改动没有保存到实验里（{1}），关闭后这些改动就没了。仍然关闭吗？',
    '{0} has changes that are not saved to the experiment yet ({1}); they are still sent when it answers again, while this window stays open. Close it anyway?':
      '{0} 有改动还没有保存到实验里（{1}）；只要这个窗口开着，连上后仍会发过去。仍然关闭吗？',
    'Ctrl+Z brings yours back': '按 Ctrl+Z 可以找回你的改动',
    'Someone saved this experiment meanwhile. Your changes are still here: choose Save to overwrite, or Restore to take theirs.':
      '这期间有人保存了这个实验。你的改动还在：点“保存”用你的改动覆盖它，或点“恢复到仪器端”换成对方的版本。',
    // the Experiments view: search, filters, actions
    'Search by name, sample, operator, instrument or date': '按名称、样品、操作人、仪器或日期搜索',
    'Search by name, sample, operator, instrument, date or notes': '按名称、样品、操作人、仪器、日期或实验备注搜索',
    'Search by name, date or instrument': '按名称、日期或仪器搜索',
    'All instruments': '全部仪器',
    'Started': '开始时间',
    'Any time': '全部日期',
    'Today': '今天',
    'Last 7 days': '最近 7 天',
    'Last 30 days': '最近 30 天',
    'Last 12 months': '最近 12 个月',
    'Status': '状态',
    'Any status': '全部状态',
    'Files with a problem': '有问题的文件',
    'Order': '排序',
    'Newest first': '最新的在前',
    'Oldest first': '最早的在前',
    'By name': '按名称',
    'Analysis saved': '已保存分析',
    'The file is damaged: it cannot be read': '文件已损坏，无法读取',
    'The raw data in this file were changed after the run': '这个文件里的原始数据在实验结束后被改动过',
    'Made by a newer version of this program: please update it to open this file': '这个文件由更新版本的程序生成，请先更新程序再打开',
    'More actions': '更多操作',
    'Rename…': '改名…',
    'Make the Excel file again': '重新生成 Excel 文件',
    'Move to the Recycle Bin…': '移到回收站…',
    'Rename the experiment': '实验改名',
    'New name': '新名称',
    'Rename': '改名',
    'Renamed: {0}': '已改名：{0}',
    'The experiment could not be renamed: {0}': '实验没能改名：{0}',
    'Move to the Recycle Bin': '移到回收站',
    '“{0}” and its Excel file go to the Windows Recycle Bin.': '“{0}”和它的 Excel 文件会移到 Windows 回收站。',
    'The program keeps its own record of the run: the experiment can be made again from the list of deleted experiments.':
      '程序保留着这次实验自己的记录，以后可以在“已删除的实验”里重新生成。',
    'The files could not be moved to the Recycle Bin: {0}': '文件没能移到回收站：{0}',
    'Moved to the Recycle Bin: {0}': '已移到回收站：{0}',
    '{0:deleted experiment} - the program keeps their records': '{0} 个已删除的实验（程序保留了它们的记录）',
    'Restore': '恢复',
    'The experiment files were made again: {0}': '实验文件已重新生成：{0}',
    'The experiment could not be restored: {0}': '实验没能恢复：{0}',
    'The manual could not be opened: {0}': '说明书没能打开：{0}',
    // plate layouts
    'Names and groups of the wells, prepared before a run. Choose one for the next experiment of an instrument: its wells are named when the run starts.':
      '实验之前准备好的孔的样品名和分组。把它设为某台仪器的下一个实验，实验一开始各孔就会按它命名。',
    'New 96-well layout': '新建 96 孔布局',
    'New 384-well layout': '新建 384 孔布局',
    'Import from Excel…': '从 Excel 导入…',
    '{0} named': '{0} 孔已命名',
    '{0:group}': '{0} 个分组',
    'changed {0}': '修改于 {0}',
    'Next experiment of {0}': '{0} 的下一个实验',
    'Edit': '编辑',
    'Use for the next experiment…': '用于下一个实验…',
    'Delete': '删除',
    'Saved': '已保存',
    'Delete the layout': '删除布局',
    'It is set for the next experiment of {0}: that choice is dropped.': '它已被设为 {0} 的下一个实验所用的布局：这个选择会作废。',
    'The layout “{0}” is deleted. Experiments that were named with it keep their names.': '布局“{0}”会被删除。已经用它命名的实验，名字不变。',
    'Deleted: {0}': '已删除：{0}',
    'The layout could not be deleted: {0}': '布局没能删除：{0}',
    'No plate was found in the file': '文件里没有找到孔板',
    'Read from {0}: check the names, then save the layout': '已从 {0} 读入，请核对名称后保存布局',
    'The layout could not be read: {0}': '布局没能读入：{0}',
    'frames': '框线',
    '{0} excluded': '{0} 孔已排除',
    // the plate layouts of the analysis page (its menu "Layouts")
    'Layouts are kept in the plate layouts of this program, which the next experiment of an instrument can use': '布局保存在本程序的孔板布局里，仪器的下一个实验也可以用',
    'Layouts are kept in this browser only: the online view does not reach the plate layouts of the program': '布局只保存在这个浏览器里：线上视图连不到程序里的孔板布局',
    'Saving layouts here needs an editor account: sign in first': '在这里保存布局需要编辑账号，请先登录',
    'Use for the next experiment': '用于下一个实验',
    'The next run that starts on the instrument gets the names and groups of “{0}”. Once used, the choice is cleared.':
      '这台仪器上下一次开始的实验会用“{0}”的样品名和分组；用过一次后自动取消。',
    'Experiment name': '实验名称',
    'Name of the next experiment': '下一个实验的名称',
    'Name of the next experiment (optional)': '下一个实验的名称（可不填）',
    'Use this layout': '使用这个布局',
    'Set for the next experiment of {0}': '已设为 {0} 的下一个实验',
    // Settings
    'The settings could not be read: {0}': '设置没能读取：{0}',
    'The settings could not be saved: {0}': '设置没能保存：{0}',
    'Settings saved': '设置已保存',
    'Name on screen': '显示名称',
    'Next experiment': '下一个实验',
    'Name (optional)': '名称（可不填）',
    'Plate layout for the next experiment': '下一个实验的孔板布局',
    'No layout': '不用布局',
    'Notifications': '通知',
    'An experiment is completed': '实验完成',
    'Keep this PC awake while an experiment is measuring': '实验测量期间不让这台电脑进入睡眠',
    'Windows may otherwise go to sleep during a long run; the instrument software then stops reading.': '否则长时间的实验中 Windows 可能进入睡眠，仪器软件就会停止读数。',
    'Default operator': '默认操作人',
    'Free space': '剩余空间',
    // the automatic backup
    'Back up automatically': '自动备份',
    'Backup folder': '备份文件夹',
    'Choose…': '选择…',
    'The newest copy of every experiment is always kept, also of experiments deleted on this PC; copies replaced by newer ones are kept this many days.':
      '每个实验最新的一份一直保留（电脑上删掉的实验也保留）；被新版本替换下来的旧份保留这么多天。',
    'The backup folder is on the same disk as the data: if that disk fails, both are lost. Choose another disk, a USB disk or a network folder.':
      '备份文件夹和数据在同一块硬盘上：这块盘坏了，两份一起没。请选另一块硬盘、U 盘或网络文件夹。',
    'Back up now': '立即备份',
    'Restore from backup…': '从备份恢复…',
    'The backup has started.': '已开始备份。',
    'The backup could not be started: {0}': '备份没能开始：{0}',
    'Off: the experiments are only on this PC\'s disk.': '已关闭：实验只在这台电脑的硬盘上。',
    'On. The first backup comes within a few minutes.': '已打开，几分钟内做第一次备份。',
    'Backing up now…': '正在备份…',
    'Last backup {0}: {1}': '上次备份 {0}：{1}',
    'The last backup failed ({0}): {1}': '上次备份失败（{0}）：{1}',
    'Last good backup: {0}.': '上一次成功的备份：{0}。',
    'Next backup: {0}.': '下次备份：{0}。',
    // (the quiet line under the overview's tiles)
    'Free space: {0}': '剩余空间：{0}',
    'Backup: off': '备份：已关闭',
    'Backup: running now': '备份：正在备份',
    'Backup: last good {0}': '备份：上一次成功 {0}',
    'Backup: no folder chosen': '备份：还没选备份文件夹',
    'Backup: the last one failed': '备份：上次备份失败',
    'Backup: on, none made yet': '备份：已打开，还没有备份',
    'Not backed up ({0}): not complete experiment files (damaged, half written, or changed by another program)': '没有备份（{0}）：不是完整的实验文件（损坏、没写完，或者被别的程序改过）',
    'Damaged copies in the backup ({0}): this PC has no complete file to make them again': '备份里损坏的份（{0}）：电脑上没有完整的原文件可以重新复制',
    'Advanced': '高级',
    'Every copy in the backup is read again and compared with its checksum; a copy that is not right is made again from the file. The backup does this by itself once a week, when no experiment is measuring.':
      '把备份里的每一份重新读一遍，和它的校验值核对；不对的一份从原来的文件重新复制。备份每周自己做一次，在没有实验测量的时候。',
    'Check the backup now': '立即核对备份',
    'The check of the backup has started.': '已开始核对备份。',
    'The backup has started; the check of every copy follows once no experiment is measuring.': '已开始备份；等没有实验测量时再核对每一份。',
    'The check of the backup could not be started: {0}': '核对备份没能开始：{0}',
    'The check waits until no experiment is measuring.': '核对要等到没有实验测量的时候。',
    'Every copy was last checked {0}.': '上次核对全部备份：{0}。',
    'Not checked yet: the next backup checks every copy, when no experiment is measuring.': '还没有核对过：下一次备份会核对每一份（在没有实验测量的时候）。',
    'Restore an experiment from the backup': '从备份恢复实验',
    'Search the backup': '在备份里查找',
    'The backup could not be read: {0}': '备份没能读取：{0}',
    'The backup holds no experiments yet.': '备份里还没有实验。',
    'On this PC': '电脑上有',
    'Deleted on this PC': '电脑上已删除',
    'Restore': '恢复',
    'Restored: {0}': '已恢复：{0}',
    'The experiment could not be restored: {0}': '实验没能恢复：{0}',
    'Showing the first {0} of {1}.': '只显示前 {0} 个，共 {1} 个。',
    // the settings view: search, changed items, defaults, export and import
    'Search the settings': '搜索设置',
    'No setting matches “{0}”.': '没有找到和“{0}”相符的设置。',
    'Changed from the default': '和默认值不同',
    'Default': '恢复默认',
    'Put this setting back to its default': '把这一项恢复成默认值',
    'On': '开',
    'Off': '关',
    'What is new: the versions': '更新说明（按版本）',
    'Show the tour again': '再看一遍入门引导',
    // the shell's commands in the page's command palette (Ctrl+K): their names and the words they are found by
    'Show the overview of the instruments': '显示仪器总览',
    'instruments status tiles overview': '仪器 状态 卡片 总览',
    'Show the analysis': '显示分析',
    'curves analysis page': '曲线 分析 页面',
    'Show the experiments': '显示实验列表',
    'experiment files list recorded': '实验 文件 列表 记录',
    'Show all BMG experiments': '显示全部 BMG 实验',
    'omega database runs': 'Omega 数据库 实验',
    'Show the plate layouts': '显示孔板布局',
    'plate layouts library next experiment': '孔板 布局 下一个实验',
    'Show {0}': '显示{0}',
    'instrument reader pcr': '仪器 读板仪 PCR',
    'data folder explorer files': '数据 文件夹 资源管理器 文件',
    'support file logs help zip': '支持 文件 日志 求助',
    'backup copy disk': '备份 复制 硬盘',
    'backup restore deleted experiment': '备份 恢复 删掉 实验',
    'update new version github': '更新 新版本',
    'About the program': '关于本程序',
    'version licence about': '版本 许可 关于',
    // an experiment file whose raw data were changed after the run
    'The raw data were changed': '原始数据被改过',
    'The raw data in this file were changed after the run (their checksum does not match): the curves may not be what the instrument measured. Open it anyway?':
      '这个文件里的原始数据在记录以后被改过（校验值对不上），曲线可能不是仪器测到的样子。仍然打开吗？',
    'Open anyway': '仍然打开',
    // readings the instrument left out (the CFX program: by the numbers of its reads)
    'Readings missing: {0}. The instrument\'s files of these reads could not be read; the other readings are complete.':
      '缺第 {0} 轮读数：仪器的这几次读数文件读不出来，其他读数是完整的。',
    'Checks of this PC': '电脑检查',
    'The checks could not be read.': '检查结果没能读取。',
    'Check again': '重新检查',
    'Program versions': '版本信息',
    'Program': '程序',
    'Edition': '版本类型',
    'Analysis page': '分析页面',
    'Installed, with the background service': '安装版（带后台服务）',
    'Portable': '便携版',
    'Support': '技术支持',
    'Include the experiment files (larger; holds your data)': '包括实验文件（文件较大，含实验数据）',
    'Save a support file…': '保存支持文件…',
    'The support file could not be made: {0}': '支持文件没能生成：{0}',
    // About
    'For research use only, not for diagnostic use.': '仅供科研，不用于临床诊断。',
    'Licence': '许可',
    'MIT License. Free to use, copy, change and pass on, also in other laboratories, provided the copyright and licence notice is kept.':
      'MIT 许可。可以免费使用、复制、修改和转给其他实验室，但须保留版权和许可声明。',
    'The program is provided as is, without warranty of any kind. The results of an analysis are the user\'s to check.': '本程序按“原样”提供，不作任何担保。分析结果需由使用者自行核对。',
    'Instrument makers': '仪器厂商',
    'This program reads the files of the instrument software; it does not control the instruments. It is not made, endorsed or supported by BMG LABTECH, RocGene or Bio-Rad. Omega and MARS are trademarks of BMG LABTECH; Archimed is a trademark of RocGene; CFX and CFX Manager are trademarks of Bio-Rad.':
      '本程序只读取仪器软件的文件，不控制仪器。它不是 BMG LABTECH、RocGene 或 Bio-Rad 公司制作的，也未经它们认可或支持。Omega 和 MARS 是 BMG LABTECH 的商标；Archimed 是 RocGene 的商标；CFX 和 CFX Manager 是 Bio-Rad 的商标。',
    'Privacy': '隐私',
    'The program works on this PC only. By default it connects nowhere: it sends no data and no usage figures. Only “Check for updates” (and the automatic check, when you turn it on) asks GitHub for the latest version number; no data are sent. Its page is served on this PC and opens only in its own window.':
      '本程序只在这台电脑上工作，默认不主动连接任何地方：不发数据，不发使用统计。只有点“检查更新”（或者你打开了自动检查）时，才向 GitHub 查询最新版本号，不发送任何数据。它的页面只在这台电脑上提供，只在程序自己的窗口里打开。',
    'Third-party software': '第三方软件',
    'reads the workbooks in the analysis page': '分析页面用它读取表格文件',
    'the window of the installed and portable editions (Microsoft)': '安装版和便携版的窗口（Microsoft）',
    'part of Windows': 'Windows 自带',
    'The analysis page on the web': '网页版分析页面',
    'The same analysis, without the instruments, for files from anywhere:': '同样的分析功能，不接仪器，可以分析任何地方来的文件：',
    'Check for updates': '检查更新',
    'Check automatically when the window opens': '打开窗口时自动检查更新',
    'Checking for updates…': '正在检查更新…',
    'Already up to date (v{0})': '已是最新版本 (v{0})',
    'No published version of this edition was found on GitHub. New versions come from whoever installed the program.': 'GitHub 上找不到这个程序已发布的版本。新版本由给你安装程序的人提供。',
    'Update check failed: {0}': '检查更新失败：{0}',
    'New version v{0} is available': '发现新版本 v{0}',
    'Downloading update v{0}… {1}%': '正在下载更新 v{0}… {1}%',
    'Installing update v{0}…': '正在安装更新 v{0}…',
    'Update failed: {0}': '更新失败：{0}',
    'Retry': '重试',
    'Release notes': '更新说明',
    'Update now': '立即更新',
    'Download page': '打开下载页',
    'Later': '稍后',
    'An instrument is measuring. The recording pauses for about 10 seconds during the update and loses nothing (missed readings are read back from the instrument software\'s files). Update now?':
      '有仪器正在测量。更新时记录会暂停约 10 秒，不丢数据（漏掉的读数会从仪器软件的文件里补回）。现在更新吗？',
    // messages of the program without variable parts (Runs.cs, Archimed.cs)
    'The run has started; waiting for the data of cycle 1.': '实验已开始，等待第 1 轮数据。',
    'Omega is not running: this is the data the last measurement left behind.': 'Omega 没有在运行，这是上次测量留下的数据。',
    'Archimed software is not running: these are the last data it recorded.': 'Archimed 软件没有在运行，这是它最后记录下的数据。',
    'The run has started. Archimed reads the plate at the end of every cycle: waiting for the first reading.':
      '实验已开始，Archimed 每一轮结束时读一次板，等第 1 次读数。',
    'The run has started. The CFX reads the plate at every plate read of its protocol: waiting for the first reading.':
      '实验已开始，CFX 在程序的每个读板步骤读一次板，等第 1 次读数。',
    'CFX Manager is not running: the instrument\'s readings reach this PC again once it runs.':
      'CFX Manager 没有在运行：它再运行时，仪器的读数才会传到这台电脑。',
    'PCR run': 'PCR 实验',
    // the protocol details of a run (what the instrument software recorded about how it was set up)
    'Protocol details': '方案详情',
    'The settings of this experiment, as the instrument software recorded them': '仪器软件记录的这次实验的设置',
    'No record': '没有记录',
    'Temperature program': '温度程序',
    'Stage {0}': '阶段 {0}',
    '{0} (data collected)': '{0} (采光)',
    '{0}, ramp {1}': '{0}，速率 {1}',
    'Ramp rate {0} for every step': '每一步的升降温速率都是 {0}',
    // the program's settings, the notifications under the bell, closing the window (11-30, the big overhaul)
    'Check that the program is running (its icon at the bottom right of the taskbar). The instrument software goes on measuring, and the readings missed meanwhile are read back afterwards: do not restart the PC while an instrument is measuring.': '请看程序是否在运行（任务栏右下角的图标）。仪器软件会继续测量，这期间漏掉的读数之后会补回：仪器正在测量时请不要重新启动电脑。',
    'No answer since {0}.': '从 {0} 起没有响应。',
    'The instrument software goes on measuring, and the readings missed meanwhile are read back afterwards: do not restart the PC while an instrument is measuring.': '仪器软件会继续测量，这期间漏掉的读数之后会补回：仪器正在测量时请不要重新启动电脑。',
    'Close this window and open the program again.': '请关闭这个窗口，再重新打开程序。',
    'If it happens again, save a support file (Settings, This PC and support) and pass it on.': '如果再次出现，请保存一份支持文件（设置 → 这台电脑和支持），交给帮你的人。',
    'The list of notifications is empty now.': '通知列表已清除。',
    'Notifications: {0} unread': '通知：{0} 条未读',
    'No notifications yet. When an experiment starts, ends or goes wrong it is noted here.': '还没有通知。实验开始、结束或出问题时会记在这里。',
    'Notification settings': '通知设置',
    'Measuring now: {0}.': '正在测量：{0}。',
    'Close to the tray': '关到托盘',
    'Exit the window': '退出窗口',
    'Changed back.': '已改回。',
    'The setting was not saved: {0}': '设置没有保存：{0}',
    'Undo': '撤销',
    'This needs a newer version of the program.': '需要新版本的程序才能用这一项。',
    'Enter a whole number from {0} to {1}.': '请输入 {0} 到 {1} 之间的整数。',
    'Not one of the choices': '不是可选的值',
    'No experiment is planned.': '没有安排下一个实验。',
    'The urgent limit must be lower than the warning ({0} GB).': '紧急提醒的数值要比普通提醒（{0} GB）小。',
    'Choose the backup folder first.': '请先选备份文件夹。',
    'The automatic backup is off.': '自动备份没有打开。',
    'The quiet hours are off.': '勿扰时段没有打开。',
    'The list is empty.': '列表是空的。',
    'Offline mode is on.': '离线模式已打开。',
    'The automatic check is off.': '自动检查没有打开。',
    'Not found on this PC now': '这台电脑上现在找不到',
    'Record this instrument': '记录这台仪器',
    'Read its data': '读数间隔',
    'every {0} s': '每 {0} 秒',
    'Automatically (as fast as the program can)': '自动（程序能多快就多快）',
    'Measuring now: it can be turned off once this run has ended.': '正在测量：这次实验结束后才能关。',
    '{0}: its new experiments are not recorded and do not appear in the overview until recording is turned on again.': '{0}：以后的新实验不会被记录，也不会出现在总览里，直到再次打开记录。',
    'Experiments recorded so far stay as they are.': '已经记录的实验保持不变。',
    'Stop recording this instrument': '停止记录这台仪器',
    'Stop recording': '停止记录',
    'Check this PC': '检查这台电脑',
    'Clear the list': '清除列表',
    'Not recorded': '不记录',
    'Started': '已开始',
    'Cannot be reached': '连不上',
    'Disk nearly full': '磁盘快满了',
    'Disk full': '磁盘已满',
    'Backup failed': '备份失败',
    'New version': '新版本',
    'Remove the plan': '取消这个安排',
    'These plans for the next experiments are cleared:': '下面这些下一个实验的安排会被清除：',
    'No plate layout has been saved yet.': '还没有保存过孔板布局。',
    'Make a plate layout': '做一个孔板布局',
    'Clear all plans': '清除全部安排',
    'Clear all…': '全部清除…',
    'Experiments holds your files; System is the program\'s own (records, logs, settings).': 'Experiments 里是你的实验文件；System 是程序自己的（记录、日志、设置）。',
    'Show the old folder': '打开旧文件夹',
    'Move': '迁移',
    'New place': '新位置',
    'Check the place': '检查这个位置',
    'Cancel the move': '取消迁移',
    'Checking…': '正在检查…',
    'Free there: {0}; needed: {1}.': '那里剩余 {0}；需要 {1}。',
    'An experiment is measuring: the move can start once it has ended.': '有实验正在测量，结束后才能开始迁移。',
    'The place can be used.': '这个位置可以用。',
    'The place could not be checked: {0}': '无法检查这个位置：{0}',
    'The move could not start: {0}': '迁移没能开始：{0}',
    'Copying {0} of {1} files…': '正在复制第 {0} / {1} 个文件…',
    'Checking the copies…': '正在核对副本…',
    'Switching to the new place…': '正在切换到新位置…',
    'The move was cancelled: the old place is used as before.': '迁移已取消，照旧使用原来的位置。',
    'The move failed: {0}. The old place is used as before.': '迁移失败：{0}。照旧使用原来的位置。',
    'Last backup': '上次备份',
    'What to tell, and how': '通知哪些事、怎么通知',
    'Event': '事件',
    'In this window': '窗口内提示',
    'Windows notification': 'Windows 通知',
    'Sound': '声音',
    'Windows notifications and their sound come from the program\'s icon in the taskbar, also when this window is closed.': 'Windows 通知和提示音由任务栏里的程序图标发出，窗口关着也会通知。',
    'Quiet from': '勿扰开始',
    'Quiet until': '勿扰结束',
    'until': '到',
    'An experiment starts': '实验开始',
    'Something goes wrong': '出问题',
    'An instrument cannot be reached': '仪器连不上',
    'The disk is nearly full': '磁盘快满了',
    'A new version is available': '有新版本',
    'stopped early, interrupted, no new data, not saved, backup failed': '提前停止、中断、没有新数据、没保存上、备份失败',
    'its software was closed or does not answer': '仪器软件被关掉或没有响应',
    'No version is skipped.': '没有跳过的版本。',
    'Offer them again': '重新提示',
    'Last checked {0}': '上次检查：{0}',
    'Updates are checked and installed in the program\'s window.': '在程序窗口里检查和安装更新。',
    'Update settings…': '更新设置…',
    'Detailed until {0}; then normal again.': '详细日志到 {0}，之后自动恢复普通。',
    'The state of the service could not be read: {0}': '读不到后台服务的状态：{0}',
    'The portable edition has no background service: this window records.': '便携版没有后台服务，由这个窗口记录。',
    'Background service': '后台服务',
    'Since': '运行自',
    'Last start': '上次启动',
    'Restart the service…': '重启服务…',
    'Restart the service': '重启服务',
    'Read again': '重新读取',
    'The service is restarted from the program\'s window.': '在程序窗口里才能重启服务。',
    'Running': '运行中',
    'Stopped': '已停止',
    'Starting': '正在启动',
    'Stopping': '正在停止',
    'Not installed': '没有安装',
    'with Windows': '随 Windows 启动',
    'after a fault (restarted by Windows)': '出错后由 Windows 重新启动',
    'after an update': '更新后',
    'restarted by a user': '有人手动重启',
    'The background service stops and starts again: the recording pauses for about 10 seconds and loses nothing (missed readings are read back from the instrument software\'s files).': '后台服务会停下再启动：记录暂停约 10 秒，不丢数据（漏掉的读数会从仪器软件的文件里补回）。',
    'Windows asks for an administrator\'s permission.': 'Windows 会要求管理员确认。',
    'The service was restarted.': '服务已重启。',
    'The service could not be restarted: {0}': '服务没能重启：{0}',
    'A file for whoever helps you: the program\'s logs, versions, settings and checks. Unless you tick the box it holds no experiment data. Nothing is sent anywhere: you pass the file on yourself.': '给帮你的人看的一个文件：程序的日志、版本、设置和检查结果。不勾选下面的框就不含实验数据。不会自动发给任何人，由你自己转交。',
    'This is the portable edition: the window itself records the instruments. Keep it open, or closed to the tray, while an experiment measures.': '这是便携版，由窗口自己记录仪器的数据。实验测量期间请让窗口开着，或者关到托盘。',
    'This window records the instruments itself: exiting it stops the recording (it asks first). Closed to the tray, it goes on recording.': '这个窗口自己在记录：退出窗口会停止记录（会先问）。关到托盘则继续记录。',
    'Window and start-up': '窗口和启动',
    'When the window opens, show': '打开窗口时显示',
    'The overview of the instruments, or the view that was open when the window was closed.': '仪器总览，或者上次关窗口时打开的那个页面。',
    'The overview': '总览',
    'The view of last time': '上次的页面',
    'When the window is closed (×)': '点窗口的 × 时',
    'Neither stops the recording: the background service goes on measuring and saving.': '都不会停止记录：后台服务照常测量和保存。',
    'Ask me': '问我',
    'Open the window when I sign in to Windows': '登录 Windows 时打开窗口',
    'The background service always starts with Windows; this opens the window as well.': '后台服务总是随 Windows 启动；这一项让窗口也一起打开。',
    'The name on screen is shown on the tiles, in the lists and in the notifications; file names keep the model and serial number.': '屏幕名显示在卡片、列表和通知里；文件名里仍用型号和序列号。',
    'Recorded with every new experiment; it can be changed for each experiment in the analysis. Empty: the Windows user who is logged on.': '每个新实验都会记下操作人，在分析里可以逐个修改。留空就记当前登录的 Windows 用户。',
    'The next run that starts on an instrument gets the name and plate layout chosen here, once.': '仪器上开始的下一个实验会用这里选的名称和孔板布局，只用一次。',
    'The next experiments of all instruments get no name and no layout.': '所有仪器的下一个实验都不再预设名称和布局。',
    'Where the experiments are kept, and what happens when the disk fills up.': '实验文件放在哪里，磁盘快满时怎么提醒。',
    'Warn when the free disk space is below': '剩余空间低于多少时提醒',
    'A banner and a notification say that the disk is nearly full.': '顶部横条和通知会说磁盘快满了。',
    'Urgent when the free disk space is below': '剩余空间低于多少时紧急提醒',
    'Below this the recording may stop: the banner turns red. Less than the warning.': '低于这个值可能无法继续记录，横条变红。要比上一项小。',
    'Backup': '备份',
    'A copy of the experiments on another disk: if this PC fails, the data are not lost.': '在别的磁盘上留一份实验文件：这台电脑坏了，数据也不会丢。',
    'Copies the experiment files to another disk, a USB disk or a network folder. Only complete files are copied, and every copy is read back and checked. Nothing is sent to the internet.': '把实验文件复制到别的磁盘、U 盘或网络文件夹。只复制完整的文件，每个副本都会读回核对。不会上传到互联网。',
    'Another disk, a USB disk or a network folder (\\\\server\\share\\folder). The background service writes it as this PC\'s system account: a network folder must let this PC write to it.': '别的磁盘、U 盘或网络文件夹（\\\\服务器\\共享名\\文件夹）。后台服务以这台电脑的系统账户写入：网络文件夹要允许这台电脑写入。',
    'Back up': '备份频率',
    'The time of day is chosen by the program, when no experiment is measuring if it can.': '具体时间由程序决定，尽量选没有实验在测量的时候。',
    'Every day': '每天',
    'Every week': '每周',
    'Also back up after every experiment': '每个实验结束后也备份一次',
    'A finished experiment is copied within a few minutes.': '实验结束后几分钟内复制。',
    'Keep earlier versions for': '旧版本保留',
    'days': '天',
    'For each kind of event: a message in this window, a Windows notification, a sound.': '每类事件分别选：窗口内提示、Windows 通知、声音。',
    'Volume of the sound': '提示音音量',
    '0 is silent.': '0 是静音。',
    'Try the sound': '试听提示音',
    'Plays the sound of a notification at this volume.': '按这个音量播放一次通知的提示音。',
    'Play': '播放',
    'Quiet hours': '勿扰时段',
    'In these hours notifications are only kept in the list: nothing pops up and nothing sounds.': '这段时间里的通知只记进列表，不弹出、不响。',
    'Quiet from … to': '勿扰时间',
    'Over midnight too, e.g. 22:00 to 07:00.': '可以跨过午夜，例如 22:00 到 07:00。',
    'Tell of errors even in quiet hours': '出错时勿扰也通知',
    'An experiment that stopped or could not be saved is told at once.': '实验停止或没保存上时，马上通知。',
    'Clear the list of notifications': '清除通知列表',
    'The list under the bell at the top of this window. Nothing else is deleted.': '窗口顶部铃铛下面的列表。不会删除别的东西。',
    'Updates': '更新',
    'Check for updates automatically': '自动检查更新',
    'Asks GitHub for the latest version number; nothing else is sent. An update is never installed without you.': '只向 GitHub 查询最新版本号，不发送别的。不经你同意不会安装更新。',
    'How often': '多久检查一次',
    'When the window opens': '打开窗口时',
    'Once a day': '每天一次',
    'Once a week': '每周一次',
    'Which versions': '接收哪些版本',
    'Test versions come earlier and may have faults: not for a PC that measures.': '测试版来得早，但可能有问题：做实验的电脑不要用。',
    'Releases': '正式版',
    'Releases and test versions': '正式版和测试版',
    'Skipped versions': '跳过的版本',
    'Versions put off with “Later” are not offered again by themselves.': '点过“稍后”的版本不会再自动提示。',
    'Network': '网络',
    'Offline mode': '离线模式',
    'The program sends no request to the internet at all: updates are not checked. The backup to a network folder still works.': '程序完全不连互联网，也不检查更新。备份到网络文件夹不受影响。',
    'Proxy': '代理',
    'Only the check for updates goes through it.': '只有检查更新会用到代理。',
    'Same as Windows': '跟随 Windows',
    'No proxy': '不用代理',
    'This proxy': '指定代理',
    'Proxy address': '代理地址',
    'A name or an IP address, without http://.': '名称或 IP 地址，不要带 http://。',
    'Proxy port': '代理端口',
    'Service and logs': '后台服务和日志',
    'Log': '日志',
    'A detailed log helps to find a fault; it goes back to normal by itself after 24 hours.': '详细日志有助于查找问题，24 小时后自动恢复普通。',
    'Normal log': '普通日志',
    'Detailed log, for 24 hours': '详细日志（24 小时）',
    'Log folder': '日志文件夹',
    'The program\'s logs, one file a day.': '程序的日志，每天一个文件。',
    'Settings file': '设置文件',
    'settings.json, for whoever helps you. A broken file is replaced by its backup.': 'settings.json，给帮你的人看。文件坏了会自动用备份。',
    'This PC and support': '这台电脑和支持',
    'Keep the experiments\' names in the support file': '支持文件里保留实验名',
    'Off: names, operators, users and serial numbers are replaced by marks.': '不勾选时，实验名、操作人、用户名和序列号都换成记号。',
    // the overview and the lists: empty lists that lead on, the experiments by operator
    'Not recorded: new experiments of this instrument are not recorded. It can be turned on under Settings, Instruments.': '不记录：这台仪器的新实验不会被记录。可以在 设置 → 仪器 里打开。',
    'Turn recording on…': '打开记录…',
    'Try again': '再试一次',
    'All operators': '全部操作人',
    'Clear the search and filters': '清除搜索和筛选',
    'No experiment file has been saved yet. Every run an instrument measures is saved here by itself; a file from elsewhere can be opened in the analysis.': '还没有保存过实验文件。仪器测量的每个实验都会自动保存到这里；别处的文件可以在分析里打开。',
    'Show the overview': '显示总览',
    'Clear the search': '清除搜索',
    'No plate layout has been saved yet. A layout names and groups the wells before a run; the next experiment of an instrument can use it.': '还没有保存过孔板布局。布局在实验开始前给孔命名和分组，仪器的下一个实验可以用它。',
    'Search (Ctrl+F)': '搜索（Ctrl+F）',
    'By instrument': '按仪器',
    'By operator': '按操作人',
    // moving the data folder, restoring from the backup, the update's download, the window that ended unexpectedly
    'Packing the zip file… {0} of {1}': '正在打包 zip 文件… {0} / {1}',
    'The zip file could not be made: {0}': 'zip 文件没能做好：{0}',
    'Zip file made: {0}': 'zip 文件已做好：{0}',
    'Save everything as one zip file…': '全部打包成一个 zip 文件…',
    'Save everything as one zip file': '全部打包成一个 zip 文件',
    'The zip file is being made in {0}.': '正在 {0} 里做 zip 文件。',
    'Folder': '文件夹',
    'Move the data folder…': '迁移数据文件夹…',
    'Moving the data folder needs a newer version of the program.': '迁移数据文件夹需要新版本的程序。',
    'The data folder was moved. The old folder is still there: {0}. Once everything is in its new place, it can be deleted.': '数据文件夹已经迁移。旧文件夹还在：{0}。确认新位置一切正常后可以删掉。',
    'Delete the old folder…': '删除旧文件夹…',
    'An experiment is measuring: the old folder can be deleted once it has ended.': '有实验正在测量，结束后才能删除旧文件夹。',
    'Delete the old data folder': '删除旧的数据文件夹',
    '{0} is deleted for good: it does not go to the Recycle Bin and cannot be brought back.': '{0} 会被永久删除：不进回收站，删了就找不回来。',
    'Delete it only once you have opened experiments from the new place.': '请先确认能从新位置打开实验，再删。',
    'Delete for good': '永久删除',
    'The old data folder was deleted.': '旧的数据文件夹已删除。',
    'The old folder could not be deleted: {0}': '旧文件夹没能删除：{0}',
    'New place of the data folder': '数据文件夹的新位置',
    'The data go to {0}.': '数据会放到 {0}。',
    'Move the data folder': '迁移数据文件夹',
    'The data folder is copied to {0} and every copy is checked; then the program uses the new place.': '数据文件夹会复制到 {0}，每个副本都会核对，然后程序改用新位置。',
    'When it switches, the recording pauses for about 10 seconds (missed readings are caught up). The old folder is kept until you delete it.': '切换时记录暂停约 10 秒（漏掉的读数会补上）。旧文件夹会保留，直到你自己删掉。',
    'Choose a folder on another disk of this PC with enough room (not a network folder or a USB disk). The data folder is copied there and checked; only then does the program use the new place. The old folder is kept until you delete it.': '选这台电脑上另一个空间足够的磁盘里的文件夹（不能是网络文件夹或 U 盘）。数据文件夹先复制过去并逐个核对，核对无误后程序才改用新位置。旧文件夹会保留，直到你自己删掉。',
    'Done: the program uses {0} now. The background service starts again there in about 10 seconds.': '完成：程序现在使用 {0}。后台服务约 10 秒后在新位置重新启动。',
    'A layout that is here already': '这里已有的布局',
    'Keep the one here (skip)': '保留这里的（跳过）',
    'Keep both (the backup\'s as a copy)': '两个都留（备份里的存成副本）',
    'Replace the one here (it is kept as .bak)': '换成备份里的（这里的留作 .bak）',
    'On this PC: not replaced': '这台电脑上有：不覆盖',
    'Missing here': '这里没有',
    'The same one is here': '这里有一样的',
    'Another version is here': '这里有另一个版本',
    'Ticked: {0:experiment}, {1:layout}.': '已勾选：{0} 个实验，{1} 个布局。',
    'Restored: {0:experiment}, {1:layout}. Not restored: {2}': '已恢复：{0} 个实验，{1} 个布局。没有恢复：{2}',
    'Restored: {0:experiment}, {1:layout}.': '已恢复：{0} 个实验，{1} 个布局。',
    'The backup could not be restored: {0}': '没能从备份恢复：{0}',
    'Restore from the backup': '从备份恢复',
    'Tick what to bring back. An experiment that is on this PC is never replaced; for a plate layout that is here in another version, choose below.': '勾选要恢复的内容。这台电脑上已有的实验永远不会被覆盖；这里有另一个版本的孔板布局，在下面选怎么处理。',
    'A layout that is here': '这里已有的布局',
    'Compare the settings in the backup…': '对比备份里的设置…',
    'Restore the ticked': '恢复勾选的',
    'The settings in the backup could not be read: {0}': '读不到备份里的设置：{0}',
    'The settings in the backup are the same as these.': '备份里的设置和现在的一样。',
    'The settings in the backup': '备份里的设置',
    'Tick what to import from the backup; the rest stays as it is.': '勾选要从备份里拿回来的设置，其余保持不变。',
    'Import the ticked': '采用',
    'Settings imported from the backup.': '已从备份拿回设置。',
    'The settings could not be imported: {0}': '设置没能拿回来：{0}',
    'The download of the update was cancelled.': '已取消下载更新。',
    'The program ended unexpectedly last time{0}. If it happens again, save a support file and pass it on.': '程序上次异常退出{0}。如果再次出现，请保存一份支持文件交给帮你的人。',
    'Save a support file': '保存支持文件',
    'The support file is on the Desktop: {0}': '支持文件已放在桌面：{0}',
    'Experiments that are on this PC now are not replaced: only those that are missing here can be restored. The restored file goes back into the Experiments folder.': '这台电脑上已有的实验不会被覆盖，只能恢复这里没有的。恢复的文件放回 Experiments 文件夹。',
    'Cancel the download': '取消下载',
    // what is new after an update, About's version information, the palette's experiments, the window's recent files
    'Settings: {0}': '设置：{0}',
    'The recent files of this window were cleared.': '已清除这个窗口的最近文件。',
    'Released': '发布日期',
    'Time zone': '时区',
    'The version information was copied.': '版本信息已复制。',
    'Updated to v{0}.': '已更新到 v{0}。',
    'What is new': '看看更新说明',
    'What is new in v{0}': 'v{0} 的更新说明',
    'Every version is listed under About.': '所有版本的更新说明都在"关于"里。',
    'Open About': '打开"关于"',
    'Copy version information': '复制版本信息',
    'How to cite': '如何引用',
    'Copy citation': '复制引用',
    'The citation was copied.': '引用已复制。',
    'Read the licences': '查看许可证',
    'How often the program asks GitHub for the latest version number.': '程序多久向 GitHub 查询一次最新版本号。',
    'The port of the proxy, e.g. 8080.': '代理的端口，例如 8080。',
    'Clear the recent files of this window': '清除这个窗口的最近文件',
    'The list of files opened in this window, also in the taskbar\'s jump list. The files themselves stay.': '这个窗口打开过的文件列表，包括任务栏跳转列表里的。文件本身不受影响。',
    'Clear the recent files': '清除最近文件',
    // the window's title bar drawn by the shell
    'The background program does not answer': '后台程序没有响应',
    'Search commands, settings and experiments (Ctrl+K)': '搜索命令、设置和实验（Ctrl+K）',
    'Search commands, settings and experiments': '搜索命令、设置和实验',
    'Title bar': '标题栏',
    'The program\'s own has the search for commands, settings and experiments and how the instruments stand. It changes when the window opens next.': '程序自己的标题栏带搜索（命令、设置、实验）和仪器状态。下次打开窗口时生效。',
    'Windows\' own': 'Windows 自带的',
    'The program\'s own': '程序自己的',
    // the archive of old experiments, the support file's preview
    'request {0}': '请求 {0}',
    '{0:archived experiment} - packed by month in the Archive folder': '{0} 个已归档的实验——按月打包在 Archive 文件夹里',
    'Bring back': '取回',
    'Brought back: {0:experiment} of {1}.': '已取回：{1} 的 {0} 个实验。',
    'The month could not be brought back: {0}': '这个月没能取回：{0}',
    'Archived months': '已归档的月份',
    '{0:month} packed, {1:experiment}.': '已打包 {0} 个月，共 {1} 个实验。',
    'Last looked {0}.': '上次检查：{0}。',
    'Show the archived experiments': '查看已归档的实验',
    'The last warnings and errors of the log ({0})': '日志里最近的警告和错误（{0} 条）',
    'A zip file on the Desktop: the logs, the crash reports, the settings and the versions, without paths or names.': '桌面上的一个 zip 文件：日志、崩溃报告、设置和版本，不含路径和名字。',
    '{0} more.': '还有 {0} 个。',
    'Save to the Desktop': '存到桌面',
    'Archive old experiments': '自动归档旧实验',
    'Months whose experiments all ended this long ago are packed into one zip file each in the Archive folder of Experiments - only while the automatic backup is on and its last good backup is newer than them. They stay in the list of experiments and can be brought back.': '某个月的实验全部结束超过这么久后，打包成一个 zip 放进 Experiments 的 Archive 文件夹——只在自动备份打开、最近一次备份比这些实验新时才归档。它们仍在实验列表里，可以取回。',
    'Never archive': '不归档',
    'After 90 days': '90 天后',
    'After 180 days': '180 天后',
    'After 1 year': '1 年后',
    'After 2 years': '2 年后',
    // back to the version before, the tray turned off at sign-in
    'Windows\' Startup apps have turned the program\'s icon off: turn it on under Windows Settings, Apps, Startup.': 'Windows 的"启动应用"关掉了程序图标：请在 Windows 设置 → 应用 → 启动 里打开。',
    'The program\'s icon in the taskbar does not start with Windows (turned off under Windows Settings, Apps, Startup): Windows notifications come only while the window is open.': '任务栏里的程序图标没有随 Windows 启动（在 Windows 设置 → 应用 → 启动 里被关掉了）：只有窗口开着时才有 Windows 通知。',
    'Go back to v{0}…': '退回到 v{0}…',
    'The version before is back: the window opens again in a moment.': '已经退回到上一个版本，窗口马上会重新打开。',
    'The version before could not be put back: {0}': '没能退回到上一个版本：{0}'
  },
  // messages of the backends with variable parts: {0} any text, {#0} a number, {~0} a message that is translated too
  patterns: [
    ['Reading failed: {0}', '读取出错：{0}'],
    ['Cannot open {0}: {1}', '无法打开 {0}：{1}'],
    ['The log folder of Archimed Analyzer was not found ({0}). Make sure that Archimed Analyzer is installed on this PC and has been run once.',
      '没有找到 Archimed Analyzer 的日志文件夹（{0}）。请确认这台电脑装了 Archimed Analyzer 并运行过一次。'],
    ['The run folder of CFX Manager was not found ({0}). Make sure that CFX Manager is installed on this PC and has run the CFX once.',
      '没有找到 CFX Manager 的运行文件夹（{0}）。请确认这台电脑装了 CFX Manager 并用它运行过 CFX。']
  ]
};
/** A text in English: {0} is a value, {0:word} a count with its noun ("1 cycle", "2 cycles"), as in the page's own T(). */
let say = (fmt, ...args) => fmt.replace(/\{(\d+)(?::([^}]+))?\}/g, (_, i, noun) => {
  const v = args[i] == null ? '' : String(args[i]);
  return noun ? v + ' ' + (v.replace(/,/g, '') === '1' ? noun : noun + 's') : v;
});
/** A fixed label or a text of a table: written in English, shown in the page's language by the page's own translator
    (or by say() where it is used to make a text). */
const en = text => text;
/** The translator the texts are made with: English by default; the shell sets the page's own (app.L). */
function useWords(fn) { if (typeof fn === 'function') say = fn; }
/** Adds the Chinese of these words to the page's Chinese pack (C = window.PKCore). Call before boot(); a pack in use
    is read again. Returns whether there was a Chinese pack. */
function addChinese(C) {
  const zh = C && C.LOCALES && C.LOCALES.zh;
  if (!zh || typeof zh !== 'object') return false;
  if (!zh.text || typeof zh.text !== 'object') zh.text = {};
  for (const word in ZH.text) if (!Object.prototype.hasOwnProperty.call(zh.text, word)) zh.text[word] = ZH.text[word];
  if (!Array.isArray(zh.patterns)) zh.patterns = [];
  const known = new Set(zh.patterns.map(p => p && p[0]));
  for (const p of ZH.patterns) if (!known.has(p[0])) zh.patterns.push(p.slice());
  if (typeof C.language === 'function' && typeof C.setLanguage === 'function' && C.language() !== 'en') C.setLanguage(C.language());
  return true;
}
/** The Chinese of a text of this file (for the few texts shown in both languages at once), or the text itself. */
const chineseOf = text => (Object.prototype.hasOwnProperty.call(ZH.text, text) ? ZH.text[text] : text);

/* ---------- the programs ---------- */
const PROGRAMS = {
  bmg: { id: 'bmg', name: 'Plate Kinetics Live', software: 'Omega', instruments: 'BMG Omega', vendor: 'BMG LABTECH' },
  archimed: { id: 'archimed', name: 'Plate Kinetics Live (Archimed)', software: 'Archimed', instruments: 'RocGene Archimed', vendor: 'RocGene' },
  cfx: { id: 'cfx', name: 'Plate Kinetics Live (CFX)', software: 'CFX Manager', instruments: 'Bio-Rad CFX', vendor: 'Bio-Rad' }
};
const ME = PROGRAMS[PROGRAM] || PROGRAMS.bmg;
/** The program an instrument belongs to, by its key ("Omega2" a BMG reader, "Archimed" and "CFX" the PCRs); this
    program's own for any other key. */
const kindOf = key => (/^(Archimed|PCR\d)/i.test(key || '') ? PROGRAMS.archimed : /^CFX/i.test(key || '') ? PROGRAMS.cfx
  : /^Omega/i.test(key || '') ? PROGRAMS.bmg : ME);
/** The software that runs an instrument: what the server says (inst.software), else the program's. */
const softwareOf = inst => (inst && inst.software) || kindOf(inst && inst.key).software;

/* ===================== logic without a DOM (tested in tests/frontend) ===================== */

const TYPING_IDLE_MS = 15000;      // a focused field counts as "typing" only this long after the last key or click
const STATES = { idle: en('Idle'), measuring: en('Measuring'), finished: en('Finished'), unreadable: en('Cannot be read'), off: en('Not recorded') };
// how an experiment stands (the "status" of the server: /api/state runs, /api/experiments, the .pkd)
const STATUS = { measuring: en('Measuring'), completed: en('Completed'), stopped: en('Stopped early'), interrupted: en('Interrupted'), unknown: en('End not seen') };
// why new curves wait: the whole sentence for each reason
const HOLD = { pointer: en('New data: the curves are updated once the mouse button is released'), dialog: en('New data: the curves are updated once the dialog is closed'),
  typing: en('New data: the curves are updated once you have finished typing') };
const NOT_DRAWN = en('Curves are shown for 96- and 384-well plates only');
const LOADED = en('Curves loaded: {0} cycles');                  // the plain line of describe() that a tile does not repeat
const WAITING_NEXT = en('Waiting for the next cycle');
// names the programs themselves give a run: Archimed.cs Unnamed, for a run whose experiment file was not found
const OWN_NAMES = [en('PCR run')];

const fin = Number.isFinite;
const isObj = v => !!v && typeof v === 'object' && !Array.isArray(v);
const plateOk = p => !!p && ((p.rows === 8 && p.cols === 12) || (p.rows === 16 && p.cols === 24));     // all the page can draw
const datasetId = (runId, channelIndex) => (channelIndex ? runId + '-ch' + (channelIndex + 1) : runId);
const numbers = (values, n, scale) => Float64Array.from({ length: n }, (_, i) => (fin(values[i]) ? values[i] * scale : NaN));
const hours = (seconds, n) => numbers(seconds, n, 1 / 3600);       // the page keeps time in hours
const has = (table, key) => Object.prototype.hasOwnProperty.call(table, key);

/** How many leading cycles of a run can be drawn: completely measured, with a usable and increasing time. */
function usableCycles(run) {
  const s = run.seconds || [], max = Math.min(run.cyclesComplete || 0, s.length);
  let n = 0;
  while (n < max && fin(s[n]) && (n === 0 || s[n] > s[n - 1])) n++;
  return n;
}

/* ---------- names of the instruments: the screen names of the settings, else a number or the kind ---------- */
let screenNames = {};
/** The screen names of the settings ({ key: { displayName } }); shown instead of "Reader 1" and the like. */
function setScreenNames(instruments) {
  screenNames = {};
  if (isObj(instruments)) for (const key in instruments) {
    const name = isObj(instruments[key]) && typeof instruments[key].displayName === 'string' ? instruments[key].displayName.trim() : '';
    if (name) screenNames[key] = name;
  }
}
/** "Omega" -> { n: 1, name: 'Reader 1' }, "Omega3" -> 3: how the user counts the readers; "Archimed" and "CFX" -> 'P',
    the PCR instrument. Other keys keep their name. A screen name given in the settings is the name. */
function reader(key) {
  const own = has(screenNames, key || '') ? screenNames[key] : '';
  if (/^(Archimed|CFX)/i.test(key || '')) return { n: 'P', name: own || say('PCR instrument') };
  // the online view's page for several PCR PCs names their instruments PCR1, PCR2 ... (online/server MergedArea)
  const pcr = /^PCR(\d{1,2})$/.exec(key || '');
  if (pcr) return { n: 'P' + pcr[1], name: own || 'PCR ' + pcr[1] };
  const m = /^Omega\s*\(?(\d*)\)?$/i.exec(key || '');
  const n = m ? +m[1] || 1 : 0;
  return { n, name: own || (n ? say('Reader {0}', n) : key || '') };
}
/** The instrument's name in every language the program has: a dataset keeps the name it was given, in the language
    that was in use then (the title must not repeat "Reader 1" beside a dataset whose name has it in Chinese). */
function readerNames(key) {
  const own = has(screenNames, key || '') ? [screenNames[key]] : [];
  if (/^(Archimed|CFX)/i.test(key || '')) return own.concat(['PCR instrument', ZH.text['PCR instrument']]);
  if (/^PCR\d{1,2}$/.test(key || '')) return own.concat([reader(key).name]);
  const n = reader(key).n;
  return own.concat(n ? ['Reader {0}', ZH.text['Reader {0}']].map(f => f.replace('{0}', n)) : [key || '']);
}
/** The name of a run as shown: its protocol's or experiment file's own name as it is (user data), a name a program
    gave it in the language in use, "Experiment" for none. */
const runName = name => (!name ? say('Experiment') : OWN_NAMES.includes(name) ? say(name) : String(name));

/** info = { label, protocol, startedAt, excitation, emission, name }: what the instrument list or the history says about
    a run; `name` (an experiment of the Experiments folder, a run of Omega's database) names the dataset as it is.
    The name is made in the language in use: it belongs to the dataset from then on, like every name on the page. */
function datasetName(run, channelIndex, info) {
  const when = (info.startedAt || '').replace('T', ' ').slice(5, 16);
  const name = info.name || [runName(info.protocol), reader(run.key).name, when].filter(Boolean).join(' · ');
  return run.channels.length > 1 ? name + ' · ' + say('Channel {0}', run.channels[channelIndex].channel) : name;
}
/** The name of the dataset of an experiment opened from its file: the experiment's name, with the instrument and the
    start when the name does not hold them (a file name of an older version does: "2026-01-15 10-30-00 alice - ..."). */
function experimentDatasetName(e, key) {
  const name = String((e && e.name) || '');
  if (/^\d{4}-\d\d-\d\d/.test(name)) return name;
  const when = String((e && e.startedAt) || '').replace('T', ' ').slice(5, 16);
  return [name || say('Experiment'), key ? reader(key).name : instrumentText(e && e.instrument), when].filter(Boolean).join(' · ');
}
/** The new name of a dataset of an experiment that was renamed (e = the experiment as the list has it, with its old
    name; key = its instrument): the name the dataset was given when it was opened - experimentDatasetName(), with
    datasetName()'s channel, in whichever language was in use then - made again with the new name. null when the
    dataset has another name: a name the user gave it on the page stays. */
function renamedDatasetName(dsName, e, key, name) {
  const now = String(dsName || ''), fresh = String(name || '').trim(), old = String((e && e.name) || '');
  if (!fresh || !isObj(e)) return null;
  const when = String(e.startedAt || '').replace('T', ' ').slice(5, 16);
  const made = (n, r) => (/^\d{4}-\d\d-\d\d/.test(n) ? n : [n, r, when].filter(Boolean).join(' · '));
  const words = t => [t, ZH.text[t]].filter(Boolean);
  const olds = !old ? words('Experiment') : OWN_NAMES.includes(old) ? words(old) : [old];
  const current = key ? reader(key).name : instrumentText(e.instrument), instruments = (key ? readerNames(key) : []).concat(instrumentText(e.instrument));
  const channel = new RegExp('^ · (?:' + words('Channel {0}').map(f => f.replace(/[.*+?^${}()|[\]\\]/g, '\\$&').replace('\\{0\\}', '.+')).join('|') + ')$');
  for (const o of olds) for (const r of instruments) {
    const before = made(o, r), rest = now.slice(before.length);
    // (an old name that begins with its date named the dataset alone: the new one gets the instrument as it is called now)
    if (now.startsWith(before) && (!rest || channel.test(rest))) return made(fresh, before === o ? current : r) + rest;
  }
  return null;
}

/** The input of the page's newDataset() for one channel of a run, cut to its first n cycles. */
function datasetInput(run, channelIndex, n, info) {
  const ch = run.channels[channelIndex], names = {}, kind = kindOf(run.key);
  const series = ch.wells.map(w => {
    if (w.content) names[w.id] = w.content;
    return { id: w.id, y: numbers(w.y, n, 1), ovf: 0 };
  });
  const filters = run.channels.length !== 1 ? '' : info.excitation && info.emission ? info.excitation + '/' + info.emission : info.excitation || '';
  // when the run started (its times count from there): the page can splice it to another dataset by actual time. As
  // the clock of the instrument PC read it, a zone the text may carry left out: every start the page compares is such
  // a clock time (a run's "Start time" line, a table's dates), so a viewer in another time zone sees the same pause.
  const startMs = wallMs(info.startedAt), timeInfo = fin(startMs) ? { unit: 's', sourceKind: 'time', startMs } : { unit: 's', sourceKind: 'time' };
  return {
    t: hours(run.seconds, n), series, names, plate: { rows: run.plate.rows, cols: run.plate.cols },
    channel: filters || say('Channel {0}', ch.channel), warnings: [], timeInfo,
    // printed in the page's export notes; made in the language in use, like the page's own notes about a source
    sourceInfo: {
      timeLabel: say('{0} reading time (s)', kind.software), native: { format: kind.instruments + ' · Plate Kinetics Live', notes: [] },
      groups: [[say('Instrument'), info.label || run.key], [say('Protocol'), info.protocol ? runName(info.protocol) : ''],
        [say('Start time'), (info.startedAt || '').replace('T', ' ').slice(0, 19)], [say('Record ID'), run.id]].map(([label, value]) => ({ label, value }))
    }
  };
}
/** What the page's exports say about the state of a run's data while it is measured ('' once it has ended). */
function inProgressText(cycles, planned, measuring) {
  if (!measuring) return '';
  return planned > 0 ? say('in progress, data up to cycle {0} of {1}', cycles, planned) : say('in progress, data up to cycle {0}', cycles);
}

/** What to do with one channel of a run. n = usable cycles; have = time points already in its dataset, -1 when it
    has no dataset; closed = that dataset was on the page earlier in this session (tab closed, project opened over it). */
function planChannel(plate, n, have, opt) {
  if (!plateOk(plate)) return 'unsupported';
  // the same number of cycles with other values: data taken too early is replaced (opt.changed)
  if (have >= 0) return (opt.auto || opt.manual) && (n > have || (n === have && n > 0 && !!opt.changed)) ? 'append' : 'none';
  if (n < 2) return 'wait';
  return opt.manual || (opt.auto && !opt.closed) ? 'create' : opt.closed ? 'closed' : 'off';
}

/** Whether the first n cycles of a channel of a run differ from what a dataset holds (times or any reading). */
function differs(ds, run, channelIndex, n) {
  const same = (a, b) => a === b || (Number.isNaN(a) && Number.isNaN(b));
  const t = hours(run.seconds, n);
  for (let k = 0; k < n; k++) if (!same(ds.t[k], t[k])) return true;
  for (const w of run.channels[channelIndex].wells) {
    const x = ds.wells[w.id];
    if (!x || !x.y) continue;
    const y = numbers(w.y, n, 1);
    for (let k = 0; k < n; k++) if (!same(x.y[k], y[k])) return true;
  }
  return false;
}

/** A field in which typing would be lost if the page redrew it. */
function isEntry(el) {
  if (!el || !el.tagName) return false;
  const tag = el.tagName.toUpperCase();
  return (tag === 'INPUT' && !/^(button|checkbox|radio|range|color|file|submit|reset)$/i.test(el.type || '')) || tag === 'TEXTAREA' || tag === 'SELECT' || !!el.isContentEditable;
}
/** Why the page must not be redrawn right now ('' = go ahead). ui = { pointerDown, overlay, entry, idleMs }. */
function holdReason(ui) {
  if (ui.pointerDown) return 'pointer';
  if (ui.overlay) return 'dialog';
  return ui.entry && ui.idleMs < TYPING_IDLE_MS ? 'typing' : '';
}

/**
 * Keeps the page's datasets in step with the runs: one dataset per run and channel, found again by id on every
 * step, never by a kept reference. env = { app: window.PKApp, fetchRun(key, id) -> Promise<run>, auto(key) -> bool,
 * busy() -> hold reason, toast(text), changed(), redraw(...parts) (optional: instead of app.inv for the dataset in view),
 * created(ds, { runId, key, channel, run }) (optional: a dataset of a run was just put on the page),
 * protocol(runId, protocolDetails, datasetRunId) (optional: a fetched run said how it was set up) }.
 */
function createFeed(env) {
  const app = env.app;
  const jobs = new Map();      // run id -> what is known about the run and what is under way for it
  const seen = new Set();      // every dataset id that was on the page in this session
  let tick = 0;                // counts the state polls: at most one automatic fetch per run and poll
  const find = id => app.S.ds.find(d => d.id === id);
  const redraw = env.redraw || app.inv;          // the shell keeps the place in the results table over a redraw

  function job(key, id) {
    if (!jobs.has(id)) jobs.set(id, { key, id, info: {}, live: false, measuring: false, planned: 0, manual: false, loading: false, payload: null, fetched: -1, rev: null, asked: -1, error: '', held: '', settled: null, fetchedSettled: null });
    return jobs.get(id);
  }
  /** Takes the instrument list of /api/state. */
  function track(instruments) {
    const live = new Set();
    tick++;
    for (const inst of instruments) {
      const r = inst.run;
      if (!r) continue;
      live.add(r.id);
      Object.assign(job(inst.key, r.id), {
        live: true, measuring: inst.state === 'measuring', planned: r.plannedCycles || 0, cyclesComplete: r.cyclesComplete, dataRev: r.dataRev, plate: r.plate,
        settled: r.settled == null ? null : r.settled,
        info: { label: inst.label, protocol: r.protocol, startedAt: r.startedAt, excitation: r.excitation, emission: r.emission }
      });
    }
    for (const j of jobs.values()) if (!live.has(j.id)) { j.live = false; j.measuring = false; }
  }
  /** The user asked for this run's curves: Reload, Load the latest curves, or a recorded run from the history.
      source(key, id) -> Promise<run>: where the run comes from this once instead of env.fetchRun (a .pkd file of the
      Experiments folder, a run of Omega's database, a file the program's window was asked to open). */
  function load(key, id, info, shown, source) {
    const j = job(key, id);
    if (info) j.info = info;
    j.manual = true;
    j.shown = shown || null;            // called once the run's dataset is in front (never for one that cannot be shown)
    j.source = source || null;
  }
  function fetchRun(j) {
    const get = j.source || env.fetchRun;
    j.source = null;
    j.loading = true;
    j.asked = tick;
    Promise.resolve().then(() => get(j.key, j.id)).then(run => {
      if (!run || typeof run !== 'object' || !Array.isArray(run.channels)) throw new Error(say('No curves were found in {0}', j.id));
      j.fetched = run.cyclesComplete || 0; j.rev = run.dataRev; j.fetchedSettled = run.settled == null ? null : run.settled; j.payload = run; j.error = '';
      // how the run was set up, when the program says it (a run of an older program does not): for the shell to show
      if (env.protocol && run.protocolDetails !== undefined) { try { env.protocol(String(run.id || j.id), run.protocolDetails, j.id); } catch (e) { /* only shown */ } }
    })
      .catch(e => {
        if (j.manual) env.toast(say('Could not read the curve data: {0}', e.message));      // a run from the history has no card to say it on
        j.error = e.message; j.manual = false; j.shown = null;
      })
      .then(() => { j.loading = false; env.changed(); });
  }
  function show(index) { const S = app.S; S.cur = index; S.zoom = null; S.sort = { key: null, dir: 1 }; }
  /** What the exports of the page say about the data of a run while it is measured. */
  function provenance(ds, j, n) {
    if (!ds.sourceInfo || typeof ds.sourceInfo !== 'object') return;
    const text = inProgressText(n, j.planned, j.live && j.measuring);
    if (text) ds.sourceInfo.provenance = text; else delete ds.sourceInfo.provenance;
  }
  function create(j, run, i, n) {
    const S = app.S, before = app.curDS();
    const ds = app.newDataset(datasetInput(run, i, n, j.info), { name: datasetName(run, i, j.info), file: j.info.label || run.key });
    ds.id = datasetId(j.id, i);
    provenance(ds, j, n);
    // an untouched example makes way, as it does for an import (the page's rule: steps set from the chart's lines are no
    // edit, notes are)
    S.ds = S.ds.filter(d => !(d.isDemo && !d.notes && !d.undo.some(s => !String(s).startsWith('{"k":"set"'))));
    S.ds.push(ds);
    seen.add(ds.id);
    const at = S.ds.indexOf(before);
    if (at >= 0) S.cur = at; else show(S.ds.length - 1);            // what the user has open stays open
    app.invAll();
    env.toast(say('Curves loaded: {0}', ds.name));
    if (env.created) { try { env.created(ds, { runId: j.id, key: j.key, channel: i, run }); } catch (e) { /* the shell's part: the dataset is there */ } }
  }
  function append(ds, j, run, i, n) {
    // always NEW arrays: the page's analysis cache and its autosave both go by array identity
    ds.t = hours(run.seconds, n);
    for (const w of run.channels[i].wells) { const x = ds.wells[w.id]; if (x) x.y = numbers(w.y, n, 1); }
    provenance(ds, j, n);
    ds.ver++;
    if (ds === app.curDS()) redraw('tabs', 'notice', 'plate', 'groups', 'chart', 'results'); else app.inv('tabs');
  }
  /** Puts a fetched run into the page. Returns true when that has to wait for the user. */
  function apply(j) {
    const run = j.payload, n = usableCycles(run), hold = env.busy();
    const auto = j.live && env.auto(j.key);
    let held = false;
    run.channels.forEach((ch, i) => {
      const id = datasetId(j.id, i), ds = find(id), have = ds ? ds.t.length : -1;
      const changed = !!ds && n > 0 && n === have && differs(ds, run, i, n);
      const plan = planChannel(run.plate, n, have, { auto, manual: j.manual, closed: seen.has(id), changed });
      if (plan !== 'create' && plan !== 'append') return;
      if (hold) held = true;
      else if (plan === 'create') create(j, run, i, n);
      else append(ds, j, run, i, n);
    });
    j.held = held ? hold : '';
    if (held) return true;
    if (j.manual) {                               // asked for by hand: say why nothing came, or bring the tab to the front
      const at = app.S.ds.indexOf(find(j.id));
      if (!plateOk(run.plate)) env.toast(say(NOT_DRAWN));
      else if (at < 0) env.toast(say('This run has fewer than 2 cycles: no curves can be shown'));
      else { if (at !== app.S.cur) { show(at); app.invAll(); } if (j.shown) j.shown(); }
    }
    j.payload = null; j.manual = false; j.shown = null;
    return false;
  }
  /** Fetches what is needed and applies what has arrived. Returns true when it should be called again soon. */
  function step() {
    // the page is still reading its saved session back (restorePending: it shows itself already and takes the session
    // when it comes): feeding now would lose that session
    if (app.S.restoring || app.S.restorePending) return true;
    for (const d of app.S.ds) seen.add(d.id);
    let again = false;
    for (const j of jobs.values()) {
      if (!j.loading && !j.payload) {
        const auto = j.live && env.auto(j.key) && plateOk(j.plate) && j.cyclesComplete >= 2 && !(seen.has(j.id) && !find(j.id));
        // dataRev moves with every well that is read; a fetch is only worth it once another cycle is complete, or
        // once the values of complete cycles have changed (`settled`; a server without it: complete cycles only)
        const stale = j.fetched < j.cyclesComplete || (j.settled != null && j.settled !== j.fetchedSettled);
        if (j.manual || (auto && j.asked !== tick && j.rev !== j.dataRev && stale)) fetchRun(j);
      }
      if (j.payload) again = apply(j) || again;
      if (!j.measuring) {                           // a run that has ended: its exports no longer call it in progress
        for (let i = 0, ds; (ds = find(datasetId(j.id, i))); i++) {
          if (!ds.sourceInfo || !ds.sourceInfo.provenance) continue;
          delete ds.sourceInfo.provenance;
          // (drawn once more: what the page holds back while a run is recorded - a curve still rising at its end -
          // is said from now on)
          if (ds === app.curDS()) redraw('results'); else app.inv('tabs');
        }
      }
      if (!j.live && !j.manual && !j.loading && !j.payload) jobs.delete(j.id);
    }
    return again;
  }
  /** For the instrument card: what to say about a live run's curves and which button to offer ('' = none). */
  function describe(id) {
    const j = jobs.get(id);
    if (!j) return { text: '', button: '' };
    if (!plateOk(j.plate)) return { text: say(NOT_DRAWN), button: '' };
    const ds = find(id), auto = env.auto(j.key), closed = !ds && seen.has(id), enough = j.cyclesComplete >= 2;
    const button = closed || j.error ? say('Reload') : !auto && enough && (!ds || ds.t.length < j.cyclesComplete) ? say('Load the latest curves') : '';
    let text;
    if (j.error) text = say('Could not read the curve data: {0}', j.error);
    else if (j.held) text = say(HOLD[j.held] || HOLD.typing);
    else if (j.loading || j.payload) text = say('Loading the curves…');
    else if (ds) text = say(auto ? LOADED : 'Curves loaded: {0} cycles (automatic loading is off)', ds.t.length);
    else if (closed) text = say('The curves tab has been closed');
    else if (!auto) text = say('Automatic loading is off');
    else text = say(enough ? 'Loading the curves…' : 'Curves are loaded once 2 cycles are complete');
    return { text, button };
  }
  return { track, load, step, describe };
}

/* ---------- texts of the instrument card ---------- */
/** A run that ended short of its plan: as the server says (stopped, interrupted, end not seen), or - from a server
    that does not say - at least two cycles short (one short may just be a last cycle that was not caught). */
function endedEarly(inst) {
  if (inst.state !== 'finished' || !inst.run) return false;
  const status = inst.run.status;
  if (status === 'completed') return false;
  if (status === 'stopped' || status === 'interrupted' || status === 'unknown') return true;
  return inst.run.plannedCycles - inst.run.cyclesComplete >= 2;
}
/** "Cycle 37 / 300": the cycle a run is in ("Cycle 37" without a plan). */
const cycleText = (n, planned) => (planned ? say('Cycle {0} / {1}', n, planned) : say('Cycle {0}', n));
/** "98 / 300 cycles": the cycles a run has ("98 cycles" without a plan). */
const cyclesText = (n, planned) => (planned ? say('{0} / {1} cycles', n, planned) : say('{0:cycle}', n));
/** The cycles of a recorded run in a list (r = an item of /api/runs; instruments = those of /api/state):
    "Measuring · 28 / 200 cycles" while it is measured, "98 / 300 cycles" when fewer than planned, "300 cycles"
    otherwise. A record does not tell whether a run was stopped or only not followed to its end (this program was
    closed meanwhile), so it is not called "ended early" here; the tile of a run that this program saw end says so. */
function recordCycles(r, instruments) {
  if (!r || r.cycles == null) return '';
  const live = (instruments || []).some(i => i.state === 'measuring' && i.run && i.run.id === r.id && i.key === r.key);
  const of = cyclesText(r.cycles, r.plannedCycles > r.cycles ? r.plannedCycles : 0);
  return live ? say(STATES.measuring) + ' · ' + of : of;
}
/** The state of an instrument in a word: how its run ended once the server says so (Completed, Stopped early,
    Interrupted, End not seen), else Idle, Measuring, Finished, Ended early, Cannot be read. */
function stateText(inst) {
  const status = inst.run && inst.run.status;
  if (inst.state === 'finished' && status && status !== 'measuring' && has(STATUS, status)) return say(STATUS[status]);
  return endedEarly(inst) ? say('Ended early') : has(STATES, inst.state) ? say(STATES[inst.state]) : inst.state || '';
}
/** Where a run stands, in two parts: { main: "Cycle 37 / 300", note: "32 / 108 wells read in this cycle" }. */
function progressParts(inst) {
  const r = inst.run;
  if (!r) return { main: '', note: '' };
  const planned = r.plannedCycles;
  if (inst.state !== 'measuring' && inst.state !== 'finished') {      // cannot be read now: whether it has ended is not known
    return { main: say(planned ? 'Cycles done: {0} / {1}' : 'Cycles done: {0}', r.cyclesComplete, planned), note: '' };
  }
  if (inst.state !== 'measuring') {
    return { main: planned ? say(endedEarly(inst) ? 'Only {0} / {1} cycles completed' : 'Completed {0} / {1} cycles', r.cyclesComplete, planned) : say('Completed {0:cycle}', r.cyclesComplete), note: '' };
  }
  if (r.cyclesStarted > r.cyclesComplete) return { main: cycleText(r.cyclesStarted, planned), note: say('{0} / {1} wells read in this cycle', r.wellsInCurrentCycle, r.wells) };
  return r.cyclesComplete ? { main: say(planned ? 'Cycles done: {0} / {1}' : 'Cycles done: {0}', r.cyclesComplete, planned), note: say(WAITING_NEXT) }
    : { main: say('Waiting for cycle 1 to begin'), note: '' };
}
function progressText(inst) {
  const p = progressParts(inst);
  if (!p.note) return p.main;
  return p.note === say(WAITING_NEXT) ? say('{0}, waiting for the next cycle', p.main) : p.main + ' · ' + p.note;
}
/** Which parts of a tile show. loaded = the run's dataset is on the page. An instrument that has begun a run whose
    first cycle is not in yet is "measuring" without a run: it is not idle, and there is nothing to draw yet. */
function tileParts(inst, loaded) {
  const run = !!inst.run;
  // (an instrument that is not recorded: no curves, nothing loaded by itself; the shell says why)
  return { run, idle: !run && inst.state === 'idle', chart: run && inst.state !== 'off', numbers: run && !!loaded, open: run && !!loaded, auto: run && inst.state !== 'off' };
}
/** Whether a text is `fmt` (with one number for {0}) as say() makes it, whatever the number. */
function isCount(fmt, text) {
  const [head, tail] = say(fmt, '\u0000').split('\u0000');
  if (tail === undefined || typeof text !== 'string' || text.length <= head.length + tail.length) return false;
  return text.startsWith(head) && text.endsWith(tail) && /^\d+$/.test(text.slice(head.length, text.length - tail.length));
}
/** What a tile says about the curves of its run. d = the feed's describe(run id): { text, button }.
    -> { empty: text in place of the chart, note: a line under the numbers, button: its label or '' }.
    With the curves on the page the plain "Curves loaded: N cycles" is not repeated, everything else is said. */
function tileLive(d, loaded, hasFeed) {
  if (!hasFeed) return { empty: loaded ? '' : say('This page cannot show curves'), note: '', button: '' };
  if (!loaded) return { empty: d.text, note: '', button: d.button };
  return { empty: '', note: isCount(LOADED, d.text) ? '' : d.text, button: d.button };
}
/** The temperature line of a tile: the newest reading of the run, with the run's own target when it has one (known
    once Omega has saved the run; Archimed sends none), never that of an earlier run; without a run, the target that
    was set last, when the server knows it. */
function temperatureText(inst) {
  const run = inst.run;
  if (run && fin(run.temperature)) return run.temperature.toFixed(1) + ' °C' + (run.targetTemperature != null ? ' · ' + say('Target {0}', run.targetTemperature) : '');
  return inst.targetTemperature != null ? say('Last target {0} °C', inst.targetTemperature) : '';
}

/* ---------- the overview: time, progress and what the analysis says about a run right now ---------- */
const pad2 = n => String(n).padStart(2, '0');
/** '2026-01-16T09:00:00' (the instrument PC's own clock) -> milliseconds; NaN when it is not a time. A time with its
    zone ("+08:00", "Z": the experiment files, the events) is that moment. */
function stampMs(text) {
  const s = String(text || ''), m = /^(\d{4})-(\d\d)-(\d\d)[T ](\d\d):(\d\d)(?::(\d\d))?/.exec(s);
  if (!m) return NaN;
  if (/(?:Z|[+-]\d\d:?\d\d)$/i.test(s.trim())) { const at = Date.parse(s.trim()); if (fin(at)) return at; }
  return new Date(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6] || 0).getTime();
}
/** '2026-01-16T09:00:00' or '2026-01-16T09:00:00+08:00' -> the clock time it reads, in this browser's zone
    (milliseconds; NaN when it is not a time): a zone is left out. */
function wallMs(text) {
  const m = /^(\d{4})-(\d\d)-(\d\d)[T ](\d\d):(\d\d)(?::(\d\d))?/.exec(String(text || ''));
  return m ? new Date(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6] || 0).getTime() : NaN;
}
/** A moment as the programs write it: the local time with its offset, "2026-01-20T09:30:00+08:00". */
function localStamp(ms) {
  const d = new Date(ms), off = -d.getTimezoneOffset(), a = Math.abs(off);
  return d.getFullYear() + '-' + pad2(d.getMonth() + 1) + '-' + pad2(d.getDate()) + 'T' + pad2(d.getHours()) + ':' + pad2(d.getMinutes()) + ':' + pad2(d.getSeconds())
    + (off < 0 ? '-' : '+') + pad2(Math.floor(a / 60)) + ':' + pad2(a % 60);
}
/** "11-19 14:30", or "14:30" when that is today. */
function clockText(ms, nowMs) {
  if (!fin(ms)) return '—';
  const d = new Date(ms), now = new Date(nowMs), time = pad2(d.getHours()) + ':' + pad2(d.getMinutes());
  const sameDay = d.getFullYear() === now.getFullYear() && d.getMonth() === now.getMonth() && d.getDate() === now.getDate();
  return sameDay ? time : pad2(d.getMonth() + 1) + '-' + pad2(d.getDate()) + ' ' + time;
}
/** A length of time the way one says it: "3 d 2 h", "9 h 15 min", "12 min", "under 1 min". */
function spanText(seconds) {
  if (!(seconds >= 0)) return '—';
  const m = Math.floor(seconds / 60), h = Math.floor(m / 60), d = Math.floor(h / 24);
  if (d) return h % 24 ? say('{0} d {1} h', d, h % 24) : say('{0} d', d);
  if (h) return m % 60 ? say('{0} h {1} min', h, m % 60) : say('{0} h', h);
  return m ? say('{0} min', m) : say('under 1 min');
}
/** Where a run stands in time. run = the run of /api/state; measuring = it is still going.
    -> { fraction 0..1 or NaN, elapsed s, remaining s or NaN, endsAt ms or NaN }.
    The end is the one the instrument's software expects (`endsAt`: Archimed logs the time left) when it is known.
    Otherwise it follows the instrument's timetable: cycle k begins (k - 1) cycle times after the start (Omega's log of a
    real run shows the readings 900 s apart to the second, the first one right at the start), so the last reading
    begins at start + (planned - 1) cycles and the run is over when that plate is read. Counting "what is left times a
    cycle" from now instead was up to a whole cycle late and jumped back at every reading. Only an instrument that is
    behind that timetable (paused) is counted from now. */
function runTiming(run, measuring, nowMs) {
  const planned = run.plannedCycles || 0, done = Math.min(run.cyclesComplete || 0, planned || Infinity);
  const started = stampMs(run.startedAt), last = stampMs(run.updatedAt), cycle = run.cycleSeconds > 0 ? run.cycleSeconds : NaN;
  const until = measuring ? nowMs : last;
  let endsAt = NaN;
  if (measuring && fin(stampMs(run.endsAt))) endsAt = Math.max(stampMs(run.endsAt), nowMs);          // the instrument's software knows it
  else if (measuring && planned && fin(cycle)) {
    const begun = Math.max(run.cyclesStarted || 0, done), due = fin(started) ? Math.min(planned, Math.floor((nowMs - started) / 1000 / cycle) + 1) : NaN;
    endsAt = fin(due) && begun >= due - 1 ? started + (planned - 1) * cycle * 1000 : nowMs + Math.max(0, planned - done) * cycle * 1000;
    endsAt = Math.max(endsAt, nowMs);
  }
  return {
    fraction: planned ? done / planned : NaN,
    elapsed: fin(started) ? Math.max(0, (until - started) / 1000) : NaN,
    remaining: fin(endsAt) ? (endsAt - nowMs) / 1000 : NaN,
    endsAt
  };
}
/** How long a run of `cycles` readings `cycleSeconds` apart takes: from the first reading to the last (the reading of
    the plate itself, under a minute for 108 wells, comes on top). 0 for a single reading. */
const runSeconds = (cycles, cycleSeconds) => (cycles > 1 && cycleSeconds > 0 ? (cycles - 1) * cycleSeconds : 0);

/** "Running for 9 h 15 min · Expected end 11-19 14:30 (about 2 d 17 h left)" / "Took 40 h · Ended 11-17 02:12". */
function timesText(inst, nowMs) {
  const run = inst.run, measuring = inst.state === 'measuring';
  if (!run) return '';
  const t = runTiming(run, measuring, nowMs), ended = stampMs(run.updatedAt);
  if (!measuring && inst.state !== 'finished') return fin(ended) ? say('Latest data: {0}', clockText(ended, nowMs)) : '';
  return [fin(t.elapsed) ? say(measuring ? 'Running for {0}' : 'Took {0}', spanText(t.elapsed)) : '',
    measuring && fin(t.endsAt) ? say('Expected end {0} (about {1} left)', clockText(t.endsAt, nowMs), spanText(t.remaining)) : '',
    !measuring && fin(ended) ? say('Ended {0}', clockText(ended, nowMs)) : ''].filter(Boolean).join(' · ');
}

/** The times of a run in parts, as timesText says them: { since: "Running for 9 h 10 min" (or "Took …" and "Ended …";
    "Latest data: …" for a run that is neither), eta: "Expected end 11-19 03:45 (about 2 days 17 h left)" while it is
    measured and its end can be told ('' else), reading: while it is measured, when its newest data came and when the
    next reading is due ("Last reading 10:02 (8 min ago) · next about 10:15"; '' else) }. The tile shows each on a line
    of its own. */
function timeParts(inst, nowMs) {
  const run = inst && inst.run, measuring = !!inst && inst.state === 'measuring';
  if (!run) return { since: '', eta: '', reading: '' };
  const t = runTiming(run, measuring, nowMs), ended = stampMs(run.updatedAt);
  if (!measuring && inst.state !== 'finished') return { since: fin(ended) ? say('Latest data: {0}', clockText(ended, nowMs)) : '', eta: '', reading: '' };
  return { since: [fin(t.elapsed) ? say(measuring ? 'Running for {0}' : 'Took {0}', spanText(t.elapsed)) : '', !measuring && fin(ended) ? say('Ended {0}', clockText(ended, nowMs)) : ''].filter(Boolean).join(' · '),
    eta: measuring && fin(t.endsAt) ? say('Expected end {0} (about {1} left)', clockText(t.endsAt, nowMs), spanText(t.remaining)) : '',
    reading: measuring ? readingText(run, nowMs) : '' };
}
/** For a run that is being measured: when its newest data came, and when the next reading is due - one short line.
    The next one is said only where the cycle time is known and the run keeps to its timetable (cycle k begins (k - 1)
    cycle times after the start, as runTiming reasons): a time within one cycle from now, never one that has passed,
    and none after the last cycle. */
function readingText(run, nowMs) {
  const last = stampMs(run.updatedAt);
  if (!fin(last)) return '';
  const started = stampMs(run.startedAt), cycle = run.cycleSeconds > 0 ? run.cycleSeconds * 1000 : NaN, planned = run.plannedCycles || 0;
  const begun = Math.max(run.cyclesStarted || 0, run.cyclesComplete || 0);
  const next = begun > 0 && (!planned || begun < planned) ? started + begun * cycle : NaN;
  return [nowMs >= last ? say('Last reading {0} ({1} ago)', clockText(last, nowMs), spanText((nowMs - last) / 1000)) : say('Last reading {0}', clockText(last, nowMs)),
    next > nowMs && next <= nowMs + cycle ? say('next about {0}', clockText(next, nowMs)) : ''].filter(Boolean).join(' · ');
}
/** For a run that is being measured: the seconds since its last data when that is more than two cycles (and
    more than five minutes) ago, else 0. An instrument that hangs, or software that waits for an answer, shows so. */
function quietSeconds(run, nowMs) {
  const last = stampMs(run.updatedAt);
  if (!fin(last)) return 0;
  const quiet = (nowMs - last) / 1000, limit = Math.max(300, 2 * (run.cycleSeconds || 0) + 60);
  return quiet > limit ? Math.floor(quiet) : 0;
}

/** What the page's analysis says about a dataset, for a tile and for the list of samples.
    ds = the page's dataset; res = its analysis (well id -> result of analyzeWell); grpPosPct = the share of positive
    replicates that makes a group positive; colour(spec) -> '#rrggbb' or null. Times are hours.
    -> { wells, positive, positiveIds, firstTime, groups: [{ id, name, color, wells, positive, call, first, time }], groupsPositive };
    a group's `time` is when it became positive: the rise of the replicate that made the call. */
function runSummary(ds, res, grpPosPct, colour, at) {
  // at (hours): the run as it was then - a well counts as positive once it had crossed its threshold (null: now)
  // (a well above a fixed or negative-control threshold from its first reading on has no call: it does not count,
  // as in the page's positive rates - the core's hasCall)
  const wells = ds.order.map(id => ds.wells[id]).filter(w => w && w.y && !w.excluded && res[w.id] && res[w.id].n > 0 && !res[w.id].aboveStart);
  const isPos = w => !!res[w.id].positive && (at == null || (fin(res[w.id].ttt) && res[w.id].ttt <= at + 1e-9));
  const time = w => { const r = res[w.id]; return fin(r.lag) ? r.lag : fin(r.ttt) ? r.ttt : NaN; };
  const earliest = ws => ws.filter(isPos).map(time).filter(fin).reduce((a, b) => Math.min(a, b), Infinity);
  const positive = wells.filter(isPos);
  const groups = (ds.groups || []).map(g => {
    const ws = wells.filter(w => w.group === g.id), times = ws.filter(isPos).map(time).filter(fin).sort((a, b) => a - b);
    const pos = ws.filter(isPos).length, call = ws.length > 0 && pos / ws.length * 100 >= grpPosPct;
    const need = Math.max(1, Math.ceil(grpPosPct * ws.length / 100 - 1e-9));       // positive wells that make the group positive
    return { id: g.id, name: g.name || '', color: (colour && colour(g.color)) || null, wells: ws.length, positive: pos, call,
      first: times.length ? times[0] : NaN, time: call && times.length >= need ? times[need - 1] : NaN };
  }).filter(g => g.wells);
  const first = earliest(wells);
  return { wells: wells.length, positive: positive.length, positiveIds: positive.map(w => w.id), firstTime: fin(first) ? first : NaN,
    groups, groupsPositive: groups.filter(g => g.call).length };
}
/** The wells that are positive now and were not before (ids). before = null: nothing is new (first look at a run). */
function newlyPositive(before, now) {
  if (!before) return [];
  const known = new Set(before);
  return now.filter(id => !known.has(id));
}
/** "1.66 h" / "99.6 min": a time in hours shown in the unit the page is set to ('h' or 'min'). */
function timeText(hoursValue, unit) {
  if (!fin(hoursValue)) return '—';
  const v = unit === 'min' ? hoursValue * 60 : hoursValue;
  return (v >= 100 ? v.toFixed(0) : v >= 10 ? v.toFixed(1) : v.toFixed(2)) + (unit === 'min' ? ' min' : ' h');
}

/* Looking back in a run from the overview: a dot on the progress bar of a tile. The bar stands for the planned
   cycles (for those read when the plan is not known); the dot stands at a reading of the run's curves, at the newest
   one while the tile is live. */
/** The moment at f (0..1 along the bar): the time (hours) of the reading there, or null at the newest one (live). */
function lookBackAt(ds, f, planned) {
  const n = ds && ds.t ? ds.t.length : 0;
  if (n < 2) return null;
  const of = Math.max(n, planned > 0 ? planned : 0), c = Math.round(Math.min(1, Math.max(0, fin(f) ? f : 1)) * of);
  return c >= n ? null : ds.t[Math.max(1, c) - 1];
}
/** Where the dot stands (0..1 along the bar) for the moment `at` (hours; null: the newest reading). */
function lookBackPlace(ds, at, planned) {
  const n = ds && ds.t ? ds.t.length : 0, of = Math.max(n, planned > 0 ? planned : 0);
  if (!of) return 0;
  if (at == null) return n / of;
  let i = 0;
  while (i < n && ds.t[i] <= at + 1e-9) i++;
  return Math.max(1, i) / of;
}
/** `delta` readings on from the moment `at` (null: the newest reading); past the newest one it is live (null). */
function lookBackStep(ds, at, delta) {
  const n = ds && ds.t ? ds.t.length : 0;
  if (n < 2) return null;
  let i = n;
  if (at != null) { i = 0; while (i < n && ds.t[i] <= at + 1e-9) i++; i = Math.max(1, i); }
  const j = Math.min(n, Math.max(1, i + delta));
  return j >= n ? null : ds.t[j - 1];
}

/** The curves of a dataset for a small chart: every well with data, the positive ones last (drawn on top), thinned
    to about `points` time points. colour(well) -> '#rrggbb' or null (a well or group colour chosen on the page).
    -> { t: number[], tMax, yMin, yMax, curves: [{ id, y: number[], positive, color }] } */
function miniCurves(ds, res, points, colour, at) {          // at (hours): positive as runSummary says (null: now)
  const n = ds.t.length, step = Math.max(1, Math.ceil(n / Math.max(2, points)));
  const index = [];
  for (let i = 0; i < n; i += step) index.push(i);
  if (n && index[index.length - 1] !== n - 1) index.push(n - 1);              // the newest point is always there
  let yMin = Infinity, yMax = -Infinity;
  const curves = ds.order.map(id => ds.wells[id]).filter(w => w && w.y && !w.excluded).map(w => {
    const y = index.map(i => (fin(w.y[i]) ? w.y[i] : NaN));
    for (const v of y) if (fin(v)) { if (v < yMin) yMin = v; if (v > yMax) yMax = v; }
    const r = res && res[w.id];
    return { id: w.id, y, positive: !!(r && r.positive && (at == null || (fin(r.ttt) && r.ttt <= at + 1e-9))), color: (colour && colour(w)) || null };
  });
  curves.sort((a, b) => a.positive - b.positive);
  if (!(yMax > yMin)) { yMin = fin(yMin) ? yMin - 1 : 0; yMax = yMin + 2; }
  const t = index.map(i => ds.t[i]);
  return { t, tMax: t.length ? t[t.length - 1] : 0, yMin, yMax, curves };
}
/** Round figures for an axis from 0..max: [0, step, 2*step, ...] with at most `count` steps above 0. */
function axisSteps(max, count) {
  if (!(max > 0)) return [0];
  const raw = max / Math.max(1, count), pow = Math.pow(10, Math.floor(Math.log10(raw)));
  const step = [1, 2, 2.5, 5, 10].map(f => f * pow).find(v => v >= raw - 1e-12 * raw);
  const out = [];
  for (let i = 0; i * step <= max * (1 + 1e-9); i++) out.push(+(i * step).toPrecision(12));
  return out;
}
/** 98500 -> "98.5K": a signal value in little room. */
function shortNumber(v) {
  if (!fin(v)) return '';
  const a = Math.abs(v);
  if (a >= 1e6) return +(v / 1e6).toPrecision(3) + 'M';
  if (a >= 1e3) return +(v / 1e3).toPrecision(3) + 'K';
  return String(+v.toPrecision(3));
}

/* ---------- why a run ended early (the server looks it up in Windows' event logs around the gap) ---------- */
const REASONS = {
  'power-loss-or-crash': en('the PC lost power or stopped unexpectedly'),
  'windows-update-restart': en('the PC restarted for a Windows update'),
  restart: en('the PC was restarted'),
  shutdown: en('the PC was shut down'),
  sleep: en('the PC went to sleep'),
  'instrument-software-crashed': en('the instrument software stopped with an error'),
  'instrument-software-closed': en('the instrument software was closed'),
  'recorder-stopped': en('the recording program was stopped'),
  unknown: en('reason unknown')
};
/** "03:10" (the clock of the PC, as the time is written), "11-26 03:10" when it is another day than `startedAt`'s. */
function whenOf(at, startedAt) {
  const m = /^(\d{4})-(\d\d)-(\d\d)[T ](\d\d):(\d\d)/.exec(String(at || ''));
  if (!m) return '';
  const day = /^(\d{4}-\d\d-\d\d)/.exec(String(startedAt || ''));
  return (day && day[1] !== m[1] + '-' + m[2] + '-' + m[3] ? m[2] + '-' + m[3] + ' ' : '') + m[4] + ':' + m[5];
}
/** An interruption { at, reason, detail } in words: "03:10 the PC restarted for a Windows update (by TrustedInstaller)". */
function interruptionText(interruption, startedAt) {
  if (!isObj(interruption)) return '';
  const reason = say(has(REASONS, interruption.reason) ? REASONS[interruption.reason] : REASONS.unknown);
  const detail = typeof interruption.detail === 'string' ? interruption.detail.trim() : '';
  const why = detail ? say('{0} ({1})', reason, detail) : reason;
  const when = whenOf(interruption.at, startedAt);
  return when ? when + ' ' + why : why;
}
/** The line a card shows for a run that was interrupted: "Ended early: 03:10 the PC restarted for a Windows update". */
const interruptionLine = run => (run && isObj(run.interruption) ? say('Ended early: {0}', interruptionText(run.interruption, run.startedAt)) : '');

/* ---------- the Experiments folder, Omega's own databases and the data folder (views of the shell) ---------- */
/** The words of a search in lower case; a date may be typed with / or . instead of - (2026/11/15). */
function searchWords(query) {
  return String(query || '').toLowerCase().replace(/(\d)[/.](?=\d)/g, '$1-').split(/\s+/).filter(Boolean);
}
/** Whether every word of a search is found in one of the texts of a row. */
function found(words, texts) {
  const all = texts.filter(t => t != null && t !== '').join('\n').toLowerCase();
  return words.every(w => all.includes(w));
}
/** An instrument as a list gives it: "Omega 0415-001234" as it is, or { model, serial }. */
const instrumentText = v => (v && typeof v === 'object' ? [v.model, v.serial].filter(Boolean).join(' ') : v == null ? '' : String(v));
const whenText = stamp => String(stamp || '').replace('T', ' ').slice(0, 16);
const newestFirst = (a, b) => String(b.startedAt || '').localeCompare(String(a.startedAt || '')) || String(b.name || '').localeCompare(String(a.name || ''));
/** The status of an experiment in a word (Measuring, Completed, Stopped early, Interrupted, End not seen). */
function statusText(status) {
  return status && has(STATUS, status) ? say(STATUS[status]) : status ? String(status) : '';
}
/** GET /api/experiments as the shell keeps it: { items, removed } (an older program answers the items alone). */
function experimentList(answer) {
  const items = Array.isArray(answer) ? answer : isObj(answer) && Array.isArray(answer.items) ? answer.items : [];
  const removed = isObj(answer) && Array.isArray(answer.removed) ? answer.removed : [];
  const archived = isObj(answer) && Array.isArray(answer.archived) ? answer.archived : [];
  return { items: items.filter(isObj), removed: removed.filter(isObj), archived: archived.filter(isObj) };
}
// what is wrong with an experiment file ("problem" of /api/experiments)
const PROBLEMS = { damaged: en('The file is damaged: it cannot be read'), changed: en('The raw data in this file were changed after the run'),
  newer: en('Made by a newer version of this program: please update it to open this file') };
const experimentProblem = e => (e && e.problem ? say(has(PROBLEMS, e.problem) ? PROBLEMS[e.problem] : String(e.problem)) : '');
/** The status in the language in use: the server's own words ({ en, zh }: "Stopped early at cycle 98 of 300") when it
    has them, else the word and the cycles. */
function experimentStatus(e, zh) {
  const own = e && isObj(e.statusText) ? (zh ? e.statusText.zh || e.statusText.en : e.statusText.en || e.statusText.zh) : '';
  const c = e && Array.isArray(e.cycles) ? e.cycles : [], done = c[0], planned = c[1];
  const cycles = fin(done) ? cyclesText(done, planned > done ? planned : 0) : '';
  if (own) return e.status === 'unknown' && cycles ? own + ' · ' + cycles : String(own);
  return [statusText(e && e.status), cycles].filter(Boolean).join(' · ');
}
const DAYS = { today: 0, week: 7, month: 30, year: 365 };
/** The experiments of the list that a search and the filters find (the search looks into the experiment notes too where
    the list has them: the program's own window asks for them, the online view never gets them). filter = { instrument
    ('' = all), date ('', 'today', 'week', 'month', 'year'), status ('', a status, or 'problem'), sort ('newest',
    'oldest', 'name') }. */
function experimentRows(list, query, filter, nowMs) {
  const words = searchWords(query), f = filter || {}, now = fin(nowMs) ? nowMs : Date.now();
  let since = -Infinity;
  if (f.date && has(DAYS, f.date)) { const d = new Date(now); d.setHours(0, 0, 0, 0); since = d.getTime() - DAYS[f.date] * 86400e3; }
  const rows = (Array.isArray(list) ? list : []).filter(e => isObj(e)
    && (!f.instrument || instrumentText(e.instrument) === f.instrument)
    && (!f.status || (f.status === 'problem' ? !!e.problem : e.status === f.status))
    && (!f.operator || String(e.operator || '').trim() === f.operator)
    && (since === -Infinity || stampMs(e.startedAt) >= since)
    && found(words, [e.name, e.file, whenText(e.startedAt), e.startedAt, instrumentText(e.instrument), statusText(e.status),
      isObj(e.statusText) ? e.statusText.en : '', isObj(e.statusText) ? e.statusText.zh : '', e.operator, e.samples, e.notes, e.runId]));
  if (f.sort === 'name') return rows.sort((a, b) => String(a.name || '').localeCompare(String(b.name || ''), undefined, { numeric: true }) || newestFirst(a, b));
  if (f.sort === 'instrument') return rows.sort((a, b) => instrumentText(a.instrument).localeCompare(instrumentText(b.instrument)) || newestFirst(a, b));
  // (those without an operator last)
  if (f.sort === 'operator') return rows.sort((a, b) => (!a.operator - !b.operator) || String(a.operator || '').localeCompare(String(b.operator || '')) || newestFirst(a, b));
  rows.sort(newestFirst);
  return f.sort === 'oldest' ? rows.reverse() : rows;
}
/** What a row of the Experiments list says under the name:
    "2026-01-15 10:30 · Omega 0415-001234 · Completed · 300 cycles · alice". */
function experimentMeta(e, zh) {
  return [whenText(e.startedAt), instrumentText(e.instrument), experimentStatus(e, zh), e.operator ? String(e.operator) : ''].filter(Boolean).join(' · ');
}
/** The experiments the page's command palette finds (Ctrl+K: S.paletteFind; P 0.2): as the list's search finds them, those
    whose name starts with what was typed first, then the newest; at most 8; none with a problem (they cannot be opened). */
function paletteExperiments(list, query, nowMs) {
  const words = searchWords(query);
  if (!words.length) return [];
  const rows = experimentRows((Array.isArray(list) ? list : []).filter(e => isObj(e) && !e.problem), query, {}, nowMs);
  const starts = e => (String(e.name || e.file || '').toLowerCase().startsWith(words[0]) ? 0 : 1);
  return rows.map((e, i) => [e, starts(e), i]).sort((a, b) => a[1] - b[1] || a[2] - b[2]).slice(0, 8).map(x => x[0]);
}
/** The instruments the experiments were measured on (for the filter), in order. */
function instrumentsOf(list) {
  return [...new Set((Array.isArray(list) ? list : []).map(e => instrumentText(isObj(e) ? e.instrument : '')).filter(Boolean))].sort();
}
/** The operators of the experiments (for the filter), in order. */
function operatorsOf(list) {
  return [...new Set((Array.isArray(list) ? list : []).map(e => (isObj(e) ? String(e.operator || '').trim() : '')).filter(Boolean))].sort((a, b) => a.localeCompare(b));
}
/** The archived experiments that a search finds, by month (newest month first): [{ month, rows }]. */
function archivedMonths(list, query) {
  const words = searchWords(query), months = new Map();
  for (const e of (Array.isArray(list) ? list : []).filter(isObj)) {
    if (!found(words, [e.name, e.month, whenText(e.startedAt), instrumentText(e.instrument), e.runId])) continue;
    const m = String(e.month || String(e.startedAt || '').slice(0, 7));
    if (!months.has(m)) months.set(m, []);
    months.get(m).push(e);
  }
  return [...months.entries()].sort((a, b) => b[0].localeCompare(a[0])).map(([month, rows]) => ({ month, rows: rows.sort(newestFirst) }));
}
/** The experiments whose files were deleted (restorable) that a search finds, newest first. */
function removedRows(list, query) {
  const words = searchWords(query);
  return (Array.isArray(list) ? list : []).filter(r => isObj(r) && found(words, [r.name, whenText(r.startedAt), instrumentText(r.instrument), r.runId])).sort(newestFirst);
}
/** The runs of Omega's own databases (GET /api/bmg/history: { key, install, user, testName, id1, startedAt, reader,
    serial, wells, cycles }) that a search finds, newest first. */
function omegaRows(list, query) {
  const words = searchWords(query);
  return (Array.isArray(list) ? list : []).filter(r => r && typeof r === 'object'
    && found(words, [r.id1, r.testName, whenText(r.startedAt), r.startedAt, r.reader, r.serial, r.user, r.install])).sort(newestFirst);
}
/** The name of a run of Omega's database: the ID1 typed in Omega, else its protocol. */
const omegaTitle = r => String(r.id1 || r.testName || '') || say('Experiment');
/** "2026-01-15 10:30 · FLUOstar Omega 415-0012 · 384 wells · 40 cycles · User alice" (and the protocol when ID1 names the run). */
function omegaMeta(r) {
  const wells = Number(r.wells), cycles = r.cycles == null || r.cycles === '' ? NaN : Number(r.cycles);
  return [whenText(r.startedAt), r.id1 && r.testName && r.id1 !== r.testName ? r.testName : '', instrumentText({ model: r.reader, serial: r.serial }),
    wells > 0 ? say('{0} wells', wells) : '', fin(cycles) ? say('{0:cycle}', cycles) : '', r.user ? say('User {0}', r.user) : ''].filter(Boolean).join(' · ');
}
/** The name of the dataset of a run of Omega's database: "RT-QuIC 3 · FLUOstar Omega 415-0012 · 01-15 10:30". */
const omegaName = r => [omegaTitle(r), instrumentText({ model: r.reader, serial: r.serial }), whenText(r.startedAt).slice(5)].filter(Boolean).join(' · ');

/** A run that comes whole - the run.json of a .pkd file (the body of /api/run, or a record of an older version:
    { summary, data, label, instrument }), the body of /api/run as Omega's database gives it, or either as a JSON text -
    as the feed's load() takes it: { run, info }; null when it holds no curves. extra = what a list knows ({ name,
    label, protocol, startedAt }); a name given there names the dataset. */
function runOf(json, extra) {
  let j = json;
  if (typeof j === 'string') { try { j = JSON.parse(j); } catch (e) { return null; } }
  if (!j || typeof j !== 'object') return null;
  const data = j.data && typeof j.data === 'object' && Array.isArray(j.data.channels) ? j.data : j;
  if (!Array.isArray(data.channels) || !data.channels.length || !data.plate) return null;
  const sum = j.summary && typeof j.summary === 'object' ? j.summary : {}, x = extra || {};
  const pick = (...values) => { for (const v of values) if (v != null && v !== '') return String(v); return ''; };
  const info = { label: pick(x.label, j.label, instrumentText(j.instrument), data.key), protocol: pick(x.protocol, sum.protocol, data.protocol),
    startedAt: pick(x.startedAt, sum.startedAt, data.startedAt), excitation: pick(sum.excitation, data.excitation), emission: pick(sum.emission, data.emission) };
  if (x.name) info.name = String(x.name);
  // a run that does not say how many cycles are complete (a run of a database): all that have a time (it has ended)
  const complete = fin(data.cyclesComplete) ? data.cyclesComplete : Array.isArray(data.seconds) ? data.seconds.length : 0;
  const run = Object.assign({}, data, { key: pick(data.key, j.instrument && j.instrument.key), id: pick(data.id, sum.id), cyclesComplete: complete });
  const layout = j.omegaLayout || data.omegaLayout || sum.omegaLayout;
  if (layout) run.omegaLayout = layout;
  // how it was set up (protocolDetails: the program's record has it in its summary, a run of /api/run in itself)
  const details = [data.protocolDetails, sum.protocolDetails, j.protocolDetails].find(v => v !== undefined);
  if (details !== undefined) run.protocolDetails = details;
  return { run, info };
}
/** An id for a dataset that the page keeps over a restart (letters, digits, - and _; with a channel's "-chN" at most
    128). An id that is one already stays as it is, so a run gets the same dataset from wherever it is opened. */
function safeId(text) {
  const s = String(text == null ? '' : text);
  if (/^[A-Za-z0-9_-]{1,100}$/.test(s)) return s;
  let hash = 2166136261;
  for (let i = 0; i < s.length; i++) { hash ^= s.charCodeAt(i); hash = Math.imul(hash, 16777619) >>> 0; }
  return (s.replace(/[^A-Za-z0-9_-]+/g, '_').replace(/^_+|_+$/g, '').slice(0, 80) || 'run') + '-' + hash.toString(36);
}

const GB = 1024 * 1024 * 1024;
/** "0.8 GB" / "640 MB": free room on a disk. */
const bytesText = n => (!(n >= 0) ? '' : n >= GB ? (n / GB).toFixed(1) + ' GB' : Math.round(n / 1048576) + ' MB');
/** What the red bar of an older server says ('' = nothing is wrong). storage = "storage" of /api/state ({ ok, message,
    messageZh, freeBytes, experimentsFolder }); zh = the page is in Chinese (the server words its message in both). */
function storageProblem(storage, zh) {
  if (!storage || typeof storage !== 'object' || storage.ok !== false) return '';
  const own = zh ? storage.messageZh || storage.message : storage.message || storage.messageZh;
  if (own) return String(own);
  return fin(storage.freeBytes) && storage.freeBytes < GB ? say('Only {0} free on the disk of the data folder: new data may not be saved.', bytesText(storage.freeBytes))
    : say('The data could not be saved: please check the disk of the data folder.');
}
/** Where a file of the Experiments folder (a path in it with /, or '' for the folder) is, for finding it by hand. */
function placeOf(folder, file) {
  const base = String(folder || 'PlateKineticsLive-data\\Experiments').replace(/[\\/]+$/, '');
  return file ? base + '\\' + String(file).replace(/\//g, '\\') : base;
}
/** Whether a full path lies in a folder (Windows: case does not count, / and \ are the same). */
function inFolder(path, folder) {
  const norm = p => String(p || '').replace(/\//g, '\\').replace(/\\+$/, '').toLowerCase();
  const f = norm(folder), p = norm(path);
  return !!f && p.startsWith(f + '\\');
}

/* ---------- problems: banners at the top of the window, by severity ---------- */
const SEVERITY = { error: 0, warning: 1, info: 2 };
/** The problems of /api/state as banners: [{ key, code, severity, text, since, dismissible, instrument }], errors first.
    dismissed = { key: since } of the banners the user closed: a problem that comes again (another "since") shows
    again. A server without "problems" has the red bar of its "storage" only. */
function problemLines(state, dismissed, zh) {
  if (!isObj(state)) return [];
  if (!Array.isArray(state.problems)) {
    const text = storageProblem(state.storage, zh);
    return text ? [{ key: 'storage|', code: 'storage', severity: 'error', text, since: '', dismissible: false, instrument: '' }] : [];
  }
  const closed = isObj(dismissed) ? dismissed : {};
  return state.problems.filter(isObj).map((p, i) => {
    const severity = has(SEVERITY, p.severity) ? p.severity : 'info', key = String(p.code || '') + '|' + String(p.instrument || '');
    const own = zh ? p.messageZh || p.message : p.message || p.messageZh, text = own ? String(own) : String(p.code || '');
    return { key, code: String(p.code || ''), severity, text: p.instrument ? say('{0}: {1}', reader(p.instrument).name, text) : text,
      since: String(p.since || ''), dismissible: !!p.dismissible, instrument: String(p.instrument || ''), order: i };
  }).filter(p => !(p.dismissible && has(closed, p.key) && closed[p.key] === p.since))
    .sort((a, b) => SEVERITY[a.severity] - SEVERITY[b.severity] || a.order - b.order);
}

/* ---------- events: an experiment completed, stopped, was interrupted, brought no new data, could not be saved ---------- */
const KINDS = { completed: en('Completed'), stopped: en('Stopped early'), interrupted: en('Interrupted'), stuck: en('No new data'), 'save-failed': en('Could not be saved') };
const EVENT_KINDS = Object.keys(KINDS);
/** What tells an event apart from every other, also over a restart of the server. */
const eventKey = e => String(isObj(e) ? e.id : '') + '|' + String(isObj(e) ? e.at || '' : '');
/** The events of /api/state not announced yet (seen: the keys announced; an array or a Set), oldest first. */
function newEvents(events, seen) {
  const known = seen instanceof Set ? seen : new Set(Array.isArray(seen) ? seen : []);
  return (Array.isArray(events) ? events : []).filter(e => isObj(e) && e.id != null && !known.has(eventKey(e)))
    .sort((a, b) => (Number(a.id) || 0) - (Number(b.id) || 0));
}
/** The problems of /api/state that are told as notifications too (as the tray tells them: Notifications.cs
    KindOfProblem): an instrument that cannot be read, the disk nearly full, a backup or a save that failed, a recorder
    that hangs - each as an event of its own (its id the problem's code and instrument, its time when it began: told once
    for each time it comes). */
const PROBLEM_KINDS = { unreadable: 'disconnected', 'disk-low': 'disk-low', 'disk-critical': 'disk-low', 'backup-failed': 'backup-failed', 'storage-failed': 'save-failed', 'recorder-stuck': 'stuck' };
function problemEvents(problems) {
  return (Array.isArray(problems) ? problems : []).filter(p => isObj(p) && has(PROBLEM_KINDS, p.code) && p.since)
    .map(p => ({ id: 'p:' + p.code + ':' + (p.instrument || ''), at: String(p.since), kind: PROBLEM_KINDS[p.code], instrument: p.instrument || '', message: String(p.message || ''),
      messageZh: String(p.messageZh || ''), problem: true }));
}
/** The title of an event: "Reader 1: Completed". */
// (the kinds of version 2 of the program's settings, beside the ones it always had)
const MORE_KINDS = { started: en('Started'), disconnected: en('Cannot be reached'), 'disk-low': en('Disk nearly full'), 'disk-critical': en('Disk full'),
  'backup-failed': en('Backup failed'), update: en('New version') };
const kindText = kind => say(has(KINDS, kind) ? KINDS[kind] : has(MORE_KINDS, kind) ? MORE_KINDS[kind] : String(kind || ''));
const eventTitle = e => (e.instrument ? say('{0}: {1}', reader(e.instrument).name, kindText(e.kind)) : kindText(e.kind));
/** What the server says about an event, in the language in use. */
const eventText = (e, zh) => String((zh ? e.messageZh || e.message : e.message || e.messageZh) || '');

/* ---------- the analysis of an experiment: saved into its .pkd file, restored when it is opened ---------- */
/** The run a dataset belongs to: { runId, channel } ("Omega2-20260120-093000-ch2" -> channel 1). */
function runOfDataset(id) {
  const m = /^(.+)-ch(\d+)$/.exec(String(id || ''));
  return m && +m[2] >= 2 ? { runId: m[1], channel: +m[2] - 1 } : { runId: String(id || ''), channel: 0 };
}
/** A run id as the programs make them: "<instrument key>-yyyyMMdd-HHmmss". */
const isRunId = id => /^[A-Za-z0-9][A-Za-z0-9 ._()-]{0,100}-\d{8}-\d{6}$/.test(String(id || ''));
/** JSON with the keys of every object in order: the same data gives the same text. */
function stableJson(v) {
  if (Array.isArray(v)) return '[' + v.map(stableJson).join(',') + ']';
  if (isObj(v)) return '{' + Object.keys(v).sort().filter(k => v[k] !== undefined).map(k => JSON.stringify(k) + ':' + stableJson(v[k])).join(',') + '}';
  return JSON.stringify(v === undefined ? null : v);
}
/** What decides whether an analysis has changed: the names, the groups and their wells (of the one grouping layer), the
    excluded wells (the plate's, the same in every layer), the notes, the settings (withSettings: false for an analysis
    that has none, made from a plate layout), the operator, the grouping layers when there are two or more (their names,
    order, groups and wells: a layer added, renamed, moved or deleted is a change; the name of a single layer when it is
    not the name a new plate gives it), the frames of each layer, and the colours (of the groups of every layer, the
    palettes of the layers, the own colours of the wells) - not the time it was made, its results (they follow from the
    rest), whether a group is shown in the chart, or what is a view: which layer is the active one and how the layers
    are shown (page.layerView: Expand / Stack; analysisView: Save / Ctrl+S writes it, a view alone is not saved by
    itself). A part that an analysis does not have (one grouping layer of the name it was given, no frames, the colours
    a new plate gives: every group the colour of its place in the palette, no palette, no colour of a well) is left
    out: such an analysis has the signature it always had. An analysis of the layout build (11-26, never released) said
    the excluded wells of each layer: all of them count, as the page puts them all on the plate. */
/** The names of the one grouping layer of a new plate (the page's "Layer 1", in English and Chinese, and its "Set 1" of
    the versions before the layers): a single layer named so is no part of the signature. */
const DEFAULT_LAYER_NAMES = ['Layer 1', '\u5206\u7ec4\u5c42 1', 'Set 1', '\u65b9\u6848 1'];      // (Layer 1, Set 1 in Chinese)
function analysisSig(a, operator, withSettings) {
  if (!isObj(a)) return '';
  const sorted = list => (Array.isArray(list) ? list.filter(w => typeof w === 'string').slice().sort() : []);
  const groupsOf = list => (Array.isArray(list) ? list : []).filter(isObj).map(g => ({ name: String(g.name || ''), wells: sorted(g.wells), role: g.role || '' }));
  const page = isObj(a.page) ? a.page : {};
  const sets = (Array.isArray(page.groupingSets) ? page.groupingSets : []).filter(isObj);
  const lists = [page.excluded].concat(sets.map(s => s.excluded)).filter(Array.isArray);
  const sig = { samples: isObj(a.samples) ? a.samples : {},
    notes: String(a.notes || '').trim(), excluded: [...new Set(sorted([].concat(...lists)))],
    settings: withSettings === false ? null : isObj(a.settings) ? a.settings : {},
    operator: String(operator == null ? a.operator || '' : operator).trim() };
  // more than one grouping layer: each one's name, groups and wells (a layer copied in from another dataset is a change);
  // the groups of the active one (a.groups) are no part then, which layer is the active one being a view
  if (sets.length > 1) sig.sets = sets.map(s => ({ name: String(s.name || ''), groups: groupsOf(s.groups) }));
  // one grouping layer: its groups, and its name once it is renamed (the names a new plate gives it, in either
  // language, are left out)
  else {
    sig.groups = groupsOf(a.groups);
    const one = String((sets.length ? sets[0].name : page.groupingSet) || '').trim();
    if (one && !DEFAULT_LAYER_NAMES.includes(one)) sig.set = one;
  }
  // the frames: of each grouping layer (one that does not say its own - an analysis of before - has those of the page,
  // as the page reads it; one that says its excluded wells - the layout build - has none then; null: none), or of the
  // page when there is one layer
  const obj = v => (isObj(v) ? v : null);
  const frames = sets.length > 1 ? sets.map(s => obj(s.frames) || (Object.prototype.hasOwnProperty.call(s, 'frames') || Array.isArray(s.excluded) ? null : obj(page.frames))) : [obj(page.frames)];
  if (frames.some(Boolean)) sig.frames = frames;
  // the colours: of the groups of each layer (in their order), the palette of each layer, the wells' own colours
  const tints = (sets.length > 1 ? sets : [Object.assign({}, sets[0], { groups: a.groups })]).map(s => ({
    colors: (Array.isArray(s.groups) ? s.groups : []).filter(isObj).map(g => String(g.color || '')),
    palette: s.palette === 'seq' || s.palette === 'mark' ? s.palette : '', hue: s.palette === 'seq' ? String(s.hue || '') : '' }));
  if (!tints.every(t => !t.palette && t.colors.every((c, i) => !c || c === 'slot:' + (i + 1)))) sig.colors = tints;
  if (isObj(page.colors) && Object.keys(page.colors).length) sig.wellColors = page.colors;
  return stableJson(sig);
}
/** The signature of the versions before the grouping layers (Plate Kinetics Live 2.5 and before: the names, the groups
    of the active grouping set, its excluded wells, the notes, the settings, the operator). A browser of before kept the
    signatures of its datasets so (a record without "v": createSync, adopt): known again by it once after the update,
    the dataset is not taken for one with changes of this device. Never changed. */
function analysisSigV1(a, operator, withSettings) {
  if (!isObj(a)) return '';
  const sorted = list => (Array.isArray(list) ? list.filter(w => typeof w === 'string').slice().sort() : []);
  const page = isObj(a.page) ? a.page : {};
  return stableJson({ samples: isObj(a.samples) ? a.samples : {},
    groups: (Array.isArray(a.groups) ? a.groups : []).filter(isObj).map(g => ({ name: String(g.name || ''), wells: sorted(g.wells), role: g.role || '' })),
    notes: String(a.notes || '').trim(), excluded: sorted(page.excluded),
    settings: withSettings === false ? null : isObj(a.settings) ? a.settings : {},
    operator: String(operator == null ? a.operator || '' : operator).trim() });
}
/** The version of analysisSig that a browser's record of a dataset is made with ({ r, h, v }; none: analysisSigV1). */
const SIG_VERSION = 2;
/** How an analysis shows its grouping layers: which one is the active one, and page.layerView (Expand / Stack, what
    the curves and the statistics follow). A view: no part of the signature (it is not saved by itself), but Save /
    Ctrl+S writes it when it is not the view of the version the dataset is based on (createSync().saveNow). */
function analysisView(a) {
  if (!isObj(a)) return '';
  const page = isObj(a.page) ? a.page : {}, sets = (Array.isArray(page.groupingSets) ? page.groupingSets : []).filter(isObj);
  return stableJson({ active: sets.length > 1 ? sets.findIndex(s => s.active === true) : 0, view: isObj(page.layerView) ? page.layerView : null });
}
/** Whether a saved analysis holds the settings it was made with (one made from a plate layout holds none). */
const hasSettings = a => isObj(a) && isObj(a.settings) && Object.keys(a.settings).length > 0;
/** The problems of one instrument (for its tile) in the language in use; "unreadable" is the tile's own message. */
function instrumentProblems(state, key, zh) {
  return (isObj(state) && Array.isArray(state.problems) ? state.problems : []).filter(p => isObj(p) && p.instrument === key && p.code !== 'unreadable')
    .map(p => String((zh ? p.messageZh || p.message : p.message || p.messageZh) || p.code || ''));
}
/** What the instrument's program says on its tile ("message"), in the language in use: in Chinese its own "messageZh"
    where it words one, else the English through the page's tables (translate); '' for an instrument not recorded. */
function instrumentMessage(inst, zh, translate) {
  if (!isObj(inst) || inst.state === 'off' || !inst.message) return '';
  if (zh && inst.messageZh) return String(inst.messageZh);
  return typeof translate === 'function' ? String(translate(String(inst.message)) || '') : String(inst.message);
}
/** The analysis to save: the page's, with who saves it and who ran the experiment, and the channel it came from. */
function analysisToSave(a, extra) {
  const x = extra || {}, out = Object.assign({}, a);
  out.savedAt = localStamp(fin(x.now) ? x.now : Date.now());          // (the program writes its own when it keeps it)
  if (x.savedBy) out.savedBy = String(x.savedBy);
  out.operator = x.operator ? String(x.operator) : null;
  if (fin(x.channel) && x.channel > 1) out.channel = x.channel;
  return out;
}
/** Sample names (and groups) as a plate layout gives them, in any of the shapes the programs write: { A1: 'name' },
    { A1: { name, group } }, { wells: { ... } } or [{ well, name, group }]. -> { names: { A1 }, groups: { A1 } }. */
function layoutNames(layout) {
  const names = {}, groups = {};
  const put = (well, v) => {
    if (typeof well !== 'string' || !/^[A-P]([1-9]|1\d|2[0-4])$/.test(well)) return;
    if (typeof v === 'string' || typeof v === 'number') { if (String(v).trim()) names[well] = String(v).trim(); return; }
    if (!isObj(v)) return;
    const name = v.name != null ? v.name : v.sample != null ? v.sample : v.id;
    if (name != null && String(name).trim()) names[well] = String(name).trim();
    if (v.group != null && String(v.group).trim()) groups[well] = String(v.group).trim();
  };
  const src = isObj(layout) && isObj(layout.wells) ? layout.wells : layout;
  if (Array.isArray(src)) for (const v of src) { if (isObj(v)) put(v.well || v.id, v); }
  else if (isObj(src)) for (const well in src) put(well, src[well]);
  return { names, groups };
}
/** An analysis that names the wells of a fresh dataset after a plate layout (and groups them by its groups): the
    other wells keep the names they have. */
function namesAnalysis(ds, layout) {
  const { names, groups } = layoutNames(layout);
  if (!Object.keys(names).length && !Object.keys(groups).length) return null;
  const samples = {};
  for (const id of ds.order || []) { const w = ds.wells[id]; const n = has(names, id) ? names[id] : w && w.name; if (n) samples[id] = n; }
  const byName = new Map();
  for (const id of ds.order || []) if (has(groups, id)) { if (!byName.has(groups[id])) byName.set(groups[id], []); byName.get(groups[id]).push(id); }
  return { format: 'plate-kinetics-live-analysis/1', samples, groups: [...byName].map(([name, wells]) => ({ name, wells })), notes: ds.notes || '' };
}
/** What became of the Excel file when an analysis was saved (or the file made again): a sentence, '' when written. */
function xlsxText(xlsx) {
  const s = String(xlsx || '');
  if (s.startsWith('saved-as:')) return say('The Excel file was open or had been changed, so a new one was made: {0}', s.slice(9).split('/').pop());
  if (s.startsWith('failed:')) return say('The Excel file could not be made: {0}', s.slice(7));
  return '';
}

/* ---------- the annotation of an experiment, the same on every device that shows it ----------
   An experiment has one annotation: analysis.json in its .pkd on the instrument PC (GET/POST /api/analysis; online the
   same routes of the online server, which forwards the save of an annotation and nothing else). For each dataset of an
   experiment a device keeps the version of the instrument the dataset shows ("rev") and what the dataset said then (its
   signature, analysisSig): what differs from that is a change made on this device.
   - A change is saved by itself about 3 s after the last one (Save or Ctrl+S: at once), where this device may save: in
     the program's window, and online when signed in. Online and not signed in a change stays in this browser. A
     dataset the page changed while it was not in view (a grouping set copied into it: touch) is saved the same way.
   - A save that does not get through (the instrument PC cannot be reached) is tried again every 30 s.
   - A newer version of the instrument goes into a dataset without changes by itself. With changes it waits for the
     user ("Newer on the instrument"): Restore from instrument takes it, Save puts this device's over it (the last save wins).
   - Every save says the version it was made on ("baseRev": the program's rev this device knows, 0 = nothing saved), so
     that it does not silently go over a save it has not seen: the program (2.6 and later) then refuses it (409, with
     its newest version), which is taken in as that newer version, with this device's changes waiting for the user.
     Save / Ctrl+S in that state names the newer version: it goes over exactly that one. A refusal whose version is this
     very save (a try of it got through, its answer was lost) counts as saved; one whose version says the same as the
     version the dataset is based on (a view saved elsewhere) is saved on it at once.
   - The workbook (.xlsx) is made again on Save / Ctrl+S ("now"), when the experiment is left or closed ("leave"), and by
     the program itself at most 10 minutes after an automatic save, which does not make it (program's window only). The
     program says what became of it with every save ("xlsx": written, saved-as:, current, pending = it makes it later
     itself, failed:).
   Everything is driven by tick(), every second and after the user did something, with the time of env.now(): the tests
   run it on a clock of their own. The program's revs are compared as "r<n>"; a program without revs is told apart by
   the time of its save ("t<savedAt>"); '' = nothing saved; null = not known yet. */
const SYNC = { saveAfterMs: 3000, retryMs: 30000, checkMs: 10000, askMs: 5000 };
/** A short fingerprint of a text (53 bits, base 36): what a browser keeps of a dataset's signature to know it again. */
function textHash(text) {
  const s = String(text == null ? '' : text);
  let h1 = 0xdeadbeef, h2 = 0x41c6ce57;
  for (let i = 0; i < s.length; i++) { const c = s.charCodeAt(i); h1 = Math.imul(h1 ^ c, 2654435761); h2 = Math.imul(h2 ^ c, 1597334677); }
  h1 = Math.imul(h1 ^ (h1 >>> 16), 2246822507) ^ Math.imul(h2 ^ (h2 >>> 13), 3266489909);
  h2 = Math.imul(h2 ^ (h2 >>> 16), 2246822507) ^ Math.imul(h1 ^ (h1 >>> 13), 3266489909);
  return (4294967296 * (2097151 & h2) + (h1 >>> 0)).toString(36);
}
/** A rev of the program ("analysisRev" of /api/state and /api/runs, "rev" of /api/analysis) as compared here. */
const revKey = v => (v == null || v === '' || String(v) === '0' ? '' : 'r' + String(v));
/** The version an answer of GET /api/analysis describes. */
function versionOf(answer) {
  if (!isObj(answer)) return '';
  const r = revKey(answer.rev), a = isObj(answer.analysis) ? answer.analysis : null;
  return r || (a ? 't' + String(answer.savedAt || a.savedAt || '') : '');
}
const revNumber = key => (/^r\d+$/.test(String(key || '')) ? +String(key).slice(1) : NaN);
/** The version a save is made on as the program counts it ("baseRev" of POST /api/analysis: 0 = nothing was saved);
    undefined where this device does not know it (a program without revs, which goes by the last save as before). */
const baseRevOf = key => (key === '' ? 0 : fin(revNumber(key)) ? revNumber(key) : undefined);
/** A save refused because the experiment was saved meanwhile (409 with the version saved now: "conflict" of the
    program, "changed" of the online server; { rev, analysis, savedAt, savedBy }); null for any other failure. */
const conflictOf = e => (e && e.status === 409 && isObj(e.data) && (e.data.error === 'conflict' || e.data.error === 'changed') ? e.data : null);
/** The most a request that outlives the page (fetch keepalive: the save as the page is closed) may carry: Chromium does
    not send one whose body is over 64 KiB (all of them together) at all, and the annotation of a 384-well run with its
    results is larger. Such a body goes as a normal request, which mostly still reaches the program while the window
    closes the page; when it does not, the page's own session keeps the change, saved the next time it is opened. */
const KEEPALIVE_BYTES = 60000;
/** Whether a body (a text, bytes, or none) may go with keepalive. */
function keepaliveFits(body) {
  if (body == null) return true;
  if (typeof body !== 'string') { const n = body.byteLength != null ? body.byteLength : body.size; return fin(n) && n <= KEEPALIVE_BYTES; }
  if (body.length * 3 <= KEEPALIVE_BYTES) return true;              // (UTF-8: at most 3 bytes for a UTF-16 unit)
  return body.length <= KEEPALIVE_BYTES && typeof TextEncoder === 'function' && new TextEncoder().encode(body).length <= KEEPALIVE_BYTES;
}
/** Whether two annotations say the same (names, groups and their wells, exclusions, notes, settings). */
const sameAnnotation = (a, b) => (!isObj(a) && !isObj(b)) || (isObj(a) && isObj(b) && analysisSig(a, '', true) === analysisSig(b, '', true));

/**
 * env = { now() -> ms,
 *   look(dsId) -> { sig, analysis } | null: the page's annotation of a dataset (null: not on the page),
 *   apply(dsId, analysis, undo): puts an annotation into a dataset (throws for one it cannot take),
 *   datasets(runId) -> [dsId]: the datasets of the experiment on the page,
 *   online() -> bool, canSave(x) -> bool: this device may save into the experiment now,
 *   fileOnly(x) -> bool: a .pkd outside the Experiments folder, saved by the program's window (no revs),
 *   canBook(x) -> bool: its workbook can be made (the experiment's file is known),
 *   extra(x, dsId) -> { savedBy, operator, channel }: what goes with a save (analysisToSave),
 *   save(x, analysis, { xlsx: 'now' | 'leave' | '' (the workbook follows), keepalive, baseRev (the version it is made
 *   on; undefined: not said) }) -> Promise<{ rev, savedAt, savedBy, xlsx, previous }> (rejects with .status; 409: no
 *   second try would change it - unless .data says the version saved meanwhile: conflictOf), savedText(x) -> what Save
 *   says when it is done ('' = "Saved to the experiment"),
 *   load(x) -> Promise<{ analysis, rev, savedAt, savedBy, file, previous }>, revert(x) -> Promise<answer>,
 *   workbook(x, { how: 'now' | 'leave', keepalive }) -> Promise<{ xlsx }>, file(x, file): the experiment's file,
 *   store: { get(dsId), set(dsId, { r, h, v } | null) }: what the browser keeps over a reload (v: SIG_VERSION),
 *   busy() -> bool: not now (a half-typed name, a drag), toast(text, ms), changed(): draw again,
 *   signIn(): online, ask the user to sign in; signedOut(): a save was refused for want of a sign-in,
 *   forget(dsId) -> bool: the page's undo steps of a dataset dropped (true: it had some),
 *   ask(title, lines, okLabel) -> Promise<bool>: a question before something that cannot be taken back (title and
 *   okLabel fixed labels, en()) }
 */
function createSync(env) {
  const records = new Map();
  let last = null;                                  // what was in view at the last tick: { x, dsId, key }
  const now = () => env.now();
  const fileOnly = x => !!(env.fileOnly && env.fileOnly(x));
  const ready = x => x.loaded || fileOnly(x);
  const mayWrite = x => !!env.canSave(x) && !x.unreachable && !x.blocked && !x.denied;
  const canBook = x => !env.online() && !fileOnly(x) && !!(env.canBook && env.canBook(x));
  const message = e => String((e && e.message) || e || '');
  /** What Save says when it is done (a .pkd outside the Experiments folder names its file). */
  const savedWord = x => (env.savedText && env.savedText(x)) || say('Saved to the experiment');

  /** The record of an experiment (extra: the shell's own fields, given when it is made). */
  function exp(runId, extra) {
    if (!records.has(runId)) records.set(runId, Object.assign({ runId, rev: null, saved: null, savedAt: '', savedBy: '', loaded: false, loading: null,
      epoch: 0, remote: '', checkedAt: -Infinity, bases: {}, seen: {}, starts: {}, pending: {}, inflight: null, offline: false, denied: false, error: '',
      refused: null, retryAt: 0, retryDs: '', bookDue: 0, bookMode: '', prev: undefined, unreachable: false, blocked: false, operator: null, news: '',
      touched: {}, asking: false, mine: '' }, extra || {}));
    return records.get(runId);
  }
  /** What a dataset shows now (kept: the last look of a dataset that is no longer on the page); `at`: when it last
      changed, the operator typed in the strip included. */
  function observe(x, dsId) {
    const got = env.look(dsId), s = x.seen[dsId];
    if (!got) return s || null;
    if (!s || s.sig !== got.sig || s.op !== x.operator) x.seen[dsId] = { sig: got.sig, at: now(), analysis: got.analysis, op: x.operator };
    else s.analysis = got.analysis;                // the newest results of a run that is measured
    // Restore from instrument undone in the page (Ctrl+Z: the names, groups, exclusions and colours of before are
    // back): this device's changes are as they were before it - never saved over the instrument's version by themselves
    const r = x.restored && x.restored[dsId], b = x.bases[dsId];
    if (r && b && got.sig !== b.sig && undoSig(got.analysis) === r.mine) { delete x.restored[dsId]; based(x, dsId, r.rev, r.sig); }
    return x.seen[dsId];
  }
  /** The state or the list of runs says the instrument has a version this device has not seen yet. */
  const remoteNewer = x => { const a = revNumber(x.remote), b = revNumber(x.rev); return !!x.remote && x.remote !== x.rev && !(fin(a) && fin(b) && a < b); };
  function based(x, dsId, rev, sig) {
    x.bases[dsId] = { rev, sig };
    if (env.store) env.store.set(dsId, sig == null ? { r: rev, v: SIG_VERSION } : { r: rev, h: textHash(sig), v: SIG_VERSION });
  }
  /** What the page's own undo puts back of an annotation (the names, groups, exclusions, colours and frames: not the
      notes, not the settings): Restore from instrument undone is known by it. */
  const undoSig = a => analysisSig(Object.assign({}, a, { notes: '' }), '', false);
  /** The words for the version of the instrument as known now ("14:32 · zhang (online)"). */
  const versionWords = x => { const at = stampMs(x.savedAt); return [fin(at) ? clockText(at, now()) : '', x.savedBy].filter(Boolean).join(' · ') || '—'; };
  /** Changes made on this device: the dataset differs from the version it is based on, or an operator was typed. */
  const changedHere = (x, dsId) => { const b = x.bases[dsId], s = x.seen[dsId]; return !!(b && s) && (s.sig !== b.sig || x.operator != null); };
  /** The instrument has a version this dataset is not based on. */
  const behind = (x, dsId) => { const b = x.bases[dsId]; return !!b && !!x.rev && b.rev !== x.rev; };

  /** An answer of the program about the annotation it has. Older than what is known: left aside. */
  function take(x, answer, epoch, o) {
    if (!isObj(answer)) return false;
    if (env.file && answer.file !== undefined) env.file(x, answer.file);
    if (fileOnly(x)) { x.loaded = true; return false; }              // the file's own annotation counts, not the program's copy
    if (epoch !== x.epoch) return false;                            // asked before this device saved, restored or undid
    known(x, answer);
    const ver = versionOf(answer), was = x.rev, a = revNumber(ver), b = revNumber(was);
    if (!(o && o.force) && fin(a) && fin(b) && a < b) return false;
    x.loaded = true; x.unreachable = false;
    if (x.offline && !x.inflight) { x.offline = false; if (x.retryAt) x.retryAt = now(); }     // it answers again: try the save now
    const saved = isObj(answer.analysis) ? answer.analysis : null;
    x.savedAt = String(answer.savedAt || (saved && saved.savedAt) || '');
    x.savedBy = String(answer.savedBy || (saved && saved.savedBy) || '');
    if (ver === was) return false;
    const same = sameAnnotation(x.saved, saved);
    x.saved = saved;
    x.rev = ver;
    if (same) {                                     // the same annotation under another version: nothing to put in
      for (const dsId of Object.keys(x.bases)) if (x.bases[dsId].rev === was) based(x, dsId, ver, x.bases[dsId].sig);
    } else if (o && o.theirs && was != null) x.news = ver;
    return true;
  }
  /** What an answer says beyond the annotation: the version before the last save ("previous": what Undo last save puts
      back; null: none), and whether the program says what becomes of the workbook (it then decides when it follows). */
  function known(x, answer) {
    if ('previous' in answer) { x.prev = isObj(answer.previous) ? answer.previous : null; x.bookMode = 'program'; }
    if (answer.xlsx) x.bookMode = 'program';
  }
  /** What became of the workbook with a save or an undo, as the program says it ("pending": the program makes it later
      itself; this page asks for it when the experiment is left). tell(text): what to say. */
  function booked(x, a, tell) {
    const book = String(a.xlsx || '');
    x.bookDue = book === 'pending' ? x.bookDue || now() : 0;
    tell(book ? xlsxText(book) : '');
  }
  function load(x) {
    if (x.loading) return x.loading;
    const epoch = x.epoch;
    x.checkedAt = now();
    x.loading = Promise.resolve().then(() => env.load(x)).then(answer => { take(x, answer, epoch, { theirs: true }); }, e => {
      const status = e && e.status;
      if (status === 404 || status === 405) { x.unreachable = true; x.loaded = true; }    // no experiment of this program, or an older program
      else x.offline = true;
    }).then(() => { x.loading = null; env.changed(); return x; });
    return x.loading;
  }
  /** Puts an annotation into a dataset, which is then based on the version of the instrument. */
  function put(x, dsId, a, undo) {
    if (x.restored) delete x.restored[dsId];
    try { env.apply(dsId, a, undo); } catch (e) {
      x.blocked = /newer version/i.test(message(e));
      x.error = message(e);
      env.toast(say('The annotation could not be loaded: {0}', x.error), 8000);
      return false;
    }
    const got = env.look(dsId);
    if (got) { x.seen[dsId] = { sig: got.sig, at: now(), analysis: got.analysis, op: x.operator }; based(x, dsId, x.rev, got.sig); }
    return true;
  }
  /** A newer version of the instrument goes into every dataset of the experiment without changes of this device. */
  function follow(x, inView) {
    if (!ready(x) || fileOnly(x) || x.rev == null) return;
    for (const dsId of env.datasets(x.runId)) {
      const b = x.bases[dsId];
      if (!b || b.rev === x.rev || x.pending[dsId]) continue;
      const s = observe(x, dsId);
      // it shows the instrument's version (Restore undone and done again, a dataset edited before the version came in
      // and now the same): based on it, nothing to decide
      if (s && x.operator == null && isObj(x.saved) && sameAnnotation(x.saved, s.analysis)) { based(x, dsId, x.rev, s.sig); continue; }
      if (!s || changedHere(x, dsId)) continue;              // changes of this device: the user decides
      if (!x.saved || sameAnnotation(x.saved, s.analysis)) { based(x, dsId, x.rev, s.sig); continue; }
      if (env.busy && env.busy()) continue;                  // not under a half-typed name or a drag: at the next tick
      if (!put(x, dsId, x.saved, false)) continue;
      // the page's steps from before someone else's version cannot be undone over it: Ctrl+Z would bring this device's
      // older annotation back, which would then be saved over theirs by itself (this device's own save, put into the
      // other channels of the experiment, leaves them)
      const dropped = x.rev !== x.mine && !!(env.forget && env.forget(dsId));
      if (dsId === inView && x.news === x.rev) {
        x.news = '';
        if (x.savedBy) env.toast(say(dropped ? '{0} saved a newer annotation: it is shown now (your earlier steps cannot be undone over it)' : '{0} saved a newer annotation: it is shown now', x.savedBy), 6000);
      }
    }
  }
  /** Saves what a dataset shows. o = { workbook: 'now' | 'leave' (the .xlsx follows), explicit (Save, Ctrl+S: say so),
      keepalive }. It is made on the version of the instrument this device knows (baseRev): a dataset is saved by
      itself only when it is based on that version (not behind), and Save / Ctrl+S puts it over that version. */
  function save(x, dsId, o) {
    const opt = o || {};
    const got = env.look(dsId) || (x.seen[dsId] ? { sig: x.seen[dsId].sig, analysis: x.seen[dsId].analysis } : null);
    if (!got || !isObj(got.analysis)) return Promise.resolve(false);
    const posted = analysisToSave(got.analysis, env.extra ? env.extra(x, dsId) : {});
    const sig = got.sig, typed = x.operator, how = opt.workbook && canBook(x) ? opt.workbook : '', baseRev = baseRevOf(x.rev);
    x.epoch++;
    const run = Promise.resolve().then(() => env.save(x, posted, { xlsx: how, keepalive: !!opt.keepalive, baseRev })).then(answer => {
      const a = isObj(answer) ? answer : {};
      Object.assign(x, { inflight: null, offline: false, denied: false, error: '', refused: null, loaded: true, news: '' });
      if (x.retryDs === dsId) { x.retryAt = 0; x.retryDs = ''; }
      if (a.savedAt) posted.savedAt = String(a.savedAt);
      if (a.savedBy) posted.savedBy = String(a.savedBy);
      x.saved = posted; x.savedAt = String(posted.savedAt || ''); x.savedBy = String(posted.savedBy || '');
      x.rev = revKey(a.rev) || 't' + x.savedAt;
      x.mine = x.rev;
      x.epoch++;                                    // what was asked before this answer is older
      based(x, dsId, x.rev, sig);
      if (x.restored) delete x.restored[dsId];
      if (x.operator === typed) x.operator = null;
      known(x, a);
      // put over the newer version of someone else (Save, after the question): said, and how theirs comes back
      const over = opt.over == null ? '' : [opt.over ? say('Saved over the version of {0}.', opt.over) : say('Saved over the newer version.'),
        revertible(x) && isObj(x.prev) ? say('Undo last save brings theirs back.') : ''].filter(Boolean).join(' ');
      booked(x, a, excel => {
        if (opt.explicit) env.toast([over || savedWord(x), excel].filter(Boolean).join(' '), excel || over ? 9000 : 4000);
        else if (excel) env.toast(excel, 9000);
      });
      return true;
    }, e => {
      x.inflight = null;
      const status = e && e.status, newer = conflictOf(e);
      if (newer) {
        // someone saved the experiment meanwhile: their version is the newer one of the instrument (what the next
        // question would have found), and this device's changes wait for the user, who is told once
        Object.assign(x, { offline: false, denied: false, error: '' });
        if (x.retryDs === dsId) { x.retryAt = 0; x.retryDs = ''; }
        if (take(x, newer, x.epoch, { theirs: true })) {
          x.epoch++;                                // what was asked before this answer is older
          // the version saved meanwhile is this very save (a try of it got through, but its answer was lost): saved
          const mine = v => analysisSig(v, null, true) + analysisView(v);
          if (mine(newer.analysis) === mine(posted)) {
            Object.assign(x, { refused: null, news: '', mine: x.rev });
            based(x, dsId, x.rev, sig);
            if (x.operator === typed) x.operator = null;
            if (opt.explicit || how) workbook(x, { how: how || 'now', explicit: opt.explicit, keepalive: opt.keepalive });
            return true;
          }
          // the same annotation under another version (the dataset was put on it): nothing to decide, saved on it now
          const b = x.bases[dsId];
          if (b && b.rev === x.rev) return save(x, dsId, opt);
          if (behind(x, dsId)) env.toast(say('Someone saved this experiment meanwhile. Your changes are still here: choose Save to overwrite, or Restore to take theirs.'), 12000);
          return false;
        }
        // (no newer version in it: a refusal as any other that a second try would not change)
      }
      if (status === 403 && env.online()) { x.denied = true; if (env.signedOut) env.signedOut(); }
      else if (!status || status === 403 || status === 408 || status === 429 || status >= 500) {
        x.offline = !status || status === 408 || status === 502 || status === 503 || status === 504;
        x.error = x.offline ? '' : message(e);
        x.retryAt = now() + SYNC.retryMs; x.retryDs = dsId;
      } else { x.error = message(e); x.refused = sig; }
      if (opt.explicit) env.toast(x.denied ? say('Sign in to save them on the instrument PC') : x.offline ? offlineText(env.online()) : say('Not saved: {0}', x.error), 8000);
      return false;
    }).then(done => { env.changed(); return done; });
    x.inflight = { dsId, sig, run };
    env.changed();
    return run;
  }
  /** The workbook made again (POST /api/analysis/xlsx). What is said: only a workbook that had to be
      named otherwise or could not be made; Save / Ctrl+S (explicit) also that it is saved; quiet: nothing (the text is
      handed back, failures too). */
  function workbook(x, o) {
    const opt = o || {};
    x.bookDue = 0;
    if (!canBook(x)) { if (opt.explicit) env.toast(savedWord(x)); return Promise.resolve(''); }
    return Promise.resolve().then(() => env.workbook(x, { how: opt.how || 'leave', keepalive: !!opt.keepalive })).then(answer => {
      const book = isObj(answer) ? String(answer.xlsx || '') : '';
      if (book === 'pending' && !x.bookDue) x.bookDue = now();      // open in a program, or the run is still measured: later
      return xlsxText(book);
    }, e => (opt.explicit || opt.quiet ? say('The Excel file could not be made: {0}', message(e)) : '')).then(text => {
      if (!opt.quiet) { if (text) env.toast(text, 9000); else if (opt.explicit) env.toast(savedWord(x)); }
      return text;
    });
  }
  /** The experiment (this dataset of it) is no longer in view: its changes are saved now, and its workbook made. */
  function leave(x, dsId, o) {
    const opt = o || {};
    if (!x || !ready(x) || x.pending[dsId]) return;
    const s = observe(x, dsId);
    // the user is being asked about this experiment (Save over a version, Restore): nothing goes now; after the answer
    if (x.asking) { if (s && changedHere(x, dsId)) { x.retryDs = dsId; x.retryAt = now(); } return; }
    if (s && changedHere(x, dsId) && !behind(x, dsId) && mayWrite(x) && x.refused !== s.sig) {
      if (x.inflight) { x.retryDs = dsId; x.retryAt = now(); return; }      // once the save under way has its answer
      save(x, dsId, { workbook: opt.workbook ? 'leave' : '', keepalive: opt.keepalive });
      return;
    }
    if (opt.workbook && x.bookDue && !x.inflight) workbook(x, { how: 'leave', keepalive: opt.keepalive });
  }
  /** A dataset found on the page without a version (the page has put its session back after a reload): what the
      browser kept tells whether it shows that version or has changes of this device; without it, a dataset that
      shows what the instrument has is based on that, else the user decides. A record kept by a version of before (no
      "v": its signature made by analysisSigV1) is read with that signature, and kept again with the one of now.
      Changes this device kept that the instrument has now (the save made as the page was closed got through, but its
      answer never came) are no changes: the dataset is based on the instrument's version. */
  function adopt(x, dsId) {
    const got = env.look(dsId);
    if (!got) return;
    if (!x.seen[dsId] || x.seen[dsId].sig !== got.sig) x.seen[dsId] = { sig: got.sig, at: now(), analysis: got.analysis, op: x.operator };
    const kept = env.store ? env.store.get(dsId) : null, rev = isObj(kept) && kept.r != null ? String(kept.r) : null;
    if (isObj(kept) && kept.h && kept.h === textHash(got.sig)) x.bases[dsId] = { rev, sig: got.sig };
    else if (isObj(kept) && kept.h && kept.v == null && kept.h === textHash(analysisSigV1(got.analysis, '', true))) based(x, dsId, rev, got.sig);
    else if (isObj(kept) && !(isObj(x.saved) && sameAnnotation(x.saved, got.analysis))) x.bases[dsId] = { rev, sig: null };
    else if (!x.saved || sameAnnotation(x.saved, got.analysis)) based(x, dsId, x.rev, got.sig);
    else based(x, dsId, null, null);
  }

  /** Every second, and after the user did something. view = { x, dsId, visible } of the experiment in view, or null. */
  function tick(view) {
    const t = now(), key = view && view.x ? view.x.runId + '|' + view.dsId : '';
    if (last && last.key !== key) leave(last.x, last.dsId, { workbook: !key || view.x !== last.x });
    last = key ? { x: view.x, dsId: view.dsId, key } : null;
    if (key) {
      const x = view.x, dsId = view.dsId, visible = view.visible !== false;
      if (!fileOnly(x) && !x.loading && !x.inflight && !x.unreachable && (!x.loaded || visible) && t - x.checkedAt >= SYNC.checkMs) load(x);
      if (ready(x) && visible && !x.pending[dsId]) {
        if (!x.bases[dsId]) adopt(x, dsId);
        const s = observe(x, dsId);
        follow(x, dsId);
        // (a little early rather than a second late: the ticks of a browser come a few ms apart from a second)
        if (s && changedHere(x, dsId) && !behind(x, dsId) && mayWrite(x) && !x.inflight && !x.asking && t - s.at >= SYNC.saveAfterMs - 250
          && (!x.retryAt || t >= x.retryAt) && x.refused !== s.sig) {
          // the instrument has a version this device has not seen: that first (with changes here, the user decides)
          if (remoteNewer(x) && !fileOnly(x)) { if (!x.loading) load(x); } else save(x, dsId, {});
        }
      }
    }
    for (const x of records.values()) {
      // a dataset the page changed while it was not in view (touch: a grouping set copied into it), about 3 s later:
      // saved as the one in view would be (in view now: the usual way)
      for (const dsId of Object.keys(x.touched || {})) {
        if (view && view.x === x && view.dsId === dsId) { delete x.touched[dsId]; continue; }
        if (t - x.touched[dsId] < SYNC.saveAfterMs - 250 || x.inflight || x.asking || !ready(x) || x.pending[dsId] || (env.busy && env.busy())) continue;
        if (remoteNewer(x) && !fileOnly(x)) continue;          // the instrument's newer version first (asked for below)
        if (!x.bases[dsId]) adopt(x, dsId);
        const s = observe(x, dsId);
        delete x.touched[dsId];
        if (s && changedHere(x, dsId) && !behind(x, dsId) && mayWrite(x) && x.refused !== s.sig)
          save(x, dsId, { workbook: !last || last.x !== x ? 'leave' : '' });
      }
      // a save that did not get through, or a dataset that was left while another save was under way
      if (x.retryDs && x.retryAt && t >= x.retryAt && !x.inflight && !x.asking && ready(x) && !x.pending[x.retryDs]) {
        const dsId = x.retryDs, s = observe(x, dsId);
        if (s && changedHere(x, dsId) && !behind(x, dsId) && mayWrite(x) && x.refused !== s.sig && !(remoteNewer(x) && !fileOnly(x)))
          save(x, dsId, { workbook: !last || last.x !== x ? 'leave' : '' });
        else if (!s || !changedHere(x, dsId) || behind(x, dsId)) { x.retryAt = 0; x.retryDs = ''; }
      }
      // the state or the list of runs says the instrument has another version: ask for it (at most every 5 s)
      if (remoteNewer(x) && x.loaded && !fileOnly(x) && !x.loading && !x.inflight && t - x.checkedAt >= SYNC.askMs) load(x);
    }
  }
  /** The dataset shows its grouping layers in another way (another active layer, Expand / Stack, …) than the version
      of the instrument it is based on: no change to save by itself, but Save writes it (analysisView). */
  const viewMoved = (x, dsId, s) => { const b = x.bases[dsId]; return !!(b && s && isObj(x.saved) && b.rev === x.rev && analysisView(x.saved) !== analysisView(s.analysis)); };
  /** A save of this device that Undo last save can take back (the program's window, an experiment of its own). */
  const revertible = x => !env.online() && !fileOnly(x) && !!env.revert && /^r/.test(String(x.rev || ''));
  /** Save or Ctrl+S: what is changed is saved at once, and so is the view of the grouping layers when only that differs;
      with nothing changed the workbook is made again. Over a newer version of the instrument (someone else's) only
      after the user said yes to it (the last save wins: theirs is gone then, but for Undo last save in the program's
      window). Online and not signed in: the user is asked to sign in. */
  function saveNow(x, dsId) {
    if (!env.canSave(x)) { if (env.online() && env.signIn) env.signIn(); else env.toast(say('This version of the analysis page cannot save into the experiment'), 6000); return Promise.resolve(false); }
    if (x.unreachable || x.blocked) { env.toast(say('Not saved: {0}', x.blocked ? x.error : say('this experiment was not recorded by this program')), 8000); return Promise.resolve(false); }
    if (x.asking) return Promise.resolve(false);            // (a question about this experiment is open: its answer first)
    // after the save under way; one refused because someone saved meanwhile leaves this dataset behind their version:
    // then this Save, pressed on the version before, waits for the user's choice (the notice) and goes over nothing
    if (x.inflight) { const knew = x.rev; return x.inflight.run.then(done => (done === false && x.rev !== knew && behind(x, dsId) ? false : saveNow(x, dsId))); }
    const s = observe(x, dsId);
    x.denied = false;
    if (!s) return Promise.resolve(false);
    if (behind(x, dsId) && changedHere(x, dsId) && env.ask) {
      // (a dataset based on no known version - edited before the instrument's came in - is not said to be older than it)
      const rev = x.rev, who = x.savedBy, at = stampMs(x.savedAt), when = fin(at) ? clockText(at, now()) : '', other = x.bases[dsId].rev == null;
      const first = other ? (who ? (when ? say('{0} saved a different annotation at {1}.', who, when) : say('{0} saved a different annotation.', who))
        : when ? say('A different annotation was saved at {0}.', when) : say('A different annotation was saved.'))
        : who ? (when ? say('{0} saved a newer annotation at {1}.', who, when) : say('{0} saved a newer annotation.', who))
          : when ? say('A newer annotation was saved at {0}.', when) : say('A newer annotation was saved.');
      const lines = [first, say(revertible(x) ? 'Save puts yours over it.' : 'Save puts yours over it: this cannot be undone.')];
      x.asking = true;
      return Promise.resolve(env.ask(en('Save over it'), lines, en('Save over it'))).then(yes => {
        x.asking = false;
        if (!yes) return false;
        // another version came while the question was open: the question is about that one now
        if (x.rev !== rev || x.inflight) return saveNow(x, dsId);
        return behind(x, dsId) && changedHere(x, dsId) ? save(x, dsId, { workbook: 'now', explicit: true, over: who }) : saveNow(x, dsId);
      }, () => { x.asking = false; return false; });
    }
    if (changedHere(x, dsId) || !x.bases[dsId] || viewMoved(x, dsId, s)) return save(x, dsId, { workbook: 'now', explicit: true });
    return workbook(x, { explicit: true, how: 'now' });
  }
  /** Restore from instrument: the changes of this device go, the instrument's version comes (its newest; when the
      instrument PC cannot be reached, the newest known). Nothing saved: what the dataset showed when it was opened.
      Where a dataset has changes of this device the user is asked first (o.name: the experiment, as the question names
      it). Each is put in as a step the page can undo: Ctrl+Z brings this device's names, groups and exclusions back
      (not its notes or settings: the hint is given only where those are the same), and they are then as they were
      before, not saved over the instrument's version by themselves (observe). */
  function restore(x, o) {
    if (x.inflight || x.asking) return Promise.resolve(false);
    const mine = env.datasets(x.runId).filter(dsId => { const s = observe(x, dsId); return !!s && changedHere(x, dsId) && !x.pending[dsId]; });
    if (mine.length && env.ask) {
      const name = String((o && o.name) || say('Experiment')), what = mine.length > 1 ? name + ' (' + say('{0:channel}', mine.length) + ')' : name;
      const line = x.saved ? say('Your changes to {0} are replaced by the version saved in the experiment ({1}).', what, versionWords(x))
        : say('Your changes to {0} are replaced by what it showed when it was opened.', what);
      // while the question is open nothing of this experiment is saved (tick, leave): a yes drops exactly the changes
      // it named; another version that came meanwhile is asked about again
      const rev = x.rev;
      x.asking = true;
      return Promise.resolve(env.ask(en('Restore from instrument'), [line], en('Restore from instrument'))).then(yes => {
        x.asking = false;
        if (!yes) return false;
        if (x.inflight) return x.inflight.run.then(() => restore(x, o));
        return x.rev !== rev ? restore(x, o) : restoreNow(x);
      }, () => { x.asking = false; return false; });
    }
    return restoreNow(x);
  }
  function restoreNow(x) {
    if (x.inflight) return Promise.resolve(false);
    const epoch = ++x.epoch;
    const back = () => {
      let done = 0, undoable = 0, partly = false;
      for (const dsId of env.datasets(x.runId)) {
        const a = x.saved || x.starts[dsId], s = x.seen[dsId], b = x.bases[dsId];
        if (!a || x.pending[dsId]) continue;
        const was = s && changedHere(x, dsId) ? { analysis: s.analysis, rev: b.rev, sig: b.sig } : null;
        if (!put(x, dsId, a, true)) continue;
        done++;
        const got = was && env.look(dsId);
        if (!got || undoSig(was.analysis) === undoSig(got.analysis)) { if (got) partly = true; continue; }
        // what Ctrl+Z brings back is known again by observe(); notes or settings it does not bring back: no hint
        (x.restored || (x.restored = {}))[dsId] = { rev: was.rev, sig: was.sig, mine: undoSig(was.analysis) };
        undoable++;
        if (String(was.analysis.notes || '').trim() !== String(got.analysis.notes || '').trim() || stableJson(was.analysis.settings || {}) !== stableJson(got.analysis.settings || {})) partly = true;
      }
      Object.assign(x, { operator: null, error: '', refused: null, denied: false, retryAt: 0, retryDs: '', news: '' });
      if (done) env.toast([say('The annotation saved in the experiment is shown again'), undoable && !partly ? say('Ctrl+Z brings yours back') : ''].filter(Boolean).join(' · '), undoable && !partly ? 8000 : 4000);
      return done > 0;
    };
    const asked = fileOnly(x) ? Promise.resolve(back()) : Promise.resolve().then(() => env.load(x)).then(answer => { take(x, answer, epoch, { force: true }); return back(); },
      e => { if (x.loaded) return back(); env.toast(say('The annotation could not be loaded: {0}', message(e)), 8000); return false; });
    return asked.then(r => { env.changed(); return r; });
  }
  /** Undo last save (the program's window only): the program puts the version before its last save back, and every
      dataset of the experiment shows it (a step the page can undo). */
  function undoSave(x) {
    if (x.inflight || env.online() || fileOnly(x) || !env.revert) return Promise.resolve(false);
    const epoch = ++x.epoch;
    return Promise.resolve().then(() => env.revert(x)).then(answer => (isObj(answer) && 'analysis' in answer ? answer : env.load(x))).then(answer => {
      take(x, answer, epoch, { force: true });
      for (const dsId of env.datasets(x.runId)) { const a = x.saved || x.starts[dsId]; if (a && !x.pending[dsId]) put(x, dsId, a, true); }
      Object.assign(x, { operator: null, error: '', refused: null, news: '' });
      booked(x, isObj(answer) ? answer : {}, excel => { if (excel) env.toast(excel, 9000); });     // (else when the experiment is left)
      env.toast(say('The annotation is back to the version before the last save'));
      return true;
    }, e => { env.toast(say('The last save could not be undone: {0}', message(e)), 8000); return false; }).then(r => { env.changed(); return r; });
  }
  /** Where the annotation of a dataset stands, for the strip: state none | same | saving | local | newer, and why. */
  function status(x, dsId) {
    const st = { state: 'none', reason: '', error: x.error, savedAt: x.savedAt, savedBy: x.savedBy, hasSaved: !!x.saved || !!x.savedAt, canRestore: false, canUndo: false };
    const here = changedHere(x, dsId);
    if (x.inflight && x.inflight.dsId === dsId) st.state = 'saving';
    else if (behind(x, dsId)) st.state = 'newer';            // with changes: the user decides; without: it goes in at the next tick
    else if (here) {
      st.reason = x.denied || !env.canSave(x) ? (env.online() ? 'signin' : 'cannot') : x.unreachable ? 'unreachable' : x.blocked ? 'error'
        : x.offline ? 'offline' : x.error ? 'error' : '';
      st.state = st.reason ? 'local' : 'saving';
    } else if (st.hasSaved) st.state = 'same';
    st.canRestore = (st.state === 'local' || st.state === 'newer') && (!!x.saved || !!x.starts[dsId]);
    // (only when the program has a version from before the last save)
    st.canUndo = st.state === 'same' && !env.online() && !fileOnly(x) && !x.unreachable && /^r/.test(String(x.rev || '')) && isObj(x.prev);
    return st;
  }
  return { exp, known: runId => records.get(runId) || null, records: () => [...records.values()], load, tick, saveNow, restore, undoSave, status,
    /** A dataset of the experiment has just been made: nothing is done to it until opened() (the instrument's version is
        being put into it). */
    opening(x, dsId) { x.pending[dsId] = true; },
    /** A dataset was just put on the page with the instrument's version (or the names of a plate layout) in it.
        edited: the user had begun to work on it before that came, so it was left as it was. */
    opened(x, dsId, edited) {
      delete x.pending[dsId];
      const got = env.look(dsId);
      if (!got) return;
      x.seen[dsId] = { sig: got.sig, at: now(), analysis: got.analysis, op: x.operator };
      if (!edited) x.starts[dsId] = got.analysis;
      // edited before the instrument's version came in, which says something else: the user decides (Save puts this
      // device's over it, Restore takes it), it is never saved over by itself
      if (edited && isObj(x.saved) && !sameAnnotation(x.saved, got.analysis)) based(x, dsId, null, null);
      else based(x, dsId, x.rev, edited && !isObj(x.saved) ? null : got.sig);
    },
    /** analysisRev of /api/state or /api/runs for a run. */
    remote(runId, rev) { const x = records.get(runId); if (x) x.remote = revKey(rev); },
    /** The page is being closed: what is changed goes now (a request that outlives the page). */
    flush() { if (last) leave(last.x, last.dsId, { workbook: true, keepalive: true }); },
    /** Signed in (online): saves refused for want of a sign-in may go again. */
    signedIn() { for (const x of records.values()) x.denied = false; },
    /** The page changed a dataset of the experiment that may not be in view (a grouping set copied into it): it is
        looked at and saved about 3 s later, as a change of the dataset in view is. */
    touch(x, dsId) { if (x && dsId) (x.touched || (x.touched = {}))[dsId] = now(); },
    changedHere, behind, fileOnly };
}
/** The reason a save did not get through when the instrument PC (online) or the background program does not answer. */
const offlineText = online => (online ? say('The instrument PC cannot be reached: trying again every 30 s') : say('The background program does not answer: trying again every 30 s'));
/** What the strip says about the annotation: { chip, note } for status() of createSync(); o = { online, now }. In the
    program's window the green state is the time of the save ("Saved 14:32 · user (PC)"). */
function syncTexts(st, o) {
  const at = stampMs(st.savedAt), who = [fin(at) ? clockText(at, o.now) : '', st.savedBy || ''].filter(Boolean).join(' · ');
  const saved = who ? say('Saved {0}', who) : st.hasSaved ? say('Saved') : '';
  if (st.state === 'same') return o.online ? { chip: say('Same as the instrument'), note: saved } : { chip: saved, note: '' };
  if (st.state === 'saving') return { chip: say('Saving…'), note: '' };
  if (st.state === 'newer') return { chip: say('Newer on the instrument'), note: saved };
  if (st.state === 'local') {
    const why = st.reason === 'signin' ? say('Sign in to save them on the instrument PC') : st.reason === 'offline' ? offlineText(o.online)
      : st.reason === 'cannot' ? say('This version of the analysis page cannot save into the experiment')
        : st.reason === 'unreachable' ? say('Not saved: {0}', say('this experiment was not recorded by this program')) : st.error ? say('Not saved: {0}', st.error) : '';
    return { chip: say('Changes only on this device'), note: why };
  }
  return { chip: '', note: '' };
}

/* ---------- the data list of the side bar: experiments that ended long ago are folded away ---------- */
const FOLD_MS = 7 * 86400e3;
/** The start of a run by its id ("...-20260120-093000"), NaN for another id. */
function runStartMs(id) {
  const m = /-(\d{4})(\d\d)(\d\d)-(\d\d)(\d\d)(\d\d)$/.exec(runOfDataset(id).runId);
  return m ? new Date(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]).getTime() : NaN;
}
/** When the run of a dataset had its last reading (ms), NaN when the dataset is no run of an instrument. */
function datasetEndMs(ds) {
  const start = runStartMs(ds && ds.id);
  if (!fin(start)) return NaN;
  let last = 0;
  for (let i = (ds.t ? ds.t.length : 0) - 1; i >= 0; i--) if (fin(ds.t[i])) { last = ds.t[i]; break; }
  return start + last * 3600e3;
}
/** Whether a dataset of the side bar is folded away: a run that ended more than 7 days ago and was not opened in the
    last 7 days, which is neither measured nor the one in view. o = { live: Set of run ids, seen: { id: ms }, current, now }. */
function foldable(ds, o) {
  if (!ds || ds.id === o.current) return false;
  const run = runOfDataset(ds.id).runId, end = datasetEndMs(ds);
  if (!fin(end) || (o.live && o.live.has(run))) return false;
  const seen = o.seen && fin(o.seen[ds.id]) ? o.seen[ds.id] : 0;
  return o.now - Math.max(end, seen) > FOLD_MS;
}

/* ---------- plate layouts: names and groups prepared before a run ---------- */
const ROW_LETTERS = 'ABCDEFGHIJKLMNOP';
const wellId = (r, c) => ROW_LETTERS[r] + (c + 1);
function wellPos(id) {
  const m = /^([A-P])([1-9]|1\d|2[0-4])$/.exec(String(id || ''));
  return m ? { r: ROW_LETTERS.indexOf(m[1]), c: +m[2] - 1 } : null;
}
/** The wells of a plate in plate order (A1, A2, ..., B1, ...). */
function plateWells(rows, cols) {
  const out = [];
  for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) out.push(wellId(r, c));
  return out;
}
/** The wells of the rectangle between two wells. */
function wellRange(a, b) {
  const p = wellPos(a), q = wellPos(b);
  if (!p || !q) return [];
  const out = [];
  for (let r = Math.min(p.r, q.r); r <= Math.max(p.r, q.r); r++) for (let c = Math.min(p.c, q.c); c <= Math.max(p.c, q.c); c++) out.push(wellId(r, c));
  return out;
}
/** A new, empty layout. */
const newLayout = (rows, cols) => ({ id: '', name: '', plate: { rows, cols }, wells: {}, updatedAt: null });
/** The layout with the wells `ids` given a name and/or a group (patch: { name, group }; '' clears it). */
function editLayout(layout, ids, patch) {
  const wells = Object.assign({}, layout.wells), p = patch || {};
  for (const id of ids) {
    const cell = Object.assign({ name: '', group: '' }, wells[id]);
    if (p.name != null) cell.name = String(p.name).trim();
    if (p.group != null) cell.group = String(p.group).trim();
    if (cell.name || cell.group) wells[id] = cell; else delete wells[id];
  }
  return Object.assign({}, layout, { wells });
}
/** The wells of `ids` that are in a group other than `group` (none when no group is given): { wells: how many, groups:
    their groups, in the order of the plate }. */
function layoutTaken(layout, ids, group) {
  const g = String(group == null ? '' : group).trim(), groups = [], wells = isObj(layout && layout.wells) ? layout.wells : {};
  let n = 0;
  if (!g) return { wells: 0, groups };
  for (const id of ids) {
    const w = wells[id], was = isObj(w) ? String(w.group || '').trim() : '';
    if (!was || was === g) continue;
    n++;
    if (!groups.includes(was)) groups.push(was);
  }
  return { wells: n, groups };
}
/** The groups of a layout, in the order of the plate: [{ name, wells }]. */
function layoutGroups(layout) {
  const out = new Map(), plate = layout && layout.plate ? layout.plate : { rows: 8, cols: 12 };
  for (const id of plateWells(plate.rows, plate.cols)) {
    const cell = layout && layout.wells && layout.wells[id];
    if (cell && cell.group) out.set(cell.group, (out.get(cell.group) || 0) + 1);
  }
  return [...out].map(([name, wells]) => ({ name, wells }));
}
/** "96 wells · 24 named · 4 groups". */
function layoutMeta(layout) {
  const plate = layout && layout.plate ? layout.plate : { rows: 8, cols: 12 }, wells = isObj(layout && layout.wells) ? layout.wells : {};
  const named = Object.keys(wells).filter(id => wells[id] && wells[id].name).length, groups = layoutGroups(layout).length;
  // (a layout saved by the analysis page can have frames and excluded wells too)
  const excluded = Array.isArray(layout && layout.excluded) ? layout.excluded.length : 0, frames = isObj(layout && layout.frames);
  return [say('{0} wells', plate.rows * plate.cols), say('{0} named', named), say('{0:group}', groups), frames ? say('frames') : '', excluded ? say('{0} excluded', excluded) : '']
    .filter(Boolean).join(' · ');
}

/* ---------- settings (GET/POST /api/settings; the program's settings.json, version 2) ----------
   { instruments: { <key>: { displayName, record, readSeconds } }, keepAwake, nextExperiment: { <key>: { name, layoutId } },
     operatorDefault, notify: { sound, kinds (the older fields), volume, events: { <group>: { inApp, system, sound } },
     quiet: { enabled, from, to, errorsAnyway } }, general: { startView, closeAction, openWindowAtSignIn, language },
     update: { autoCheck, frequency, channel, skipped, lastCheck }, network: { proxy, proxyHost, proxyPort, offline },
     log: { level, verboseUntil }, data: { diskWarnGB, diskCriticalGB, archiveAfterDays }, privacy: { supportNames },
     backup: { enabled, folder, keepDays, every, afterRun } }
   An older program sends fewer sections: settingsHas() says which parts it sent, and the shell greys out the others. */
/** The groups of events a notification is chosen for (each: a message in the window, a Windows notification, a sound). */
const NOTIFY_GROUPS = ['started', 'completed', 'error', 'disconnected', 'diskLow', 'updateAvailable'];
const NOTIFY_LABELS = { started: en('An experiment starts'), completed: en('An experiment is completed'), error: en('Something goes wrong'),
  disconnected: en('An instrument cannot be reached'), diskLow: en('The disk is nearly full'), updateAvailable: en('A new version is available') };
const NOTIFY_NOTES = { started: '', completed: '', error: en('stopped early, interrupted, no new data, not saved, backup failed'),
  disconnected: en('its software was closed or does not answer'), diskLow: '', updateAvailable: '' };
const NOTIFY_DEFAULTS = { started: [true, false, false], completed: [true, true, true], error: [true, true, true],
  disconnected: [true, true, true], diskLow: [true, true, false], updateAvailable: [true, false, false] };
/** The group of an event of /api/state ("stopped", "interrupted", "stuck", "save-failed" and anything new: an error). */
const eventGroup = kind => ({ started: 'started', completed: 'completed', disconnected: 'disconnected', 'disk-low': 'diskLow', update: 'updateAvailable' })[kind] || 'error';
const CHOICES = {
  'general.startView': ['overview', 'last'], 'general.closeAction': ['ask', 'tray', 'exit'], 'general.language': ['', 'zh', 'en'], 'general.titleBar': ['system', 'custom'],
  'update.frequency': ['start', 'daily', 'weekly'], 'update.channel': ['stable', 'beta'], 'network.proxy': ['system', 'none', 'manual'],
  'log.level': ['normal', 'verbose'], 'backup.every': ['day', 'week']
};
/** Values the program keeps itself: never sent back. */
const PROGRAM_KEPT = ['version', 'update.lastCheck', 'log.verboseUntil'];
/** The sections POST /api/settings merges item by item (the others it replaces as a whole). */
const MERGED = ['general', 'notify', 'backup', 'update', 'network', 'log', 'data', 'privacy'];
const clone = v => (v === undefined ? undefined : JSON.parse(JSON.stringify(v)));
/** The settings of a program that has every section, all at their defaults. */
function settingsDefaults() {
  const events = {};
  for (const g of NOTIFY_GROUPS) events[g] = { inApp: NOTIFY_DEFAULTS[g][0], system: NOTIFY_DEFAULTS[g][1], sound: NOTIFY_DEFAULTS[g][2] };
  return {
    instruments: {}, keepAwake: true, nextExperiment: {}, operatorDefault: '',
    notify: { sound: true, kinds: EVENT_KINDS.slice(), volume: 80, events, quiet: { enabled: false, from: '22:00', to: '07:00', errorsAnyway: true } },
    general: { startView: 'overview', closeAction: 'ask', openWindowAtSignIn: false, language: '', titleBar: 'system' },
    update: { autoCheck: false, frequency: 'daily', channel: 'stable', skipped: [], lastCheck: '' },
    network: { proxy: 'system', proxyHost: '', proxyPort: 0, offline: false },
    log: { level: 'normal', verboseUntil: '' },
    data: { diskWarnGB: 5, diskCriticalGB: 1, archiveAfterDays: 0 },
    privacy: { supportNames: false },
    backup: { enabled: false, folder: '', keepDays: 14, every: 'day', afterRun: true }
  };
}
const isTime = v => typeof v === 'string' && /^([01]\d|2[0-3]):[0-5]\d$/.test(v);
/** The settings with everything in place and of the right kind (what is missing or wrong: its default). The backup
    only from a program that has it. */
function settingsOf(raw) {
  const s = isObj(raw) ? raw : {}, d = settingsDefaults(), sec = name => (isObj(s[name]) ? s[name] : {});
  const bool = (v, def) => (typeof v === 'boolean' ? v : def);
  const int = (v, lo, hi, def, zero) => (Number.isInteger(v) && ((v >= lo && v <= hi) || (zero && v === 0)) ? v : def);
  const pick = (path, v) => (CHOICES[path].includes(v) ? v : CHOICES[path][0] === '' ? '' : d[path.split('.')[0]][path.split('.')[1]]);
  const text = (v, max) => (typeof v === 'string' ? v.trim().slice(0, max) : '');
  const instruments = {}, next = {};
  if (isObj(s.instruments)) for (const k in s.instruments) {
    const i = s.instruments[k];
    if (!isObj(i)) continue;
    const entry = { displayName: text(i.displayName, 60), record: i.record !== false, readSeconds: int(i.readSeconds, 1, 60, 0, true) };
    if (entry.displayName || !entry.record || entry.readSeconds) instruments[k] = entry;
  }
  if (isObj(s.nextExperiment)) for (const k in s.nextExperiment) {
    const n = s.nextExperiment[k];
    if (isObj(n) && ((n.name && String(n.name).trim()) || n.layoutId)) next[k] = { name: n.name ? String(n.name).trim() : '', layoutId: n.layoutId ? String(n.layoutId) : '' };
  }
  const n = sec('notify'), q = isObj(n.quiet) ? n.quiet : {}, ev = isObj(n.events) ? n.events : {};
  const events = {};
  for (const g of NOTIFY_GROUPS) {
    const e = isObj(ev[g]) ? ev[g] : {}, def = d.notify.events[g];
    events[g] = { inApp: bool(e.inApp, def.inApp), system: bool(e.system, def.system), sound: bool(e.sound, def.sound) };
  }
  const g = sec('general'), u = sec('update'), net = sec('network'), log = sec('log'), data = sec('data');
  const warn = int(data.diskWarnGB, 1, 500, d.data.diskWarnGB);
  return {
    instruments, keepAwake: s.keepAwake !== false, nextExperiment: next, operatorDefault: text(s.operatorDefault, 100),
    notify: { sound: n.sound !== false, kinds: Array.isArray(n.kinds) ? EVENT_KINDS.filter(k => n.kinds.includes(k)) : EVENT_KINDS.slice(),
      volume: int(n.volume, 0, 100, d.notify.volume, true), events,
      quiet: { enabled: bool(q.enabled, false), from: isTime(q.from) ? q.from : d.notify.quiet.from, to: isTime(q.to) ? q.to : d.notify.quiet.to, errorsAnyway: bool(q.errorsAnyway, true) } },
    general: { startView: pick('general.startView', g.startView), closeAction: pick('general.closeAction', g.closeAction),
      openWindowAtSignIn: bool(g.openWindowAtSignIn, false), language: pick('general.language', g.language), titleBar: pick('general.titleBar', g.titleBar) },
    update: { autoCheck: bool(u.autoCheck, d.update.autoCheck), frequency: pick('update.frequency', u.frequency), channel: pick('update.channel', u.channel),
      skipped: Array.isArray(u.skipped) ? u.skipped.filter(v => typeof v === 'string' && v.trim()).map(v => v.trim()).slice(0, 50) : [],
      lastCheck: typeof u.lastCheck === 'string' ? u.lastCheck : '' },
    network: { proxy: pick('network.proxy', net.proxy), proxyHost: text(net.proxyHost, 200), proxyPort: int(net.proxyPort, 1, 65535, 0, true), offline: bool(net.offline, false) },
    log: { level: pick('log.level', log.level), verboseUntil: typeof log.verboseUntil === 'string' ? log.verboseUntil : '' },
    data: { diskWarnGB: warn, diskCriticalGB: Math.min(int(data.diskCriticalGB, 1, 500, d.data.diskCriticalGB), Math.max(1, warn - 1)),
      archiveAfterDays: int(data.archiveAfterDays, 30, 3650, 0, true) },
    privacy: { supportNames: bool(sec('privacy').supportNames, false) },
    // (the automatic backup: only from a program that has it)
    ...(isObj(s.backup) ? { backup: backupOf(s.backup) } : {})
  };
}
/** Which parts of the settings a program sent: the sections and their items ("general", "general.startView", "backup.every",
    "instruments.record" when an instrument has that item). A program of before sends no "general": its items cannot be set. */
function settingsHas(raw) {
  const out = new Set(), s = isObj(raw) ? raw : {};
  for (const k of Object.keys(s)) {
    out.add(k);
    if (MERGED.includes(k) && isObj(s[k])) for (const sub of Object.keys(s[k])) out.add(k + '.' + sub);
  }
  // the items of the instruments are known from the sections of version 2 (a program that has them has "general")
  if (out.has('general')) { out.add('instruments.record'); out.add('instruments.readSeconds'); }
  return out;
}
/** The value at a path ("notify.quiet.from", "instruments.Omega2.record") of settings s; undefined when there is none. */
function settingAt(s, path) {
  let v = s;
  for (const part of String(path).split('.')) { if (!isObj(v) || !has(v, part)) return undefined; v = v[part]; }
  return v;
}
/** A copy of settings s with a value put at a path (the objects on the way are made), made safe by settingsOf. An
    instrument's entry gets the other items of an entry. */
function settingWith(s, path, value) {
  const out = clone(isObj(s) ? s : settingsOf({})), parts = String(path).split('.');
  if (parts[0] === 'instruments' && parts.length === 3) {
    out.instruments = Object.assign({}, out.instruments);
    out.instruments[parts[1]] = Object.assign({ displayName: '', record: true, readSeconds: 0 }, out.instruments[parts[1]], { [parts[2]]: value });
  } else {
    let at = out;
    for (const part of parts.slice(0, -1)) { if (!isObj(at[part])) at[part] = {}; at = at[part]; }
    at[parts[parts.length - 1]] = clone(value);
  }
  const hadBackup = isObj(out.backup), safe = settingsOf(out);
  if (!hadBackup) delete safe.backup;
  return safe;
}
/** The default of a setting (a path as for settingAt). */
const settingDefault = path => clone(settingAt(settingsDefaults(), path));
/** What Save sends (POST /api/settings): what differs between draft and loaded (the settings it was changed from). Of
    the sections the program merges item by item only the items that differ (so that what changed meanwhile elsewhere -
    a version skipped in the window, say - is not put back); the instruments as a whole; of the next experiments only
    the instruments changed, put into the newest ones (fresh: read again just before; else loaded's), so that a next
    experiment a run took meanwhile does not come back, nor does one chosen elsewhere go. What the program keeps itself
    is never sent. */
function settingsChanges(draft, loaded, fresh) {
  const out = {}, d = isObj(draft) ? draft : {}, l = isObj(loaded) ? loaded : {};
  for (const k of Object.keys(d)) {
    if (PROGRAM_KEPT.includes(k) || stableJson(d[k]) === stableJson(l[k])) continue;
    if (MERGED.includes(k) && isObj(d[k]) && isObj(l[k])) {
      const part = {};
      for (const sub of Object.keys(d[k])) if (!PROGRAM_KEPT.includes(k + '.' + sub) && stableJson(d[k][sub]) !== stableJson(l[k][sub])) part[sub] = d[k][sub];
      if (Object.keys(part).length) out[k] = part;
    } else out[k] = d[k];
  }
  if (out.nextExperiment) {
    const dn = isObj(d.nextExperiment) ? d.nextExperiment : {}, ln = isObj(l.nextExperiment) ? l.nextExperiment : {};
    const next = Object.assign({}, isObj(fresh) && isObj(fresh.nextExperiment) ? fresh.nextExperiment : ln);
    for (const key of new Set(Object.keys(dn).concat(Object.keys(ln)))) {
      if (stableJson(dn[key] || null) === stableJson(ln[key] || null)) continue;
      if (dn[key]) next[key] = dn[key]; else delete next[key];
    }
    out.nextExperiment = next;
  }
  return out;
}
/** Settings s with changes (as settingsChanges makes them) put in: the merged sections item by item. */
function settingsApplied(s, changes) {
  const out = clone(isObj(s) ? s : {});
  for (const k of Object.keys(isObj(changes) ? changes : {})) {
    if (MERGED.includes(k) && isObj(changes[k]) && isObj(out[k])) Object.assign(out[k], clone(changes[k]));
    else out[k] = clone(changes[k]);
  }
  return out;
}
/** The settings of the automatic backup with everything in place: { enabled, folder, keepDays (1-365, else 14), every
    (day | week), afterRun }. */
function backupOf(raw) {
  const b = isObj(raw) ? raw : {}, days = Number(b.keepDays);
  return { enabled: b.enabled === true, folder: typeof b.folder === 'string' ? b.folder.trim() : '', keepDays: Number.isInteger(days) && days >= 1 && days <= 365 ? days : 14,
    every: b.every === 'week' ? 'week' : 'day', afterRun: b.afterRun !== false };
}
/** Whether two folders are on the same disk: the same drive letter, or the same network share. */
function sameDisk(a, b) {
  const root = p => {
    const t = String(p || '').trim().replace(/\//g, '\\');
    const m = /^([A-Za-z]):/.exec(t) || /^\\\\([^\\]+\\[^\\]+)/.exec(t);
    return m ? m[1].toLowerCase() : '';
  };
  const x = root(a), y = root(b);
  return !!x && x === y;
}
/** What the automatic backup came to, in a line (status: /api/state "backup"; zh: the server's own Chinese). */
function backupLine(status, zh) {
  if (!isObj(status)) return '';
  if (!status.enabled) return say('Off: the experiments are only on this PC\'s disk.');
  if (status.running) return say('Backing up now…');
  const msg = String((zh ? status.messageZh || status.message : status.message || status.messageZh) || '');
  const next = status.nextAt ? ' ' + say('Next backup: {0}.', whenText(status.nextAt)) : '';
  if (!status.lastAt) return say('On. The first backup comes within a few minutes.');
  if (status.ok === true) return say('Last backup {0}: {1}', whenText(status.lastAt), msg) + next;
  const good = status.lastOkAt ? ' ' + say('Last good backup: {0}.', whenText(status.lastOkAt)) : '';
  return say('The last backup failed ({0}): {1}', whenText(status.lastAt), msg) + good + next;
}
/** The quiet line under the overview's tiles, in parts: the free space on the disk of the data folder, and where the
    automatic backup stands (Off is said as it is: no warning; a failure has its banner) - each with the section of the
    settings it leads to: [{ text, section }]. A part the state does not carry is left out (an older program). */
function healthParts(state, nowMs) {
  const out = [], st = isObj(state) ? state.storage : null, b = isObj(state) ? state.backup : null;
  if (isObj(st) && fin(st.freeBytes) && st.freeBytes >= 0) out.push({ text: say('Free space: {0}', bytesText(st.freeBytes)), section: 'data' });
  if (isObj(b)) {
    const good = stampMs(b.lastOkAt || (b.ok === true ? b.lastAt : ''));
    const text = !b.enabled ? say('Backup: off') : b.running ? say('Backup: running now') : fin(good) ? say('Backup: last good {0}', clockText(good, nowMs))
      : !b.folder ? say('Backup: no folder chosen') : b.lastAt ? say('Backup: the last one failed') : say('Backup: on, none made yet');
    out.push({ text, section: 'backup' });
  }
  return out;
}
/** When every copy in the backup was last read again and compared with its checksum (status: /api/state "backup"; its
    "checkedAt" and "checkWaits"); '' for a backup that is off, or a program without that check. */
function backupCheckLine(status) {
  if (!isObj(status) || !status.enabled || !('checkedAt' in status)) return '';
  if (status.checkWaits) return say('The check waits until no experiment is measuring.');
  return status.checkedAt ? say('Every copy was last checked {0}.', whenText(status.checkedAt))
    : say('Not checked yet: the next backup checks every copy, when no experiment is measuring.');
}
/** The readings the instrument left out of a run (its "missingReads": the numbers of the reads), in a line; '' for none.
    zh: the numbers joined the Chinese way. */
function missingLine(run, zh) {
  const list = isObj(run) && Array.isArray(run.missingReads) ? run.missingReads.filter(n => fin(n) && n > 0) : [];
  if (!list.length) return '';
  const shown = list.slice(0, 20).join(zh ? '\u3001' : ', ') + (list.length > 20 ? ' …' : '');
  return say('Readings missing: {0}. The instrument\'s files of these reads could not be read; the other readings are complete.', shown);
}
/** The words a setting is found by: its names (one or several labels) in English and Chinese, and more words; lower case. */
const settingWords = (labels, more) => [].concat(labels).map(l => String(l || '') + ' ' + chineseOf(String(l || ''))).concat(more || '').join(' ').toLowerCase();
/** Whether a text (lower case) holds every word of a search. */
const settingFound = (words, text) => !words.length || words.every(w => String(text || '').includes(w));
/** The next experiment of an instrument in words: "Batch 12 · layout RT-QuIC 24 x 4" ('' for none). */
function nextText(next, layouts) {
  if (!isObj(next) || (!next.name && !next.layoutId)) return '';
  const layout = next.layoutId ? (Array.isArray(layouts) ? layouts : []).find(l => isObj(l) && l.id === next.layoutId) : null;
  return [next.name || '', next.layoutId ? say('layout {0}', layout ? layout.name || next.layoutId : next.layoutId) : ''].filter(Boolean).join(' · ');
}

/* ---------- notifications: which, how, and not twice ---------- */
/** "HH:mm" in minutes of the day; NaN for anything else. */
const minutesOf = t => (isTime(t) ? +t.slice(0, 2) * 60 + +t.slice(3) : NaN);
/** Whether a moment (ms) lies in the quiet hours (from > to: over midnight; from = to: never). */
function inQuiet(quiet, atMs) {
  if (!isObj(quiet) || !quiet.enabled) return false;
  const f = minutesOf(quiet.from), t = minutesOf(quiet.to);
  if (!fin(f) || !fin(t) || f === t) return false;
  const day = new Date(atMs), m = day.getHours() * 60 + day.getMinutes();
  return f < t ? m >= f && m < t : m >= f || m < t;
}
/** The same event told again within this long is not told again (P 9). */
const NOTIFY_REPEAT_MS = 10 * 60000;
/** What makes two events the same: what happened, on which instrument, to which experiment. */
const noticeKey = e => [isObj(e) ? e.kind : '', isObj(e) ? e.instrument || '' : '', isObj(e) ? e.runId || '' : ''].join('|');
/** How an event is told in the window: { group, repeat (the same one within 10 min: not again), quiet (quiet hours, and
    not an error let through), card (a message pops up), sound, keep (kept in the list of notifications) }. lastTold:
    noticeKey -> when it was last told (ms). settings: as settingsOf makes them (null: the defaults). */
function notifyPlan(e, settings, nowMs, lastTold) {
  const s = isObj(settings) && isObj(settings.notify) && isObj(settings.notify.events) ? settings : settingsOf(settings);
  const group = eventGroup(isObj(e) ? e.kind : ''), ch = s.notify.events[group];
  const last = isObj(lastTold) ? lastTold[noticeKey(e)] : undefined;
  const repeat = fin(last) && nowMs - last >= 0 && nowMs - last < NOTIFY_REPEAT_MS;
  const quiet = inQuiet(s.notify.quiet, nowMs) && !(s.notify.quiet.errorsAnyway && group === 'error');
  // (an older program whose settings have no "events": the kinds it lists are the ones told)
  const listed = !(isObj(settings) && isObj(settings.notify) && Array.isArray(settings.notify.kinds) && has(KINDS, e.kind)) || settings.notify.kinds.includes(e.kind);
  return { group, repeat, quiet, card: ch.inApp && listed && !quiet && !repeat, sound: ch.sound && listed && !quiet && !repeat, keep: !repeat };
}
/** Whether the window tells of an event at all (the settings' kinds of an older program; every new kind). */
function wanted(e, settings) {
  const kinds = isObj(settings) && isObj(settings.notify) && Array.isArray(settings.notify.kinds) ? settings.notify.kinds : EVENT_KINDS;
  return kinds.includes(e.kind) || !has(KINDS, e.kind);
}
/** The list of notifications in the window (newest first, at most 100): an event put in, or the one it repeats moved
    to the top with its new time (unread again). Returns the new list. */
function inboxWith(list, e, nowMs) {
  const items = (Array.isArray(list) ? list : []).filter(isObj);
  const key = noticeKey(e), at = stampMs(e.at), when = fin(at) ? at : nowMs;
  const item = { key, id: String(e.id == null ? '' : e.id), at: when, kind: String(e.kind || ''), group: eventGroup(e.kind),
    instrument: String(e.instrument || ''), runId: String(e.runId || ''), name: String(e.name || ''), message: String(e.message || ''),
    messageZh: String(e.messageZh || ''), read: false };
  return [item].concat(items.filter(i => !(i.key === key && nowMs - i.at < NOTIFY_REPEAT_MS))).slice(0, 100);
}

/* ---------- the program's sections of the settings center (the page's S.settings, page.md) ----------
   Each item: id (program.*), path (where its value is in the settings; none: the shell does it), type (toggle, choice,
   select, number, text, action, custom), label and desc (fixed labels: the page translates them), options, min, max,
   unit, export (false: not in an export - paths and names), needs (a part the program must have sent: settingsHas). */
const ITEM = (id, path, type, label, desc, more) => Object.assign({ id, path, type, label, desc }, more || {});
const PROGRAM_SECTIONS = [
  { id: 'window', title: en('Window and start-up'), order: 11, icon: 'window', items: [
    ITEM('program.startView', 'general.startView', 'choice', en('When the window opens, show'), en('The overview of the instruments, or the view that was open when the window was closed.'),
      { options: [['overview', en('The overview')], ['last', en('The view of last time')]], needs: 'general' }),
    ITEM('program.closeAction', 'general.closeAction', 'choice', en('When the window is closed (×)'), en('Neither stops the recording: the background service goes on measuring and saving.'),
      { options: [['ask', en('Ask me')], ['tray', en('Close to the tray')], ['exit', en('Exit the window')]], needs: 'general' }),
    ITEM('program.openWindowAtSignIn', 'general.openWindowAtSignIn', 'toggle', en('Open the window when I sign in to Windows'), en('The background service always starts with Windows; this opens the window as well.'), { needs: 'general' }),
    ITEM('program.titleBar', 'general.titleBar', 'choice', en('Title bar'), en('The program\'s own has the search for commands, settings and experiments and how the instruments stand. It changes when the window opens next.'),
      { options: [['system', en('Windows\' own')], ['custom', en('The program\'s own')]], needs: 'general.titleBar', restart: true }),
    ITEM('program.keepAwake', 'keepAwake', 'toggle', en('Keep this PC awake while an experiment is measuring'), en('Windows may otherwise go to sleep during a long run; the instrument software then stops reading.'))] },
  { id: 'instruments', title: en('Instruments'), order: 22, icon: 'reader', note: en('The name on screen is shown on the tiles, in the lists and in the notifications; file names keep the model and serial number.'), items: [
    ITEM('program.operatorDefault', 'operatorDefault', 'text', en('Default operator'), en('Recorded with every new experiment; it can be changed for each experiment in the analysis. Empty: the Windows user who is logged on.'),
      { maxLength: 100, export: false })] },
  { id: 'next', title: en('Next experiment'), order: 23, icon: 'next', note: en('The next run that starts on an instrument gets the name and plate layout chosen here, once.'), items: [
    ITEM('program.next.clear', '', 'action', en('Clear all plans'), en('The next experiments of all instruments get no name and no layout.'), { button: en('Clear all…'), export: false })] },
  { id: 'data', title: en('Data'), order: 24, icon: 'folder', note: en('Where the experiments are kept, and what happens when the disk fills up.'), items: [
    ITEM('program.diskWarnGB', 'data.diskWarnGB', 'number', en('Warn when the free disk space is below'), en('A banner and a notification say that the disk is nearly full.'), { min: 1, max: 500, unit: 'GB', needs: 'data' }),
    ITEM('program.diskCriticalGB', 'data.diskCriticalGB', 'number', en('Urgent when the free disk space is below'), en('Below this the recording may stop: the banner turns red. Less than the warning.'), { min: 1, max: 499, unit: 'GB', needs: 'data' }),
    ITEM('program.archiveAfterDays', 'data.archiveAfterDays', 'select', en('Archive old experiments'), en('Months whose experiments all ended this long ago are packed into one zip file each in the Archive folder of Experiments - only while the automatic backup is on and its last good backup is newer than them. They stay in the list of experiments and can be brought back.'),
      { options: [[0, en('Never archive')], [90, en('After 90 days')], [180, en('After 180 days')], [365, en('After 1 year')], [730, en('After 2 years')]], needs: 'data' })] },
  { id: 'backup', title: en('Backup'), order: 25, icon: 'backup', note: en('A copy of the experiments on another disk: if this PC fails, the data are not lost.'), items: [
    ITEM('program.backup.enabled', 'backup.enabled', 'toggle', en('Back up automatically'), en('Copies the experiment files to another disk, a USB disk or a network folder. Only complete files are copied, and every copy is read back and checked. Nothing is sent to the internet.'), { needs: 'backup' }),
    ITEM('program.backup.folder', 'backup.folder', 'custom', en('Backup folder'), en('Another disk, a USB disk or a network folder (\\\\server\\share\\folder). The background service writes it as this PC\'s system account: a network folder must let this PC write to it.'), { export: false, needs: 'backup' }),
    ITEM('program.backup.every', 'backup.every', 'choice', en('Back up'), en('The time of day is chosen by the program, when no experiment is measuring if it can.'), { options: [['day', en('Every day')], ['week', en('Every week')]], needs: 'backup.every' }),
    ITEM('program.backup.afterRun', 'backup.afterRun', 'toggle', en('Also back up after every experiment'), en('A finished experiment is copied within a few minutes.'), { needs: 'backup.afterRun' }),
    ITEM('program.backup.keepDays', 'backup.keepDays', 'number', en('Keep earlier versions for'), en('The newest copy of every experiment is always kept, also of experiments deleted on this PC; copies replaced by newer ones are kept this many days.'), { min: 1, max: 365, unit: en('days'), needs: 'backup' })] },
  { id: 'notifications', title: en('Notifications'), order: 26, icon: 'bell', items: [
    ITEM('program.notify.events', 'notify.events', 'custom', en('What to tell, and how'), en('For each kind of event: a message in this window, a Windows notification, a sound.'), { needs: 'notify.events', wide: true }),
    ITEM('program.notify.volume', 'notify.volume', 'number', en('Volume of the sound'), en('0 is silent.'), { min: 0, max: 100, step: 10, unit: '%', needs: 'notify.volume' }),
    ITEM('program.notify.test', '', 'action', en('Try the sound'), en('Plays the sound of a notification at this volume.'), { button: en('Play') }),
    ITEM('program.notify.quiet', 'notify.quiet.enabled', 'toggle', en('Quiet hours'), en('In these hours notifications are only kept in the list: nothing pops up and nothing sounds.'), { needs: 'notify.quiet' }),
    ITEM('program.notify.quiet.hours', '', 'custom', en('Quiet from … to'), en('Over midnight too, e.g. 22:00 to 07:00.'), { needs: 'notify.quiet' }),
    ITEM('program.notify.quiet.errors', 'notify.quiet.errorsAnyway', 'toggle', en('Tell of errors even in quiet hours'), en('An experiment that stopped or could not be saved is told at once.'), { needs: 'notify.quiet' }),
    ITEM('program.notify.clear', '', 'action', en('Clear the list of notifications'), en('The list under the bell at the top of this window. Nothing else is deleted.'), { button: en('Clear the list') })] },
  { id: 'updates', title: en('Updates'), order: 82, icon: 'update', items: [
    ITEM('program.update.autoCheck', 'update.autoCheck', 'toggle', en('Check for updates automatically'), en('Asks GitHub for the latest version number; nothing else is sent. An update is never installed without you.'), { needs: 'update' }),
    ITEM('program.update.frequency', 'update.frequency', 'choice', en('How often'), en('How often the program asks GitHub for the latest version number.'), { options: [['start', en('When the window opens')], ['daily', en('Once a day')], ['weekly', en('Once a week')]], needs: 'update' }),
    ITEM('program.update.channel', 'update.channel', 'choice', en('Which versions'), en('Test versions come earlier and may have faults: not for a PC that measures.'), { options: [['stable', en('Releases')], ['beta', en('Releases and test versions')]], needs: 'update' }),
    ITEM('program.update.skipped', 'update.skipped', 'custom', en('Skipped versions'), en('Versions put off with “Later” are not offered again by themselves.'), { needs: 'update' })] },
  { id: 'network', title: en('Network'), order: 84, icon: 'network', items: [
    ITEM('program.network.offline', 'network.offline', 'toggle', en('Offline mode'), en('The program sends no request to the internet at all: updates are not checked. The backup to a network folder still works.'), { needs: 'network' }),
    ITEM('program.network.proxy', 'network.proxy', 'choice', en('Proxy'), en('Only the check for updates goes through it.'), { options: [['system', en('Same as Windows')], ['none', en('No proxy')], ['manual', en('This proxy')]], needs: 'network' }),
    ITEM('program.network.proxyHost', 'network.proxyHost', 'text', en('Proxy address'), en('A name or an IP address, without http://.'), { maxLength: 200, placeholder: 'proxy.example.org', export: false, needs: 'network' }),
    ITEM('program.network.proxyPort', 'network.proxyPort', 'number', en('Proxy port'), en('The port of the proxy, e.g. 8080.'), { min: 1, max: 65535, export: false, needs: 'network' })] },
  { id: 'service', title: en('Service and logs'), order: 92, icon: 'service', items: [
    ITEM('program.log.level', 'log.level', 'choice', en('Log'), en('A detailed log helps to find a fault; it goes back to normal by itself after 24 hours.'), { options: [['normal', en('Normal log')], ['verbose', en('Detailed log, for 24 hours')]], needs: 'log' }),
    ITEM('program.log.open', '', 'action', en('Log folder'), en('The program\'s logs, one file a day.'), { button: en('Open') }),
    ITEM('program.settingsFile', '', 'action', en('Settings file'), en('settings.json, for whoever helps you. A broken file is replaced by its backup.'), { button: en('Open') })] },
  { id: 'support', title: en('This PC and support'), order: 95, icon: 'help', items: [
    ITEM('program.privacy.clearRecent', '', 'action', en('Clear the recent files of this window'), en('The list of files opened in this window, also in the taskbar\'s jump list. The files themselves stay.'), { button: en('Clear the recent files'), export: false }),
    ITEM('program.privacy.supportNames', 'privacy.supportNames', 'toggle', en('Keep the experiments\' names in the support file'), en('Off: names, operators, users and serial numbers are replaced by marks.'), { needs: 'privacy.supportNames' })] }
];
/** A program item by its id. */
const programItem = id => { for (const s of PROGRAM_SECTIONS) for (const i of s.items) if (i.id === id) return i; return null; };

/* ---------- the protocol details of a run ---------- */
/* The program reads how a run was set up from the instrument software's own files (BMG: Omega's protocol row; Archimed:
   the experiment file) and hands it over ready to show, in both languages, as "protocolDetails":
     { sections: [{ title, titleZh, rows: [{ label, labelZh, value, valueZh }] }],
       steps: [{ stage, kind, repeats, label, labelZh, steps: [{ temperature, hold, ramp, collect }] }] (PCR only) }   or null.
   The page knows nothing of the instruments' own field names or codes: it only shows these. The name of a stage
   (label / labelZh, e.g. "Stage 1 · Cycling × 99") is the program's (its table of stage kinds is the only one); a stage
   without one is named by its number and its kind as the program gives it. Values come from the instruments' files:
   they are shown as text, never as markup. */
/** A text of the program's data: a string or a finite number, else ''. */
const plainText = v => (typeof v === 'string' ? v.trim() : typeof v === 'number' && fin(v) ? String(v) : '');
/** protocolDetails in the language in use: { sections: [{ title, rows: [{ label, value }] }], stages: [line], ramp }
    (stages: the temperature program, one line per stage; ramp: the one ramp rate of every step, '' when they differ),
    or null when nothing is known. Whatever is missing or of an odd type is left out. */
function protocolView(pd, zh) {
  if (!isObj(pd)) return null;
  const pick = (o, name) => (zh && plainText(o[name + 'Zh'])) || plainText(o[name]) || plainText(o[name + 'Zh']);
  const sections = (Array.isArray(pd.sections) ? pd.sections : []).filter(isObj).map(s => ({
    own: plainText(s.title), title: pick(s, 'title'),
    rows: (Array.isArray(s.rows) ? s.rows : []).filter(isObj).map(r => ({ label: pick(r, 'label'), value: pick(r, 'value') })).filter(r => r.label && r.value)
  })).filter(s => s.rows.length);
  const stagesIn = (Array.isArray(pd.steps) ? pd.steps : []).filter(isObj)
    .map(s => ({ s, steps: (Array.isArray(s.steps) ? s.steps : []).filter(isObj).filter(t => plainText(t.temperature) || plainText(t.hold)) }))
    .filter(x => x.steps.length);
  const ramps = stagesIn.flatMap(x => x.steps.map(t => plainText(t.ramp)));
  const ramp = ramps.length && ramps[0] && ramps.every(r => r === ramps[0]) ? ramps[0] : '';
  const stages = stagesIn.map(({ s, steps }, i) => {
    let name = pick(s, 'label');
    if (!name) {
      const n = fin(s.stage) ? s.stage : i + 1, kind = typeof s.kind === 'string' ? s.kind.trim() : '', repeats = fin(s.repeats) ? s.repeats : 0;
      name = [say('Stage {0}', n), kind].filter(Boolean).join(' · ') + (repeats > 1 ? ' × ' + repeats : '');
    }
    const program = steps.map(t => {
      let text = [plainText(t.temperature), plainText(t.hold)].filter(Boolean).join(' ');
      if (!ramp && plainText(t.ramp)) text = say('{0}, ramp {1}', text, plainText(t.ramp));
      return t.collect === true ? say('{0} (data collected)', text) : text;
    }).join(' → ');
    return say('{0}: {1}', name, program);
  });
  // the program gives the temperature program also as a section of rows (for the workbook): shown once, as the stages
  const shown = sections.filter(sec => !(stages.length && sec.own === 'Temperature program')).map(sec => ({ title: sec.title, rows: sec.rows }));
  if (!shown.length && !stages.length) return null;
  return { sections: shown, stages, ramp };
}

/* ---------- the PC and the program (GET /api/health) ---------- */
/** The checks of the PC in the language in use: [{ code, ok, text }]. */
function checkLines(health, zh) {
  return (isObj(health) && Array.isArray(health.checks) ? health.checks : []).filter(isObj)
    .map(c => ({ code: String(c.code || ''), ok: c.ok !== false, text: String((zh ? c.messageZh || c.message : c.message || c.messageZh) || c.code || '') }));
}
const EDITIONS = { installed: en('Installed, with the background service'), portable: en('Portable') };
const editionText = edition => (has(EDITIONS, edition) ? say(EDITIONS[edition]) : String(edition || ''));

/* ---------- updates of the program (its window only): the notice at the top and the line in About ----------
   The window checks GitHub (when the user asks in About, or at its start when the automatic check is on) and says
   { cmd: 'updateInfo', available, manual, version, notes, url, canInstall, auto, error, errorZh, state: none |
   'downloading' | 'installing' | 'error', progress, code }, which the page hands to the shell (SAAShell.updateInfo). */
/** An updateInfo as the shell keeps it: what the messages of a download under way leave out (the version, its page,
    whether it can be installed) is kept from the one before. Only an https address is a page to open. */
function updateTaken(prev, m) {
  const p = isObj(prev) ? prev : {}, o = isObj(m) ? m : {};
  const state = o.state === 'downloading' || o.state === 'installing' || o.state === 'error' ? o.state : '';
  return { available: o.available === true || !!state, manual: o.manual === true, state,
    version: String(o.version || p.version || ''), url: typeof o.url === 'string' && /^https:\/\//i.test(o.url) ? o.url : p.url || '',
    canInstall: typeof o.canInstall === 'boolean' ? o.canInstall : !!p.canInstall,
    progress: fin(+o.progress) ? Math.max(0, Math.min(100, Math.round(+o.progress))) : 0,
    error: typeof o.error === 'string' ? o.error : '', errorZh: typeof o.errorZh === 'string' ? o.errorZh : '',
    noRelease: o.noRelease === true };
}
/** The buttons of the notice. */
const UPDATE_ACTIONS = { retry: en('Retry'), notes: en('Release notes'), install: en('Update now'), page: en('Download page'), later: en('Later') };
/** The notice of an update (u: updateTaken; zh: the shell is in Chinese, the window's own Chinese of an error is
    shown): { sev, text, actions } or null. "Update now" only where the window can install it, else its download page;
    a failed one can be tried again; no "Later" while it is downloaded or installed. */
function updateBanner(u, zh) {
  if (!isObj(u) || (!u.state && !(u.available && u.version))) return null;
  const busy = u.state === 'downloading' || u.state === 'installing', failed = u.state === 'error';
  const text = u.state === 'downloading' ? say('Downloading update v{0}… {1}%', u.version, u.progress)
    : u.state === 'installing' ? say('Installing update v{0}…', u.version)
      : failed ? say('Update failed: {0}', (zh && u.errorZh) || u.error) : say('New version v{0} is available', u.version);
  const actions = [failed ? 'retry' : '', u.url ? 'notes' : '', !busy && !failed ? (u.canInstall ? 'install' : u.url ? 'page' : '') : '', busy ? '' : 'later'];
  return { sev: failed ? 'error' : 'info', text, actions: actions.filter(Boolean) };
}
/** The line beside "Check for updates" in About: what the last check (or the update under way) came to. o = { checking,
    current: the version of this program, zh }. A check of the window's own start says only what it found. */
/** Two versions in order: < 0, 0, > 0 ("v3.22.0" and "3.22.0.0" are the same). */
function compareVersions(a, b) {
  const parts = v => String(v == null ? '' : v).trim().replace(/^v/i, '').split('.').map(n => parseInt(n, 10) || 0);
  const x = parts(a), y = parts(b);
  for (let i = 0; i < Math.max(x.length, y.length); i++) { const d = (x[i] || 0) - (y[i] || 0); if (d) return d < 0 ? -1 : 1; }
  return 0;
}
/** What is new since a version: the entries of the page's history (S.history(): { v, date, items }) after "since", up to
    and with "now", newest first. */
function newSince(history, since, now) {
  return (Array.isArray(history) ? history : []).filter(h => isObj(h) && h.v && compareVersions(h.v, since) > 0 && compareVersions(h.v, now) <= 0)
    .sort((a, b) => compareVersions(b.v, a.v));
}
/** The time zone of this PC, to be seen beside times: "Asia/Shanghai (UTC+08:00)". */
function timeZoneText(zone, offsetMinutes) {
  const m = -offsetMinutes, sign = m < 0 ? '-' : '+', abs = Math.abs(m);
  const utc = 'UTC' + sign + String(Math.floor(abs / 60)).padStart(2, '0') + ':' + String(abs % 60).padStart(2, '0');
  return zone ? zone + ' (' + utc + ')' : utc;
}
/** A version as it is shown: three parts ("3.21.1"; Windows' fourth part, when it is 0, is left out). */
function shortVersion(v) {
  return String(v == null ? '' : v).trim().replace(/^v?(\d+\.\d+\.\d+)\.0$/, '$1');
}
function updateLine(u, o) {
  if (o.checking) return say('Checking for updates…');
  if (!isObj(u)) return '';
  if (u.state) return updateBanner(u, o.zh).text;
  const error = (o.zh && u.errorZh) || u.error;
  if (error) return u.manual ? say('Update check failed: {0}', error) : '';
  if (u.available && u.version) return say('New version v{0} is available', u.version);
  if (!u.manual) return '';
  // no published release of this program on GitHub: whether a newer version exists is not known (never "up to date")
  return u.noRelease ? say('No published version of this edition was found on GitHub. New versions come from whoever installed the program.')
    : say('Already up to date (v{0})', o.current || '');
}
/** The name of a file in a Content-Disposition header (filename*=UTF-8''... first). */
function fileNameOf(header) {
  const h = String(header || '');
  const star = /filename\*\s*=\s*(?:UTF-8|utf-8)''([^;]+)/.exec(h);
  if (star) { try { return decodeURIComponent(star[1].trim().replace(/^"|"$/g, '')); } catch (e) { /* the plain name */ } }
  const plain = /filename\s*=\s*"((?:[^"\\]|\\.)*)"/.exec(h) || /filename\s*=\s*([^;]+)/.exec(h);
  return plain ? plain[1].trim().replace(/\\(.)/g, '$1') : '';
}

const logic = { ZH, PROGRAM, PROGRAMS, ME, say: (fmt, ...args) => say(fmt, ...args), en, useWords, addChinese, chineseOf,
  TYPING_IDLE_MS, STATES, STATUS, HOLD, KINDS, EVENT_KINDS, REASONS, PROBLEMS, OWN_NAMES, plateOk, datasetId, usableCycles,
  kindOf, softwareOf, setScreenNames, reader, readerNames, runName, datasetName, experimentDatasetName, renamedDatasetName, datasetInput, inProgressText,
  planChannel, differs, isEntry, holdReason, createFeed, endedEarly, cycleText, cyclesText, stateText, progressParts, progressText, tileParts, tileLive,
  temperatureText, timesText, timeParts, readingText, recordCycles,
  runSeconds, stampMs, wallMs, localStamp, clockText, spanText, runTiming, quietSeconds, runSummary, newlyPositive, timeText,
  miniCurves, axisSteps, shortNumber, lookBackAt, lookBackPlace, lookBackStep, interruptionText, interruptionLine,
  searchWords, instrumentText, statusText, experimentList, experimentRows, paletteExperiments, experimentMeta, experimentStatus, experimentProblem, instrumentsOf, operatorsOf, removedRows, archivedMonths,
  omegaRows, omegaTitle, omegaMeta, omegaName, runOf, safeId, bytesText, storageProblem, placeOf, inFolder,
  problemLines, instrumentProblems, instrumentMessage, eventKey, newEvents, PROBLEM_KINDS, problemEvents, eventTitle, eventText, wanted, runOfDataset, isRunId, stableJson, analysisSig, analysisSigV1, SIG_VERSION, analysisView, hasSettings, analysisToSave,
  layoutNames, namesAnalysis, xlsxText, SYNC, textHash, revKey, versionOf, baseRevOf, conflictOf, KEEPALIVE_BYTES, keepaliveFits, sameAnnotation, createSync, syncTexts,
  FOLD_MS, runStartMs, datasetEndMs, foldable,
  wellId, wellPos, plateWells, wellRange, newLayout, editLayout, layoutTaken, layoutGroups, layoutMeta, settingsOf, settingsChanges, nextText, backupOf, sameDisk, backupLine, healthParts, backupCheckLine, missingLine,
  NOTIFY_GROUPS, NOTIFY_LABELS, NOTIFY_NOTES, eventGroup, SETTINGS_MERGED: MERGED, settingsDefaults, settingsHas, settingAt, settingWith, settingDefault, settingsApplied, isTime, settingWords, settingFound,
  minutesOf, inQuiet, NOTIFY_REPEAT_MS, noticeKey, notifyPlan, inboxWith, PROGRAM_SECTIONS, programItem, checkLines, editionText, fileNameOf,
  updateTaken, UPDATE_ACTIONS, updateBanner, updateLine, shortVersion, compareVersions, newSince, timeZoneText, protocolView };
if (typeof module === 'object' && module.exports) module.exports = logic;      // loaded by the tests
else window.SAALogic = logic;                                                 // in the page: for web/shell.js
})();
