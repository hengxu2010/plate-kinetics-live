/* Plate Kinetics Live - the shell around the analysis page: the side bar (views, instruments, datasets), the overview
   with one live tile per instrument, the experiment strip above the analysis (status, operator, Save), the
   Experiments view (the .pkd and .xlsx files: search, open, rename, Excel, Recycle Bin, restore), all runs of Omega's
   own databases (BMG), plate layouts, Settings and About, the problems of the program as banners and the events of
   the runs as notifications. Its look is web/shell.css, its logic (the feed of live curves, texts, numbers) web/live.js.
   The same file serves all programs (BMG, Archimed, CFX); what differs is said by live.js (X.ME, X.PROGRAM).

   The server adds both scripts to the head and one line before the page's boot(): SAAShell.mount(window.PKApp).
   mount() then moves the page's own parts (found by id, never copied) into the shell BEFORE the page draws itself for
   the first time, so its code measures the arrangement it will be shown in. The page's code is not changed; what the
   shell does to its elements is: move them, add attributes to the dataset tabs, and style them. The analysis of a
   dataset is read and put back through the page's own functions (app.getDatasetAnalysis, app.applyDatasetAnalysis).

   A page that is not recognised (no window.PKApp, or a part is missing) is left as it is: the overview is then put
   above it ("classic" mode), without live curves. In the online view (window.SAAOnline) only the annotation of an
   experiment can be changed (names, groups, notes, analysis settings: saved on the instrument PC for one who is signed
   in, kept in this browser for anyone else); nothing else is changed or set there. Everyone there can download each
   experiment's .pkd and Excel file; one who is signed in also has the Experiments view and all BMG experiments (to
   search, open and download, nothing more) and the PC's status (problems, events, the checks of the PC).

   Languages: every text here is written in English; its Chinese is in web/live.js (ZH), which mount() adds to the
   page's own Chinese pack. The page starts in the language the user chose (the page remembers it), else in Windows'
   display language (navigator.languages; "Follow the system" in its settings); the shell follows <html lang>.
   - Fixed labels (buttons, headings, tooltips, aria-labels, placeholders) are marked en('...') and are NOT under
     translate="no": the page's own translator translates them, also those added later.
   - Texts made from data (states, figures, times, notes, results of actions) are made with say() in the language the
     page is in and sit under translate="no", so the page leaves them alone; they are made again when the page
     switches its language (it sets the lang attribute of <html>). User data (names of datasets, protocols and wells,
     serial numbers) is always under translate="no".
   - Messages of the backend are English (or English and Chinese); they are shown through the page's tr().
   Every request goes through api(): its one call of fetch is the line the online view rewrites. */
(function () {
'use strict';
const X = window.SAALogic;
if (!X || window.SAAShell) return;
const say = X.say;                 // a text in the language of the page (English until mount() hands over the page's own)
const en = X.en;                   // a fixed label: the page's translator shows it in the page's language

/* ---------- small things ---------- */
const $ = (sel, root) => (root || document).querySelector(sel);
/** h('div', { cls: 'x', onclick: f }, child, 'text', [more]) */
function h(tag, props, ...kids) {
  const el = document.createElement(tag);
  for (const k in props) {
    const v = props[k];
    if (k.startsWith('on')) el.addEventListener(k.slice(2), v);
    else if (v === true) el.setAttribute(k, '');
    else if (v !== false && v != null) el.setAttribute(k === 'cls' ? 'class' : k, v);
  }
  el.append(...kids.flat().filter(k => k != null && k !== false));
  return el;
}
const setText = (el, text) => { if (el.textContent !== text) el.textContent = text; };
const setAttr = (el, name, value) => { if (el.getAttribute(name) !== value) el.setAttribute(name, value); };
const show = (el, on) => { if (el && el.hidden === on) el.hidden = !on; };
const button = (label, onclick, cls) => h('button', { cls: 'btn' + (cls ? ' ' + cls : ''), type: 'button', onclick }, label);
/** A button whose label is made with say(): the page's translator leaves it alone. */
const dataButton = (label, onclick, cls) => { const b = button(label, onclick, cls); b.setAttribute('translate', 'no'); return b; };
const fin = Number.isFinite;
const enc = encodeURIComponent;
const LF = String.fromCharCode(10);
const ICONS = {
  overview: 'M2.5 2.5h4.5v4.5h-4.5zM9 2.5h4.5v4.5H9zM2.5 9h4.5v4.5h-4.5zM9 9h4.5v4.5H9z',
  analysis: 'M2 13.5h12M3 11c2.2 0 2.6-7 5-7s2.8 4.5 5 4.5',
  history: 'M8 4.5V8l2.3 1.6M2.6 8a5.4 5.4 0 1 0 1.7-3.9M2.4 2.6v2.6H5',
  plus: 'M8 3v10M3 8h10',
  close: 'M4 4l8 8M12 4l-8 8',
  experiments: 'M1.8 4.2c0-.7.5-1.2 1.2-1.2h3.1l1.5 1.6H13c.7 0 1.2.5 1.2 1.2v6.2c0 .7-.5 1.2-1.2 1.2H3c-.7 0-1.2-.5-1.2-1.2zM1.8 6.4h12.4',
  bmg: 'M2.8 4c0-1.1 2.3-2 5.2-2s5.2.9 5.2 2-2.3 2-5.2 2-5.2-.9-5.2-2zM2.8 4v8c0 1.1 2.3 2 5.2 2s5.2-.9 5.2-2V4M2.8 8c0 1.1 2.3 2 5.2 2s5.2-.9 5.2-2',
  layouts: 'M2 3.5h12v9H2zM2 6.5h12M2 9.5h12M5 3.5v9M8 3.5v9M11 3.5v9',
  settings: 'M8 5.6a2.4 2.4 0 1 0 0 4.8 2.4 2.4 0 0 0 0-4.8zM8 1.8v1.6M8 12.6v1.6M3.6 3.6l1.1 1.1M11.3 11.3l1.1 1.1M1.8 8h1.6M12.6 8h1.6M3.6 12.4l1.1-1.1M11.3 4.7l1.1-1.1',
  help: 'M8 14.2a6.2 6.2 0 1 0 0-12.4 6.2 6.2 0 0 0 0 12.4zM6.2 6.3a1.9 1.9 0 0 1 3.7.6c0 1.3-1.9 1.6-1.9 2.8M8 11.5v.2',
  about: 'M8 14.2a6.2 6.2 0 1 0 0-12.4 6.2 6.2 0 0 0 0 12.4zM8 7.3v4M8 4.9v.2',
  alert: 'M8 2.3l6.2 11H1.8zM8 6.6v3.1M8 11.5v.2',
  info: 'M8 14.2a6.2 6.2 0 1 0 0-12.4 6.2 6.2 0 0 0 0 12.4zM8 7.3v4M8 4.9v.2',
  check: 'M3 8.5l3.2 3L13 4.8',
  person: 'M8 8.2a2.7 2.7 0 1 0 0-5.4 2.7 2.7 0 0 0 0 5.4zM2.8 14c.4-2.7 2.6-4.2 5.2-4.2s4.8 1.5 5.2 4.2',
  more: 'M3.5 8h.2M8 8h.2M12.5 8h.2',
  folder: 'M1.8 4.2c0-.7.5-1.2 1.2-1.2h3.1l1.5 1.6H13c.7 0 1.2.5 1.2 1.2v6.2c0 .7-.5 1.2-1.2 1.2H3c-.7 0-1.2-.5-1.2-1.2z',
  download: 'M8 2.5v8M4.8 7.4L8 10.6l3.2-3.2M2.8 13.3h10.4',
  back: 'M9.5 3.5L5 8l4.5 4.5',
  window: 'M2 3.5h12v9H2zM2 6.2h12',
  reader: 'M2.5 4.5h11v7h-11zM4.6 6.8h.2M7.1 6.8h.2M9.6 6.8h.2M4.6 9.2h.2M7.1 9.2h.2M9.6 9.2h.2',
  next: 'M2.5 3.5h11v10h-11zM2.5 6.5h11M5.5 2v3M10.5 2v3M5 9.5h2.5',
  bell: 'M4 11V7.2a4 4 0 0 1 8 0V11l1.2 1.5H2.8zM6.5 13.8a1.6 1.6 0 0 0 3 0',
  update: 'M13.2 8a5.2 5.2 0 1 1-1.6-3.8M13.6 2.6v2.8h-2.8',
  network: 'M8 14.2a6.2 6.2 0 1 0 0-12.4 6.2 6.2 0 0 0 0 12.4zM1.8 8h12.4M8 1.8c1.7 1.7 2.6 3.8 2.6 6.2S9.7 12.5 8 14.2C6.3 12.5 5.4 10.4 5.4 8S6.3 3.5 8 1.8z',
  service: 'M2.5 3h11v4h-11zM2.5 9h11v4h-11zM4.6 5h.2M4.6 11h.2',
  backup: 'M2.5 3.5h11v3h-11zM3.5 6.5v6.5h9V6.5M6.5 9h3',
  play: 'M5 3.5v9l7-4.5z',
  search: 'M7 2.5a4.5 4.5 0 1 0 0 9 4.5 4.5 0 0 0 0-9zM10.4 10.4l3.6 3.6'
};
/** The path of an icon: the page's own set first (app.S.icons: one set of line icons for the whole software), else the
    shell's (the same drawing, 16 x 16, stroke 1.5). */
const iconPath = name => { const own = app && app.S && app.S.icons && typeof app.S.icons === 'object' ? app.S.icons[name] : null; return typeof own === 'string' && own ? own : ICONS[name]; };
function icon(name) {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  svg.setAttribute('viewBox', '0 0 16 16'); svg.setAttribute('fill', 'none'); svg.setAttribute('stroke', 'currentColor');
  svg.setAttribute('stroke-width', '1.5'); svg.setAttribute('stroke-linecap', 'round'); svg.setAttribute('stroke-linejoin', 'round'); svg.setAttribute('aria-hidden', 'true');
  const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
  path.setAttribute('d', iconPath(name));
  svg.appendChild(path);
  return svg;
}

let app = null;                    // window.PKApp, or null on a page that is not recognised
let core = null;                   // the page's PKCore (its languages): app.C, else window.PKCore when there is one
let mode = '';                     // 'shell' | 'classic'
let view = 'overview';             // overview | analysis | experiments | bmg | layouts | settings | about (shell mode only)
let online = false;                // the online view of this PC (window.SAAOnline, set after the shell is loaded): it only shows
const token = () => (document.querySelector('meta[name="saa-token"]') || {}).content || '';
const PREFS_KEY = 'saa.panel.v1';
const prefs = { auto: {} };
try { Object.assign(prefs, JSON.parse(localStorage.getItem(PREFS_KEY))); } catch (e) { /* no storage: defaults */ }
for (const k of ['auto', 'dismissed', 'seen', 'paths', 'runIds', 'filter', 'sync']) if (!prefs[k] || typeof prefs[k] !== 'object' || Array.isArray(prefs[k])) prefs[k] = {};
let prefsTimer = 0;
const savePrefs = () => { clearTimeout(prefsTimer); prefsTimer = 0; try { localStorage.setItem(PREFS_KEY, JSON.stringify(prefs)); } catch (e) { /* the choice lasts for this session */ } };
const savePrefsSoon = () => { if (!prefsTimer) prefsTimer = setTimeout(savePrefs, 3000); };
const autoOn = key => prefs.auto[key] !== false;
/** A message of the backend (English) in the language of the page. */
const tr = text => (text && core && typeof core.tr === 'function' ? core.tr(text) : text);
const inChinese = () => /^zh/i.test(document.documentElement.lang || '');
/** The program's window (WebView2): messages go to it with postMessage. null in a browser. */
const host = () => (window.chrome && window.chrome.webview && typeof window.chrome.webview.postMessage === 'function' ? window.chrome.webview : null);
/** What the program's window says about itself before the page runs: { window, user, pc, edition, recordsHere }. */
const hostInfo = () => (window.PKHost && typeof window.PKHost === 'object' ? window.PKHost : {});

/** A signal that ends a request after ms: AbortSignal.timeout, or where a browser does not have it (older iOS Safari,
    older Android WebViews: the online view) a controller of its own. (Its timer is left to run: aborting a request that
    has ended does nothing, and while the answer is still being read it ends that too, as AbortSignal.timeout does.) */
function timeoutSignal(ms) {
  if (typeof AbortSignal !== 'undefined' && typeof AbortSignal.timeout === 'function') return AbortSignal.timeout(ms);
  if (typeof AbortController !== 'function') return undefined;
  const ctl = new AbortController();
  setTimeout(() => ctl.abort(), ms);
  return ctl.signal;
}
/** Every request to the program goes through here. opt = { method ('GET', 'POST' with a body), body (an object is
    sent as JSON, bytes as they are), seconds (15): how long to wait, as: 'blob' for a file, keepalive: the request
    outlives the page (it is being closed; only a body small enough for it: X.keepaliveFits) }. An answer that is not
    OK throws an Error that carries its status, the server's own words and its answer (data). A POST names this site as
    its origin (under the page's no-referrer policy it would say "null"; the online view checks the origin of every
    POST). */
async function api(path, opt) {
  const o = opt || {};
  const headers = { 'X-SAA-Token': token() };
  let body;
  if (o.body !== undefined) {
    const raw = o.body instanceof Blob || o.body instanceof ArrayBuffer || ArrayBuffer.isView(o.body);
    body = raw ? o.body : JSON.stringify(o.body);
    headers['Content-Type'] = raw ? 'application/octet-stream' : 'application/json';
  }
  const method = o.method || (body !== undefined ? 'POST' : 'GET');
  const init = { method, cache: 'no-store', headers, body, signal: timeoutSignal((o.seconds || 15) * 1000) };
  if (method === 'POST') init.referrerPolicy = 'same-origin';
  if (o.keepalive && X.keepaliveFits(body)) init.keepalive = true;
  let res;
  try {
    res = await fetch(path, init);
  } catch (e) { throw Object.assign(new Error(say('The Plate Kinetics Live background program does not answer')), { offline: true }); }
  if (res.ok && o.as === 'blob') {
    // (a file the online view passes on is cut off when the PC drops out: then no half file is saved)
    try { return { blob: await res.blob(), name: X.fileNameOf(res.headers.get('Content-Disposition')) }; }
    catch (e) { throw new Error(say('The file did not arrive in full: please try again')); }
  }
  const data = await res.json().catch(() => null);
  if (!res.ok) {
    // the program's words ({ error, errorZh }), or the online server's ({ error: its code, message, messageZh })
    const own = data && typeof data === 'object' ? (inChinese() ? data.messageZh || data.errorZh || data.message || data.error : data.message || data.error || data.errorZh) : '';
    // online, what needs a sign-in: the sign-in of this device has ended (or never was); online.js looks again
    const signIn = online && res.status === 403 && !!data && data.error === 'sign-in required';
    if (signIn && window.SAAOnline && typeof window.SAAOnline.refresh === 'function') window.SAAOnline.refresh();
    const error = new Error(signIn ? say('Sign in to see this') : res.status === 403 ? (online ? say('The request was refused: please reload the page')
      : say('The background program refused the request: close the window and start the program again'))
      : own ? tr(String(own)) : res.status === 404 ? say('The background program does not have this data') : say('The request failed ({0})', res.status));
    error.status = res.status;
    error.signIn = signIn;
    error.data = data;               // (a save refused as made on another version says the version saved now: 409)
    // (a fault of the program names its line in the log, for whoever helps)
    if (data && data.requestId != null && res.status >= 500) error.message += ' [' + say('request {0}', String(data.requestId)) + ']';
    throw error;
  }
  return data;
}
/** Online: an experiment's complete file, its .pkd (data, information, the saved annotation) or its Excel file (GET
    /api/download; while it is measuring, the data so far), saved as a download. Open to everyone who has the link, for
    the runs the view shows; the online server passes the program's file on. */
async function download(runId, kind, b) {
  if (b) b.disabled = true;
  try {
    const got = await api('/api/download?runId=' + enc(runId) + '&kind=' + kind, { as: 'blob', seconds: 300 });
    saveBlob(got.blob, got.name || runId + '.' + kind);
  } catch (e) { failNote(say('The file could not be downloaded: {0}', e.message), e); }
  if (b) b.disabled = false;
}
/** The online view's two buttons of an experiment: its .pkd and its Excel file (for run ids the online server takes). */
function downloadButtons(runId) {
  if (!online || !downloadable(runId)) return null;
  // (the labels are names of file types: the same in every language; the tooltips are translated)
  const make = (kind, label, hint) => {
    const b = h('button', { cls: 'btn sm ghost', type: 'button', title: hint, 'aria-label': hint, onclick: () => download(runId, kind, b) }, icon('download'), h('span', { translate: 'no' }, label));
    return b;
  };
  return h('span', { cls: 'saa-dl' }, make('pk', PK, en('Download the experiment file (.pkd)')), make('xlsx', EXCEL, en('Download the Excel file')));
}
const downloadable = runId => /^[A-Za-z0-9_-]{1,80}$/.test(String(runId || ''));
/** A file the program sends (an export, the support file) saved as a download; in the program's window a "Save as"
    dialog asks where (in the folder of the experiment shown). */
function saveBlob(blob, name) {
  const url = URL.createObjectURL(blob), a = h('a', { href: url, download: name || 'download' });
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 60000);
}
/** A short message at the bottom right that goes by itself (2-4 s: a success, a step under way). */
function toast(text, ms) { note(text, { ms: ms || 4000 }); }
/** A message at the bottom right (the page's own place for them): o = { action: [label, run] (a button: Undo, Open…),
    error (a failure: it stays until it is closed, and is read out at once), sticky, ms }. Returns its element. */
function note(text, o) {
  const box = document.getElementById('toasts'), opt = o || {};
  if (!box || !text) return null;
  const stays = !!(opt.error || opt.sticky);
  const el = h('div', { cls: 'toast saa-toast' + (opt.error ? ' saa-toast-err' : ''), role: opt.error ? 'alert' : 'status', translate: 'no' },
    opt.error ? icon('alert') : null, h('span', { cls: 'saa-toast-text' }, text),
    opt.action ? h('button', { cls: 'btn sm ghost saa-toast-act', type: 'button', onclick: () => { el.remove(); opt.action[1](); } }, opt.action[0]) : null,
    stays ? h('button', { cls: 'saa-toast-x', type: 'button', title: say('Close this message'), 'aria-label': say('Close this message'), onclick: () => el.remove() }, icon('close')) : null);
  box.appendChild(el);
  if (!stays) setTimeout(() => el.remove(), opt.ms || 4000);
  return el;
}
/** A failure: what went wrong and what to do about it; it stays until it is closed (P 8). */
function failNote(text, e) {
  const help = howTo(e);
  return note(help ? text + ' ' + help : text, { error: true });
}
/** What to do about a failed request, in a sentence ('' when the message says it already). */
function howTo(e) {
  if (!e || online) return '';
  // (never "restart the PC": that would end a run the instrument software is measuring)
  if (e.offline) return say('Check that the program is running (its icon at the bottom right of the taskbar). The instrument software goes on measuring, and the readings missed meanwhile are read back afterwards: do not restart the PC while an instrument is measuring.');
  if (e.status === 403) return '';
  if (e.status >= 500) return say('If it happens again, save a support file (Settings, This PC and support) and pass it on.');
  return '';
}
/** An empty list: a sentence that says why, and the buttons that lead on ([label, run]). */
function emptyState(text, actions) {
  return h('div', { cls: 'saa-empty', translate: 'no' }, h('p', null, text),
    actions && actions.length ? h('div', { cls: 'saa-card-actions' }, actions.map(([label, run]) => button(label, run, 'sm'))) : null);
}
/** Grey rows where a list is being read (no blank space, no spinner). */
function skeletonRows(n) {
  return h('div', { cls: 'saa-skel', role: 'status', 'aria-label': say('Loading…') }, Array.from({ length: n || 3 }, () => h('div', { cls: 'saa-skel-row' }, h('i'), h('i'))));
}
/** A dialog in the page's own style (window.confirm is blocked in some hosts). foot(close) returns its buttons, the
    harmless one first: it gets the focus. Escape, the cross and a click outside close it too. Returns close().
    The title and the buttons are fixed labels; what the content says from data is under translate="no". */
function dialog(title, content, foot, onClose, wide) {
  const last = document.activeElement;
  const onKey = e => { if (e.key === 'Escape') { e.stopPropagation(); close(); } };
  function close() {
    if (!back.isConnected) return;
    back.remove();
    document.removeEventListener('keydown', onKey, true);
    if (last && last.focus) last.focus();
    if (onClose) onClose();
  }
  const back = h('div', { cls: 'modal-back', onmousedown: e => { if (e.target === back) close(); } },
    h('div', { cls: 'modal saa-dialog' + (wide ? ' saa-dialog-wide' : ''), role: 'dialog', 'aria-modal': 'true', 'aria-label': title },
      h('div', { cls: 'modal-head' }, h('h3', null, title), h('button', { cls: 'btn icon ghost', type: 'button', 'aria-label': en('Close'), onclick: close }, icon('close'))),
      h('div', { cls: 'modal-body' }, content),
      h('div', { cls: 'modal-foot' }, foot(close))));
  document.addEventListener('keydown', onKey, true);
  document.body.appendChild(back);
  const first = back.querySelector('.modal-body input, .modal-body select') || back.querySelector('.modal-foot button');
  if (first) first.focus();
  return close;
}
/** Asks before something that cannot be taken back; resolves to true only through the confirming button. */
function confirmDialog(title, lines, okLabel) {
  return new Promise(resolve => {
    let yes = false;
    dialog(title, lines.map(t => h('p', { translate: 'no' }, t)), close => [button(en('Cancel'), close), button(okLabel, () => { yes = true; close(); }, 'primary')], () => resolve(yes));
  });
}
/** Asks for a line of text; resolves to it, or to null when the dialog is closed. */
function askText(title, label, value, okLabel) {
  return new Promise(resolve => {
    let answer = null;
    const input = h('input', { type: 'text', cls: 'saa-wide-input', value: value || '', maxlength: '200', 'aria-label': label });
    const ok = close => { answer = input.value.trim(); close(); };
    let shut = null;
    input.addEventListener('keydown', e => { if (e.key === 'Enter' && input.value.trim()) { e.preventDefault(); ok(shut); } });
    shut = dialog(title, [h('label', { cls: 'saa-field' }, h('span', null, label), input)],
      close => [button(en('Cancel'), close), button(okLabel, () => { if (input.value.trim()) ok(close); }, 'primary')], () => resolve(answer));
    input.select();
  });
}

/* ---------- what the user is doing: redrawing the page under a half-typed name or a drag would destroy it ---------- */
const ui = { pointerDown: false, lastInput: 0 };
const own = el => !!(el && el.closest && el.closest('[data-saa]'));          // our own fields: the page never redraws them
function busy() {
  const el = document.activeElement;
  // a name typed into a list the page rebuilds (a group, a dataset, a grouping) would be lost by a redraw, however
  // long the pause: it holds until the box is left
  const naming = !!(el && el.matches && el.matches('#groupList .gname, #dsTabs input, #gsets .gset-in'));
  return X.holdReason({
    pointerDown: ui.pointerDown, overlay: !!document.querySelector('.modal-back, .pop'),
    entry: X.isEntry(el) && !own(el), idleMs: naming ? 0 : Date.now() - ui.lastInput
  });
}

/* ===================== state ===================== */
let state = null, offline = '', stateAt = 0, lostAt = 0, retry = 0, feed = null, recent = null, recentAt = 0, health = null, settings = null, layoutList = null;
/** The moment the tiles and the rows are drawn for: now - or, while the program does not answer, the moment it answered
    last: what it said then is all that is known, so no time runs on and no alarm is raised from the wait itself. */
const shownNow = () => (offline && stateAt ? stateAt : Date.now());
const tiles = new Map();           // instrument key -> its tile in the overview
const rows = new Map();            // instrument key -> its row in the side bar
const readers = () => (state && Array.isArray(state.instruments) ? state.instruments : []);
const readerOf = key => readers().find(i => i.key === key) || null;
const title = inst => X.reader(inst.key).name;
const subtitle = inst => inst.label || [inst.key, inst.serial].filter(Boolean).join(' · ');
const badge = key => String(X.reader(key).n || '•');
/** The names on screen: those of the settings, else those the state gives its instruments (the online view has no settings). */
function useScreenNames() {
  const names = {};
  for (const i of readers()) if (i.displayName) names[i.key] = { displayName: String(i.displayName) };
  X.setScreenNames(Object.assign(names, settings ? settings.instruments : {}));
}
const experimentsFolder = () => String((state && state.storage && state.storage.experimentsFolder) || (health && health.experimentsFolder) || '');
const edition = () => String(hostInfo().edition || (health && health.edition) || '');

/** The dataset on the page for a run (channel 0 = its first channel), or null. */
function datasetOf(runId, channel) {
  if (!app) return null;
  const id = X.datasetId(runId, channel || 0);
  return app.S.ds.find(d => d.id === id) || null;
}
const dsById = id => (app ? app.S.ds.find(d => d.id === id) || null : null);
const channelsOf = runId => { let n = 0; while (datasetOf(runId, n)) n++; return n; };
/** Which instrument a dataset came from, by its id (a run's id begins with the instrument's key): the instrument or null. */
function readerOfDataset(ds) {
  if (!ds || typeof ds.id !== 'string') return null;
  return readers().filter(i => ds.id.startsWith(i.key + '-')).sort((a, b) => b.key.length - a.key.length)[0] || null;
}

/* ===================== building ===================== */
let shell = null, overview, analysis, tilesBox, healthBox = null, noteBox, noteActions = null, lostActions = null, sideLost = null, sideNote, recentBox, navButtons = {}, readerBox, titleMain, titleSub,
  settingsCard, dataTabs = null, sideMore = null, bannerBox, eventsBox, olderButton = null, pageSave = null;

function pageParts() {
  const bar = $('header.topbar');
  const parts = { bar, brand: bar && $('.brand', bar), tabs: $('#dsTabs'), actions: bar && $('.top-actions', bar), notice: $('#notice'), work: $('#workspace'), toasts: $('#toasts') };
  if (!Object.values(parts).every(Boolean)) return null;
  // the page's "⋯" of its datasets (close all / the others) and its switch of the datasets' names: the same ones in the
  // side bar here (a page of before has neither)
  parts.more = $('#dsSideMore');
  parts.names = $('#dsNames');
  return parts;
}

function mount(pkApp) {
  if (mode) return;
  app = pkApp || null;
  online = !!window.SAAOnline;
  // The words of the shell go into the page's own Chinese pack and its texts are made with the page's translator, so
  // they follow the language the page is in. (Without the hook a page that has the same core is used the same way.)
  core = app ? app.C : window.PKCore || null;
  if (core) { X.addChinese(core); X.useWords(app ? app.L : core.T); }
  // an experiment is saved into its own file: no unsaved change of the page's project file (its "●", the question
  // when the page is closed)
  if (app && app.S) app.S.savedElsewhere = ds => !!expOf(ds);
  // and whether one has changes that are not in its experiment (closing several datasets at once names them), as the
  // close button of one asks (guardClose)
  if (app && app.S) app.S.unsavedElsewhere = ds => {
    const x = expOf(ds);
    if (!x) return false;
    const st = sync.status(x, ds.id);
    return st.state === 'local' || (st.state === 'newer' && sync.changedHere(x, ds.id));
  };
  // the page's Ctrl+, and F1 in the program: the shell's settings and the program's manual
  if (app && app.S) {
    app.S.openSettings = where => { if (mode === 'shell') openSettings(typeof where === 'string' ? where : ''); };
    app.S.openHelp = topic => openHelp(view === 'analysis' && !ps.moveOpen ? topic : '');
    // the shell's own commands in the page's command palette (Ctrl+K), after the page's
    app.S.commands = () => shellCommands();
    // and the experiments it finds once something is typed (beside the settings, the datasets, the recent files)
    app.S.paletteFind = q => paletteFind(q);
  }
  // the page's Save of an experiment, and its "Save all": the program saves the experiments (at once, not ~3 s later)
  if (app && app.S) app.S.saveInProgram = ds => { const x = expOf(ds); if (x) sync.saveNow(x, ds.id); };
  if (app && app.S) app.S.saveAllElsewhere = async () => {
    // one after the other: an experiment with changes made here over a newer version asks first whether to save over
    // it (saveNow), and two such questions never stand at once
    for (const ds of app.S.ds.slice()) {
      const x = expOf(ds), st = x ? sync.status(x, ds.id) : null;
      if (st && (st.state === 'local' || (st.state === 'newer' && sync.changedHere(x, ds.id)))) {
        try { await sync.saveNow(x, ds.id); } catch (e) { /* the next one still */ }
      }
    }
  };
  // the plate layouts the page saves and applies (its menu "Layouts"): the program's own library (/api/layouts, the one
  // the next experiment of an instrument uses); the online view does not reach it: the page keeps them in the browser,
  // and saves them for one who is signed in for editing only
  // a plate layout of the page: its card can set it for the next experiment of an instrument (saved first)
  const layCard = !online && document.querySelector('#layoutCard .lay-acts');
  if (layCard && app && typeof app.saveLayoutBack === 'function')
    layCard.appendChild(button(en('Use for the next experiment…'), async () => {
      const ds = app.curDS();
      if (!ds || !ds.layout) return;
      const id = await app.saveLayoutBack(ds);
      if (id) useLayout({ id, name: ds.name });
    }, ''));
  if (app && app.S) app.S.layoutStore = online
    ? { note: en('Layouts are kept in this browser only: the online view does not reach the plate layouts of the program'),
      canSave: () => editor(), why: en('Saving layouts here needs an editor account: sign in first') }
    : { note: en('Layouts are kept in the plate layouts of this program, which the next experiment of an instrument can use'),
      list: () => api('/api/layouts', { seconds: 30 }),
      save: l => api('/api/layouts', { method: 'POST', body: { layout: l }, seconds: 30 }).then(a => { layoutsChanged(); return a && a.id; }),
      remove: id => api('/api/layouts/delete?id=' + enc(id), { method: 'POST', seconds: 30 }).then(() => { layoutsChanged(); }) };
  // the analysis presets the page saves and applies (its menu "Presets"): the program's (/api/presets, beside the plate
  // layouts), shared by everyone who uses the program on this PC; the online view does not reach them: the page keeps
  // them in the browser
  if (app && app.S && !online) app.S.presetStore = {
    list: () => api('/api/presets', { seconds: 30 }).then(a => (a && Array.isArray(a.presets) ? a.presets : [])),
    save: list => api('/api/presets', { method: 'POST', body: { presets: list }, seconds: 30 }) };
  // datasets the page changed that may not be in view (a grouping set copied into them): saved into their experiments
  // as a change of the one in view is (web/live.js createSync().touch)
  if (app && app.S) app.S.datasetsEdited = ids => {
    for (const id of Array.isArray(ids) ? ids : []) { const x = expOf(dsById(id)); if (x) sync.touch(x, id); }
    syncSoon();
  };
  const parts = app ? pageParts() : null;
  mode = parts ? 'shell' : 'classic';
  // the page's About (its gear menu, its version badge) is the program's own here, with the program's versions and
  // its check for updates: no offer to download the web page inside an installed program (a page whose parts are not
  // found has no views, no About of the shell: there the page keeps its own, its label and its palette entry)
  if (parts && app.S) app.S.openAbout = () => { go('about'); return true; };
  document.documentElement.classList.add(parts ? 'saa-mode-shell' : 'saa-mode-classic');
  if (online) document.documentElement.classList.add('saa-view-only');
  buildOverview();
  if (parts) buildShell(parts); else document.body.prepend(bannerBox, overview);
  if (parts) buildTitleBar();
  eventsBox = h('div', { cls: 'saa-events', 'data-saa': true, 'aria-live': 'polite' });
  document.body.appendChild(eventsBox);
  if (app) setTimeout(start, 0); else start();          // from the hook: after the page's boot()
}

/** The shell's commands for the page's command palette (Ctrl+K): the views, each instrument, the data folder, the
    support file, the backup, the check for updates, About. [{ label, words, run }]: label and words in English (fixed
    labels: their Chinese is in live.js, so the palette finds them in either language). Only what can be done here now. */
function shellCommands() {
  if (mode !== 'shell') return [];
  const may = name => !(online && !editor() && editorView(name));
  const c = (label, words, run) => ({ label, words, run });
  const list = [c(en('Show the overview of the instruments'), en('instruments status tiles overview'), () => go('overview')),
    c(en('Show the analysis'), en('curves analysis page'), () => go('analysis')),
    c(en('Show the experiments'), en('experiment files list recorded'), () => go('experiments'))];
  if (X.PROGRAM === 'bmg' && omegaView) list.push(c(en('Show all BMG experiments'), en('omega database runs'), () => go('bmg')));
  if (!online) list.push(c(en('Show the plate layouts'), en('plate layouts library next experiment'), () => go('layouts')));
  for (const inst of readers()) list.push(c(say('Show {0}', title(inst)), en('instrument reader pcr'), () => openReader(inst.key)));
  if (!online) {
    list.push(c(en('Open data folder'), en('data folder explorer files'), () => openFolder('')),
      c(en('Save a support file…'), en('support file logs help zip'), () => supportBundle()));
    if (state && state.backup && state.backup.enabled)
      list.push(c(en('Back up now'), en('backup copy disk'), () => backupNow()), c(en('Restore from backup…'), en('backup restore deleted experiment'), () => restoreFromBackup()));
  }
  if (updating()) list.push(c(en('Check for updates'), en('update new version github'), () => { go('about'); checkUpdates(); }));
  list.push(c(en('About the program'), en('version licence about'), () => go('about')));
  // the program's sections of the settings (the page's palette has the settings' items)
  if (!online) for (const sec of X.PROGRAM_SECTIONS) list.push(c(say('Settings: {0}', say(sec.title)), X.settingWords([sec.title].concat(sec.items.map(i => i.label)), sec.id), () => openSettings(sec.id)));
  // (the experiments: what is typed finds them, paletteFind)
  if (!(online && !editor()) && !files.list && !files.loading) loadFiles();
  const views = { [en('Show the experiments')]: 'experiments', [en('Show all BMG experiments')]: 'bmg', [en('Show the plate layouts')]: 'layouts' };
  return list.filter(x => !views[x.label] || may(views[x.label]));
}
/** What the page's command palette finds beside its commands once something is typed (S.paletteFind, P 0.2): the
    experiments of the Experiments folder as the list's search finds them (name, sample, operator, date, instrument,
    state), else the runs recorded; at most 8, each opened as in the list. The name as it is; under it the row's words. */
function paletteFind(q) {
  if (mode !== 'shell' || (online && !editor())) return [];
  if (!files.list && !files.loading) loadFiles();
  const zh = inChinese();
  if (files.list && files.list.length)
    return X.paletteExperiments(files.list, q).map(e => ({ label: String(e.name || e.file || ''), what: X.experimentMeta(e, zh), kind: 'Experiment', run: () => openFile(e, { disabled: false }) }));
  const runs = (recent || []).filter(r => r && r.key && r.id).map(r => ({ name: r.protocol ? X.runName(r.protocol) : String(r.id), startedAt: r.startedAt, instrument: X.reader(r.key).name, r }));
  return X.paletteExperiments(runs, q).map(e => ({ label: e.name, what: X.experimentMeta(e, zh), kind: 'Experiment',
    run: () => openRecorded(e.r.key, e.r.id, { label: e.r.label, protocol: e.r.protocol, startedAt: e.r.startedAt }) }));
}
/** The page's first-use tour again, over the analysis view it points at. */
function showTourAgain() {
  if (!(app && app.S && typeof app.S.showTour === 'function')) return;
  go('analysis');
  setTimeout(() => { try { app.S.showTour(); } catch (e) { console.error(e); } }, 60);
}

/** The analysis settings, set once per kind of assay, become a strip across the top of the analysis view, shown on
    demand: open, they sit right above the curves and the plate they change. */
function settingsStrip(p) {
  // (opened and closed with the page's own button "Analysis settings", as in the desktop program and on the website)
  settingsCard = $('#settingsCard');
  if (!settingsCard) return;
  p.work.prepend(settingsCard);
}

function buildShell(p) {
  const nav = (name, label) => (navButtons[name] = h('button', { cls: 'saa-nav-item', type: 'button', onclick: () => (name === 'settings' ? openSettings() : go(name)) }, icon(name), h('span', null, label)));
  const navAction = (name, label, onclick) => h('button', { cls: 'saa-nav-item', type: 'button', onclick }, icon(name), h('span', null, label));
  // the online view of this PC: no layouts, no settings, nothing to save but annotations; the experiments and Omega's
  // runs only for one who is signed in, read-only (editorViews)
  buildLists();
  if (!online) { buildLayouts(); buildSettingsView(); }
  buildAbout();
  olderButton = h('button', { cls: 'saa-older', type: 'button', translate: 'no', hidden: true, onclick: () => { prefs.showOlder = !prefs.showOlder; savePrefs(); markTabs(); } });
  // the side bar names the program one is in, not the analysis page inside it (which edition: About and the window's
  // title say it); a name, the same in every language
  const brandName = $('.brand-name > span', p.brand);
  if (brandName) { brandName.textContent = 'Plate Kinetics Live'; brandName.setAttribute('translate', 'no'); }
  const side = h('aside', { cls: 'saa-side' },
    p.brand,
    h('nav', { cls: 'saa-nav', 'aria-label': en('Views') }, nav('overview', en('Overview')), nav('analysis', en('Analysis')),
      nav('experiments', en('Experiments')), X.PROGRAM === 'bmg' ? nav('bmg', en('All BMG experiments')) : null,
      online ? null : nav('layouts', en('Plate layouts'))),
    h('div', { cls: 'saa-sec' }, h('span', null, en('Instruments'))),
    sideNote = h('div', { cls: 'saa-note saa-side-note', translate: 'no', hidden: true }),
    sideLost = h('div', { cls: 'saa-side-acts', hidden: true }, button(en('Restart the service…'), () => restartService(), 'sm')),
    readerBox = h('div', { cls: 'saa-readers' }),
    h('div', { cls: 'saa-sec' }, h('span', null, en('Data')),
      sideMore = p.more ? Object.assign(p.more, { className: 'saa-mini saa-more' }) : null,
      h('button', { cls: 'saa-mini', type: 'button', title: en('Import a data file'), 'aria-label': en('Import a data file'), onclick: () => { const b = $('#btnImport'); if (b) b.click(); } }, icon('plus'))),
    p.tabs,
    olderButton,
    p.names ? h('div', { cls: 'saa-dsnames' }, p.names) : null,
    h('div', { cls: 'saa-side-foot' },
      online ? navAction('history', en('History'), openHistory) : nav('settings', en('Settings')),
      online ? null : navAction('help', en('Help'), openHelp),
      nav('about', en('About'))));
  // (the page's version badge opens About: the program's own, through S.openAbout of mount())
  p.bar.prepend(h('div', { cls: 'saa-title', translate: 'no' }, titleMain = h('h1'), titleSub = h('span')));
  // the bell of the notifications: in every view, before the page's own actions
  p.bar.insertBefore(buildBell(), p.actions);
  dataTabs = p.tabs;
  dataTabs.setAttribute('data-empty', say('No data yet'));        // in the page's language from start() on (relang)
  pageSave = $('#btnSave', p.actions);
  stripProtocol = protocolBox('saa-pd-card');
  stripProtocol.el.hidden = true;
  analysis = h('div', { cls: 'saa-view saa-analysis' }, buildStrip(), stripProtocol.el, p.notice, p.work);
  shell = h('div', { id: 'saaShell', cls: 'saa-shell' }, side,
    h('div', { cls: 'saa-main' }, bannerBox, p.bar, overview, analysis, filesView, omegaView, layoutsView, settingsView, aboutView));
  document.body.prepend(shell);
  settingsStrip(p);
  // a dataset picked in the side bar is what the user wants to see
  p.tabs.addEventListener('click', e => { if (e.target.closest('.ds-tab') && !e.target.closest('[data-close]')) go('analysis'); });
  p.tabs.addEventListener('keydown', e => { if ((e.key === 'Enter' || e.key === ' ') && e.target.classList.contains('ds-tab')) go('analysis'); });
  new MutationObserver(tabsChanged).observe(p.tabs, { childList: true });
  editorViews();
  go('overview', true);
}
/** Online, the Experiments view and all BMG experiments are there for one who is signed in (to look, open and download:
    nothing is changed there); they come and go with the sign-in, and what they had read goes with it. */
const editorView = name => name === 'experiments' || name === 'bmg';
function editorViews() {
  const on = !online || editor();
  for (const name in navButtons) if (editorView(name)) show(navButtons[name], on);
  if (on) return;
  files.list = null; files.removed = []; files.error = ''; files.at = 0;
  omega.list = null; omega.error = '';
  health = null;
  if (mode === 'shell' && editorView(view)) go('overview');
}
/** Online: this device was signed in or out (online.js: the event "saaonline:me"). */
function signedInChanged() {
  editorViews();
  bannerSig = '';
  if (view === 'about') renderAbout(true);
  render();
}

function buildOverview() {
  // the banners: problems of the program (a save failed, the disk is nearly full, a start-up repair, ...). Above the
  // overview of a page that is not recognised; buildShell() puts them at the top of the main column.
  bannerBox = h('div', { cls: 'saa-banners', 'data-saa': true });
  overview = h('section', { cls: 'saa-view saa-overview', 'data-saa': true, 'aria-label': en('Overview') },
    noteBox = h('div', { cls: 'saa-note', translate: 'no', hidden: true }),
    noteActions = h('div', { cls: 'saa-card-actions saa-note-acts', hidden: true },
      button(en('Import a data file'), () => { const b = $('#btnImport'); if (b) b.click(); }, 'sm'), button(en('Check this PC'), () => openSettings('support'), 'sm ghost')),
    // the background program does not answer (the installed edition): the one safe thing to do about it
    lostActions = h('div', { cls: 'saa-card-actions saa-note-acts', hidden: true }, button(en('Restart the service…'), () => restartService(), 'sm')),
    tilesBox = h('div', { cls: 'saa-tiles' }, [0, 1].map(() => h('article', { cls: 'saa-tile saa-tile-skel', 'aria-hidden': 'true' }, skeletonRows(4)))),
    // the free space and the backup at a glance (renderHealth)
    healthBox = h('div', { cls: 'saa-health', translate: 'no', hidden: true }),
    recentBox = h('div', { cls: 'saa-recent', hidden: true }));
}

/* ===================== views ===================== */
function go(next, quiet) {
  const views = { overview, analysis, experiments: filesView, bmg: omegaView, layouts: layoutsView, settings: settingsView, about: aboutView };
  if (mode !== 'shell' || !views[next] || (online && !editor() && editorView(next))) return;
  const changed = view !== next;
  view = next;
  setAttr(shell, 'data-view', next);
  // (also on the root: what the page puts outside the shell - its first-use tour - follows the view: shell.css)
  setAttr(document.documentElement, 'data-saa-view', next);
  for (const name in views) if (views[name]) show(views[name], name === next);
  for (const name in navButtons) navButtons[name].classList.toggle('on', name === next);
  if (quiet) return;
  if (changed) {
    // (a tile that looks back is live again once the overview is left)
    if (next !== 'overview') for (const t of tiles.values()) t.at = null;
    window.scrollTo(0, 0);
    // the view of last time (Settings, Window and start-up: "When the window opens, show")
    if (next !== 'settings' && next !== 'about') { prefs.lastView = next; savePrefsSoon(); }
    // what the page drew while its cards were not shown was measured as zero wide
    if (next === 'analysis') app.inv('plate', 'chart', 'results');
  }
  if (next === 'experiments') loadFiles();             // read again every time it is shown: a run may have been added
  if (next === 'bmg') loadOmega(false);                // read once (the databases can be large): Refresh reads again
  if (next === 'layouts' && changed) loadLayouts();
  if (next === 'settings' && changed) openSettingsView();
  if (next === 'about' && changed) renderAbout(true);
  render();
}
/** Brings a dataset to the front in the analysis view. False when it is not on the page. */
function openDataset(ds) {
  const S = app.S, at = S.ds.indexOf(ds);
  if (at < 0) return false;
  if (at !== S.cur) { S.cur = at; S.zoom = null; S.sort = { key: null, dir: 1 }; app.invAll(); }
  go('analysis');
  return true;
}
/** The curves of an instrument's run when they are on the page, else its tile. */
function openReader(key) {
  const inst = readerOf(key), tile = tiles.get(key);
  const ds = inst && inst.run && datasetOf(inst.run.id, tile ? tile.channel : 0);
  if (ds && openDataset(ds)) return;
  go('overview');
  if (tile) { tile.el.scrollIntoView({ block: 'nearest' }); tile.el.classList.remove('flash'); void tile.el.offsetWidth; tile.el.classList.add('flash'); }
}

let lastCurrent = null;
/** Marks the datasets of the list that are runs of an instrument: its number in front, the dot while it is measured;
    folds away the runs that ended more than 7 days ago and were not opened since. Called when the page has redrawn
    its list and with every news of the instruments (a run that has ended is no longer live; after a restart the
    instruments are known later than the list is drawn). */
function markTabs() {
  if (!app || !dataTabs) return;
  const S = app.S, tabs = dataTabs.querySelectorAll('.ds-tab[data-i]');
  if (tabs.length !== S.ds.length) return;          // the page has not redrawn its list yet: these are old indexes
  const live = new Set(readers().filter(i => i.state === 'measuring' && i.run).map(i => i.run.id)), cur = app.curDS();
  const fold = { live, seen: prefs.seen, current: cur ? cur.id : '', now: Date.now() };
  let folded = 0;
  for (const el of tabs) {
    const ds = S.ds[+el.dataset.i], inst = readerOfDataset(ds);
    if (inst) setAttr(el, 'data-reader', badge(inst.key)); else el.removeAttribute('data-reader');
    el.toggleAttribute('data-live', !!(inst && inst.state === 'measuring' && inst.run && ds.id.startsWith(inst.run.id)));
    const away = X.foldable(ds, fold);
    el.toggleAttribute('data-folded', away);
    if (away) folded++;
  }
  dataTabs.classList.toggle('saa-show-older', !!prefs.showOlder);
  if (sideMore) show(sideMore, S.ds.length > 0);          // (the page's "⋯": something to close)
  if (olderButton) {
    show(olderButton, folded > 0);
    setText(olderButton, prefs.showOlder ? say('Hide older experiments') : say('Show {0:older experiment}', folded));
    setAttr(olderButton, 'title', say('Experiments that ended more than a week ago and were not opened since'));
    setAttr(olderButton, 'aria-expanded', String(!!prefs.showOlder));
  }
}
/** The page has redrawn its dataset list: mark the datasets that are runs of an instrument, and follow what it opened. */
function tabsChanged() {
  if (!app) return;
  markTabs();
  const cur = app.curDS();
  // a file was imported, a project opened or the example loaded while another view was showing: that is what to look at
  if (cur && lastCurrent && cur !== lastCurrent && view !== 'analysis' && !readerOfDataset(cur)) go('analysis');
  lastCurrent = cur;
  renderTitle();
  renderStrip();
}

const TITLES = { experiments: en('Experiments'), bmg: en('All BMG experiments'), layouts: en('Plate layouts'), settings: en('Settings'), about: en('About') };
function renderTitle() {
  if (mode !== 'shell') return;
  const list = readers(), measuring = list.filter(i => i.state === 'measuring').length;
  if (view === 'overview') {
    setText(titleMain, say('Overview'));
    const awake = state && state.keepAwake && state.keepAwake.active ? say('This PC is kept awake while an experiment is measuring') : '';
    setText(titleSub, !state || !list.length ? awake : [say('{0:instrument}', list.length), measuring ? say('{0} measuring', measuring) : say('No run in progress'), awake].filter(Boolean).join(' · '));
    return;
  }
  if (view !== 'analysis') {
    // (the settings center in the settings view has its own heading, with its search: not said twice)
    setText(titleMain, view === 'settings' && ps.center ? '' : say(TITLES[view] || view));
    const shown = view === 'bmg' ? omega.list : view === 'experiments' ? files.list : view === 'layouts' ? layoutList : null;
    const count = shown ? (view === 'layouts' ? say('{0:layout}', shown.length) : say('{0:experiment}', shown.length)) : '';
    setText(titleSub, view === 'settings' || view === 'about' ? '' : [count, view === 'experiments' && !online ? experimentsFolder() : ''].filter(Boolean).join(' · '));
    return;
  }
  const ds = app.curDS(), inst = readerOfDataset(ds);
  setText(titleMain, ds ? ds.name : say('Analysis'));
  const live = !!(inst && inst.run && ds.id.startsWith(inst.run.id));
  // for the run in view: where it stands, and what the feed has to say (waiting for the user, a failed read, auto-load off)
  const note = live && feed ? X.tileLive(feed.describe(inst.run.id), true, true).note : '';
  setText(titleSub, !ds ? '' : inst ? [X.readerNames(inst.key).some(n => n && ds.name.includes(n)) ? '' : title(inst), live ? X.stateText(inst) : '', live ? X.progressText(inst) : '', note].filter(Boolean).join(' · ')
    : ds.file && ds.file !== ds.name ? ds.file : '');
}

/** The page has switched its language: everything made with say() is made again (the page's translator takes care of
    the fixed labels). Also called once at the start, after the page has set its language. */
function relang() {
  if (dataTabs) setAttr(dataTabs, 'data-empty', say('No data yet'));      // shown by the style sheet: no translator sees it
  for (const t of tiles.values()) { t.lastSig = null; t.groupSig = null; t.channels.replaceChildren(); }
  bannerSig = '';
  renderEvents();
  renderRecent();
  renderFiles();
  renderOmega();
  renderLayouts();
  renderInbox();
  if (ps.center) addSections();
  if (view === 'settings') settingsChanged();
  tellLanguage();
  if (view === 'about') renderAbout(false);
  upd.sig = '';
  renderUpdate();
  stripSig = '';
  render();
}

/* ===================== polling and drawing ===================== */
/** Feeds the page and redraws the shell; again shortly while the feed is waiting for the page or the user. */
function kick() {
  clearTimeout(retry);
  retry = feed && feed.step() ? setTimeout(kick, 400) : 0;
  render();
}
let firstState = true, pollTimer = 0;
async function poll() {
  clearTimeout(pollTimer);
  try {
    state = await api('/api/state'); offline = ''; stateAt = Date.now(); lostAt = 0;
    if (readers().some(i => i.displayName)) useScreenNames();
    if (feed) feed.track(readers());
    for (const i of readers()) if (i.run && i.run.analysisRev !== undefined) sync.remote(i.run.id, i.run.analysisRev);     // a newer annotation saved elsewhere
    for (const i of readers()) if (i.run) noteProtocol(i.run.id, i.run.protocolDetails);
    // while the program reads its instrument's files for the first time ("starting") it has no instrument to report
    // yet: that is not "not found", so the overview stays and says nothing about it until the first look is done
    if (firstState && !state.starting) { firstState = false; if (mode === 'shell' && !readers().length) go('analysis'); }
  } catch (e) { offline = e.message; if (!lostAt) lostAt = stateAt || Date.now(); }       // (since when: the last answer)
  // whatever goes wrong in the drawing, the next look must come: a window that stops asking shows "measuring" for ever
  try {
    kick();
    if (!offline) { announce(); openQueued(); }
    if (Date.now() - recentAt > 60000) loadRecent();
    if (view === 'experiments' && Date.now() - files.at > 30000) loadFiles();      // a run that is measured is written every cycle
  } catch (e) { console.error(e); }
  // (a window in the background or minimized asks every 15 s; back in front it asks at once: start())
  pollTimer = setTimeout(poll, document.visibilityState === 'hidden' ? 15000 : 2000);
}
function render() {
  const list = readers();
  markTabs();
  renderBanners();
  // the program does not answer: since when, that the measurement itself goes on, and what to do (never "restart the
  // PC": that would end a run the instrument software is measuring). The installed edition has a button for it.
  const lost = offline ? say('{0}; what is shown below is the state before the connection was lost.', offline) + ' ' + say('No answer since {0}.', X.clockText(lostAt, Date.now())) : '';
  const advice = !offline || online ? '' : [say('The instrument software goes on measuring, and the readings missed meanwhile are read back afterwards: do not restart the PC while an instrument is measuring.'),
    edition() === 'portable' ? say('Close this window and open the program again.') : ''].filter(Boolean).join(' ');
  const restart = !!offline && canRestartService();
  const notes = [lost,
    state && !state.starting && !list.length ? say('{0} was not found on this PC: only imported data can be analysed.', X.ME.instruments) : '',
    app ? '' : say('Live curves need the analysis page that comes with this program: this page cannot load them. The instrument status is shown as usual.')].filter(Boolean);
  setText(noteBox, (advice ? [lost, advice].concat(notes.slice(1)) : notes).join(' '));
  show(noteBox, notes.length > 0);
  show(lostActions, restart);
  // no instrument on this PC: what can be done instead (import a file, check the PC)
  if (noteActions) show(noteActions, mode === 'shell' && !online && !!state && !state.starting && !list.length);
  // the grey tiles stand until the program has said what it has
  if ((state && !state.starting) || offline || list.length) for (const el of tilesBox.querySelectorAll('.saa-tile-skel')) el.remove();
  if (sideNote) {               // the side bar is in sight in every view: what the overview's note says must not be missed elsewhere
    setText(sideNote, notes.join(' '));
    show(sideNote, notes.length > 0);
    show(sideLost, restart);
    setAttr(shell, 'data-offline', offline ? '1' : '0');
  }
  for (const inst of list) {
    if (!tiles.has(inst.key)) { tiles.set(inst.key, makeTile(inst.key)); tilesBox.appendChild(tiles.get(inst.key).el); }
    updateTile(tiles.get(inst.key), inst);
    if (readerBox) {
      if (!rows.has(inst.key)) { rows.set(inst.key, makeRow(inst.key)); readerBox.appendChild(rows.get(inst.key).el); }
      updateRow(rows.get(inst.key), inst);
    }
  }
  for (const group of [tiles, rows]) for (const x of group.values()) show(x.el, list.some(inst => inst.key === x.key));
  renderHealth();
  renderTitle();
  renderStrip();
  renderLiveBits();
  settingsFollow();
  renderTitleBar();
}

/* ---------- problems: one banner each, errors first; "recovered" and the like can be closed ---------- */
let bannerSig = '';
function renderBanners() {
  // online the PC's status is for one who is signed in: the state of anyone else carries no problems (and its "storage"
  // alone says nothing there)
  const lines = online && !editor() && !(state && Array.isArray(state.problems)) ? [] : X.problemLines(state, prefs.dismissed, inChinese());
  const acts = lines.map(problemAction);
  const sig = JSON.stringify(lines.map((p, i) => [p.key, p.severity, p.text, p.since, p.dismissible, acts[i] && acts[i][0]])) + document.documentElement.lang;
  if (sig === bannerSig) return;
  bannerSig = sig;
  bannerBox.replaceChildren(...lines.map((p, i) => h('div', { cls: 'saa-banner', 'data-sev': p.severity, role: p.severity === 'error' ? 'alert' : 'status', translate: 'no' },
    icon(p.severity === 'info' ? 'info' : 'alert'), h('span', null, p.text),
    acts[i] ? h('span', { cls: 'saa-banner-acts' }, dataButton(acts[i][0], acts[i][1], 'sm')) : null,
    p.dismissible ? h('button', { cls: 'saa-banner-x', type: 'button', title: say('Close this message'), 'aria-label': say('Close this message'),
      onclick: () => { prefs.dismissed[p.key] = p.since; savePrefs(); bannerSig = ''; renderBanners(); } }, icon('close')) : null)),
    ...(upd.el ? [upd.el] : []));        // (the notice of an update stays, after them: renderUpdate)
}
/** Where the banner of a problem leads, with one button: [label, run], or null. An instrument that cannot be read, or
    whose software saves to a disk that is nearly full (not the data folder's: the data folder cannot help there): its
    tile (its curves when they are on the page), as the bell's list leads; "Check this PC" when it is not known here.
    What the settings deal with: their section - the data folder for its own disk that is nearly full or a save that
    failed, the backup, the service for a recorder that hangs (not online: nothing is set there). */
const PROBLEM_SECTIONS = { 'disk-low': 'data', 'disk-critical': 'data', 'storage-failed': 'data', 'backup-failed': 'backup', 'recorder-stuck': 'service' };
function problemAction(p) {
  const ofInstrument = p.code === 'unreadable' || ((p.code === 'disk-low' || p.code === 'disk-critical') && !!p.instrument);
  const inst = ofInstrument && p.instrument ? readerOf(p.instrument) : null;
  if (inst) return [say('Show {0}', title(inst)), () => openReader(inst.key)];
  if (online || mode !== 'shell') return null;
  if (ofInstrument) return [say('Check this PC'), () => openSettings('support')];
  const sec = X.PROGRAM_SECTIONS.find(s => s.id === PROBLEM_SECTIONS[p.code]);
  return sec ? [say('Settings: {0}', say(sec.title)), () => openSettings(sec.id)] : null;
}
/** The quiet line under the tiles: the free space of the data folder's disk and where the backup stands, each part
    leading to its settings. Only where those settings are: the program's own window or browser (not online, not
    above a page whose parts are not found). */
let healthSig = '';
function renderHealth() {
  if (!healthBox) return;
  const parts = mode === 'shell' && !online ? X.healthParts(state, Date.now()) : [];
  const sig = JSON.stringify(parts) + document.documentElement.lang;
  if (sig === healthSig) return;
  healthSig = sig;
  const secs = X.PROGRAM_SECTIONS;
  healthBox.replaceChildren(...parts.flatMap((p, i) => {
    const sec = secs.find(s => s.id === p.section), label = sec ? say('Settings: {0}', say(sec.title)) : '';
    return (i ? [h('span', { cls: 'saa-health-sep', 'aria-hidden': 'true' }, '·')] : []).concat(
      h('button', { cls: 'saa-health-part', type: 'button', title: label, onclick: () => openSettings(p.section) }, p.text));
  }));
  show(healthBox, parts.length > 0);
}

/* ---------- events: a notification in the window for each, once (the installed program's tray also tells Windows) ---------- */
/** The events of the state that were not announced in this browser yet: each as a card at the bottom right, with a
    sound when the settings ask for one - not in the installed program's window, whose tray icon already sounds, and
    not in the online view. The first time the window is opened the events there are only noted: nothing old is
    announced. (What was announced is kept in the browser, read again each time: a second window does not repeat it.) */
function announce() {
  if (!state || !Array.isArray(state.events)) return;
  try { const stored = JSON.parse(localStorage.getItem(PREFS_KEY)); if (stored && Array.isArray(stored.events)) prefs.events = stored.events; } catch (e) { /* this window's own list */ }
  const first = !Array.isArray(prefs.events), seen = new Set(first ? [] : prefs.events);
  // (and the problems that are told too: an instrument that cannot be read, the disk nearly full, ...)
  const told = state.events.concat(online && !editor() ? [] : X.problemEvents(state.problems));
  const fresh = X.newEvents(told, seen);
  if (!fresh.length && !first) return;
  for (const e of fresh) seen.add(X.eventKey(e));
  prefs.events = [...seen].slice(-200);
  savePrefs();
  if (first) return;
  tell(fresh.filter(e => X.wanted(e, settings)));
}
const cards = [];                  // the events shown, the newest first (four at most); made again in another language
function renderEvents() {
  if (!eventsBox) return;
  const close = e => { const at = cards.indexOf(e); if (at >= 0) cards.splice(at, 1); renderEvents(); };
  eventsBox.replaceChildren(...cards.map(e => {
    const kind = String(e.kind || ''), at = X.stampMs(e.at);
    return h('div', { cls: 'saa-event', 'data-kind': kind, role: 'status', translate: 'no' },
      h('div', { cls: 'saa-event-head' }, icon(kind === 'completed' ? 'check' : 'alert'), h('b', null, X.eventTitle(e)), h('span', null, fin(at) ? X.clockText(at, Date.now()) : ''),
        h('button', { cls: 'saa-event-x', type: 'button', title: say('Close this message'), 'aria-label': say('Close this message'), onclick: () => close(e) }, icon('close'))),
      e.name ? h('div', { cls: 'saa-event-name' }, String(e.name)) : null,
      X.eventText(e, inChinese()) ? h('p', null, X.eventText(e, inChinese())) : null,
      e.runId && e.instrument ? h('div', { cls: 'saa-event-foot' }, dataButton(say('Open'), () => { close(e); openRecorded(e.instrument, e.runId, { name: e.name }); }, 'sm')) : null);
  }));
}
/** A short two-note chime (no sound file: the browser makes it). Silent where the browser does not allow sound. */
function beep(volume) {
  // (at the volume of the settings: Notifications, Volume of the sound)
  const v = fin(volume) ? volume : settings && settings.notify ? settings.notify.volume : 80, level = Math.max(0, Math.min(100, v)) / 100;
  if (!level) return;
  try {
    const Ctx = window.AudioContext || window.webkitAudioContext;
    if (!Ctx) return;
    const ctx = new Ctx(), t0 = ctx.currentTime;
    [[880, 0], [1175, 0.18]].forEach(([f, d]) => {
      const o = ctx.createOscillator(), g = ctx.createGain();
      o.type = 'sine'; o.frequency.value = f;
      g.gain.setValueAtTime(0.0001, t0 + d); g.gain.exponentialRampToValueAtTime(Math.max(0.0002, 0.25 * level), t0 + d + 0.02); g.gain.exponentialRampToValueAtTime(0.0001, t0 + d + 0.32);
      o.connect(g); g.connect(ctx.destination); o.start(t0 + d); o.stop(t0 + d + 0.35);
    });
    setTimeout(() => { try { ctx.close(); } catch (err) { /* gone */ } }, 1200);
  } catch (e) { /* no sound here */ }
}

/* ---------- the list of notifications under the bell (P 9) ---------- */
/* Every event the window tells of is kept here (the newest 100, in this browser: a second window sees the same list),
   also those that did not pop up (quiet hours, a kind that is only listed). The bell at the top shows how many are
   unread; its panel lists them, and a click on one opens its experiment or instrument. The same event within 10
   minutes is not told again (X.notifyPlan). */
const INBOX_KEY = 'saa.inbox.v1';
let inboxMemory = { items: [], told: {} };
function inboxData() {
  try {
    const got = JSON.parse(localStorage.getItem(INBOX_KEY));
    if (got && Array.isArray(got.items)) inboxMemory = { items: got.items.filter(i => i && typeof i === 'object'), told: got.told && typeof got.told === 'object' ? got.told : {} };
  } catch (e) { /* this window's own list */ }
  return inboxMemory;
}
function saveInbox(data) {
  const now = Date.now();
  for (const k of Object.keys(data.told)) if (!(now - data.told[k] < X.NOTIFY_REPEAT_MS)) delete data.told[k];
  inboxMemory = data;
  try { localStorage.setItem(INBOX_KEY, JSON.stringify(data)); } catch (e) { /* kept for this window */ }
  renderBell();
}
const inbox = () => inboxData().items;
function clearInbox() {
  const data = inboxData();
  data.items = [];
  saveInbox(data);
  renderInbox();
  settingsChanged();
  toast(say('The list of notifications is empty now.'));
}
/** An event (of /api/state, or the shell's own: a new version) as the settings say: kept in the list, a card, a sound. */
function tell(list) {
  if (!list.length) return;
  const data = inboxData(), now = Date.now(), shown = [];
  let sound = false;
  for (const e of list) {
    const plan = X.notifyPlan(e, settings, now, data.told);
    if (!plan.keep) continue;
    data.items = X.inboxWith(data.items, e, now);
    data.told[X.noticeKey(e)] = now;
    if (plan.card) shown.push(e);
    if (plan.sound) sound = true;
  }
  saveInbox(data);
  renderInbox();
  if (shown.length) {
    cards.unshift(...shown.reverse());
    cards.splice(4);
    renderEvents();
  }
  // (in the installed program the tray's icon sounds, also when this window is closed; never online)
  if (sound && !online && edition() !== 'installed') beep();
}
let bell = null, bellCount = null, inboxPanel = null;
function buildBell() {
  bell = h('button', { cls: 'saa-bell', type: 'button', title: en('Notifications'), 'aria-label': en('Notifications'), 'aria-haspopup': 'dialog', 'aria-expanded': 'false', onclick: () => toggleInbox() },
    icon('bell'), bellCount = h('span', { cls: 'saa-bell-n', translate: 'no', hidden: true }));
  return bell;
}
function renderBell() {
  if (!bell) return;
  const n = inbox().filter(i => !i.read).length;
  setText(bellCount, n > 99 ? '99+' : String(n));
  show(bellCount, n > 0);
  setAttr(bell, 'data-unread', n ? '1' : '0');
  setAttr(bell, 'title', n ? say('Notifications: {0} unread', n) : say('Notifications'));
}
function toggleInbox(force) {
  const open = force != null ? force : !(inboxPanel && inboxPanel.isConnected);
  if (!open) { closeInbox(); return; }
  closeMenu();
  inboxPanel = h('div', { cls: 'saa-inbox', role: 'dialog', 'aria-label': say('Notifications'), 'data-saa': true });
  document.body.appendChild(inboxPanel);
  renderInbox(true);
  const r = bell.getBoundingClientRect(), w = inboxPanel.offsetWidth;
  inboxPanel.style.left = Math.max(8, Math.min(window.innerWidth - w - 8, r.right - w)) + 'px';
  inboxPanel.style.top = (r.bottom + 6) + 'px';
  setAttr(bell, 'aria-expanded', 'true');
  const first = inboxPanel.querySelector('.saa-inbox-item, button');
  if (first) first.focus();
  const away = ev => { if (inboxPanel && !inboxPanel.contains(ev.target) && !bell.contains(ev.target)) closeInbox(); };
  const key = ev => { if (ev.key === 'Escape') { ev.stopPropagation(); closeInbox(); bell.focus(); } };
  document.addEventListener('pointerdown', away, true);
  document.addEventListener('keydown', key, true);
  inboxPanel.closeIt = () => { document.removeEventListener('pointerdown', away, true); document.removeEventListener('keydown', key, true); };
  // opened: the unread ones are read now (they keep their mark while the panel is open)
  const data = inboxData();
  if (data.items.some(i => !i.read)) { inboxPanel.fresh = new Set(data.items.filter(i => !i.read).map(i => i.key + '|' + i.at)); for (const i of data.items) i.read = true; saveInbox(data); }
}
function closeInbox() {
  if (inboxPanel) { if (inboxPanel.closeIt) inboxPanel.closeIt(); inboxPanel.remove(); }
  inboxPanel = null;
  if (bell) setAttr(bell, 'aria-expanded', 'false');
}
const GROUP_ICONS = { started: 'play', completed: 'check', error: 'alert', disconnected: 'alert', diskLow: 'alert', updateAvailable: 'update' };
function renderInbox() {
  renderBell();
  if (!inboxPanel || !inboxPanel.isConnected) return;
  const items = inbox(), fresh = inboxPanel.fresh || new Set(), zh = inChinese();
  const head = h('div', { cls: 'saa-inbox-head' }, h('h2', null, en('Notifications')), h('span', { cls: 'spacer' }),
    items.length ? button(en('Clear the list'), () => clearInbox(), 'sm ghost') : null,
    h('button', { cls: 'btn sm ghost icon', type: 'button', title: en('Notification settings'), 'aria-label': en('Notification settings'), onclick: () => { closeInbox(); openSettings('notifications'); } }, icon('settings')));
  const list = items.length ? h('div', { cls: 'saa-inbox-list', role: 'list' }, items.map(i => {
    const e = { kind: i.kind, instrument: i.instrument, name: i.name, message: i.message, messageZh: i.messageZh };
    const target = inboxTarget(i);
    const row = h(target ? 'button' : 'div', { cls: 'saa-inbox-item' + (fresh.has(i.key + '|' + i.at) ? ' new' : ''), type: target ? 'button' : null, role: 'listitem', 'data-group': i.group, translate: 'no',
      onclick: target ? () => { closeInbox(); target(); } : null },
      icon(GROUP_ICONS[i.group] || 'info'),
      h('span', { cls: 'saa-inbox-text' }, h('b', null, X.eventTitle(e)), i.name ? h('span', null, i.name) : null, X.eventText(e, zh) ? h('em', null, X.eventText(e, zh)) : null),
      h('span', { cls: 'saa-inbox-time' }, X.clockText(i.at, Date.now())));
    return row;
  })) : emptyState(say('No notifications yet. When an experiment starts, ends or goes wrong it is noted here.'), [[en('Notification settings'), () => { closeInbox(); openSettings('notifications'); }]]);
  inboxPanel.replaceChildren(head, list);
}
/** Where a notification leads: its experiment, its instrument, the data folder's settings, About (null: nowhere). */
function inboxTarget(i) {
  if (i.runId && i.instrument && feed) return () => openRecorded(i.instrument, i.runId, { name: i.name });
  if (i.instrument && readerOf(i.instrument)) return () => openReader(i.instrument);
  if (i.group === 'diskLow') return () => openSettings('data');
  if (i.group === 'updateAvailable') return () => go('about');
  return null;
}
/** A new version the window found by itself (not one the user asked for: that is shown where it was asked). */
function tellUpdate(u) {
  if (!u || u.manual || !u.available || u.state || !u.version) return;
  const id = 'update-' + u.version;
  if (inbox().some(i => i.id === id)) return;
  tell([{ id, kind: 'update', at: X.localStamp(Date.now()), message: 'New version v' + u.version + ' is available',
    messageZh: X.chineseOf('New version v{0} is available').replace('{0}', u.version) }]);
}

/* ---------- the language of the program's own parts (the tray's menu, its dialogs) follows the page ---------- */
let toldLanguage = '';
function tellLanguage() {
  if (online || mode !== 'shell') return;
  const lang = inChinese() ? 'zh' : 'en';
  if (lang !== toldLanguage) { toldLanguage = lang; tellHost({ cmd: 'language', lang }); }
  if (settings && ps.has.has('general.language') && wantOf('general.language') !== lang) putSetting('general.language', lang, true);
}

/* ---------- files handed over by a second start of the program (--open): "openQueue" of the state ---------- */
const queued = new Set();
function openQueued() {
  if (online || !state || !Array.isArray(state.openQueue)) return;
  for (const item of state.openQueue) {
    if (!item || !item.id || queued.has(item.id)) continue;
    queued.add(item.id);
    api('/api/pk-file?id=' + enc(item.id), { seconds: 60 }).then(answer => openPk(Object.assign({ name: item.name, path: item.path }, answer)))
      .catch(e => { if (e.status !== 404) failNote(say('{0} could not be opened: {1}', item.name || item.path || '', e.message), e); });
  }
}

/* ---------- an instrument in the side bar ---------- */
function makeRow(key) {
  const r = { key };
  r.el = h('div', { cls: 'saa-reader' },
    h('button', { cls: 'saa-reader-main', type: 'button', title: en('Show the curves of this instrument'), onclick: () => openReader(key) },
      r.badge = h('span', { cls: 'saa-badge', translate: 'no' }),
      h('span', { cls: 'saa-reader-text', translate: 'no' }, r.name = h('b'), r.sub = h('span')),
      r.bar = h('span', { cls: 'saa-bar' }, r.fill = h('i'))));
  return r;
}
function updateRow(r, inst) {
  const run = inst.run, measuring = inst.state === 'measuring', timing = run ? X.runTiming(run, measuring, shownNow()) : null;
  setAttr(r.el, 'data-s', inst.state);
  setAttr(r.el, 'data-early', X.endedEarly(inst) ? '1' : '0');
  setText(r.badge, badge(inst.key));
  setText(r.name, title(inst));
  // the same figure as the tile, in little room: the cycle the run is in while measuring, else what was completed
  const cycles = !run ? '' : measuring ? X.cycleText(Math.max(run.cyclesStarted || 0, run.cyclesComplete || 0, 1), run.plannedCycles)
    : X.cyclesText(run.cyclesComplete, run.plannedCycles);
  setText(r.sub, [X.stateText(inst), cycles].filter(Boolean).join(' · '));
  show(r.bar, !!(timing && fin(timing.fraction) && measuring));
  if (timing && fin(timing.fraction)) r.fill.style.width = (timing.fraction * 100).toFixed(1) + '%';
}

/* ---------- an instrument in the overview ---------- */
function makeTile(key) {
  const t = { key, inst: null, channel: 0, sig: '', plateSig: '', seen: null, fresh: 0, freshAt: 0, at: null, dragging: null };
  const stat = (label, cls) => { const name = h('span', null, label), value = h('b', { translate: 'no' }), note = h('em', { translate: 'no' }); const el = h('div', { cls: 'saa-stat' + (cls ? ' ' + cls : '') }, name, value, note); return { el, name, value, note }; };
  t.auto = h('input', { type: 'checkbox', onchange: () => { prefs.auto[key] = t.auto.checked; savePrefs(); kick(); } });
  t.liveButton = dataButton('', () => { feed.load(key, t.inst.run.id); kick(); }, 'sm');
  t.wells = stat(en('Wells positive'), 'pos'); t.samples = stat(en('Groups positive'), 'pos'); t.first = stat(en('Earliest rise'));
  t.canvas = h('canvas');
  t.plate = h('canvas');
  t.el = h('article', { cls: 'saa-tile' },
    h('header', { cls: 'saa-tile-head' },
      t.badge = h('span', { cls: 'saa-badge', translate: 'no' }),
      h('div', { cls: 'saa-tile-name', translate: 'no' }, t.name = h('b'), t.sub = h('span')),
      h('div', { cls: 'saa-tile-side', translate: 'no' }, t.state = h('span', { cls: 'saa-state' }), t.temp = h('span', { cls: 'saa-temp' }))),
    t.run = h('div', { cls: 'saa-run', translate: 'no' },
      h('div', { cls: 'saa-proto' }, t.protocol = h('b'), t.filters = h('span'), t.channels = h('div', { cls: 'saa-channels seg sm', hidden: true })),
      t.progress = h('div', { cls: 'saa-progress' }, t.cycles = h('b'), t.cycleNote = h('span'), h('span', { cls: 'spacer' }), t.percent = h('span'),
        t.backLive = h('button', { cls: 'btn sm saa-back', type: 'button', hidden: true, onclick: () => t.toLive() })),
      t.bar = h('div', { cls: 'saa-bar' }, t.fill = h('i'), t.knob = h('span', { cls: 'saa-knob', tabindex: '0', role: 'slider', hidden: true })),
      t.eta = h('div', { cls: 'saa-eta', hidden: true }),
      t.times = h('div', { cls: 'saa-times' }),
      t.reading = h('div', { cls: 'saa-times saa-reading', hidden: true }),
      t.op = h('div', { cls: 'saa-op', hidden: true }, icon('person'), t.opName = h('span')),
      (t.protocolBox = protocolBox('saa-pd-tile')).el),
    t.message = h('div', { cls: 'saa-warn', translate: 'no' }),
    t.off = h('div', { cls: 'saa-idle saa-off', hidden: true }, h('p', { translate: 'no' }, t.offText = h('span')), t.offButton = dataButton('', () => openSettings('instruments'), 'sm')),
    t.idle = h('div', { cls: 'saa-idle' },
      t.idleText = h('p', { translate: 'no' }),
      // (what the next experiment will be called: here while the instrument is idle, above the foot under a run that has ended)
      t.plan = h('div', { cls: 'saa-plan', hidden: true },
        t.next = h('div', { cls: 'saa-next', hidden: true }, t.nextText = h('span', { translate: 'no' }), button(en('Change'), () => openSettings('next'), 'sm ghost')),
        t.planLink = h('button', { cls: 'saa-plan-link', type: 'button', hidden: true, onclick: () => openSettings('next') }, en('Plan the next experiment…'))),
      t.last = h('div', { cls: 'saa-last' })),
    t.chartBox = h('div', { cls: 'saa-chart' },
      h('button', { cls: 'saa-chart-hit', type: 'button', title: en('Open the curves of this run in Analysis'), 'aria-label': en('Open in Analysis'), onclick: () => openReader(key) }, t.canvas),
      t.empty = h('div', { cls: 'saa-chart-empty' }, t.emptyText = h('span', { translate: 'no' }))),
    t.stats = h('div', { cls: 'saa-stats' }, t.wells.el, t.samples.el, t.first.el),
    t.detail = h('div', { cls: 'saa-detail' },
      h('div', { cls: 'saa-plate' }, t.plate, h('div', { cls: 'saa-legend' }, h('span', { cls: 'p' }, en('Positive')), h('span', { cls: 'n' }, en('No rise')), h('span', { cls: 'e' }, en('No data')))),
      t.groups = h('div', { cls: 'saa-samples', translate: 'no' })),
    t.live = h('div', { cls: 'hint saa-live' }, t.liveText = h('span', { translate: 'no' })),
    t.foot = h('footer', { cls: 'saa-tile-foot' },
      t.open = button(en('View analysis'), () => openReader(key), 'primary'),
      h('span', { cls: 'spacer' }),
      t.autoBox = h('label', { cls: 'chk', title: en('When this is off, new data of this instrument does not go into the analysis page by itself') }, t.auto, en('Load curves automatically'))));
  setAttr(t.op, 'title', en('Operator'));
  if (window.ResizeObserver) new ResizeObserver(() => { t.sig = t.plateSig = ''; drawTile(t); drawPlate(t); }).observe(t.el);
  wireLookBack(t);
  return t;
}
/** Looking back in the run of a tile: press or drag along its progress bar, or the keys on its dot (left / right a
    reading, Page Up / Down ten, Home the first, End or Esc live). The tile then shows the run as it was then; at the
    right end it is live again. It only looks: no setting changes. A tile that looks back says so (its frame, "Looking
    back: …") and has the way back in sight: "Back to live", Esc anywhere in the tile; it is live again by itself when
    the overview is left (go) and after ten minutes in which nothing was done (updateTile), so that a stray click
    does not leave a monitor showing an earlier moment as if it were now. */
const LOOK_BACK_IDLE_MS = 10 * 60 * 1000;
function wireLookBack(t) {
  const planned = () => (t.inst && t.inst.run ? t.inst.run.plannedCycles : 0);
  const set = at => { t.lookedAt = Date.now(); if (at === t.at) return; t.at = at; if (t.inst) updateTile(t, t.inst); };
  t.toLive = () => set(null);
  t.el.addEventListener('keydown', e => { if (e.key === 'Escape' && t.at != null) { e.preventDefault(); e.stopPropagation(); set(null); } });
  const place = e => { const r = t.bar.getBoundingClientRect(); return r.width ? Math.min(1, Math.max(0, (e.clientX - r.left) / r.width)) : 1; };
  t.bar.addEventListener('pointerdown', e => {
    if (e.button !== 0 || !t.ds || !t.ds.t || t.ds.t.length < 2) return;
    e.preventDefault();
    t.dragging = e.pointerId;
    try { t.bar.setPointerCapture(e.pointerId); } catch (err) { /* ignore */ }
    set(X.lookBackAt(t.ds, place(e), planned()));
    // (the keys of the dot, Esc among them, act from here on)
    try { t.knob.focus({ preventScroll: true }); } catch (err) { /* ignore */ }
  });
  t.bar.addEventListener('pointermove', e => { if (t.dragging === e.pointerId && t.ds) set(X.lookBackAt(t.ds, place(e), planned())); });
  const end = e => { if (t.dragging === e.pointerId) t.dragging = null; };
  t.bar.addEventListener('pointerup', end);
  t.bar.addEventListener('pointercancel', end);
  t.knob.addEventListener('keydown', e => {
    if (!t.ds || !t.ds.t || t.ds.t.length < 2) return;
    const step = { ArrowLeft: -1, ArrowDown: -1, ArrowRight: 1, ArrowUp: 1, PageDown: -10, PageUp: 10 }[e.key];
    if (step != null) set(X.lookBackStep(t.ds, t.at, step));
    else if (e.key === 'Home') set(X.lookBackAt(t.ds, 0, planned()));
    else if (e.key === 'End' || (e.key === 'Escape' && t.at != null)) set(null);
    else return;
    e.preventDefault();
    e.stopPropagation();
  });
}
function updateTile(t, inst) {
  const run = inst.run, now = shownNow(), measuring = inst.state === 'measuring', software = X.softwareOf(inst);
  t.inst = inst;
  setAttr(t.el, 'data-s', inst.state);
  setAttr(t.el, 'data-early', X.endedEarly(inst) ? '1' : '0');
  setText(t.badge, badge(inst.key));
  setText(t.name, title(inst));
  setText(t.sub, subtitle(inst));
  const version = inst.version ? say('{0} software version {1}', software, inst.version) : '';
  if (t.sub.title !== version) t.sub.title = version;
  // (the program does not answer: how the instrument stands now is not known - not "Measuring" as if it were seen)
  setText(t.state, offline && lostAt ? say('Not known since {0}', X.clockText(lostAt, Date.now())) : X.stateText(inst));
  setText(t.temp, X.temperatureText(inst));

  // the curves of the run and what the analysis says about them
  const count = run ? channelsOf(run.id) : 0;
  if (t.channel >= count) t.channel = 0;
  const ds = run ? datasetOf(run.id, t.channel) : null, parts = X.tileParts(inst, !!ds);
  const liveNow = X.tileLive(run && feed ? feed.describe(run.id) : { text: '', button: '' }, !!ds, !!feed);
  if (!ds || !t.ds || ds.id !== t.ds.id) t.at = null;            // another run or channel: live again
  else if (t.at != null && Date.now() - Math.max(t.lookedAt || 0, ui.lastInput) > LOOK_BACK_IDLE_MS) t.at = null;      // nothing done for ten minutes
  t.ds = ds;

  show(t.run, parts.run);
  let stale = '';
  if (run) {
    const timing = X.runTiming(run, measuring, now), progress = X.progressParts(inst);
    setText(t.protocol, X.runName(run.protocol));
    setText(t.filters, [run.excitation && run.emission ? run.excitation + ' / ' + run.emission : run.excitation || '', run.gain != null ? say('Gain {0}', run.gain) : ''].filter(Boolean).join(' · '));
    setText(t.cycles, progress.main);
    setText(t.cycleNote, progress.note);
    const looking = t.at != null && !!ds;
    setText(t.percent, looking ? say('Looking back: {0}', X.timeText(t.at, app ? app.S.view.timeUnit : 'h')) : fin(timing.fraction) ? Math.floor(timing.fraction * 100) + '%' : '');
    t.percent.classList.toggle('look', looking);
    setText(t.backLive, say('Back to live'));          // (under translate="no", as the rest of the run: made in the page's language)
    show(t.backLive, looking);
    t.fill.style.width = fin(timing.fraction) ? (timing.fraction * 100).toFixed(1) + '%' : '0';
    // the dot: the moment the tile shows (the newest reading while live); only with the run's curves on the page
    const canLook = !!(ds && ds.t && ds.t.length > 1);
    show(t.knob, canLook);
    setAttr(t.bar, 'title', canLook ? say('Look back in this run: drag the dot; at the right end it is live again') : '');
    setAttr(t.knob, 'aria-label', say('Look back in this run'));
    t.bar.classList.toggle('look', canLook);
    if (canLook) t.knob.style.left = (X.lookBackPlace(ds, t.at, run.plannedCycles) * 100).toFixed(2) + '%';
    if (looking) setAttr(t.knob, 'aria-valuetext', X.timeText(t.at, app ? app.S.view.timeUnit : 'h')); else t.knob.removeAttribute('aria-valuetext');
    setAttr(t.el, 'data-look', looking ? '1' : '0');
    const times = X.timeParts(inst, now);
    setText(t.times, times.since);
    setText(t.eta, times.eta);
    show(t.eta, !!times.eta);
    // (while the program does not answer: only when the newest reading came - how long ago and the next one would be
    // told from its last answer, times that have gone by)
    const lastData = X.stampMs(run.updatedAt), reading = offline && times.reading && fin(lastData) ? say('Last reading {0}', X.clockText(lastData, Date.now())) : times.reading;
    setText(t.reading, reading);
    show(t.reading, !!reading);
    const tip = fin(lastData) ? say('Latest data: {0}', X.clockText(lastData, now)) : '';
    if (t.progress.title !== tip) t.progress.title = tip;
    // a run that should be going but has brought nothing for two cycles: say so (not while the program does not
    // answer: then it is this window that hears nothing, not the instrument that brings nothing)
    const quiet = measuring && !offline ? X.quietSeconds(run, now) : 0;
    if (quiet) stale = say('No new data for {0}: please check the instrument and the {1} software.', X.spanText(quiet), software);
    show(t.channels, count > 1);
    if (count > 1 && t.channels.childElementCount !== count)
      t.channels.replaceChildren(...Array.from({ length: count }, (_, i) => h('button', { type: 'button', onclick: () => { t.channel = i; t.sig = t.plateSig = ''; render(); } }, say('Channel {0}', i + 1))));
    [...t.channels.children].forEach((b, i) => b.classList.toggle('on', i === t.channel));
    const operator = run.operator ? String(run.operator) : '';
    setText(t.opName, operator);
    show(t.op, !!operator);
    // how the run was set up: once the program has said something about it (an older program says nothing)
    show(t.protocolBox.el, protocols.has(run.id));
    if (protocols.has(run.id)) renderProtocol(t.protocolBox, protocols.get(run.id));
  } else setAttr(t.el, 'data-look', '0');          // (no run: nothing to look back in, and no frame that says so)
  // what the instrument's problems, its run's end and its software say: a line each (the style sheet keeps the breaks)
  const message = [inst.state === 'finished' ? X.interruptionLine(run) : '', X.missingLine(run, inChinese()), inst.state === 'off' ? '' : tr(inst.message), stale, ...X.instrumentProblems(state, inst.key, inChinese())].filter(Boolean).join(LF);
  setText(t.message, message);
  show(t.message, !!message);

  let sum = null;
  if (ds && app.ensureAnalysis) {
    try { sum = X.runSummary(ds, app.ensureAnalysis(ds), (app.setOf ? app.setOf(ds) : app.S.set).grpPosPct, spec => (app.resolveColor ? app.resolveColor(spec, dark()) : null), t.at); }
    catch (e) { sum = null; }
  }
  if (sum && t.at == null) {
    // wells that turned positive with the newest cycle (not those a changed threshold made positive)
    const mark = ds.id + '|' + app.S.setVer;
    if (t.seen && t.seen.mark === mark && ds.t.length > t.seen.cycles) { t.fresh = X.newlyPositive(t.seen.ids, sum.positiveIds).length; t.freshAt = ds.t.length; }
    else if (!t.seen || t.seen.mark !== mark) t.fresh = 0;
    t.seen = { mark, cycles: ds.t.length, ids: sum.positiveIds };
  }
  const unit = app ? app.S.view.timeUnit : 'h';
  setText(t.wells.value, sum ? sum.positive + ' / ' + sum.wells : '—');
  setText(t.wells.note, sum && t.at == null && t.fresh && t.freshAt === ds.t.length && measuring ? say('+{0} this cycle', t.fresh) : '');
  t.wells.el.classList.toggle('some', !!(sum && sum.positive));
  setText(t.samples.value, sum && sum.groups.length ? sum.groupsPositive + ' / ' + sum.groups.length : '—');
  setText(t.samples.note, sum && !sum.groups.length ? say('No groups yet') : '');
  t.samples.el.classList.toggle('some', !!(sum && sum.groupsPositive));
  setText(t.first.value, sum ? X.timeText(sum.firstTime, unit) : '—');
  setText(t.first.note, sum && !sum.positive ? say('No rise yet') : '');
  renderGroups(t, sum, unit);

  const off = inst.state === 'off';
  show(t.off, off);
  if (off) {
    setText(t.offText, say('Not recorded: new experiments of this instrument are not recorded. It can be turned on under Settings, Instruments.'));
    setText(t.offButton, say('Turn recording on…'));
  }
  show(t.idle, parts.idle);
  if (parts.idle) {
    setText(t.idleText, say('Idle. Start a run in the {0} software: its curves appear here by themselves.', software));
    const last = (recent || []).find(r => r.key === inst.key), sig = last ? last.id : '';
    if (t.lastSig !== sig) {
      t.lastSig = sig;
      t.last.replaceChildren(...(last ? [h('span', null, en('Last run')), runRow(last)] : []));
    }
    show(t.last, !!last);
  }
  // the name and plate layout the next run of this instrument gets (Settings, Next experiment), with the way to change
  // them: while it is idle, and under a run that has ended - between two runs is when the next one is prepared. Nothing
  // planned: a quiet way to plan one. (Not online: nothing is set there.)
  const plans = !!settings && !online && (inst.state === 'idle' || inst.state === 'finished');
  show(t.plan, plans);
  if (plans) {
    if (parts.idle) { if (t.plan.parentNode !== t.idle) t.idle.insertBefore(t.plan, t.last); }
    else if (t.plan.parentNode !== t.el) t.el.insertBefore(t.plan, t.foot);
    const next = X.nextText(settings.nextExperiment[inst.key], layoutList);
    setText(t.nextText, next ? say('Next experiment: {0}', next) : '');
    show(t.next, !!next);
    show(t.planLink, !next);
  }
  show(t.chartBox, parts.chart);
  t.chartBox.classList.toggle('none', !ds);
  show(t.empty, !ds);
  setText(t.emptyText, liveNow.empty);
  // the button of the curves (Reload / Load the latest curves) sits where its text is: in the empty chart, or under the numbers
  const home = ds ? t.live : t.empty;
  if (t.liveButton.parentNode !== home) home.appendChild(t.liveButton);
  setText(t.liveButton, liveNow.button);
  show(t.liveButton, !!liveNow.button);
  setText(t.liveText, liveNow.note);
  show(t.live, !!ds && !!(liveNow.note || liveNow.button));
  show(t.stats, parts.numbers);
  show(t.detail, parts.numbers);
  show(t.open, parts.open);
  show(t.autoBox, !!feed && parts.auto);
  t.auto.checked = autoOn(inst.key);
  drawTile(t);
  drawPlate(t);
}
/** The groups (replicate wells of a sample) of a run that have turned positive, the one that turned last on top. */
function renderGroups(t, sum, unit) {
  const list = sum ? sum.groups : [], sig = unit + '|' + (sum ? sum.wells : '') + '|' + list.map(g => [g.id, g.name, g.color, g.positive, g.wells, g.call, g.time].join()).join('|');
  if (t.groupSig === sig) return;
  t.groupSig = sig;
  if (!list.length) {
    t.groups.replaceChildren(h('p', { cls: 'hint' }, sum ? say('Select replicate wells in “Analysis” and group them (or click “Group by name”): the groups that turned positive are then shown here.') : ''));
    return;
  }
  const MAX = 5, positive = list.filter(g => g.call).sort((a, b) => (fin(b.time) ? b.time : -1) - (fin(a.time) ? a.time : -1));
  const row = g => h('div', { cls: 'saa-sample', title: say('{0}: {1} / {2} wells positive', g.name, g.positive, g.wells) },
    h('i', { style: g.color ? 'background:' + g.color : null }), h('span', null, g.name || say('Unnamed')), h('b', null, g.positive + '/' + g.wells), h('em', null, X.timeText(g.time, unit).replace(/ [a-z]+$/, '')));
  t.groups.replaceChildren(...[
    h('div', { cls: 'saa-samples-head' }, positive.length ? [h('span', null, say('Latest positive groups')), h('span', null, say('Positive at ({0})', unit === 'min' ? 'min' : 'h'))] : say('No group has turned positive yet')),
    ...positive.slice(0, MAX).map(row),
    positive.length > MAX ? h('div', { cls: 'hint' }, say('{0} more: see all of them in Analysis', positive.length - MAX)) : null].filter(Boolean));
}

/* ---------- the small chart and the small plate of a tile ---------- */
const dark = () => (app && app.isDark ? app.isDark() : !!(window.matchMedia && matchMedia('(prefers-color-scheme: dark)').matches));
const cssColor = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
function canvasFor(c, w, hgt) {
  const ratio = window.devicePixelRatio || 1, g = c.getContext('2d');
  c.width = Math.round(w * ratio); c.height = Math.round(hgt * ratio);
  g.setTransform(ratio, 0, 0, ratio, 0, 0);
  g.clearRect(0, 0, w, hgt);
  return g;
}
function drawTile(t) {
  const ds = t.ds, box = t.chartBox, w = box.clientWidth, hgt = box.clientHeight;
  if (!ds || !w || !hgt) { if (!ds) t.sig = ''; return; }
  const unit = app.S.view.timeUnit === 'min' ? 'min' : 'h';
  const sig = [ds.id, ds.ver, app.S.setVer, ds.t.length, w, hgt, window.devicePixelRatio, dark(), unit, t.at].join('|');
  if (sig === t.sig) return;
  t.sig = sig;
  const m = X.miniCurves(ds, ds.res, Math.max(60, Math.floor(w / 2)), null, t.at);
  const g = canvasFor(t.canvas, w, hgt);
  const pad = { l: 40, r: 10, t: 10, b: 22 }, pw = w - pad.l - pad.r, ph = hgt - pad.t - pad.b;
  const lo = Math.min(0, m.yMin), span = (m.yMax - lo) * 1.06, ySteps = X.axisSteps(span, 4), top = Math.max(span, ySteps[ySteps.length - 1] || 1);
  const tf = unit === 'min' ? 60 : 1, tMax = m.tMax > 0 ? m.tMax : 1, xSteps = X.axisSteps(tMax * tf, 4);
  const sx = v => pad.l + (v / tMax) * pw, sy = v => pad.t + ph - ((v - lo) / top) * ph;
  g.font = '10.5px ' + (cssColor('--font-mono') || 'monospace');
  g.lineWidth = 1;
  g.strokeStyle = cssColor('--grid'); g.fillStyle = cssColor('--muted');
  g.textAlign = 'right'; g.textBaseline = 'middle';
  for (const v of ySteps) {
    const y = Math.round(sy(lo + v)) + 0.5;
    g.beginPath(); g.moveTo(pad.l, y); g.lineTo(w - pad.r, y); g.stroke();
    g.fillText(X.shortNumber(lo + v), pad.l - 6, y);
  }
  g.textAlign = 'center'; g.textBaseline = 'top';
  for (const v of xSteps) if (sx(v / tf) < w - pad.r - 18) g.fillText(String(v), sx(v / tf), pad.t + ph + 6);
  g.textAlign = 'right';
  g.fillText(unit, w - pad.r, pad.t + ph + 6);
  const neutral = cssColor('--muted'), positive = cssColor('--pos');
  g.lineJoin = 'round';
  for (const curve of m.curves) {
    g.beginPath();
    let pen = false;
    curve.y.forEach((v, i) => {
      if (!fin(v)) { pen = false; return; }
      if (pen) g.lineTo(sx(m.t[i]), sy(v)); else g.moveTo(sx(m.t[i]), sy(v));
      pen = true;
    });
    g.strokeStyle = curve.positive ? positive : neutral;
    g.globalAlpha = curve.positive ? 0.85 : 0.45;
    g.lineWidth = curve.positive ? 1.2 : 1;
    g.stroke();
  }
  g.globalAlpha = 1;
  if (t.at != null && fin(t.at) && m.tMax > 0) {          // looking back: a line at that moment, what came after it veiled
    const x = Math.round(sx(Math.min(t.at, tMax))) + 0.5;
    g.globalAlpha = 0.6;
    g.fillStyle = cssColor('--surface');
    g.fillRect(x, pad.t, Math.max(0, w - pad.r - x), ph);
    g.globalAlpha = 1;
    g.strokeStyle = cssColor('--ink-2');
    g.lineWidth = 1;
    g.beginPath(); g.moveTo(x, pad.t); g.lineTo(x, pad.t + ph); g.stroke();
  }
}
/** One square per well: red = positive, grey = measured and not positive, outline = nothing measured there. */
function drawPlate(t) {
  const ds = t.ds, c = t.plate, box = c.parentNode;
  if (!ds || !box.clientWidth) { if (!ds) t.plateSig = ''; return; }
  const rowsN = ds.plate.rows, cols = ds.plate.cols, res = ds.res || {};
  const cell = Math.max(4, Math.min(22, Math.floor(Math.min(box.clientWidth, 184) / cols))), gap = cell >= 12 ? 3 : cell >= 8 ? 2 : 1;
  const w = cols * cell, hgt = rowsN * cell;
  const calls = ds.order.map(id => { const well = ds.wells[id], r = res[id]; return !well || !well.y || well.excluded || !r || !r.n ? 0 : r.positive && (t.at == null || (fin(r.ttt) && r.ttt <= t.at + 1e-9)) ? 2 : 1; });
  const sig = [ds.id, cell, window.devicePixelRatio, dark(), calls.join('')].join('|');
  if (sig === t.plateSig) return;
  t.plateSig = sig;
  c.style.width = w + 'px'; c.style.height = hgt + 'px';
  const g = canvasFor(c, w, hgt), colours = [cssColor('--hair-2'), cssColor('--muted'), cssColor('--pos')], radius = cell >= 12 ? 3 : cell >= 8 ? 2 : 1;
  ds.order.forEach((id, i) => {
    const well = ds.wells[id];
    if (!well) return;
    const x = well.c * cell + gap / 2, y = well.r * cell + gap / 2, size = cell - gap;
    g.beginPath();
    if (calls[i]) {
      if (g.roundRect) g.roundRect(x, y, size, size, radius); else g.rect(x, y, size, size);
      g.fillStyle = colours[calls[i]]; g.globalAlpha = calls[i] === 2 ? 1 : 0.5; g.fill();
      // (positive: also a dot in the middle, so that it is not told by its colour alone)
      if (calls[i] === 2 && size >= 7) { g.beginPath(); g.globalAlpha = 1; g.fillStyle = cssColor('--surface'); g.arc(x + size / 2, y + size / 2, Math.max(1, size / 6), 0, Math.PI * 2); g.fill(); }
    } else {
      g.globalAlpha = 1; g.lineWidth = 1; g.strokeStyle = colours[0];
      g.rect(Math.round(x) + 0.5, Math.round(y) + 0.5, Math.max(1, size - 1), Math.max(1, size - 1)); g.stroke();
    }
  });
  g.globalAlpha = 1;
}

/* ---------- recorded runs under the tiles ---------- */
async function loadRecent() {
  recentAt = Date.now();
  try { recent = await api('/api/runs'); } catch (e) { return; }
  if (!Array.isArray(recent)) recent = [];
  for (const r of recent) if (r && r.analysisRev !== undefined) sync.remote(r.id, r.analysisRev);
  render();
  renderRecent();
}
function renderRecent() {
  if (!recent) return;
  const list = recent.slice(0, 6);
  show(recentBox, list.length > 0);
  recentBox.replaceChildren(
    h('div', { cls: 'saa-recent-head' }, h('h2', null, en('Recent runs')), h('span', { cls: 'spacer' }),
      recent.length > list.length ? dataButton(say('All {0} runs', recent.length), () => ((online && !editor()) || mode !== 'shell' ? openHistory() : go('experiments')), 'sm ghost') : null),
    h('div', { cls: 'saa-runs' }, list.map(r => runRow(r))));
}
/** A recorded run with its Open button (online also its .pkd and Excel file). The analysis view comes to the front once
    the run really is on the page (a run with fewer than two cycles cannot be shown: the feed says so and the view stays). */
function runRow(r, close) {
  const open = button(en('Open'), () => {
    if (typeof close === 'function') close();
    openRecorded(r.key, r.id, { label: r.label, protocol: r.protocol, startedAt: r.startedAt });
  }, 'sm');
  open.disabled = !feed;
  return h('div', { cls: 'saa-runrow' },
    h('span', { cls: 'saa-badge', translate: 'no' }, badge(r.key)),
    h('div', { translate: 'no' }, h('b', null, r.protocol ? X.runName(r.protocol) : '—'), h('span', { cls: 'hint' }, [X.reader(r.key).name, (r.startedAt || '').replace('T', ' ').slice(0, 16), X.recordCycles(r, readers())].filter(Boolean).join(' · '))),
    open, downloadButtons(r.id));
}
/** A run the program recorded, through the feed (live while it is measured); its saved analysis follows. */
function openRecorded(key, id, info) {
  if (!feed) { toast(say('This page cannot show curves')); return; }
  feed.load(key, id, info && (info.protocol || info.label) ? info : null, () => go('analysis'));
  kick();
}
async function openHistory() {
  const list = h('div', { cls: 'saa-runs' }, h('p', { translate: 'no' }, say('Loading…')));
  const close = dialog(en('History'), list, shut => [button(en('Close'), shut)]);
  try {
    const runs = await api('/api/runs');
    list.replaceChildren(...runs.map(r => runRow(r, close)));
    if (!runs.length) list.replaceChildren(h('p', { translate: 'no' }, say('No run has been recorded yet')));
  } catch (e) { list.replaceChildren(h('p', { cls: 'saa-err', translate: 'no' }, e.message)); }
}

/* ===================== the experiment in the analysis view: status, operator, its annotation ===================== */
/* Each run of an instrument is an experiment with a .pkd file (and an .xlsx) in the Experiments folder. What the user
   does to it in the analysis - names, groups, notes, settings, the operator - is its annotation, one for every device
   that shows the experiment. It is saved by itself a few seconds after a change (Save, Ctrl+S: at once): POST
   /api/analysis, or, for a .pkd opened from outside the Experiments folder, by the program's window itself ({cmd:
   'saveAnalysisTo'}). When an experiment is opened its saved annotation is put in (GET /api/analysis, or the one handed
   over with the file); without one, the sample names of Omega's plate layout ("omegaLayout"). The rules - when it is
   saved, what comes from the instrument, the status chip - are web/live.js's createSync(); here they are wired to the
   page, the program and the window. Online the annotation can be changed too: signed in, it is saved on the instrument
   PC (the online server forwards that save and nothing else); not signed in, it stays in this browser. Nothing else
   can be changed online. */
const given = new Map();           // dataset id of a run that is being opened -> the analysis that came with its file (or null)
/** Online: whether this device is signed in for changing annotations (online.js publishes it as window.SAAOnline.me). */
const editor = () => !!(online && window.SAAOnline && window.SAAOnline.me && window.SAAOnline.me.editor === true);
/** A .pkd opened from outside the Experiments folder, saved by the program's window into that file. */
const fileOnly = x => !online && !!host() && !!x.path && !X.inFolder(x.path, experimentsFolder());
const sync = X.createSync({
  now: () => Date.now(),
  look: dsId => {
    if (!app || typeof app.getDatasetAnalysis !== 'function' || !dsById(dsId)) return null;
    try { const a = app.getDatasetAnalysis(dsId); return a ? { sig: X.analysisSig(a, '', true), analysis: a } : null; } catch (e) { return null; }
  },
  apply: (dsId, analysis, undo) => app.applyDatasetAnalysis(dsId, analysis, { undo }),
  datasets: runId => (app ? app.S.ds.filter(d => realRunId(d.id) === runId).map(d => d.id) : []),
  online: () => online,
  canSave: () => (online ? editor() : !!app && typeof app.getDatasetAnalysis === 'function'),
  fileOnly,
  canBook: x => x.bookMode === 'program' || !!x.file,
  extra: (x, dsId) => {
    const info = hostInfo();
    return { savedBy: !online && info.user ? info.user + (info.pc ? ' (' + info.pc + ')' : '') : '', operator: operatorOf(x), channel: X.runOfDataset(dsId).channel + 1 };
  },
  save: saveAnnotation,
  savedText: x => (fileOnly(x) ? say('Saved into {0}', x.path.split(/[\\/]/).pop())
    : x.path && !X.inFolder(x.path, experimentsFolder()) ? say('Saved into this program\'s own file of the experiment: {0}', String(x.file || '').split('/').pop()) : ''),
  load: x => api('/api/analysis?runId=' + enc(x.runId), { seconds: 30 }),
  revert: x => api('/api/analysis/revert?runId=' + enc(x.runId), { method: 'POST', seconds: 60 }),
  // the workbook, made by the program ("now": Ctrl+S, "leave": the experiment was left or closed)
  workbook: (x, o) => api('/api/analysis/xlsx?runId=' + enc(x.runId) + '&xlsx=' + (o.how === 'now' ? 'now' : 'leave'), { method: 'POST', seconds: 120, keepalive: o.keepalive }),
  file: (x, file) => { if (file) { x.file = String(file); tellCurrent(); } },
  store: { get: dsId => prefs.sync[dsId] || null, set: (dsId, v) => { if (v) prefs.sync[dsId] = v; else delete prefs.sync[dsId]; savePrefsSoon(); } },
  busy: () => !!busy(),
  toast,
  changed: () => { stripSig = ''; renderStrip(); },
  signIn: () => { if (window.SAAOnline && typeof window.SAAOnline.signIn === 'function') window.SAAOnline.signIn(); },
  signedOut: () => { if (window.SAAOnline && typeof window.SAAOnline.refresh === 'function') window.SAAOnline.refresh(); },
  forget: dsId => dropSteps(app, dsById(dsId)),
  ask: (title, lines, okLabel) => confirmDialog(title, lines, okLabel)
});
/** The page's undo and redo steps of a dataset dropped (someone else's version was put in by itself: Ctrl+Z must not
    bring an older annotation of this device back over it); true when it had some. */
function dropSteps(pk, ds) {
  if (!ds || !Array.isArray(ds.undo) || !Array.isArray(ds.redo) || !(ds.undo.length || ds.redo.length)) return false;
  ds.undo.length = 0;
  ds.redo.length = 0;
  if (pk && typeof pk.inv === 'function') pk.inv('tabs');      // (the page sets its undo buttons with every drawing)
  return true;
}
const expFor = runId => sync.exp(runId, { file: null, path: prefs.paths[runId] || null, info: {} });
/** The run id of a dataset id ("Omega2-20260120-093000-ch2" -> "Omega2-20260120-093000"; a dataset made safe from an
    odd run id has it in prefs.runIds). */
function realRunId(dsId) {
  const base = X.runOfDataset(dsId).runId;
  return prefs.runIds[base] || base;
}
/** The experiment of a dataset (null: an imported table, an example, a run of Omega's own database). */
function expOf(ds) {
  if (!ds || typeof ds.id !== 'string') return null;
  const runId = realRunId(ds.id), known = sync.known(runId);
  if (known) return known;
  if (!X.isRunId(runId) && !readers().some(i => i.run && i.run.id === runId)) return null;
  return expFor(runId);
}
/** A dataset of a run was just made by the feed: its saved annotation goes in, or the names of Omega's plate layout. */
function created(ds, c) {
  const realId = c.run && c.run.id ? String(c.run.id) : c.runId;
  if (realId !== c.runId) { prefs.runIds[c.runId] = realId; savePrefs(); }
  const x = expFor(realId), handed = given.has(c.runId) ? given.get(c.runId) : undefined;
  prefs.seen[ds.id] = Date.now();                     // opened now: not folded away in the data list for a week
  savePrefsSoon();
  sync.opening(x, ds.id);                             // nothing is saved from it before its annotation is in
  restoreInto(ds.id, x, c.run, handed);
}
async function restoreInto(dsId, x, run, handed) {
  let edited = false;
  try {
    if (handed !== undefined) {
      // the annotation in the file: the version a file outside Experiments is saved over, else the first known
      if (handed && typeof handed === 'object' && (fileOnly(x) || !x.saved)) x.saved = handed;
      if (!online) sync.load(x);                      // what the program has: its place in Experiments, its newest version
    } else await sync.load(x);
    const ds = dsById(dsId);
    if (!ds || !app || typeof app.applyDatasetAnalysis !== 'function') return;
    // the user has begun to work on it: what is there stays
    if (ds.undo && ds.undo.some(s => !String(s).startsWith('{"k":"set"'))) { edited = true; return; }
    const analysis = handed !== undefined ? handed : x.saved;
    try {
      if (analysis && typeof analysis === 'object') app.applyDatasetAnalysis(ds.id, analysis, { undo: false });
      else {
        const names = X.namesAnalysis(ds, run && run.omegaLayout);
        if (names) app.applyDatasetAnalysis(ds.id, names, { undo: false });
      }
    } catch (e) { failNote(say('The saved analysis could not be put back: {0}', pageError(e)), e); }
  } finally {
    sync.opened(x, dsId, edited);
    stripSig = '';
    renderStrip();
  }
}
/** A message of the page's own functions in the language in use (a newer format has its own sentence here). */
const pageError = e => (/newer version of Plate Kinetics Live/.test(String(e && e.message)) ? say(X.PROBLEMS.newer) : tr(String((e && e.message) || e)));

/* ---------- how a run was set up: protocolDetails, as the program hands it over ---------- */
/* The program reads the settings of a run from the instrument software's files and gives them ready to show
   (web/live.js protocolView) with the run of /api/run, /api/pk and /api/pk-file (docs/protocol-details-contract.md of the lab's folder;
   a run summary of /api/state or an experiment of /api/experiments that carries it is taken too). They are kept here
   by run id (null: the program knows nothing of it); shown collapsed under "Protocol details" beside the run's other
   information: on its tile (once known) and above its analysis ("No record" when nothing is known). */
const protocols = new Map();       // run id -> protocolDetails (an object, or null)
/** The program said how a run was set up (or that it does not know: null). */
function noteProtocol(runId, details) {
  if (!runId || details === undefined) return;
  const value = details && typeof details === 'object' ? details : null;
  if (protocols.has(runId) && X.stableJson(protocols.get(runId)) === X.stableJson(value)) return;
  protocols.set(runId, value);
  stripSig = '';
}
const protocolAsked = new Set();
/** An experiment in view whose curves were not fetched in this session (put back from the page's own saved session):
    its run is asked for once, for what the program says about its protocol. */
function askProtocol(runId) {
  if (protocols.has(runId) || protocolAsked.has(runId) || !X.isRunId(runId)) return;
  protocolAsked.add(runId);
  api('/api/run?key=' + enc(runId.replace(/-\d{8}-\d{6}$/, '')) + '&id=' + enc(runId), { seconds: 60 })
    .then(run => { noteProtocol(runId, run && typeof run === 'object' && run.protocolDetails !== undefined ? run.protocolDetails : null); renderStrip(); })
    .catch(() => { /* not known here (a file from elsewhere): "No record" */ });
}
/** A collapsed "Protocol details" (a <details> element: it opens on click and stays as the user left it). */
function protocolBox(cls) {
  const box = { sig: null };
  // (made with say(), under translate="no": on a tile it sits among the run's data, which the page's translator leaves alone)
  box.el = h('details', { cls: 'saa-pd ' + cls },
    box.summary = h('summary', { translate: 'no' }),
    box.body = h('div', { cls: 'saa-pd-body', translate: 'no' }));
  return box;
}
/** Fills a "Protocol details" with what the program said: its sections (label, value), for a PCR the temperature
    program one line per stage; "No record" when nothing is known. Every value is put in as text. */
function renderProtocol(box, details) {
  const zh = inChinese(), view = X.protocolView(details, zh), sig = (zh ? 'zh' : 'en') + JSON.stringify(view);
  setText(box.summary, say('Protocol details'));
  setAttr(box.summary, 'title', say('The settings of this experiment, as the instrument software recorded them'));
  if (box.sig === sig) return;
  box.sig = sig;
  if (!view) { box.body.replaceChildren(h('p', { cls: 'saa-pd-none' }, say('No record'))); return; }
  const section = (title, ...kids) => h('section', { cls: 'saa-pd-sec' }, title ? h('h4', null, title) : null, ...kids);
  const parts = view.sections.map(sec => section(sec.title, h('dl', null, ...sec.rows.flatMap(r => [h('dt', null, r.label), h('dd', null, r.value)]))));
  if (view.stages.length) {
    parts.push(section(say('Temperature program'), h('div', { cls: 'saa-pd-steps' }, ...view.stages.map(line => h('p', null, line)),
      view.ramp ? h('p', { cls: 'saa-pd-ramp' }, say('Ramp rate {0} for every step', view.ramp)) : null)));
  }
  box.body.replaceChildren(...parts);
}

let strip = null, stripSig = '', stripProtocol = null;
function buildStrip() {
  const s = strip = {};
  s.el = h('div', { cls: 'saa-exp', 'data-saa': true, hidden: true },
    s.state = h('span', { cls: 'saa-exp-state', translate: 'no' }),
    s.text = h('span', { cls: 'saa-exp-text', translate: 'no' }),
    s.opBox = h('span', { cls: 'saa-exp-op' }, icon('person'), h('span', { cls: 'saa-exp-label' }, en('Operator')),
      s.opShow = dataButton('', () => editOperator(), 'sm ghost'),
      s.opInput = h('input', { type: 'text', maxlength: '100', hidden: true, 'aria-label': en('Operator'),
        onkeydown: e => { if (e.key === 'Enter') { e.preventDefault(); s.opInput.blur(); } if (e.key === 'Escape') { e.preventDefault(); s.opInput.value = s.opInput.dataset.was || ''; s.opInput.blur(); } },
        onblur: () => commitOperator() })),
    h('span', { cls: 'spacer' }),
    // the annotation: the same as the instrument's, being saved, changed only here, or newer on the instrument
    s.sync = h('span', { cls: 'saa-sync', translate: 'no', role: 'status', hidden: true }, s.syncText = h('span')),
    s.saved = h('span', { cls: 'saa-exp-saved', translate: 'no' }),
    s.signin = button(en('Sign in'), () => sync.saveNow(expOf(app.curDS()), app.curDS().id), 'sm'),
    s.restore = button(en('Restore from instrument'), () => restoreExperiment(), 'sm'),
    s.undo = button(en('Undo last save'), () => undoLastSave(), 'sm ghost'),
    s.folder = button(en('Show in folder'), () => { const x = expOf(app.curDS()); if (x && x.file) openFolder(x.file); }, 'sm ghost'),
    s.rename = button(en('Rename…'), () => renameCurrent(), 'sm ghost'),
    s.export = button(en('Export current data'), () => { const x = expOf(app.curDS()); if (x) exportCurrent(x.runId, x.file, app.curDS().name); }, 'sm ghost'),
    s.downloads = h('span', { cls: 'saa-exp-dl', hidden: true }),         // online: the experiment's .pkd and Excel file
    s.save = button(en('Save'), () => saveExperiment(), 'sm primary'));
  setAttr(s.save, 'title', en('Save the names, groups, notes and settings into the experiment file (Ctrl+S)'));
  setAttr(s.export, 'title', en('An Excel file of the data measured so far'));
  setAttr(s.restore, 'title', en('Drop the changes on this device and load the annotation saved in the experiment'));
  setAttr(s.undo, 'title', en('Bring the annotation back to how it was before the last save'));
  setAttr(s.signin, 'title', en('Sign in to save them on the instrument PC'));
  return s.el;
}
/** Who ran the experiment: as typed here, as saved, as the program recorded it, the default of the settings, the user. */
function operatorOf(x) {
  if (x.operator != null) return x.operator;
  if (x.saved && x.saved.operator) return String(x.saved.operator);
  const inst = readers().find(i => i.run && i.run.id === x.runId);
  if (inst && inst.run.operator) return String(inst.run.operator);
  if (x.info && x.info.operator) return String(x.info.operator);
  return (settings && settings.operatorDefault) || (state && state.operator ? String(state.operator) : '') || '';
}
function editOperator() {
  const x = expOf(app.curDS());
  if (!x || online) return;
  const s = strip;
  s.opInput.value = s.opInput.dataset.was = operatorOf(x);
  s.opInput.dataset.run = x.runId;                 // what is typed belongs to this experiment, whatever is shown later
  show(s.opShow, false); show(s.opInput, true);
  s.opInput.focus(); s.opInput.select();
}
function commitOperator() {
  const s = strip;
  if (s.opInput.hidden) return;
  const x = sync.known(s.opInput.dataset.run || '');
  if (x) { const v = s.opInput.value.trim(); if (v !== operatorOf(x)) x.operator = v; }
  show(s.opInput, false); show(s.opShow, true);
  stripSig = ''; renderStrip();
  syncSoon();
}
/** The strip above the analysis of an experiment: how it stands, who ran it, where its annotation stands (the chip:
    the same as the instrument's, being saved, changed only on this device, newer on the instrument), and what can be
    done about it. Online only the annotation can be changed: no operator, no files, no undo of a save. */
function renderStrip() {
  if (!strip || mode !== 'shell') return;
  const ds = app.curDS(), x = view === 'analysis' ? expOf(ds) : null;
  // another experiment in view while its operator was being typed: what was typed goes to the one it was typed for
  if (!strip.opInput.hidden && (!x || strip.opInput.dataset.run !== x.runId)) { commitOperator(); return; }
  if (pageSave) show(pageSave, !x);                      // the page's "Save project" is for imported tables; an experiment is saved into its file
  show(strip.el, !!x);
  if (stripProtocol) {
    show(stripProtocol.el, !!x);
    if (x) { askProtocol(x.runId); renderProtocol(stripProtocol, protocols.get(x.runId)); }
  }
  if (!x) return;
  if (!x.loaded && !x.loading && x.checkedAt === -Infinity && !fileOnly(x)) sync.load(x);
  const inst = readers().find(i => i.run && i.run.id === x.runId), live = !!(inst && inst.state === 'measuring');
  const status = live ? 'measuring' : inst && inst.run && inst.run.status ? inst.run.status : x.info && x.info.status ? x.info.status : '';
  const why = inst && inst.state === 'finished' ? X.interruptionLine(inst.run) : '';
  const st = sync.status(x, ds.id), words = X.syncTexts(st, { online, now: Date.now() });
  // Save: in the program's window always (Ctrl+S makes the workbook too); online for one who is signed in, when a change
  // did not get through or would go over a newer version
  const canSave = online ? editor() && (st.state === 'local' || st.state === 'newer') : typeof app.getDatasetAnalysis === 'function';
  const sig = [x.runId, status, why, operatorOf(x), st.state, st.reason, st.canRestore, st.canUndo, words.chip, words.note, x.file, live, canSave, editor(), !!x.inflight,
    document.documentElement.lang, inst ? X.progressText(inst) : ''].join('\u0001');
  if (sig === stripSig) return;
  stripSig = sig;
  setText(strip.state, status ? X.statusText(status) : '');
  setAttr(strip.state, 'data-status', status || 'none');
  show(strip.state, !!status);
  setText(strip.text, why || (live ? X.progressText(inst) : ''));
  setText(strip.opShow, operatorOf(x) || say('not given'));
  strip.opShow.disabled = online;                         // online the operator stays as it was recorded
  setText(strip.syncText, words.chip);
  setAttr(strip.sync, 'data-sync', st.state);
  setAttr(strip.sync, 'title', words.note || words.chip);
  show(strip.sync, !!words.chip);
  setText(strip.saved, words.note);
  setAttr(strip.saved, 'data-state', st.state !== 'local' ? 'ok' : st.reason === 'signin' || st.reason === 'offline' ? 'dirty' : 'error');
  show(strip.saved, !!words.note);
  show(strip.signin, online && !editor() && st.state === 'local');
  show(strip.restore, st.canRestore);
  show(strip.undo, st.canUndo);
  show(strip.folder, !online && !!x.file);
  show(strip.rename, !online && !!x.file && !fileOnly(x));
  strip.rename.disabled = live;                            // (as in the list: not while it is measured)
  show(strip.export, !online && live);
  if (strip.downloads.dataset.run !== x.runId) { strip.downloads.dataset.run = x.runId; strip.downloads.replaceChildren(...[downloadButtons(x.runId)].filter(Boolean)); }
  show(strip.downloads, online && downloadable(x.runId));
  show(strip.save, canSave);
  strip.save.disabled = !!x.inflight;
  const quiet = st.state === 'same' || st.state === 'none' || st.state === 'saving';
  strip.save.classList.toggle('ghost', quiet);
  strip.save.classList.toggle('primary', !quiet);
  tellCurrent();
}
/** Save, Ctrl+S: the annotation of the experiment in view at once, and its workbook; online and not signed in, the
    sign-in of the online view. */
function saveExperiment() {
  if (!app) return;
  const ds = app.curDS(), x = expOf(ds);
  if (!x) return;
  if (strip && !strip.opInput.hidden) commitOperator();
  sync.saveNow(x, ds.id);
}
/** A dataset tab's close button (the page's #dsTabs [data-close]): an experiment with changes that are not in the
    experiment (changed only on this device, or with a newer version on the instrument: they would be lost) is closed
    only after a question that says why; anything else goes to the page as it was (the page closes an experiment saved
    elsewhere without a question of its own). The close of a "yes" is the page's own, clicked again. */
let closing = false;
function guardClose(e) {
  const b = !closing && mode === 'shell' && app && e.target && e.target.closest ? e.target.closest('#dsTabs [data-close]') : null;
  const ds = b ? app.S.ds[+b.dataset.close] : null, x = ds ? expOf(ds) : null;
  if (!x) return;
  // (a newer version without changes here goes into the dataset by itself: nothing to lose)
  const st = sync.status(x, ds.id);
  if (st.state !== 'local' && !(st.state === 'newer' && sync.changedHere(x, ds.id))) return;
  e.preventDefault();
  e.stopImmediatePropagation();
  const words = X.syncTexts(st, { online, now: Date.now() }), why = st.state === 'newer' ? words.chip : words.note || words.chip;
  // what the instrument PC (online) or the program did not answer is tried again every 30 s, also once the dataset is
  // closed, while this window stays open; anything else goes with it
  const later = st.state === 'local' && st.reason === 'offline';
  confirmDialog(en('Close dataset'), [later ? say('{0} has changes that are not saved to the experiment yet ({1}); they are still sent when it answers again, while this window stays open. Close it anyway?', ds.name, why)
    : say('{0} has changes that are not saved to the experiment ({1}): they are lost when it is closed. Close it anyway?', ds.name, why)], en('Close')).then(yes => {
    const i = app.S.ds.indexOf(ds), again = yes && i >= 0 ? document.querySelector('#dsTabs [data-close="' + i + '"]') : null;
    if (!again) return;
    if (later) sync.touch(x, ds.id);                // (its last look goes with the next tries: web/live.js tick)
    closing = true;
    try { again.click(); } finally { closing = false; }
  });
}
/** Restore from instrument: the changes of this device go (after a question), the annotation saved in the experiment
    comes. */
function restoreExperiment() {
  const ds = app.curDS(), x = expOf(ds);
  if (x) sync.restore(x, { name: (x.info && x.info.name) || (ds && ds.name) || '' });
}
/** Undo last save (the program's window): POST /api/analysis/revert, after a question. */
async function undoLastSave() {
  const ds = app.curDS(), x = expOf(ds);
  if (!x || online) return;
  const at = X.stampMs(x.savedAt), when = [fin(at) ? X.clockText(at, Date.now()) : '', x.savedBy].filter(Boolean).join(' · ') || '—';
  if (await confirmDialog(en('Undo last save'), [say('The annotation goes back to how it was before the last save ({0}).', when)], en('Undo last save'))) sync.undoSave(x);
}
/** An annotation saved: into the program's file of the experiment (POST /api/analysis; xlsx=now or xlsx=leave asks for
    its workbook too, an automatic save says nothing: the program makes it later), or, for a .pkd opened from outside the
    Experiments folder, by the program's window into that file. A refusal that no second try would change carries the
    status 409. The save says the version it was made on ("baseRev", when known): the program (and the online server)
    refuse one made on another version with 409 and the version saved now; a program of before ignores it. */
async function saveAnnotation(x, analysis, o) {
  const refused = text => Object.assign(new Error(text), { status: 409 });
  if (fileOnly(x)) {
    const answer = await askHost({ cmd: 'saveAnalysisTo', path: x.path, analysis }, 'analysisSaved', x.path, 60);
    if (!answer || !answer.ok) throw refused(tr(String((answer && answer.error) || '')) || say('The window could not save the file'));
    // (the file was changed elsewhere and the user chose "Save as" in the window's question: the new file is the one
    // saved into from now on)
    if (answer.savedTo) {
      x.path = String(answer.savedTo); prefs.paths[x.runId] = x.path; savePrefs();
      toast(say('Saved: {0}', String(answer.name || x.path.split(/[\\/]/).pop()).replace(/\.pkd$/i, '')));
    }
    return { savedAt: answer.savedAt || X.localStamp(Date.now()) };
  }
  if (!online && x.path && !x.file && !X.inFolder(x.path, experimentsFolder()))
    throw refused(say('This file lies outside the Experiments folder and was not recorded on this PC: it can only be saved into in the program\'s window'));
  // (baseRev undefined: left out of the JSON)
  try { return await api('/api/analysis?runId=' + enc(x.runId) + (o.xlsx ? '&xlsx=' + o.xlsx : ''), { method: 'POST', body: { analysis, baseRev: o.baseRev }, seconds: 120, keepalive: o.keepalive }); }
  catch (e) { if (e.status === 404) e.message = say('this experiment was not recorded by this program'); throw e; }
}
/** The annotation of the experiment in view looked at now (and every second): web/live.js's createSync().tick(). */
let syncTimer = 0;
function syncNow() {
  clearTimeout(syncTimer);
  syncTimer = 0;
  if (mode !== 'shell' || !app || app.S.restoring || app.S.restorePending) return;
  let current = null;
  if (view === 'analysis') {
    const ds = app.curDS(), x = expOf(ds);
    if (x) current = { x, dsId: ds.id, visible: document.visibilityState !== 'hidden' };
  }
  try { sync.tick(current); } catch (e) { console.error(e); }
  renderStrip();
}
/** After something the user did: looked at shortly (the page has done its part by then). */
const syncSoon = () => { if (!syncTimer) syncTimer = setTimeout(syncNow, 250); };
/** The current data of a run that is still measuring as an Excel file (GET /api/export-xlsx). */
async function exportCurrent(runId, file, name) {
  if (file) tellHost({ cmd: 'currentExperiment', file });
  try {
    const got = await api('/api/export-xlsx?runId=' + enc(runId), { as: 'blob', seconds: 120 });
    saveBlob(got.blob, got.name || (name || runId) + '.xlsx');
  } catch (e) { failNote(say('The Excel file could not be made: {0}', e.message), e); }
}

/* ---------- the program's window: messages both ways ---------- */
const answers = new Map();         // 'recycled|<file>' / 'analysisSaved|<path>' / 'oldDataFolderOpened|' -> what waits for the window's answer
function tellHost(message) { const bridge = host(); if (bridge) { try { bridge.postMessage(message); } catch (e) { /* the window is going */ } } }
/** Sends a message to the program's window and waits for its answer ({cmd: answer, ...} of the same file). */
function askHost(message, answer, key, seconds) {
  const bridge = host();
  if (!bridge) return Promise.reject(new Error(say('Only the program\'s window can do this')));
  return new Promise((resolve, reject) => {
    const id = answer + '|' + key;
    const timer = setTimeout(() => { answers.delete(id); reject(new Error(say('The window did not answer'))); }, (seconds || 30) * 1000);
    answers.set(id, got => { clearTimeout(timer); resolve(got); });
    bridge.postMessage(message);
  });
}
let currentTold = null;
/** The window opens the "Save as" dialog of every download in the folder of the experiment that is shown. */
function tellCurrent() {
  if (!host() || mode !== 'shell') return;
  const x = view === 'analysis' ? expOf(app.curDS()) : null, file = x && x.file ? x.file : '';
  if (file === currentTold) return;
  currentTold = file;
  tellHost({ cmd: 'currentExperiment', file });
}

/* ===================== the Experiments folder and all BMG experiments ===================== */
/* Experiments: the .pkd files the program writes for every run (GET /api/experiments: items and the "removed" ones whose
   files the user deleted); one is opened (GET /api/pk) like a recorded run. All BMG experiments: every run of Omega's
   own databases (GET /api/bmg/history); Open shows one (GET /api/bmg/run), Save writes its .pkd and .xlsx into
   Experiments (POST /api/bmg/save). */
const LIMIT = 300;                 // rows drawn at most: a search finds the others
const EXCEL = 'Excel';             // the tag of an experiment whose .xlsx is there: the same word in every language
const PK = '.pkd';                  // (a file type: the same in every language too)
const files = { list: null, removed: [], archived: [], error: '', query: '', at: 0, loading: false, sig: '', body: null, foot: null, removedBox: null, filters: null };
const omega = { list: null, error: '', query: '', loading: false, sig: '', body: null, foot: null, saved: new Map() };   // saved: key -> file
let filesView = null, omegaView = null, layoutsView = null, settingsView = null, aboutView = null;

/** A view with a search box and a list; `list` is files or omega (its rows go into list.body). */
function listView(label, list, redraw, buttons, note, placeholder) {
  list.body = h('div', { cls: 'saa-runs' });
  list.foot = h('p', { cls: 'hint saa-list-foot', translate: 'no', hidden: true });
  return h('section', { cls: 'saa-view saa-list', 'data-saa': true, 'aria-label': label, hidden: true },
    h('div', { cls: 'saa-list-card' },
      h('div', { cls: 'saa-list-head' },
        list.search = h('input', { cls: 'saa-search', type: 'search', placeholder, 'aria-label': placeholder, title: en('Search (Ctrl+F)'),
          oninput: e => { list.query = e.target.value; redraw(); } }),
        h('span', { cls: 'spacer' }), buttons),
      note, list.body, list.foot));
}
function buildLists() {
  const f = prefs.filter;
  const select = (name, label, options) => {
    const el = h('select', { cls: 'saa-select', 'aria-label': label, onchange: () => { f[name] = el.value; savePrefs(); files.sig = ''; renderFiles(); } },
      options.map(([value, text]) => h('option', { value, selected: (f[name] || '') === value }, text)));
    return el;
  };
  files.instrument = h('select', { cls: 'saa-select', 'aria-label': en('Instrument'), translate: 'no', onchange: () => { f.instrument = files.instrument.value; savePrefs(); files.sig = ''; renderFiles(); } });
  files.operator = h('select', { cls: 'saa-select', 'aria-label': en('Operator'), translate: 'no', onchange: () => { f.operator = files.operator.value; savePrefs(); files.sig = ''; renderFiles(); } });
  files.filters = h('div', { cls: 'saa-filters' },
    files.instrument, files.operator,
    select('date', en('Started'), [['', en('Any time')], ['today', en('Today')], ['week', en('Last 7 days')], ['month', en('Last 30 days')], ['year', en('Last 12 months')]]),
    select('status', en('Status'), [['', en('Any status')], ['measuring', en('Measuring')], ['completed', en('Completed')], ['stopped', en('Stopped early')],
      ['interrupted', en('Interrupted')], ['unknown', en('End not seen')], ['problem', en('Files with a problem')]]),
    select('sort', en('Order'), [['', en('Newest first')], ['oldest', en('Oldest first')], ['name', en('By name')], ['instrument', en('By instrument')], ['operator', en('By operator')]]));
  files.removedBox = h('details', { cls: 'saa-removed', hidden: true });
  files.archivedBox = h('details', { cls: 'saa-removed saa-archived', hidden: true });
  // (online: read-only - no folder, no deleted experiments to restore)
  filesView = listView(en('Experiments'), files, renderFiles, online ? null : button(en('Open data folder'), () => openFolder('')), files.filters,
    online ? en('Search by name, sample, operator, instrument or date') : en('Search by name, sample, operator, instrument, date or notes'));
  filesView.querySelector('.saa-list-card').append(files.removedBox, files.archivedBox);
  if (X.PROGRAM === 'bmg') omegaView = listView(en('All BMG experiments'), omega, renderOmega, button(en('Refresh'), () => loadOmega(true)),
    h('p', { cls: 'hint saa-compat' }, en('Verified with Omega 6.20 and 6.40, plate-mode kinetics, 96 and 384 wells. Runs of other versions or modes are listed too, but they may not open correctly.')),
    en('Search by name, date or instrument'));
}
/** Draws the rows of a list again when what they show has changed. */
function renderList(list, rowsShown, row, empty, extra, again) {
  if (!list.body) return;
  const sig = [list.list ? JSON.stringify(list.list) : '', list.error, list.query, list.saved ? [...list.saved].join() : '', document.documentElement.lang, extra || ''].join('\u0001');
  if (sig === list.sig) return;
  list.sig = sig;
  // being read: grey rows; could not be read: why, and Try again; nothing (found): why, and what leads on
  const none = !list.list ? (list.error ? emptyState(list.error, again ? [[say('Try again'), again]] : []) : skeletonRows(5))
    : rowsShown.length ? null : typeof empty === 'string' ? emptyState(empty, []) : empty;
  if (none && !list.list && list.error) none.classList.add('saa-err');
  list.body.replaceChildren(...(none ? [none] : rowsShown.slice(0, LIMIT).map(row)));
  const foot = [rowsShown.length > LIMIT ? say('{0} more: search to find them', rowsShown.length - LIMIT) : '', list.list ? list.error : ''].filter(Boolean).join(' · ');
  setText(list.foot, foot);
  show(list.foot, !!foot);
}
function renderFiles() {
  if (!files.body) return;
  const f = prefs.filter, all = files.list || [];
  // the instruments of the list for its filter (one that is chosen stays, even when no experiment of it is left)
  const names = X.instrumentsOf(all);
  if (f.instrument && !names.includes(f.instrument)) names.push(f.instrument);
  const options = [['', say('All instruments')], ...names.map(n => [n, n])], osig = JSON.stringify(options);
  if (files.instrument.dataset.sig !== osig) {
    files.instrument.dataset.sig = osig;
    files.instrument.replaceChildren(...options.map(([value, text]) => h('option', { value, selected: (f.instrument || '') === value }, text)));
  }
  // the operators of the list (one that is chosen stays)
  const people = X.operatorsOf(all);
  if (f.operator && !people.includes(f.operator)) people.push(f.operator);
  const ops = [['', say('All operators')], ...people.map(n => [n, n])], psig = JSON.stringify(ops);
  if (files.operator.dataset.sig !== psig) {
    files.operator.dataset.sig = psig;
    files.operator.replaceChildren(...ops.map(([value, text]) => h('option', { value, selected: (f.operator || '') === value }, text)));
  }
  const filter = { instrument: f.instrument || '', operator: f.operator || '', date: f.date || '', status: f.status || '', sort: f.sort || '' };
  const found = X.experimentRows(all, files.query, filter, Date.now());
  const filtered = files.query || filter.instrument || filter.operator || filter.date || filter.status;
  const empty = all.length ? emptyState(say('No experiment matches the search'), [[say('Clear the search and filters'), () => clearFilters()]])
    : emptyState(online ? say('No experiment file has been saved yet') : say('No experiment file has been saved yet. Every run an instrument measures is saved here by itself; a file from elsewhere can be opened in the analysis.'),
      online ? [] : [[say('Show the overview'), () => go('overview')]]);
  renderList(files, found, fileRow, empty, JSON.stringify(filter), () => { files.error = ''; files.sig = ''; renderFiles(); loadFiles(); });
  renderArchived();
  // the experiments whose files were deleted: they can be made again from the program's own record (not online)
  const removed = online ? [] : X.removedRows(files.removed, files.query), rsig = JSON.stringify(removed) + document.documentElement.lang + filtered;
  if (files.removedBox.dataset.sig !== rsig) {
    files.removedBox.dataset.sig = rsig;
    show(files.removedBox, removed.length > 0);
    files.removedBox.replaceChildren(h('summary', { translate: 'no' }, say('{0:deleted experiment} - the program keeps their records', removed.length)),
      h('div', { cls: 'saa-runs' }, removed.slice(0, LIMIT).map(removedRow)));
  }
}
function renderOmega() {
  const found = X.omegaRows(omega.list, omega.query);
  renderList(omega, found, omegaRow, omega.list && omega.list.length ? emptyState(say('No experiment matches the search'), [[say('Clear the search'), () => { omega.query = ''; if (omega.search) omega.search.value = ''; renderOmega(); }]])
    : emptyState(say('No run was found in the Omega databases'), [[say('Refresh'), () => loadOmega(true)]]), '', () => { omega.error = ''; omega.sig = ''; renderOmega(); loadOmega(true); });
}
/** "Clear the search and filters" of the Experiments list. */
function clearFilters() {
  const f = prefs.filter;
  for (const k of ['instrument', 'operator', 'date', 'status']) delete f[k];
  savePrefs();
  files.query = '';
  if (files.search) files.search.value = '';
  for (const sel of files.filters.querySelectorAll('select')) if (sel !== files.filters.querySelector('select[aria-label="' + en('Order') + '"]')) sel.value = '';
  files.sig = '';
  renderFiles();
}
async function loadFiles() {
  if (files.loading || (online && !editor())) return;
  files.loading = true;
  files.at = Date.now();
  // (the program's own list: with the start of each experiment's notes, for the search; the online view: without)
  try { const got = X.experimentList(await api('/api/experiments' + (online ? '' : '?notes=1'), { seconds: 60 })); files.list = got.items; files.removed = got.removed; files.archived = got.archived; files.error = ''; noteFiles(); }
  catch (e) { files.error = quietOnline(e) ? '' : e.message; }
  files.loading = false;
  renderFiles();
  renderTitle();
}
/** Online, an answer "sign-in required" to a view of one who was signed in: the sign-in has ended. Nothing is said
    (online.js is asked again, and the views go with the sign-in). */
const quietOnline = e => !!(online && e && e.signIn);
/** What the list knows of the experiments that are open: their files, operators and states. */
function noteFiles() {
  for (const e of files.list || []) if (e.runId) noteProtocol(String(e.runId), e.protocolDetails);
  for (const e of files.list || []) {
    const x = e.runId ? sync.known(e.runId) : null;
    if (!x) continue;
    x.file = e.file || x.file;
    x.info = Object.assign({}, x.info, { operator: e.operator || x.info.operator, status: e.status || x.info.status, name: e.name });
  }
  stripSig = '';
}
async function loadOmega(again) {
  if (omega.loading || (omega.list && !again) || (online && !editor())) return;
  omega.loading = true;
  try { const list = await api('/api/bmg/history', { seconds: 120 }); omega.list = Array.isArray(list) ? list : []; omega.error = ''; }
  catch (e) { omega.error = quietOnline(e) ? '' : e.message; }
  omega.loading = false;
  renderOmega();
  renderTitle();
}

/** An experiment of the Experiments folder: its name, what it is, Open, Show in folder, and more in a menu (online:
    Open and its two files to download). */
function fileRow(e) {
  const measuring = e.status === 'measuring', problem = X.experimentProblem(e);
  const open = button(en('Open'), () => openFile(e, open), 'sm');
  open.disabled = !feed || e.problem === 'damaged' || e.problem === 'newer';
  const what = h('div', { cls: 'saa-file', translate: 'no' },
    h('b', null, e.name || e.file || '—', e.xlsx ? h('span', { cls: 'saa-tag' }, EXCEL) : null, e.hasAnalysis ? h('span', { cls: 'saa-tag' }, say('Analysis saved')) : null),
    h('span', { cls: 'hint' }, X.experimentMeta(e, inChinese())),
    problem ? h('span', { cls: 'saa-why' }, problem) : null);
  if (online) return h('div', { cls: 'saa-runrow saa-exprow' + (e.problem ? ' bad' : '') }, what, open, downloadButtons(e.runId));
  const more = h('button', { cls: 'btn sm ghost icon', type: 'button', title: en('More actions'), 'aria-label': en('More actions'), 'aria-haspopup': 'menu' }, icon('more'));
  // (the same menu on a right click of the row and with the menu key; Enter opens, F2 renames, Delete to the Recycle Bin)
  const items = () => [
    [en('Open'), () => { if (!open.disabled) openFile(e, open); }, open.disabled, 'Enter'],
    [en('Show in folder'), () => openFolder(e.file || ''), false],
    [en('Rename…'), () => renameFile(e), measuring || !!e.problem, 'F2'],
    [en('Make the Excel file again'), () => regenerate(e), measuring || !!e.problem],
    [en('Export current data'), () => exportCurrent(e.runId, e.file, e.name), !measuring || !e.runId],
    [en('Move to the Recycle Bin…'), () => recycle(e), measuring, 'Delete']];
  more.addEventListener('click', () => rowMenu(more, items()));
  const row = h('div', { cls: 'saa-runrow saa-exprow' + (e.problem ? ' bad' : ''), tabindex: '0', 'aria-label': e.name || e.file || '' }, what, open,
    button(en('Show in folder'), () => openFolder(e.file || ''), 'sm ghost'),
    more);
  rowKeys(row, items);
  return row;
}
/** The menu of a row on its right click (where the mouse is) and with the keyboard (the menu key, Shift+F10: under the
    row); the keys the menu names act on the row that has the focus. */
function rowKeys(row, items) {
  row.addEventListener('contextmenu', ev => { if (ev.target.closest('input, textarea')) return; ev.preventDefault(); rowMenu(row, items(), ev.clientX || ev.clientY ? { x: ev.clientX, y: ev.clientY } : null); });
  row.addEventListener('keydown', ev => {
    if (ev.target !== row) return;
    if (ev.key === 'ContextMenu' || (ev.key === 'F10' && ev.shiftKey)) { ev.preventDefault(); rowMenu(row, items()); return; }
    const hit = items().find(it => it[3] && it[3] === ev.key && !it[2]);
    if (hit) { ev.preventDefault(); hit[1](); }
  });
}
/** A small menu under a button: [label, action, disabled]. */
function rowMenu(anchor, items, at) {
  closeMenu();
  // [label, action, disabled, key]: the key is shown beside its label (the same in every language)
  const menu = h('div', { cls: 'saa-menu', role: 'menu', 'data-saa': true }, items.map(([label, act, off, key]) => {
    const b = h('button', { type: 'button', role: 'menuitem', onclick: () => { closeMenu(); act(); } }, h('span', null, label), key ? h('kbd', { cls: 'saa-menu-key', translate: 'no' }, key) : null);
    b.disabled = !!off;
    return b;
  }));
  document.body.appendChild(menu);
  const r = anchor.getBoundingClientRect(), w = menu.offsetWidth;
  const left = at ? at.x : r.right - w, top = at ? at.y : r.bottom + 4;
  menu.style.left = Math.max(8, Math.min(window.innerWidth - w - 8, left)) + 'px';
  menu.style.top = Math.max(8, Math.min(window.innerHeight - menu.offsetHeight - 8, top)) + 'px';
  const first = menu.querySelector('button:not(:disabled)');
  if (first) first.focus();
  const away = ev => { if (!menu.contains(ev.target) && ev.target !== anchor) closeMenu(); };
  const key = ev => { if (ev.key === 'Escape') { ev.stopPropagation(); closeMenu(); anchor.focus(); } };
  menuClose = () => { menu.remove(); document.removeEventListener('pointerdown', away, true); document.removeEventListener('keydown', key, true); window.removeEventListener('scroll', closeMenu, true); menuClose = null; };
  document.addEventListener('pointerdown', away, true);
  document.addEventListener('keydown', key, true);
  window.addEventListener('scroll', closeMenu, true);
}
let menuClose = null;
function closeMenu() { if (menuClose) menuClose(); }

async function openFile(e, b) {
  const inst = readers().find(i => i.run && i.run.id === e.runId);
  const x = e.runId ? expFor(e.runId) : null;
  if (x) {
    x.file = e.file || x.file;
    x.info = Object.assign({}, x.info, { operator: e.operator, status: e.status, name: e.name });
    if (x.path) { x.path = null; delete prefs.paths[e.runId]; savePrefs(); }      // opened from Experiments now: saved there
  }
  if (inst && inst.state === 'measuring') { openRecorded(inst.key, inst.run.id, null); return; }       // measured now: live from the program
  b.disabled = true;
  try {
    let run;
    try { run = await api('/api/pk?file=' + enc(e.file || ''), { seconds: 60 }); }
    catch (err) {
      // the raw data were changed after the run (their checksum does not match): opened only when the user says so
      if (!(err.status === 409 && err.data && err.data.changed)) throw err;
      b.disabled = !feed;
      if (!(await confirmDialog(en('The raw data were changed'), [say('The raw data in this file were changed after the run (their checksum does not match): the curves may not be what the instrument measured. Open it anyway?')], en('Open anyway')))) return;
      b.disabled = true;
      run = await api('/api/pk?file=' + enc(e.file || '') + '&changed=1', { seconds: 60 });
    }
    const got = X.runOf(run, {});
    showRun(run, { name: X.experimentDatasetName(e, got && got.run.key), startedAt: e.startedAt, label: X.instrumentText(e.instrument) }, e.runId || e.name);
  } catch (err) { if (!quietOnline(err)) failNote(say('Could not read the curve data: {0}', err.message), err); }
  b.disabled = !feed;
}
async function renameFile(e) {
  const name = await askText(en('Rename the experiment'), en('New name'), e.name || '', en('Rename'));
  if (!name || name === e.name) return;
  try {
    const answer = await api('/api/experiments/rename?file=' + enc(e.file || '') + '&name=' + enc(name), { method: 'POST', seconds: 60 });
    toast(say('Renamed: {0}', name));
    if (e.runId && sync.known(e.runId) && answer && answer.file) sync.known(e.runId).file = String(answer.file);
    renameOpen(e, name);
  } catch (err) { failNote(say('The experiment could not be renamed: {0}', err.message), err); }
  loadFiles();
}
/** The experiment e was renamed: its datasets on the page that still carry the name they were opened with get the new
    one, made the same way (X.renamedDatasetName); a name given on the page stays. The name is no part of the analysis:
    nothing to save, no step to undo. */
function renameOpen(e, name) {
  if (!app || !e || !e.runId) return;
  const runId = String(e.runId), key = X.isRunId(runId) ? runId.replace(/-\d{8}-\d{6}$/, '') : '';
  let changed = false;
  for (const ds of app.S.ds) {
    if (realRunId(ds.id) !== runId) continue;
    const fresh = X.renamedDatasetName(ds.name, e, key, name);
    if (fresh && fresh !== ds.name) { ds.name = fresh; changed = true; }
  }
  if (changed) { app.inv('tabs'); renderTitle(); }
}
/** Rename… in the strip above the analysis: the experiment in view, as the Experiments list has it. */
async function renameCurrent() {
  const x = expOf(app.curDS());
  if (!x || !x.file || online) return;
  const find = () => (files.list || []).find(f => f.runId === x.runId);
  if (!find()) await loadFiles();
  renameFile(find() || { file: x.file, name: (x.info && x.info.name) || '', runId: x.runId });
}
async function regenerate(e) {
  try {
    const answer = await api('/api/experiments/regenerate-xlsx?file=' + enc(e.file || ''), { method: 'POST', seconds: 120 });
    toast(X.xlsxText(answer && answer.xlsx) || say('The Excel file was made again: {0}', e.name || ''), 8000);
  } catch (err) { failNote(say('The Excel file could not be made: {0}', err.message), err); }
  loadFiles();
}
async function recycle(e) {
  const yes = await confirmDialog(en('Move to the Recycle Bin'), [say('“{0}” and its Excel file go to the Windows Recycle Bin.', e.name || e.file),
    say('The program keeps its own record of the run: the experiment can be made again from the list of deleted experiments.')], en('Move to the Recycle Bin'));
  if (!yes) return;
  try { await api('/api/experiments/recycle?file=' + enc(e.file || ''), { method: 'POST', seconds: 60 }); }
  catch (err) {
    // the background service cannot use the Recycle Bin of the user: the program's window does it
    if (err.status !== 409 || !host()) { failNote(say('The files could not be moved to the Recycle Bin: {0}', err.message), err); return; }
    try {
      const answer = await askHost({ cmd: 'recycle', file: e.file }, 'recycled', e.file, 60);
      if (!answer || !answer.ok) throw new Error(tr(String((answer && answer.error) || '')) || say('The request failed ({0})', 409));
    } catch (failed) { failNote(say('The files could not be moved to the Recycle Bin: {0}', failed.message), failed); return; }
  }
  toast(say('Moved to the Recycle Bin: {0}', e.name || e.file));
  loadFiles();
}
/** The archived experiments (packed by month in Experiments\\Archive): each month with its experiments, and "Bring back". */
function renderArchived() {
  if (!files.archivedBox) return;
  const months = online ? [] : X.archivedMonths(files.archived, files.query), sig = JSON.stringify(months) + document.documentElement.lang;
  if (files.archivedBox.dataset.sig === sig) return;
  files.archivedBox.dataset.sig = sig;
  const count = months.reduce((n, m) => n + m.rows.length, 0);
  show(files.archivedBox, count > 0);
  files.archivedBox.replaceChildren(h('summary', { translate: 'no' }, say('{0:archived experiment} - packed by month in the Archive folder', count)),
    h('div', { cls: 'saa-runs' }, months.map(m => {
      const back = dataButton(say('Bring back'), () => unarchive(m.month, back), 'sm');
      return h('div', { cls: 'saa-runrow' }, h('div', { cls: 'saa-file', translate: 'no' }, h('b', null, m.month + ' · ' + say('{0:experiment}', m.rows.length)),
        h('span', { cls: 'hint' }, m.rows.slice(0, 8).map(e => e.name || e.runId).join(', ') + (m.rows.length > 8 ? ' …' : ''))), back);
    })));
}
async function unarchive(month, b) {
  if (b) b.disabled = true;
  try {
    const got = await api('/api/experiments/unarchive?month=' + enc(month), { method: 'POST', body: {}, seconds: 300 });
    // (the program says how many experiments came back; one of before listed its files)
    const n = got && typeof got.experiments === 'number' ? got.experiments : Array.isArray(got && got.files) ? got.files.length : 0;
    toast(say('Brought back: {0:experiment} of {1}.', n, month), 5000);
    loadFiles();
  } catch (e) { if (b) b.disabled = false; failNote(say('The month could not be brought back: {0}', e.message), e); }
}
function removedRow(r) {
  const again = button(en('Restore'), async () => {
    again.disabled = true;
    try {
      const answer = await api('/api/experiments/restore?runId=' + enc(r.runId || ''), { method: 'POST', seconds: 120 });
      toast(say('The experiment files were made again: {0}', String((answer && answer.file) || r.name || '').split('/').pop().replace(/\.pkd$/i, '')));
      loadFiles();
    } catch (err) { failNote(say('The experiment could not be restored: {0}', err.message), err); again.disabled = false; }
  }, 'sm');
  return h('div', { cls: 'saa-runrow' },
    h('div', { cls: 'saa-file', translate: 'no' }, h('b', null, r.name || r.runId || '—'), h('span', { cls: 'hint' }, [String(r.startedAt || '').replace('T', ' ').slice(0, 16), X.instrumentText(r.instrument)].filter(Boolean).join(' · '))),
    again);
}

/** A run of Omega's database: its name, what it is, Open and Save (Show in folder once it is saved). */
function omegaRow(r) {
  const open = button(en('Open'), () => openOmega(r, open), 'sm');
  open.disabled = !feed;
  const what = h('div', { cls: 'saa-file', translate: 'no' }, h('b', null, X.omegaTitle(r)), h('span', { cls: 'hint' }, X.omegaMeta(r)));
  if (online) return h('div', { cls: 'saa-runrow' }, what, open);         // online: to look at only
  const saved = omega.saved.get(r.key);
  const save = saved != null ? button(en('Show in folder'), () => openFolder(saved), 'sm ghost') : button(en('Save'), () => saveOmega(r, save), 'sm ghost');
  const row = h('div', { cls: 'saa-runrow', tabindex: '0', 'aria-label': X.omegaTitle(r) }, what, open, save);
  rowKeys(row, () => [[en('Open'), () => { if (!open.disabled) openOmega(r, open); }, open.disabled, 'Enter'],
    saved != null ? [en('Show in folder'), () => openFolder(saved), false] : [en('Save'), () => saveOmega(r, save), save.disabled]]);
  return row;
}
async function openOmega(r, b) {
  b.disabled = true;
  try {
    showRun(await api('/api/bmg/run?key=' + enc(r.key), { seconds: 120 }),
      { name: X.omegaName(r), startedAt: r.startedAt, protocol: r.testName, label: X.instrumentText({ model: r.reader, serial: r.serial }) }, 'bmg-' + r.key);
  } catch (e) { if (!quietOnline(e)) failNote(say('Could not read the curve data: {0}', e.message), e); }
  b.disabled = !feed;
}
async function saveOmega(r, b) {
  b.disabled = true;
  try {
    const answer = await api('/api/bmg/save?key=' + enc(r.key), { method: 'POST', seconds: 300 });
    const file = answer && answer.file ? String(answer.file) : '';
    omega.saved.set(r.key, file);
    files.at = 0;                                        // the Experiments folder has a new file
    toast(say('Saved: {0}', file.split('/').pop().replace(/\.pkd$/i, '') || X.omegaTitle(r)));
    renderOmega();
  } catch (e) { failNote(say('Saving failed: {0}', e.message), e); b.disabled = false; }
}

/** Puts a run that came whole (a .pkd file, a run of Omega's database, a file the window was asked to open) on the
    page as a dataset, as Open does with a recorded run of the history, and shows it in Analysis. analysis: the
    analysis that came with the file (null: none; undefined: ask the program for the saved one). */
function showRun(json, extra, fallbackId, analysis) {
  if (!feed) { toast(say('This page cannot show curves')); return; }
  const got = X.runOf(json, extra);
  if (!got) { toast(say('No curves were found in {0}', extra.name || '')); return; }
  const id = X.safeId(got.run.id || fallbackId);
  if (analysis !== undefined) given.set(id, analysis);
  feed.load(got.run.key, id, got.info, () => go('analysis'), () => Promise.resolve(got.run));
  kick();
}
/** An experiment file handed over whole: { run, analysis, name, path, info } (the program's window or GET /api/pk-file). */
function openPk(p) {
  const got = p && X.runOf(p.run, {});
  if (!got) { toast(say('No curves were found in {0}', (p && (p.name || p.path)) || '')); return; }
  const runId = String(got.run.id || p.name || 'file'), ds = datasetOf(X.safeId(runId), 0);
  if (ds) { openDataset(ds); toast(say('This experiment is open already: {0}', ds.name)); return; }
  const x = expFor(runId);
  if (p.path) { x.path = String(p.path); prefs.paths[runId] = x.path; savePrefs(); }
  if (p.info && typeof p.info === 'object') x.info = Object.assign({}, x.info, p.info);
  // (its annotation goes in with the dataset: restoreInto)
  showRun(p.run, { name: p.name || (p.info && p.info.name) || '' }, runId, p.analysis && typeof p.analysis === 'object' ? p.analysis : null);
}

/** Shows a file of the Experiments folder in Explorer ('' = the folder itself): through the program's window when the
    page is in it, else through the server. A server that cannot open Explorer (a Windows service) answers 409: then
    the place is shown, to be found by hand. */
async function openFolder(file) {
  const bridge = host();
  if (bridge) { bridge.postMessage({ cmd: 'openFolder', file: file || '' }); return; }
  try { await api('/api/open-folder?file=' + enc(file || '')); }
  catch (e) {
    if (e.status !== 409) { failNote(say('The folder could not be opened: {0}', e.message), e); return; }
    const place = X.placeOf(experimentsFolder(), file);
    dialog(en('Data folder'), [h('p', { translate: 'no' }, say('Explorer cannot be opened from here. The location is:')), h('p', { cls: 'saa-path', translate: 'no' }, place)],
      shut => [button(en('Close'), shut)]);
  }
}
/** The manual: the program's window opens it itself; else the program (it runs in the user's session). */
async function openHelp(topic) {
  const lang = inChinese() ? 'zh' : 'en', where = /^[a-z][a-z0-9-]{0,40}$/.test(String(topic || '')) ? String(topic) : helpTopic();
  if (host()) { if (where) tellHost({ cmd: 'help', lang, topic: where }); else tellHost({ cmd: 'help', lang }); return; }
  try { await (where ? api('/api/open-help?lang=' + lang + '&topic=' + enc(where)) : api('/api/open-help?lang=' + lang)); }
  catch (e) { failNote(say('The manual could not be opened: {0}', e.message), e); }
}
/** The chapter of the manual for what is in view (F1; the manual's anchors: help/index.html "<lang>-<topic>"). */
function helpTopic() {
  if (mode !== 'shell') return '';
  // (a dialog of the shell that has a chapter of its own: moving the experiments)
  if (ps.moveOpen) return 'migrate';
  if (view === 'settings') {
    const c = ps.center && typeof ps.center.current === 'function' ? ps.center.current() : ps.fb.section;
    return c === 'backup' ? 'backup' : c ? 'settings-' + c : 'settings';
  }
  // the analysis of an instrument's run: the chapter of one instrument, live
  if (view === 'analysis') { const ds = app && app.curDS(); return ds && readerOfDataset(ds) ? 'live' : 'analysis'; }
  return { overview: 'view-overview', experiments: 'view-experiments', bmg: 'view-experiments', layouts: 'layouts', about: 'about' }[view] || '';
}

/* ===================== plate layouts: prepared before a run, used by the next experiment of an instrument ===================== */
// (a layout is made and changed on the analysis page - its plate layout: the plate, the groups, the grouping layers;
// app.openNewLayout, app.editLayout, app.saveLayoutBack - and kept in the program's library, /api/layouts)
const lay = { error: '', loading: false, list: null, body: null };
function buildLayouts() {
  lay.file = h('input', { type: 'file', accept: '.xlsx', hidden: true, onchange: e => { const f = e.target.files[0]; e.target.value = ''; if (f) importLayout(f); } });
  lay.body = h('div', { cls: 'saa-runs' });
  lay.listCard = h('div', { cls: 'saa-list-card' },
    h('div', { cls: 'saa-list-head' },
      h('p', { cls: 'hint saa-lay-intro' }, en('Names and groups of the wells, prepared before a run. Choose one for the next experiment of an instrument: its wells are named when the run starts.')),
      h('span', { cls: 'spacer' }),
      button(en('New 96-well layout'), () => newLayoutIn(8), 'sm'), button(en('New 384-well layout'), () => newLayoutIn(16), 'sm'),
      button(en('Import from Excel…'), () => lay.file.click(), 'sm'), lay.file),
    lay.body);
  layoutsView = h('section', { cls: 'saa-view saa-list', 'data-saa': true, 'aria-label': en('Plate layouts'), hidden: true }, lay.listCard);
}
async function loadLayouts() {
  if (lay.loading) return;
  lay.loading = true;
  try { const got = await api('/api/layouts', { seconds: 30 }); layoutList = Array.isArray(got) ? got : []; lay.error = ''; }
  catch (e) { lay.error = e.message; }
  lay.loading = false;
  renderLayouts();
  renderTitle();
  if (view === 'settings') settingsChanged();
}
function renderLayouts() {
  if (!lay.body) return;
  if (!layoutList) { lay.body.replaceChildren(lay.error ? emptyState(lay.error, [[say('Try again'), () => loadLayouts()]]) : skeletonRows(3)); return; }
  if (!layoutList.length) {
    lay.body.replaceChildren(emptyState(say('No plate layout has been saved yet. A layout names and groups the wells before a run; the next experiment of an instrument can use it.'),
      [[say('New 96-well layout'), () => newLayoutIn(8)], [say('Import from Excel…'), () => lay.file.click()]]));
    return;
  }
  lay.body.replaceChildren(...layoutList.map(l => {
    const changed = X.stampMs(String(l.updatedAt || ''));
    const users = readers().filter(i => settings && settings.nextExperiment[i.key] && settings.nextExperiment[i.key].layoutId === l.id).map(i => X.reader(i.key).name);
    const row = h('div', { cls: 'saa-runrow', tabindex: '0', 'aria-label': l.name || '' },
      h('div', { cls: 'saa-file', translate: 'no' }, h('b', null, l.name || say('Unnamed')),
        h('span', { cls: 'hint' }, [X.layoutMeta(l), fin(changed) ? say('changed {0}', X.clockText(changed, Date.now())) : ''].filter(Boolean).join(' · ')),
        users.length ? h('span', { cls: 'saa-next-use' }, say('Next experiment of {0}', users.join(', '))) : null),
      button(en('Edit'), () => editInPage(l), 'sm'),
      button(en('Use for the next experiment…'), () => useLayout(l), 'sm ghost'),
      button(en('Delete'), () => deleteLayout(l), 'sm ghost'));
    rowKeys(row, () => [[en('Edit'), () => editInPage(l), false, 'Enter'], [en('Use for the next experiment…'), () => useLayout(l), false], [en('Delete'), () => deleteLayout(l), false, 'Delete']]);
    return row;
  }));
}
/** The analysis page saved, renamed or deleted a layout (its menu "Layouts"): this view and "next experiment" follow. */
function layoutsChanged() {
  if (lay.body && view === 'layouts') { loadLayouts(); return; }
  api('/api/layouts', { seconds: 30 }).then(l => { layoutList = Array.isArray(l) ? l : []; render(); }).catch(() => { /* looked at again later */ });
}
/** A new layout: the page's "New plate layout" (its name and plate), shown in the analysis view. */
function newLayoutIn(rowsN) {
  if (app && typeof app.openNewLayout === 'function') app.openNewLayout(rowsN, () => go('analysis'));
}
/** A layout of the library (or one read from Excel, not kept yet) on the analysis page, to be changed there; Save on
    its card writes it back into the library (the same layout). */
function editInPage(l) {
  const ds = app && typeof app.editLayout === 'function' ? app.editLayout(l) : null;
  if (ds) go('analysis');
  return ds;
}
async function deleteLayout(l) {
  if (!l || !l.id) return;
  // (the settings as they are now: a run may have taken its next experiment since they were read)
  try { settings = X.settingsOf(await api('/api/settings')); } catch (e) { /* as known */ }
  const next = settings ? settings.nextExperiment : {}, users = Object.keys(next).filter(k => next[k].layoutId === l.id).map(k => X.reader(k).name);
  const yes = await confirmDialog(en('Delete the layout'), [say('The layout “{0}” is deleted. Experiments that were named with it keep their names.', l.name || ''),
    users.length ? say('It is set for the next experiment of {0}: that choice is dropped.', users.join(', ')) : ''].filter(Boolean), en('Delete'));
  if (!yes) return;
  try {
    await api('/api/layouts/delete?id=' + enc(l.id), { method: 'POST' });
    toast(say('Deleted: {0}', l.name || ''));
    // (a layout of the page that was this one: saved again, it is a new one)
    if (app && app.S) for (const d of app.S.ds) if (d.layout && d.libId === l.id) d.libId = '';
  } catch (e) { failNote(say('The layout could not be deleted: {0}', e.message), e); }
  loadLayouts();
}
async function importLayout(file) {
  try {
    const answer = await api('/api/layouts/import-xlsx', { method: 'POST', body: await file.arrayBuffer(), seconds: 60 });
    const l = answer && answer.layout;
    if (!l || !l.plate) throw new Error(say('No plate was found in the file'));
    l.id = '';
    if (!l.name || l.name === 'Layout') l.name = file.name.replace(/\.xlsx$/i, '');
    if (editInPage(l)) toast(say('Read from {0}: check the names, then save the layout', file.name), 8000);
  } catch (e) { failNote(say('The layout could not be read: {0}', e.message), e); }
}
/** The layout for the next experiment of an instrument (settings "nextExperiment"), with the experiment's name. */
async function useLayout(l) {
  let current;
  try { current = X.settingsOf(await api('/api/settings')); } catch (e) { failNote(say('The settings could not be read: {0}', e.message), e); return; }
  const list = readers();
  if (!list.length) { toast(say('{0} was not found on this PC: only imported data can be analysed.', X.ME.instruments)); return; }
  const pickInst = h('select', { 'aria-label': en('Instrument'), translate: 'no' }, list.map(i => h('option', { value: i.key }, X.reader(i.key).name + (i.serial ? ' · ' + i.serial : ''))));
  const name = h('input', { type: 'text', maxlength: '120', cls: 'saa-wide-input', 'aria-label': en('Name of the next experiment'), placeholder: en('Name of the next experiment (optional)') });
  const fill = () => { const n = current.nextExperiment[pickInst.value]; name.value = n && n.name ? n.name : ''; };
  pickInst.addEventListener('change', fill);
  fill();
  dialog(en('Use for the next experiment'), [
    h('p', { translate: 'no' }, say('The next run that starts on the instrument gets the names and groups of “{0}”. Once used, the choice is cleared.', l.name || '')),
    h('label', { cls: 'saa-field' }, h('span', null, en('Instrument')), pickInst),
    h('label', { cls: 'saa-field' }, h('span', null, en('Experiment name')), name)],
  close => [button(en('Cancel'), close), button(en('Use this layout'), async () => {
    const next = Object.assign({}, current.nextExperiment, { [pickInst.value]: { name: name.value.trim(), layoutId: l.id } });
    try {
      await flushSettings();
      settingsLoaded(await api('/api/settings', { method: 'POST', body: { nextExperiment: next } }));
      close();
      toast(say('Set for the next experiment of {0}', X.reader(pickInst.value).name));
    } catch (e) { failNote(say('The settings could not be saved: {0}', e.message), e); }
    renderLayouts(); render();
  }, 'primary')]);
}

/* ===================== Settings: the program's sections of the settings center ===================== */
/* The settings center is the page's (app.S.settings: the same in the website, the desktop program and here): its
   sections on the left, a search, every item with its description, a dot and "Default" where it differs from its
   default, export, import and "Reset all". The shell puts the center into its Settings view (S.settings.mount) and adds
   the program's own sections (X.PROGRAM_SECTIONS: window and start-up, instruments, next experiment, data, backup,
   notifications, updates, network, service and logs, this PC and support). A page without the center: the shell draws
   the same sections itself (fallback, below).
   The program's settings are saved as they are changed: the changes of a moment go in one POST /api/settings (only
   what changed). A save says so with Undo; a failure says why, stays until it is closed and puts back what is saved.
   What would stop or change the recording asks first. An item the program does not have (an older program) is greyed
   out with the reason. */
const ps = { want: null, has: new Set(), timer: 0, saving: false, again: false, loud: false, center: null, error: '', sig: '',
  service: null, move: null, moveKnown: null, proxyDraft: null, fb: { section: 'window', query: '', box: null, nav: null, main: null, search: null, pending: false } };
const SECTION_ICONS = { window: 'window', instruments: 'reader', next: 'next', data: 'folder', backup: 'backup', notifications: 'bell',
  updates: 'update', network: 'network', service: 'service', support: 'help' };
const clone = v => (v === undefined ? undefined : JSON.parse(JSON.stringify(v)));
/** An icon as the page's settings center takes it: the text of a small svg. */
const iconText = name => '<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="' + (iconPath(name) || ICONS.settings) + '"/></svg>';

/** The checks of this PC and the program's versions (GET /api/health). */
async function loadHealth() {
  try { health = await api('/api/health', { seconds: 20 }); } catch (e) { health = health || null; }
  return health;
}
/** A card of About. title: a fixed label, or a node (data under translate="no"). */
function card(title, ...body) { return h('section', { cls: 'saa-card' }, h('h2', null, title), ...body); }
/** The program's settings were read (GET or POST /api/settings): what is shown follows, unless the user is changing them. */
function settingsLoaded(raw) {
  settings = X.settingsOf(raw);
  ps.has = X.settingsHas(raw);
  ps.error = '';
  if (!ps.timer && !ps.saving) ps.want = clone(settings);
  useScreenNames();
  settingsChanged();
}
async function loadSettings() {
  try { settingsLoaded(await api('/api/settings')); }
  catch (e) { ps.error = e.message; settingsChanged(); }
}
/** The value the settings view shows (what is saved, or what is being saved). */
const wantOf = path => X.settingAt(ps.want || settings || X.settingsOf({}), path);
/** A setting changed in the view: saved shortly, with the other changes of the moment. quiet: no "Saved" (the window's
    own choices: the language, a remembered close). Returns false when the settings are not known yet. */
function putSetting(path, value, quiet) {
  if (!ps.want) return false;
  ps.want = X.settingWith(ps.want, path, value);
  if (!quiet) ps.loud = true;
  clearTimeout(ps.timer);
  ps.timer = setTimeout(flushSettings, 600);
  settingsChanged();
  return true;
}
/** Saves what was changed (only that: POST /api/settings merges it item by item). What was changed while a save was on
    its way is saved after it. A failure puts back what is saved and says why. */
async function flushSettings(undoing) {
  clearTimeout(ps.timer);
  ps.timer = 0;
  if (ps.saving) { ps.again = true; return; }
  if (!ps.want || !settings) return;
  let body = X.settingsChanges(ps.want, settings);
  if (!Object.keys(body).length) return;
  const sent = ps.want, before = settings, loud = ps.loud;
  ps.loud = false;
  ps.saving = true;
  try {
    // (the next experiments: those of the other instruments as they are now - a run may have taken its plan)
    if (body.nextExperiment) body = X.settingsChanges(ps.want, before, X.settingsOf(await api('/api/settings')));
    const raw = await api('/api/settings', { method: 'POST', body, seconds: 30 });
    settings = X.settingsOf(raw);
    ps.has = X.settingsHas(raw);
    ps.want = X.settingsApplied(settings, X.settingsChanges(ps.want, sent));
    useScreenNames();
    if (undoing) toast(say('Changed back.'), 2500);
    else if (loud) savedNote(before, body);
    if (body.update && 'autoCheck' in body.update) tellHost({ cmd: 'setAutoUpdate', on: settings.update.autoCheck });
  } catch (e) {
    ps.want = clone(settings);
    failNote(say('The setting was not saved: {0}', e.message), e);
  }
  ps.saving = false;
  for (const t of tiles.values()) { t.lastSig = null; t.groupSig = null; }
  settingsChanged();
  render();
  if (ps.again) { ps.again = false; flushSettings(); }
}
/** "Saved" with Undo: Undo puts back what this save changed. */
function savedNote(before, body) {
  const back = {};
  for (const k of Object.keys(body)) {
    if (X.SETTINGS_MERGED.includes(k) && before[k] && typeof body[k] === 'object') {
      back[k] = {};
      for (const sub of Object.keys(body[k])) back[k][sub] = clone(before[k][sub]);
    } else back[k] = clone(before[k]);
  }
  note(say('Settings saved'), { action: [say('Undo'), () => { ps.want = X.settingsApplied(ps.want, back); flushSettings(true); }], ms: 5000 });
}
/** Something in the settings changed (read, saved, being saved; the instruments, the checks): the view follows. */
function settingsChanged() {
  if (ps.center) { try { ps.center.refresh(); } catch (e) { console.error(e); } }
  else if (view === 'settings') fbRender();
}
/** Why an item cannot be changed now ('' when it can). */
function itemBlocked(i) {
  if (!settings) return ps.error ? say('The settings could not be read: {0}', ps.error) : say('Loading…');
  if (i.needs && !ps.has.has(i.needs)) return say('This needs a newer version of the program.');
  return '';
}
/** A value of a control as the setting keeps it: a whole number in its range; an option of a list as the list has it. */
function coerce(i, v) {
  if (i.type === 'number') {
    const n = Number(v);
    if (!Number.isInteger(n) || (i.min != null && n < i.min) || (i.max != null && n > i.max)) throw new Error(say('Enter a whole number from {0} to {1}.', i.min, i.max));
    return n;
  }
  if ((i.type === 'select' || i.type === 'choice') && Array.isArray(i.options)) {
    const o = i.options.find(x => String(x[0]) === String(v));
    if (!o) throw new Error(say('Not one of the choices'));
    return o[0];
  }
  if (i.type === 'toggle') return !!v;
  if (i.type === 'text') return String(v == null ? '' : v).trim().slice(0, i.maxLength || 200);
  return v;
}
/* A proxy of its own needs its server and its port (the program refuses "This proxy" without both): chosen without
   them, it is a draft here (ps.proxyDraft { host, port }), not saved; the server and the port are kept in it until both
   are there, then the three are saved together (one save: the changes of a moment go in one POST). Another choice drops
   the draft. */
const proxyManual = () => wantOf('network.proxy') === 'manual' || !!ps.proxyDraft;
/** "Proxy" chosen. */
function proxyChoose(i, v) {
  let value;
  try { value = coerce(i, v); } catch (e) { failNote(e.message); settingsChanged(); return; }
  const host = wantOf('network.proxyHost') || '', port = wantOf('network.proxyPort') || 0;
  if (value === 'manual' && (!host || !port)) { ps.proxyDraft = { host, port }; settingsChanged(); return; }
  ps.proxyDraft = null;
  putSetting(i.path, value);
}
/** The proxy's server or port: saved as any setting, or kept in the draft until both are there. */
function proxyPart(i, v) {
  let value;
  try { value = coerce(i, v); } catch (e) { failNote(e.message); settingsChanged(); return; }
  const d = ps.proxyDraft;
  if (!d) { putSetting(i.path, value); return; }
  d[i.path === 'network.proxyHost' ? 'host' : 'port'] = value;
  if (!d.host || !d.port) { settingsChanged(); return; }
  ps.proxyDraft = null;
  putSetting('network.proxyHost', d.host);
  putSetting('network.proxyPort', d.port);
  putSetting('network.proxy', 'manual');
}
/** The page's settings center, when the page has it. */
function centerOf() {
  const c = app && app.S && app.S.settings;
  return c && typeof c.addSection === 'function' && typeof c.mount === 'function' && typeof c.open === 'function' ? c : null;
}
/** The Settings view: the page's center in it with the program's sections, else the shell's own drawing of them. */
/** The Settings view comes into sight: the settings, the checks, the layouts, the service and a move are read again. */
function openSettingsView() {
  loadSettings();
  loadHealth().then(() => settingsChanged());
  loadLayouts();
  loadService();
  loadMove();
  loadArchive();
  api('/api/diagnostics', { seconds: 30 }).then(d => { ps.diag = d; settingsChanged(); }).catch(() => { ps.diag = null; });
  if (!ps.center) fbRender();
}
async function loadArchive() {
  try { ps.archive = await api('/api/archive', { seconds: 30 }); } catch (e) { ps.archive = null; }
  settingsChanged();
}
async function loadMove() {
  try { ps.move = await api('/api/data/move', { seconds: 15 }); ps.moveKnown = true; }
  catch (e) { if (e.status === 404) ps.moveKnown = false; }
  settingsChanged();
}
/** What the settings show of the instruments (their list, their states) changed: drawn again (the center gets the
    sections again: each instrument has its own controls). */
function settingsFollow() {
  if (mode !== 'shell' || online) return;
  // (and the backup's zip and the files it names: the backup's section shows them; the line of its check follows by
  // itself - liveBit - so that its Advanced part stays open)
  const b = state && state.backup;
  const sig = readers().map(i => i.key + ':' + i.state).join(',') + '|' + (b ? JSON.stringify([b.zip, b.skipped, b.damaged]) : '');
  if (sig === ps.sig) return;
  ps.sig = sig;
  if (ps.center) { addSections(); settingsChanged(); } else if (view === 'settings') fbRender();
}
/** The view the window opens with: the overview, or the view of last time (once, at the start, if the user has not
    moved on yet). */
let startViewDone = false;
function applyStartView() {
  if (startViewDone || mode !== 'shell' || !settings) return;
  startViewDone = true;
  const last = prefs.lastView;
  if (settings.general.startView === 'last' && view === 'overview' && ['analysis', 'experiments', 'bmg', 'layouts'].includes(last)) go(last);
}
function setUpSettings() {
  const c = centerOf();
  if (c) {
    try { c.mount(settingsView, { show: () => go('settings') }); ps.center = c; }
    catch (e) { console.error(e); ps.center = null; }
  }
  addSections();
}
/** The program's sections into the center (again when the instruments change: each has its own controls). */
function addSections() {
  if (!ps.center) return;
  for (const sec of programSections()) { try { ps.center.addSection(sec); } catch (e) { console.error(e); } }
}
/** Opens the settings (at a section or an item: "notifications", "program.backup.folder"). */
function openSettings(where) {
  if (mode !== 'shell' || online) return;
  if (ps.center) { try { ps.center.open(where || undefined); return; } catch (e) { console.error(e); } }
  go('settings');
  if (where) fbOpen(where);
}
/** The program's sections as the center takes them (page.md: S.settings.addSection). */
function programSections() {
  return X.PROGRAM_SECTIONS.map(sec => {
    const draw = SECTION_RENDER[sec.id];
    return { id: sec.id, title: sec.title, order: sec.order, icon: iconText(SECTION_ICONS[sec.id]), note: sec.note || undefined,
      words: X.settingWords([sec.title].concat(sec.items.map(i => i.label)), sec.id), items: sec.items.map(itemSpec),
      render: draw ? (box, ctx) => { try { draw(box, ctx || {}); } catch (e) { console.error(e); } } : undefined };
  });
}
/** An item of the table (live.js) as the center takes it: its value read and saved here. */
function itemSpec(i) {
  const spec = { id: i.id, label: i.label, desc: i.desc || undefined, type: i.type, scope: 'computer', words: X.settingWords([i.label, i.desc || ''], i.id) };
  for (const k of ['options', 'min', 'max', 'step', 'unit', 'placeholder', 'maxLength', 'button', 'wide', 'restart']) if (i[k] !== undefined) spec[k] = i[k];
  if (i.export === false || !i.path) spec.export = false;
  if (i.path) {
    spec.get = () => wantOf(i.path);
    spec.set = v => {
      let value;
      try { value = coerce(i, v); } catch (e) { failNote(e.message); settingsChanged(); return; }
      putSetting(i.path, value);
    };
    spec.def = X.settingDefault(i.path);
  }
  spec.disabled = () => itemBlocked(i);
  if (i.needs && i.needs.includes('.') && !['notify.events', 'notify.volume', 'notify.quiet'].includes(i.needs)) spec.when = () => !settings || ps.has.has(i.needs);
  const extra = ITEM_EXTRA[i.id];
  if (extra) Object.assign(spec, extra(i, spec));
  return spec;
}
/** What an item does besides reading and saving its value. */
const ITEM_EXTRA = {
  'program.closeAction': () => ({ desc: hostInfo().recordsHere ? en('This window records the instruments itself: exiting it stops the recording (it asks first). Closed to the tray, it goes on recording.') : undefined }),
  'program.openWindowAtSignIn': (i) => ({ disabled: () => itemBlocked(i) || (hostInfo().trayAtSignIn === 'off' ? say('Windows\' Startup apps have turned the program\'s icon off: turn it on under Windows Settings, Apps, Startup.') : '') }),
  'program.next.clear': () => ({ run: () => clearAllPlans(), disabled: () => (!settings ? say('Loading…') : Object.keys(wantOf('nextExperiment') || {}).length ? '' : say('No experiment is planned.')) }),
  'program.diskCriticalGB': (i, spec) => ({ set: v => {
    let n;
    try { n = coerce(i, v); } catch (e) { failNote(e.message); settingsChanged(); return; }
    if (n >= wantOf('data.diskWarnGB')) { failNote(say('The urgent limit must be lower than the warning ({0} GB).', wantOf('data.diskWarnGB'))); settingsChanged(); return; }
    putSetting(i.path, n);
  } }),
  'program.backup.enabled': (i, spec) => ({ disabled: () => itemBlocked(i) || (!wantOf('backup.folder') && !wantOf('backup.enabled') ? say('Choose the backup folder first.') : '') }),
  'program.backup.folder': () => ({ render: el => renderBackupFolder(el) }),
  'program.backup.every': (i) => ({ disabled: () => itemBlocked(i) || (!wantOf('backup.enabled') ? say('The automatic backup is off.') : '') }),
  'program.backup.afterRun': (i) => ({ disabled: () => itemBlocked(i) || (!wantOf('backup.enabled') ? say('The automatic backup is off.') : '') }),
  'program.notify.events': () => ({ render: el => renderNotifyTable(el) }),
  'program.notify.test': () => ({ run: () => beep(wantOf('notify.volume')) }),
  'program.notify.quiet.hours': (i) => ({ get: () => ({ from: wantOf('notify.quiet.from'), to: wantOf('notify.quiet.to') }), def: { from: '22:00', to: '07:00' },
    set: v => { if (v && X.isTime(v.from) && X.isTime(v.to)) { putSetting('notify.quiet.from', v.from); putSetting('notify.quiet.to', v.to); } },
    render: el => renderQuietHours(el), disabled: () => itemBlocked(i) || (!wantOf('notify.quiet.enabled') ? say('The quiet hours are off.') : '') }),
  'program.notify.quiet.errors': (i) => ({ disabled: () => itemBlocked(i) || (!wantOf('notify.quiet.enabled') ? say('The quiet hours are off.') : '') }),
  'program.notify.clear': () => ({ run: () => clearInbox(), disabled: () => (inbox().length ? '' : say('The list is empty.')) }),
  'program.update.frequency': (i) => ({ disabled: () => itemBlocked(i) || (wantOf('network.offline') ? say('Offline mode is on.') : !wantOf('update.autoCheck') ? say('The automatic check is off.') : '') }),
  'program.update.autoCheck': (i) => ({ disabled: () => itemBlocked(i) || (wantOf('network.offline') ? say('Offline mode is on.') : '') }),
  'program.update.skipped': () => ({ render: el => renderSkipped(el) }),
  'program.network.proxyHost': (i) => ({ when: proxyManual, get: () => (ps.proxyDraft ? ps.proxyDraft.host : wantOf(i.path)), set: v => proxyPart(i, v) }),
  'program.network.proxyPort': (i) => ({ when: proxyManual, get: () => (ps.proxyDraft ? ps.proxyDraft.port : wantOf(i.path)), set: v => proxyPart(i, v) }),
  'program.network.proxy': (i) => ({ disabled: () => itemBlocked(i) || (wantOf('network.offline') ? say('Offline mode is on.') : ''),
    get: () => (ps.proxyDraft ? 'manual' : wantOf(i.path)), set: v => proxyChoose(i, v) }),
  'program.log.open': () => ({ run: () => openProgramFile('logs') }),
  'program.settingsFile': () => ({ run: () => openProgramFile('settings') }),
  'program.privacy.clearRecent': () => ({ when: () => !!host(), run: () => { tellHost({ cmd: 'clearRecent' }); toast(say('The recent files of this window were cleared.')); } })
};
/** Rows the search of the center finds (page.md: data-set-item, data-find), in a section's own drawing. */
const findable = (el, id, labels, more) => { el.setAttribute('data-set-item', id); el.setAttribute('data-find', X.settingWords(labels, more)); return el; };
/** A text field saved when it is left (or with Enter), not with every key; Escape puts back what is saved. */
function commitField(input, save) {
  let was = input.value;
  input.addEventListener('focus', () => { was = input.value; });
  input.addEventListener('keydown', e => {
    if (e.key === 'Enter') { e.preventDefault(); input.blur(); }
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); input.value = was; input.blur(); }
  });
  input.addEventListener('change', () => { if (input.value !== was) { was = input.value; save(input.value); } });
  return input;
}

/* ---------- the sections' own drawings ---------- */
const SECTION_RENDER = {
  window: box => {
    if (hostInfo().trayAtSignIn === 'off') box.append(h('p', { cls: 'saa-why', translate: 'no' }, say('The program\'s icon in the taskbar does not start with Windows (turned off under Windows Settings, Apps, Startup): Windows notifications come only while the window is open.')));
    if (hostInfo().recordsHere) box.append(h('p', { cls: 'hint', translate: 'no' }, say('This is the portable edition: the window itself records the instruments. Keep it open, or closed to the tray, while an experiment measures.')));
  },
  instruments: box => renderInstrumentSettings(box),
  next: box => renderNextPlans(box),
  data: box => renderDataFolder(box),
  backup: box => renderBackupStatus(box),
  updates: box => renderUpdateStatus(box),
  service: box => renderService(box),
  support: box => renderSupport(box)
};
/** The keys of the instruments the settings speak of: those found on this PC, then any other the settings name. */
function settingKeys() {
  const keys = readers().map(i => i.key), s = ps.want || settings || {};
  for (const k of Object.keys(s.instruments || {}).concat(Object.keys(s.nextExperiment || {}))) if (!keys.includes(k)) keys.push(k);
  return keys;
}
/** The plain name of an instrument ("Reader 2", "PCR instrument"), before any name on screen. */
function plainName(key) {
  const n = X.reader(key).n;
  return n ? (n === 'P' ? say('PCR instrument') : /^P\d/.test(String(n)) ? 'PCR ' + String(n).slice(1) : say('Reader {0}', n)) : key;
}
const instHead = key => {
  const inst = readerOf(key);
  return h('div', { cls: 'saa-set-inst-head', translate: 'no' }, h('span', { cls: 'saa-badge', 'data-s': inst ? inst.state : '' }, badge(key)), h('b', null, plainName(key)),
    h('span', { cls: 'hint' }, inst ? [subtitle(inst), X.stateText(inst)].filter(Boolean).join(' · ') : say('Not found on this PC now')));
};
/** Each instrument: its name on screen, whether it is recorded, how often its data are read. */
function renderInstrumentSettings(box) {
  const keys = settingKeys();
  if (!keys.length) { box.append(emptyState(say('{0} was not found on this PC: only imported data can be analysed.', X.ME.instruments), [[say('Check this PC'), () => openSettings('support')]])); return; }
  const may = !itemBlocked({ needs: 'instruments.record' });
  for (const key of keys) {
    const inst = readerOf(key), entry = (wantOf('instruments') || {})[key] || { displayName: '', record: true, readSeconds: 0 }, plain = plainName(key);
    const measuring = !!(inst && inst.state === 'measuring');
    const name = commitField(h('input', { type: 'text', value: entry.displayName || '', maxlength: '60', placeholder: plain, 'aria-label': say('{0}: {1}', plain, say('Name on screen')) }),
      v => putSetting('instruments.' + key + '.displayName', v.trim()));
    const record = h('input', { type: 'checkbox', checked: entry.record !== false, disabled: !may || (measuring && entry.record !== false),
      'aria-label': say('{0}: {1}', plain, say('Record this instrument')), onchange: () => setRecord(key, record) });
    const every = h('select', { 'aria-label': say('{0}: {1}', plain, say('Read its data')), disabled: !may, translate: 'no',
      onchange: () => putSetting('instruments.' + key + '.readSeconds', Number(every.value)) },
      [0, 1, 2, 3, 5, 10, 30, 60].map(n => h('option', { value: String(n), selected: (entry.readSeconds || 0) === n }, n ? say('every {0} s', n) : say('Automatically (as fast as the program can)'))));
    const row = (label, control, note) => h('div', { cls: 'saa-set-row' }, h('span', { cls: 'saa-set-row-label' }, label), h('span', { cls: 'saa-set-row-control' }, control), note || null);
    box.append(findable(h('div', { cls: 'saa-set-inst', translate: 'no' }, instHead(key),
      row(say('Name on screen'), name),
      row(say('Record this instrument'), h('label', { cls: 'chk' }, record, h('span', { translate: 'no' }, entry.record !== false ? say('On') : say('Off'))),
        measuring ? h('span', { cls: 'hint', translate: 'no' }, say('Measuring now: it can be turned off once this run has ended.'))
          : !may ? h('span', { cls: 'hint', translate: 'no' }, say('This needs a newer version of the program.')) : null),
      row(say('Read its data'), every)), 'program.instruments.' + key, [plain, key, 'Name on screen', 'Record this instrument', 'Read its data', 'Instruments'], entry.displayName));
  }
}
/** Turning the recording of an instrument off asks first (its new runs are not recorded); on again at once. */
async function setRecord(key, box) {
  const on = box.checked, plain = plainName(key);
  if (!on) {
    const yes = await confirmDialog(say('Stop recording this instrument'), [say('{0}: its new experiments are not recorded and do not appear in the overview until recording is turned on again.', plain),
      say('Experiments recorded so far stay as they are.')], say('Stop recording'));
    if (!yes) { box.checked = true; return; }
  }
  putSetting('instruments.' + key + '.record', on);
}
/** The next experiment of each instrument: its name and plate layout (used once, by the next run that starts). */
function renderNextPlans(box) {
  const keys = settingKeys(), layouts = layoutList || [];
  if (!keys.length) { box.append(h('p', { cls: 'hint', translate: 'no' }, say('{0} was not found on this PC: only imported data can be analysed.', X.ME.instruments))); return; }
  for (const key of keys) {
    const next = (wantOf('nextExperiment') || {})[key] || { name: '', layoutId: '' }, plain = plainName(key);
    const put = (k, v) => putSetting('nextExperiment.' + key, Object.assign({ name: '', layoutId: '' }, (wantOf('nextExperiment') || {})[key], { [k]: v }));
    const name = commitField(h('input', { type: 'text', value: next.name || '', maxlength: '120', placeholder: say('Name (optional)'), 'aria-label': say('{0}: {1}', plain, say('Name of the next experiment')) }), v => put('name', v.trim()));
    const pick = h('select', { 'aria-label': say('{0}: {1}', plain, say('Plate layout for the next experiment')), translate: 'no', onchange: () => put('layoutId', pick.value) },
      h('option', { value: '' }, say('No layout')), layouts.map(l => h('option', { value: l.id, selected: l.id === next.layoutId }, l.name || l.id)));
    const clear = next.name || next.layoutId ? dataButton(say('Remove the plan'), () => putSetting('nextExperiment.' + key, null), 'sm ghost') : null;
    box.append(findable(h('div', { cls: 'saa-set-inst', translate: 'no' }, instHead(key),
      h('div', { cls: 'saa-set-row' }, h('span', { cls: 'saa-set-row-label' }, say('Next experiment')), h('span', { cls: 'saa-set-row-control saa-field-row' }, name, pick, clear))),
      'program.next.' + key, [plain, key, 'Next experiment', 'Plate layout for the next experiment'], next.name));
  }
  if (!layouts.length) box.append(h('p', { cls: 'hint' }, h('span', null, say('No plate layout has been saved yet.')), ' ', dataButton(say('Make a plate layout'), () => go('layouts'), 'sm ghost')));
}
async function clearAllPlans() {
  const plans = wantOf('nextExperiment') || {}, keys = Object.keys(plans);
  if (!keys.length) return;
  const yes = await confirmDialog(say('Clear all plans'), [say('These plans for the next experiments are cleared:')].concat(keys.map(k => '• ' + plainName(k) + ': ' + X.nextText(plans[k], layoutList))), say('Clear all plans'));
  if (yes) putSetting('nextExperiment', {});
}
/** The data folder: where it is, how much room is left; open it; move the experiments to another place. */
function renderDataFolder(box) {
  const hl = health || {}, mv = ps.move;
  box.append(h('div', { cls: 'saa-set-block', translate: 'no' },
    h('div', { cls: 'saa-kv', translate: 'no' },
      h('span', null, say('Data folder')), h('code', { cls: 'saa-path' }, String(hl.dataFolder || '—')),
      h('span', null, say('Experiments')), h('code', { cls: 'saa-path' }, experimentsFolder() || '—'),
      h('span', null, say('Free space')), h('b', null, fin(hl.freeBytes) ? X.bytesText(hl.freeBytes) : '—')),
    h('p', { cls: 'hint' }, say('Experiments holds your files; System is the program\'s own (records, logs, settings).')),
    h('div', { cls: 'saa-card-actions' }, dataButton(say('Open data folder'), () => openFolder('')),
      ps.moveKnown === false ? null : dataButton(say('Move the data folder…'), () => moveWizard(), 'sm'))));
  if (ps.moveKnown === false) box.append(h('p', { cls: 'hint', translate: 'no' }, say('Moving the data folder needs a newer version of the program.')));
  // the archive: the months packed, the months that wait and why
  const ar = ps.archive;
  if (ar && (ar.enabled || (Array.isArray(ar.months) && ar.months.length))) {
    const held = Array.isArray(ar.held) ? ar.held : [], months = Array.isArray(ar.months) ? ar.months : [], last = X.stampMs(ar.lastAt);
    box.append(findable(h('div', { cls: 'saa-set-block', translate: 'no' }, h('h3', null, say('Archived months')),
      h('p', { cls: 'hint' }, [say('{0:month} packed, {1:experiment}.', months.length, months.reduce((n, m) => n + (Number(m.count) || 0), 0)), fin(last) ? say('Last looked {0}.', X.clockText(last, Date.now())) : ''].filter(Boolean).join(' ')),
      held.length ? h('ul', { cls: 'saa-plain' }, held.slice(0, 12).map(x => h('li', null, String(x.month || '') + ': ' + String((inChinese() ? x.reasonZh || x.reason : x.reason || x.reasonZh) || '')))) : null,
      h('div', { cls: 'saa-card-actions' }, dataButton(say('Show the archived experiments'), () => go('experiments'), 'sm ghost'))),
    'program.archive', ['Archive', 'Archive old experiments']));
  }
  // the folder of before, kept after a move until the user deletes it
  if (mv && mv.oldFolder) {
    box.append(h('div', { cls: 'saa-set-block saa-note', translate: 'no' },
      h('p', null, say('The data folder was moved. The old folder is still there: {0}. Once everything is in its new place, it can be deleted.', mv.oldFolder)),
      h('div', { cls: 'saa-card-actions' }, dataButton(say('Show the old folder'), () => openPath(mv.oldFolder), 'sm'),
        dataButton(say('Delete the old folder…'), () => deleteOldFolder(mv.oldFolder), 'sm ghost'))));
  }
}
/** "Delete the old folder…": for good, after a question that says so (POST /api/data/move/delete-old). */
async function deleteOldFolder(folder) {
  if (readers().some(i => i.state === 'measuring')) { failNote(say('An experiment is measuring: the old folder can be deleted once it has ended.')); return; }
  const yes = await confirmDialog(say('Delete the old data folder'), [say('{0} is deleted for good: it does not go to the Recycle Bin and cannot be brought back.', folder),
    say('Delete it only once you have opened experiments from the new place.')], say('Delete for good'));
  if (!yes) return;
  try {
    await api('/api/data/move/delete-old', { method: 'POST', body: { folder, confirm: true }, seconds: 300 });
    toast(say('The old data folder was deleted.'));
    loadMove();
  } catch (e) { failNote(say('The old folder could not be deleted: {0}', e.message), e); }
}
/** The backup folder: a field (saved when it is left) and Choose… (the window's folder dialog); a warning when it is
    on the disk of the data. */
function renderBackupFolder(el) {
  const folder = wantOf('backup.folder') || '';
  const input = commitField(h('input', { type: 'text', value: folder, maxlength: '260', placeholder: SAMPLE_BACKUP, 'aria-label': say('Backup folder') }), v => putSetting('backup.folder', v.trim()));
  const same = !!(folder && health && health.dataFolder && X.sameDisk(folder, health.dataFolder));
  el.append(...[h('span', { cls: 'saa-field-row' }, input, host() ? dataButton(say('Choose…'), () => tellHost({ cmd: 'pickBackupFolder', path: folder }), 'sm') : null),
    same ? h('p', { cls: 'saa-err', role: 'status' }, say('The backup folder is on the same disk as the data: if that disk fails, both are lost. Choose another disk, a USB disk or a network folder.')) : null].filter(Boolean));
}
// (folders as examples in empty fields: the same in every language)
const SAMPLE_BACKUP = 'E:' + String.fromCharCode(92) + 'Backup', SAMPLE_DATA = 'E:' + String.fromCharCode(92) + 'PlateKineticsLive-data';
/** What the backup came to, and its actions: back up now, restore (a preview of what is in it first). */
function renderBackupStatus(box) {
  const st = state && state.backup;
  const line = h('p', { cls: 'hint', translate: 'no', role: 'status' }, X.backupLine(st, inChinese()));
  liveBit(line, () => X.backupLine(state && state.backup, inChinese()));
  // everything as one zip file (a program that has it: the one with "backup.every"); how far it is
  const zipOn = ps.has.has('backup.every'), zip = h('p', { cls: 'hint', translate: 'no', role: 'status' }, zipLine(st && st.zip));
  liveBit(zip, () => zipLine(state && state.backup && state.backup.zip));
  // the files the last backup left out (not complete experiment files) and the copies found damaged, by name
  const named = (count, list, title) => (count > 0 ? h('details', { cls: 'saa-recent-log', translate: 'no' }, h('summary', null, title),
    h('pre', { cls: 'saa-path' }, (Array.isArray(list) ? list : []).map(String).join(LF) + (count > (Array.isArray(list) ? list.length : 0) ? LF + '…' : ''))) : null);
  const skipped = st ? named(st.skippedCount, st.skipped, say('Not backed up ({0}): not complete experiment files (damaged, half written, or changed by another program)', st.skippedCount)) : null;
  const damaged = st ? named(st.damagedCount, st.damaged, say('Damaged copies in the backup ({0}): this PC has no complete file to make them again', st.damagedCount)) : null;
  // the check of every copy (a program that has it: its status has "checkedAt"), rarely needed: under Advanced
  const checkOn = !!(st && 'checkedAt' in st), check = h('p', { cls: 'hint', translate: 'no', role: 'status' }, X.backupCheckLine(st));
  liveBit(check, () => X.backupCheckLine(state && state.backup));
  box.append(findable(h('div', { cls: 'saa-set-block', translate: 'no' }, h('h3', null, say('Last backup')), line, zipOn ? zip : null, skipped, damaged,
    h('div', { cls: 'saa-card-actions' },
      dataButton(say('Back up now'), () => backupNow(), 'sm'),
      dataButton(say('Restore from backup…'), () => restoreFromBackup(), 'sm'),
      zipOn ? dataButton(say('Save everything as one zip file…'), () => zipBackup(), 'sm ghost') : null)),
    'program.backup.now', ['Back up now', 'Restore from backup', 'Backup', 'Save everything as one zip file']),
  ...(checkOn ? [findable(h('details', { cls: 'saa-set-block saa-recent-log', translate: 'no' }, h('summary', null, say('Advanced')),
    h('p', { cls: 'hint' }, say('Every copy in the backup is read again and compared with its checksum; a copy that is not right is made again from the file. The backup does this by itself once a week, when no experiment is measuring.')),
    check, h('div', { cls: 'saa-card-actions' }, dataButton(say('Check the backup now'), () => checkBackup(), 'sm'))),
  'program.backup.check', ['Check the backup now', 'Backup'], 'checksum verify')] : []));
}
/** How far the zip of everything is (/api/state backup.zip: { state: idle | running | done | failed, done, total, file,
    message, messageZh }); '' when there is none. */
function zipLine(z) {
  if (!z || typeof z !== 'object' || !z.state || z.state === 'idle') return '';
  if (z.state === 'running') return say('Packing the zip file… {0} of {1}', z.done || 0, z.total || '?');
  if (z.state === 'failed') return say('The zip file could not be made: {0}', String((inChinese() ? z.messageZh || z.message : z.message || z.messageZh) || ''));
  return z.file ? say('Zip file made: {0}', z.file) : '';
}
/** Everything (experiments, layouts, settings) as one zip file in a folder the user chooses: the window's folder dialog
    first, then POST /api/backup/zip; its progress is in /api/state's backup.zip. */
function zipBackup() {
  const go2 = folder => api('/api/backup/zip', { method: 'POST', body: { folder }, seconds: 30 })
    .then(() => { toast(say('The zip file is being made in {0}.', folder), 5000); setTimeout(poll, 1500); })
    .catch(e => failNote(e.status === 404 ? say('This needs a newer version of the program.') : say('The zip file could not be made: {0}', e.message), e));
  if (host()) { picks.zip = p => { delete picks.zip; go2(p); }; tellHost({ cmd: 'pickFolder', purpose: 'zip', path: '' }); return; }
  askText(say('Save everything as one zip file'), say('Folder'), '', say('Save')).then(folder => { if (folder) go2(folder); });
}
/** The notifications: for each group of events a message in the window, a Windows notification, a sound. */
function renderNotifyTable(el) {
  const events = wantOf('notify.events') || {}, off = !!itemBlocked({ needs: 'notify.events' });
  const head = h('div', { cls: 'saa-ntable-row saa-ntable-head' }, h('span', null, say('Event')), h('span', null, say('In this window')), h('span', null, say('Windows notification')), h('span', null, say('Sound')));
  const rows = X.NOTIFY_GROUPS.map(g => {
    const ch = events[g] || {};
    const box = (k, label) => h('input', { type: 'checkbox', checked: !!ch[k], disabled: off, 'aria-label': say('{0}: {1}', say(X.NOTIFY_LABELS[g]), say(label)),
      onchange: e => putSetting('notify.events.' + g, Object.assign({}, (wantOf('notify.events') || {})[g], { [k]: e.target.checked })) });
    return findable(h('div', { cls: 'saa-ntable-row' }, h('span', null, h('b', null, say(X.NOTIFY_LABELS[g])), X.NOTIFY_NOTES[g] ? h('em', { cls: 'hint' }, say(X.NOTIFY_NOTES[g])) : null),
      h('span', null, box('inApp', 'In this window')), h('span', null, box('system', 'Windows notification')), h('span', null, box('sound', 'Sound'))),
    'program.notify.' + g, [X.NOTIFY_LABELS[g], X.NOTIFY_NOTES[g], 'Notifications']);
  });
  el.append(...[h('div', { cls: 'saa-ntable', translate: 'no', role: 'group', 'aria-label': say('What to tell, and how') }, head, ...rows),
    edition() === 'installed' ? h('p', { cls: 'hint' }, say('Windows notifications and their sound come from the program\'s icon in the taskbar, also when this window is closed.')) : null].filter(Boolean));
}
function renderQuietHours(el) {
  const on = !!wantOf('notify.quiet.enabled') && !itemBlocked({ needs: 'notify.quiet' });
  const time = (path, label) => {
    const input = h('input', { type: 'time', value: wantOf(path) || '', disabled: !on, 'aria-label': label, step: '60' });
    input.addEventListener('change', () => { if (X.isTime(input.value)) putSetting(path, input.value); });
    return input;
  };
  el.append(h('span', { cls: 'saa-field-row saa-times-row', translate: 'no' }, time('notify.quiet.from', say('Quiet from')), h('span', null, say('until')), time('notify.quiet.to', say('Quiet until'))));
}
function renderSkipped(el) {
  const list = wantOf('update.skipped') || [];
  if (!list.length) { el.append(h('span', { cls: 'hint', translate: 'no' }, say('No version is skipped.'))); return; }
  el.append(h('span', { cls: 'saa-field-row', translate: 'no' }, list.map(v => h('span', { cls: 'saa-tag' }, 'v' + v)),
    dataButton(say('Offer them again'), () => putSetting('update.skipped', []), 'sm ghost')));
}
/** Updates: check now, and what the last check came to (the program's window only). */
function renderUpdateStatus(box) {
  if (!updating()) { box.append(h('p', { cls: 'hint' }, say('Updates are checked and installed in the program\'s window.'))); return; }
  const last = X.stampMs(upd.lastCheck || (settings && settings.update ? settings.update.lastCheck : ''));
  const offline = !!wantOf('network.offline');
  const check = dataButton(say('Check for updates'), () => checkUpdates(), 'sm');
  check.disabled = offline;
  const line = h('span', { cls: 'hint saa-update-line', translate: 'no', role: 'status' }, offline ? say('Offline mode is on.') : updateLineText());
  liveBit(line, () => (wantOf('network.offline') ? say('Offline mode is on.') : updateLineText()));
  box.append(findable(h('div', { cls: 'saa-set-block', translate: 'no' }, h('div', { cls: 'saa-card-actions' }, check, line),
    fin(last) ? h('p', { cls: 'hint', translate: 'no' }, say('Last checked {0}', X.clockText(last, Date.now()))) : null), 'program.update.now', ['Check for updates', 'Updates']));
}
/** The background service: how it runs, since when, and Restart (the window asks Windows for the administrator). */
function renderService(box) {
  const s = ps.service, verbose = settings && settings.log && settings.log.level === 'verbose' ? X.stampMs(settings.log.verboseUntil) : NaN;
  if (fin(verbose)) box.append(h('p', { cls: 'hint', translate: 'no' }, say('Detailed until {0}; then normal again.', X.clockText(verbose, Date.now()))));
  const lines = [];
  if (!s) lines.push(h('p', { cls: 'hint', translate: 'no' }, ps.serviceError ? say('The state of the service could not be read: {0}', ps.serviceError) : edition() === 'portable' ? say('The portable edition has no background service: this window records.') : say('Loading…')));
  else {
    const since = X.stampMs(s.since), start = s.lastStart && X.stampMs(s.lastStart.at);
    lines.push(h('div', { cls: 'saa-kv', translate: 'no' },
      h('span', null, say('Background service')), h('b', { cls: 'saa-svc', 'data-svc': String(s.status || '') }, serviceText(s.status)),
      fin(since) ? h('span', null, say('Since')) : null, fin(since) ? h('span', null, X.clockText(since, Date.now())) : null,
      fin(start) ? h('span', null, say('Last start')) : null, fin(start) ? h('span', null, [X.clockText(start, Date.now()), startText(s.lastStart.how || (s.lastStart.afterCrash ? 'crash-restart' : ''))].filter(Boolean).join(' · ')) : null));
  }
  const restart = dataButton(say('Restart the service…'), () => restartService(), 'sm');
  restart.disabled = !host() || !!(s && s.canRestart === false);
  box.append(findable(h('div', { cls: 'saa-set-block', translate: 'no' }, h('h3', null, say('Background service')), ...lines,
    h('div', { cls: 'saa-card-actions' }, restart, dataButton(say('Read again'), () => loadService(true), 'sm ghost')),
    !host() ? h('p', { cls: 'hint' }, say('The service is restarted from the program\'s window.')) : null), 'program.service', ['Background service', 'Restart the service', 'Service and logs']));
}
const SERVICE_STATES = { running: say('Running'), stopped: say('Stopped'), starting: say('Starting'), stopping: say('Stopping'), none: say('Not installed') };
const serviceText = st => (SERVICE_STATES[st] ? say(SERVICE_STATES[st]) : String(st || '—'));
const STARTS = { normal: say('with Windows'), 'crash-restart': say('after a fault (restarted by Windows)'), update: say('after an update'), user: say('restarted by a user') };
const startText = how => (STARTS[how] ? say(STARTS[how]) : String(how || ''));
async function loadService(again) {
  if (online) return;
  try { ps.service = await api('/api/service', { seconds: 15 }); ps.serviceError = ''; if (ps.service && typeof ps.service.canRestart === 'boolean') ps.canRestart = ps.service.canRestart; }
  catch (e) { ps.service = null; ps.serviceError = e.status === 404 ? say('This needs a newer version of the program.') : e.message; }
  if (again || view === 'settings') settingsChanged();
}
/** Whether this window can restart the background service: the installed edition's window (the portable edition has no
    service: its window records), unless the service said that it cannot be (kept from when it last answered). */
const canRestartService = () => !online && !!host() && edition() === 'installed' && ps.canRestart !== false;
async function restartService() {
  const measuring = readers().filter(i => i.state === 'measuring').map(i => title(i));
  const yes = await confirmDialog(say('Restart the service'), [say('The background service stops and starts again: the recording pauses for about 10 seconds and loses nothing (missed readings are read back from the instrument software\'s files).'),
    measuring.length ? say('Measuring now: {0}.', measuring.join(', ')) : '', say('Windows asks for an administrator\'s permission.')].filter(Boolean), say('Restart the service'));
  if (yes) tellHost({ cmd: 'restartService' });
}
/** The window's answer to restartService. */
function serviceRestarted(m) {
  if (m.ok) { toast(say('The service was restarted.'), 4000); setTimeout(() => loadService(true), 3000); }
  else if (!m.cancelled) failNote(say('The service could not be restarted: {0}', (inChinese() ? m.errorZh || m.error : m.error || m.errorZh) || ''));
}
/** This PC and support: the checks, the versions, the support file. */
function renderSupport(box) {
  const zh = inChinese();
  box.append(findable(h('div', { cls: 'saa-set-block', translate: 'no' }, h('h3', null, say('Checks of this PC')),
    health ? h('ul', { cls: 'saa-checklist', translate: 'no' }, X.checkLines(health, zh).map(c => h('li', { 'data-ok': c.ok ? '1' : '0' }, icon(c.ok ? 'check' : 'alert'), h('span', null, c.text))))
      : h('p', { cls: 'hint', translate: 'no' }, say('The checks could not be read.')),
    h('div', { cls: 'saa-card-actions' }, dataButton(say('Check again'), async () => { await loadHealth(); settingsChanged(); }, 'sm'))), 'program.checks', ['Checks of this PC', 'disk space data folder']),
  findable(h('div', { cls: 'saa-set-block', translate: 'no' }, h('h3', null, say('Program versions')), versionsList()), 'program.versions', ['Program versions', 'version']),
  ...(ps.diag && Array.isArray(ps.diag.recentProblems) && ps.diag.recentProblems.length ? [findable(h('details', { cls: 'saa-set-block saa-recent-log', translate: 'no' }, h('summary', null, say('The last warnings and errors of the log ({0})', ps.diag.recentProblems.length)),
    h('pre', { cls: 'saa-path' }, ps.diag.recentProblems.slice(-20).map(l => typeof l === 'string' ? l : JSON.stringify(l)).join(LF))), 'program.log.recent', ['log warnings errors'])] : []),
  findable(h('div', { cls: 'saa-set-block', translate: 'no' }, h('h3', null, say('Support')),
    h('p', { cls: 'hint' }, say('A file for whoever helps you: the program\'s logs, versions, settings and checks. Unless you tick the box it holds no experiment data. Nothing is sent anywhere: you pass the file on yourself.')),
    h('label', { cls: 'chk saa-check' }, ps.withData = h('input', { type: 'checkbox' }), h('span', null, say('Include the experiment files (larger; holds your data)'))),
    h('div', { cls: 'saa-card-actions' }, dataButton(say('Save a support file…'), () => supportBundle(), 'sm'))), 'program.supportFile', ['Support', 'Save a support file', 'logs help zip']));
}
/** Opens the log folder or the settings file: the program's window does it; else the program shows it (or its place). */
async function openProgramFile(which) {
  if (host()) { tellHost({ cmd: which === 'logs' ? 'openLogFolder' : 'openSettingsFile' }); return; }
  try { await api('/api/open-folder?which=' + which); }
  catch (e) {
    if (e.status !== 409) { failNote(say('The folder could not be opened: {0}', e.message), e); return; }
    const place = which === 'logs' ? (health && health.logFolder) || '' : (health && health.settingsFile) || '';
    dialog(say('Data folder'), [h('p', { translate: 'no' }, say('Explorer cannot be opened from here. The location is:')), h('p', { cls: 'saa-path', translate: 'no' }, place || '—')], shut => [dataButton(say('Close'), shut)]);
  }
}
/** The old data folder after a move ("Show the old folder"): the window opens it - the folder the program knows of
    itself, not a path of the page - and says when it is gone; a window of before (it opens only files of Experiments)
    or none: the place is shown, to be found by hand. */
async function openPath(path) {
  if (host() && hostInfo().oldDataFolder) {
    try {
      const got = await askHost({ cmd: 'openOldDataFolder' }, 'oldDataFolderOpened', '', 30);
      if (got && got.ok) return;
      const why = got ? String((inChinese() ? got.errorZh || got.error : got.error || got.errorZh) || '') : '';
      if (why) { failNote(why); return; }
    } catch (e) { /* no answer: the place is shown */ }
  }
  dialog(say('Data folder'), [h('p', { cls: 'saa-path', translate: 'no' }, path)], shut => [dataButton(say('Close'), shut)]);
}
/** Texts of the settings that change while they are shown (the backup's line, the check for updates): set again by
    render() while they are on the screen. */
const liveBits = new Set();
function liveBit(el, text) { liveBits.add({ el, text }); }
function renderLiveBits() {
  for (const b of liveBits) { if (!b.el.isConnected) { liveBits.delete(b); continue; } try { setText(b.el, b.text()); } catch (e) { liveBits.delete(b); } }
}

/* ---------- moving the data folder to another place (P 5.5): a wizard ---------- */
/** Choose a place, check its room and rights (POST /api/data/move/check), copy and check every copy (POST /api/data/move,
    its progress GET /api/data/move), switch (the service starts again there); the old folder stays until the user
    deletes it. Not while an experiment is measuring (the program refuses too). */
async function moveWizard() {
  const measuring = () => readers().some(i => i.state === 'measuring');
  const path = h('input', { type: 'text', cls: 'saa-wide-input', maxlength: '240', placeholder: SAMPLE_DATA, 'aria-label': say('New place of the data folder') });
  const result = h('div', { cls: 'saa-move-check', translate: 'no', role: 'status' });
  const progress = h('div', { cls: 'saa-move-progress', translate: 'no', hidden: true }, h('div', { cls: 'saa-bar' }, h('i')), h('p', { cls: 'hint' }));
  let checked = null, close = null, timer = 0, startButton = null, checkButton = null, cancelButton = null;
  const busyNow = () => !!(ps.move && /^(copying|verifying|switching)$/.test(ps.move.state));
  const drawButtons = () => {
    if (startButton) startButton.disabled = !checked || !checked.ok || measuring() || busyNow();
    if (checkButton) checkButton.disabled = busyNow();
    if (cancelButton) show(cancelButton, busyNow());
  };
  const words = p => String((inChinese() ? p.zh || p.messageZh || p.en || p.message : p.en || p.message || p.zh || p.messageZh) || '');
  const check = async () => {
    checked = null;
    result.replaceChildren(h('p', { cls: 'hint' }, say('Checking…')));
    try {
      checked = await api('/api/data/move/check', { method: 'POST', body: { folder: path.value.trim() }, seconds: 120 });
      const lines = [];
      if (checked.target) lines.push(say('The data go to {0}.', checked.target));
      if (fin(checked.free)) lines.push(say('Free there: {0}; needed: {1}.', X.bytesText(checked.free), X.bytesText(checked.size || 0)));
      const problems = (Array.isArray(checked.problems) ? checked.problems : []).map(words).filter(Boolean);
      result.replaceChildren(...[...lines.map(t => h('p', { cls: 'hint' }, t)), ...problems.map(t => h('p', { cls: 'saa-err' }, t)),
        checked.ok ? h('p', { cls: 'saa-ok' }, say('The place can be used.')) : null,
        checked.ok && measuring() ? h('p', { cls: 'saa-why' }, say('An experiment is measuring: the move can start once it has ended.')) : null].filter(Boolean));
    } catch (e) { result.replaceChildren(h('p', { cls: 'saa-err' }, e.status === 404 ? say('This needs a newer version of the program.') : say('The place could not be checked: {0}', e.message))); }
    drawButtons();
  };
  const follow = async () => {
    clearTimeout(timer);
    try { ps.move = await api('/api/data/move', { seconds: 15 }); } catch (e) { /* the service starts again after a move: asked again */ }
    const m = ps.move || {};
    show(progress, !!m.state && m.state !== 'idle');
    const part = fin(m.bytes) && m.bytes > 0 ? m.bytesDone / m.bytes : fin(m.files) && m.files > 0 ? m.filesDone / m.files : 0;
    progress.querySelector('i').style.width = Math.round(Math.max(0, Math.min(1, part)) * 100) + '%';
    setText(progress.querySelector('p'), moveText(m));
    drawButtons();
    if (busyNow()) timer = setTimeout(follow, 1000);
    else if (m.state === 'done') { setTimeout(() => { loadHealth().then(() => settingsChanged()); files.at = 0; }, 12000); }
  };
  const start = async () => {
    if (measuring()) { failNote(say('An experiment is measuring: the move can start once it has ended.')); return; }
    const yes = await confirmDialog(say('Move the data folder'), [say('The data folder is copied to {0} and every copy is checked; then the program uses the new place.', checked.target || path.value.trim()),
      say('When it switches, the recording pauses for about 10 seconds (missed readings are caught up). The old folder is kept until you delete it.')], say('Move'));
    if (!yes) return;
    try { await api('/api/data/move', { method: 'POST', body: { folder: path.value.trim() }, seconds: 60 }); follow(); }
    catch (e) { failNote(say('The move could not start: {0}', e.message), e); }
  };
  path.addEventListener('input', () => { checked = null; result.replaceChildren(); drawButtons(); });
  picks.dataMove = p => { path.value = p; check(); };
  ps.moveOpen = true;
  close = dialog(say('Move the data folder'), [
    h('p', { cls: 'hint', translate: 'no' }, say('Choose a folder on another disk of this PC with enough room (not a network folder or a USB disk). The data folder is copied there and checked; only then does the program use the new place. The old folder is kept until you delete it.')),
    h('label', { cls: 'saa-field', translate: 'no' }, h('span', null, say('New place')), h('span', { cls: 'saa-field-row' }, path, host() ? dataButton(say('Choose…'), () => tellHost({ cmd: 'pickFolder', purpose: 'dataMove', path: path.value }), 'sm') : null)),
    result, progress],
  shut => [button(en('Close'), shut),
    checkButton = dataButton(say('Check the place'), () => check(), 'sm'),
    cancelButton = h('button', { cls: 'btn', type: 'button', translate: 'no', onclick: () => { if (busyNow()) api('/api/data/move/cancel', { method: 'POST', body: {} }).then(follow).catch(e => failNote(e.message, e)); }, hidden: true }, say('Cancel the move')),
    startButton = dataButton(say('Move'), () => start(), 'primary')], () => { clearTimeout(timer); delete picks.dataMove; ps.moveOpen = false; loadMove(); }, true);
  drawButtons();
  follow();
  return close;
}
const MOVE_STATES = { copying: en('Copying {0} of {1} files…'), verifying: en('Checking the copies…'), switching: en('Switching to the new place…'), cancelled: en('The move was cancelled: the old place is used as before.') };
function moveText(m) {
  if (!m || !m.state) return '';
  if (m.state === 'copying') return say(MOVE_STATES.copying, m.filesDone || 0, m.files || '?');
  if (m.state === 'done') return say('Done: the program uses {0} now. The background service starts again there in about 10 seconds.', m.to || m.current || '');
  if (m.state === 'failed') return say('The move failed: {0}. The old place is used as before.', (inChinese() ? m.messageZh || m.message : m.message || m.messageZh) || '');
  return MOVE_STATES[m.state] ? say(MOVE_STATES[m.state]) : '';
}
/** The folders the window's dialog chose ({ cmd: 'folderPicked', purpose, path }): purpose -> what takes it. */
const picks = {};

/* ---------- the shell's own drawing of the sections (a page without the settings center) ---------- */
/** The settings view as the center would draw it: the sections on the left with a search, the items of one section
    (or what the search finds in all of them) on the right. */
function buildSettingsView() {
  const fb = ps.fb;
  fb.search = h('input', { type: 'search', cls: 'saa-set-search', placeholder: say('Search the settings'), 'aria-label': say('Search the settings'),
    oninput: () => { fb.query = fb.search.value; fbRender(); } });
  fb.nav = h('nav', { cls: 'saa-sc-nav', 'aria-label': en('Settings'), translate: 'no' });
  fb.main = h('div', { cls: 'saa-sc-main', translate: 'no' });
  settingsView = h('section', { cls: 'saa-view saa-list saa-settings-view', 'data-saa': true, 'aria-label': en('Settings'), hidden: true },
    fb.box = h('div', { cls: 'saa-sc' }, h('div', { cls: 'saa-sc-side' }, fb.search, fb.nav), fb.main));
  // a field being typed in is not drawn again under the user's hands: the drawing waits until it is left
  fb.main.addEventListener('focusout', () => { if (fb.pending) setTimeout(() => { if (fb.pending) fbRender(); }, 0); });
}
function fbOpen(where) {
  const fb = ps.fb, sec = X.PROGRAM_SECTIONS.find(s => s.id === where || s.items.some(i => i.id === where));
  if (sec) { fb.section = sec.id; fb.query = ''; if (fb.search) fb.search.value = ''; }
  fbRender();
  const el = where && fb.main ? fb.main.querySelector('[data-set-item="' + where + '"]') : null;
  if (el) { el.scrollIntoView({ block: 'center' }); el.classList.remove('flash'); void el.offsetWidth; el.classList.add('flash'); }
}
function fbRender() {
  const fb = ps.fb;
  if (ps.center || !fb.main || mode !== 'shell') return;
  const active = document.activeElement;
  if (active && fb.main.contains(active) && X.isEntry(active)) { fb.pending = true; return; }
  fb.pending = false;
  const sections = programSections().sort((a, b) => a.order - b.order), words = X.searchWords(fb.query);
  fb.nav.replaceChildren(...sections.map(s => {
    const b = h('button', { cls: 'saa-sc-tab' + (!words.length && s.id === fb.section ? ' on' : ''), type: 'button', onclick: () => { fb.section = s.id; fb.query = ''; fb.search.value = ''; fbRender(); fb.main.scrollTop = 0; } });
    b.append(icon(SECTION_ICONS[s.id] || 'settings'), h('span', null, say(s.title)));
    if (!words.length && s.id === fb.section) b.setAttribute('aria-current', 'page');
    return b;
  }));
  const shown = words.length ? sections : sections.filter(s => s.id === fb.section);
  const parts = [];
  for (const s of shown) {
    const items = s.items.map(fbItem).filter(Boolean), own = h('div', { cls: 'saa-sc-own' });
    if (s.render) s.render(own, { query: words, refresh: () => fbRender() });
    const all = h('section', { cls: 'saa-sc-sec', 'data-section': s.id }, h('h2', null, say(s.title)), s.note ? h('p', { cls: 'hint saa-sc-note' }, say(s.note)) : null, ...items, own.childNodes.length ? own : null);
    if (words.length) {
      let any = false;
      for (const el of all.querySelectorAll('[data-set-item]')) {
        const hit = X.settingFound(words, (el.getAttribute('data-find') || '') + ' ' + el.textContent.toLowerCase());
        el.hidden = !hit;
        any = any || hit;
      }
      if (!any && !X.settingFound(words, s.words)) continue;
    }
    parts.push(all);
  }
  fb.main.replaceChildren(...(parts.length ? parts : [h('p', { cls: 'hint saa-set-none', translate: 'no' }, say('No setting matches “{0}”.', fb.query.trim()))]));
}
/** An item: its name, its description, its control, a dot and "Default" when it differs from its default, why it
    cannot be changed now. */
function fbItem(spec) {
  if (spec.when && !spec.when()) return null;
  const why = spec.disabled ? spec.disabled() : '', def = typeof spec.def === 'function' ? spec.def() : spec.def;
  const changed = !!spec.get && def !== undefined && X.stableJson(spec.get()) !== X.stableJson(def);
  const control = h('div', { cls: 'saa-si-control' });
  const v = spec.get ? spec.get() : undefined;
  if (spec.type === 'toggle') control.append(h('label', { cls: 'saa-switch' }, h('input', { type: 'checkbox', role: 'switch', checked: !!v, disabled: !!why, 'aria-label': say(spec.label), onchange: e => spec.set(e.target.checked) }), h('span', { 'aria-hidden': 'true' })));
  else if (spec.type === 'choice') control.append(h('div', { cls: 'seg sm', role: 'radiogroup', 'aria-label': say(spec.label) }, spec.options.map(([value, label]) =>
    h('button', { type: 'button', role: 'radio', cls: String(value) === String(v) ? 'on' : null, 'aria-checked': String(String(value) === String(v)), disabled: !!why, onclick: () => spec.set(value) }, say(label)))));
  else if (spec.type === 'select') control.append(h('select', { disabled: !!why, 'aria-label': say(spec.label), onchange: e => spec.set(e.target.value) }, spec.options.map(([value, label]) => h('option', { value: String(value), selected: String(value) === String(v) }, say(label)))));
  else if (spec.type === 'number') control.append(commitField(h('input', { type: 'number', cls: 'saa-num', value: v == null ? '' : String(v), min: spec.min, max: spec.max, step: spec.step || 1, disabled: !!why, 'aria-label': say(spec.label) }), x => spec.set(x)), ...(spec.unit ? [h('span', { cls: 'hint' }, spec.unit)] : []));
  else if (spec.type === 'text') control.append(commitField(h('input', { type: 'text', value: v == null ? '' : String(v), maxlength: String(spec.maxLength || 200), placeholder: spec.placeholder || null, disabled: !!why, 'aria-label': say(spec.label) }), x => spec.set(x)));
  else if (spec.type === 'action') { const b = dataButton(say(spec.button || spec.label), () => spec.run(), 'sm'); b.disabled = !!why; control.append(b); }
  else if (spec.type === 'custom' && spec.render) spec.render(control);
  return h('div', { cls: 'saa-si' + (changed ? ' changed' : '') + (why ? ' off' : '') + (spec.wide ? ' wide' : ''), 'data-set-item': spec.id, 'data-find': spec.words || '' },
    h('div', { cls: 'saa-si-text' },
      h('div', { cls: 'saa-si-label' }, h('span', null, say(spec.label)), changed ? h('i', { cls: 'saa-set-dot', title: say('Changed from the default'), 'aria-label': say('Changed from the default'), role: 'img' }) : null),
      spec.desc ? h('p', { cls: 'hint' }, say(spec.desc)) : null,
      why && spec.type !== 'action' ? h('p', { cls: 'saa-si-why', translate: 'no' }, why) : null),
    control,
    changed && !why && spec.set ? h('button', { cls: 'btn sm ghost saa-set-reset', type: 'button', title: say('Put this setting back to its default'), translate: 'no', onclick: () => spec.set(clone(def)) }, say('Default')) : null);
}

/* ---------- the backup: now, restore (a preview of what is in it first), one zip file ---------- */
async function backupNow() {
  try {
    await api('/api/backup/run', { method: 'POST', body: {} });
    toast(say('The backup has started.'));
    setTimeout(poll, 1500);
  } catch (e) { failNote(say('The backup could not be started: {0}', e.message), e); }
}
/** "Check the backup now": a backup that reads every copy again (POST /api/backup/check); while an experiment is
    measuring, the backup goes on as usual and the check follows once none is. */
async function checkBackup() {
  try {
    await api('/api/backup/check', { method: 'POST', body: {} });
    toast(readers().some(i => i.state === 'measuring') ? say('The backup has started; the check of every copy follows once no experiment is measuring.') : say('The check of the backup has started.'));
    setTimeout(poll, 1500);
  } catch (e) { failNote(say('The check of the backup could not be started: {0}', e.message), e); }
}

/** "Restore from backup…": what the backup holds (to search and look at first); one that is missing here goes back
    into Experiments, one that is here can come back as a copy beside it (nothing is replaced). */
async function restoreFromBackup() {
  let preview;
  try { preview = await api('/api/backup/preview', { seconds: 120 }); }
  catch (e) {
    if (e.status === 404 && (!e.data || e.data.error === 'not found')) { restoreOneByOne(); return; }      // a program of before: one by one
    failNote(say('The backup could not be read: {0}', e.message), e);
    return;
  }
  const exps = (Array.isArray(preview.experiments) ? preview.experiments : []).filter(i => i && i.file);
  const lays = (Array.isArray(preview.layouts) ? preview.layouts : []).filter(l => l && l.id);
  const search = h('input', { type: 'search', cls: 'saa-wide-input', placeholder: say('Search the backup'), 'aria-label': say('Search the backup'), oninput: () => draw() });
  const ticks = new Map(), layTicks = new Map(), MOST = 300;
  const list = h('div', { cls: 'saa-backup-list', translate: 'no' });
  const conflict = h('select', { 'aria-label': say('A layout that is here already'), translate: 'no' },
    h('option', { value: 'skip' }, say('Keep the one here (skip)')), h('option', { value: 'copy' }, say('Keep both (the backup\'s as a copy)')), h('option', { value: 'replace' }, say('Replace the one here (it is kept as .bak)')));
  const count = h('p', { cls: 'hint', translate: 'no', role: 'status' });
  let go2 = null;
  function draw() {
    const words = X.searchWords(search.value);
    const found = exps.filter(i => !words.length || words.every(w => [i.name, i.file, i.instrument, i.startedAt, X.statusText(i.status)].some(t => String(t || '').toLowerCase().includes(w))));
    const rows = found.slice(0, MOST).map(i => {
      const box = h('input', { type: 'checkbox', checked: !!ticks.get(i.file), disabled: !!i.here, 'aria-label': String(i.name || i.file), onchange: e => { ticks.set(i.file, e.target.checked); tally(); } });
      return h('label', { cls: 'saa-backup-row' + (i.here ? ' here' : '') }, box,
        h('span', { cls: 'saa-backup-name' }, h('b', null, String(i.name || i.file)),
          h('span', { cls: 'hint' }, [i.startedAt ? String(i.startedAt).replace('T', ' ').slice(0, 16) : '', i.instrument || '', X.statusText(i.status)].filter(Boolean).join(' · '))),
        h('span', { cls: 'hint' }, i.here ? say('On this PC: not replaced') : i.goneSince ? say('Deleted on this PC') : say('Missing here')));
    });
    const layRows = lays.map(l => h('label', { cls: 'saa-backup-row' }, h('input', { type: 'checkbox', checked: !!layTicks.get(l.id), disabled: !!l.same, 'aria-label': String(l.name || l.id), onchange: e => { layTicks.set(l.id, e.target.checked); tally(); } }),
      h('span', { cls: 'saa-backup-name' }, h('b', null, String(l.name || l.id))),
      h('span', { cls: 'hint' }, l.same ? say('The same one is here') : l.here ? say('Another version is here') : say('Missing here'))));
    list.replaceChildren(...[h('h4', null, say('Experiments')), ...(rows.length ? rows : [h('p', { cls: 'hint' }, exps.length ? say('No experiment matches the search') : say('The backup holds no experiments yet.'))]),
      found.length > MOST ? h('p', { cls: 'hint' }, say('Showing the first {0} of {1}.', MOST, found.length)) : null,
      lays.length ? h('h4', null, say('Plate layouts')) : null, ...layRows].filter(Boolean));
    tally();
  }
  function tally() {
    const files = exps.filter(i => !i.here && ticks.get(i.file)).length, layouts = lays.filter(l => !l.same && layTicks.get(l.id));
    setText(count, say('Ticked: {0:experiment}, {1:layout}.', files, layouts.length));
    show(conflict.parentNode, layouts.some(l => l.here));
    if (go2) go2.disabled = !files && !layouts.length;
  }
  async function restore(close) {
    const files = exps.filter(i => !i.here && ticks.get(i.file)).map(i => i.file), layouts = lays.filter(l => !l.same && layTicks.get(l.id)).map(l => l.id);
    if (!files.length && !layouts.length) return;
    go2.disabled = true;
    try {
      const got = await api('/api/backup/restore', { method: 'POST', body: { files, layouts, layoutConflict: conflict.value }, seconds: 600 });
      const skipped = Array.isArray(got && got.skipped) ? got.skipped : [];
      close();
      const done = (Array.isArray(got && got.restored) ? got.restored.length : 0), laid = (Array.isArray(got && got.layouts) ? got.layouts.length : 0);
      if (skipped.length) failNote(say('Restored: {0:experiment}, {1:layout}. Not restored: {2}', done, laid, skipped.map(s => String(s.item || '') + ' (' + String((inChinese() ? s.reasonZh || s.reason : s.reason || s.reasonZh) || '') + ')').join('; ')));
      else toast(say('Restored: {0:experiment}, {1:layout}.', done, laid), 6000);
      loadFiles();
      if (laid) layoutsChanged();
    } catch (e) { go2.disabled = false; failNote(say('The backup could not be restored: {0}', e.message), e); }
  }
  dialog(say('Restore from the backup'), [
    h('p', { cls: 'hint', translate: 'no' }, say('Tick what to bring back. An experiment that is on this PC is never replaced; for a plate layout that is here in another version, choose below.')),
    search, list, h('label', { cls: 'saa-field', translate: 'no', hidden: true }, h('span', null, say('A layout that is here')), conflict), count,
    preview.settings ? h('div', { cls: 'saa-card-actions' }, dataButton(say('Compare the settings in the backup…'), () => compareBackupSettings(), 'sm ghost')) : null],
  close => [button(en('Close'), close), go2 = dataButton(say('Restore the ticked'), () => restore(close), 'primary')], null, true);
  draw();
}
/** A setting by its id of the program's .pkset ("notify.volume", "notify.events.error.sound"): the name of its item in
    the settings, in the language in use; the id itself for one the settings do not show. */
function settingName(id) {
  let best = null;
  for (const sec of X.PROGRAM_SECTIONS) for (const i of sec.items) if (i.path && (id === i.path || String(id).startsWith(i.path + '.')) && (!best || i.path.length > best.path.length)) best = i;
  return best ? say(best.label) + (best.path !== id ? ' (' + String(id).slice(best.path.length + 1) + ')' : '') : String(id);
}
async function compareBackupSettings() {
  let pkset, found;
  try {
    pkset = await api('/api/backup/settings', { seconds: 60 });
    found = await api('/api/settings/import?preview=1', { method: 'POST', body: pkset, seconds: 60 });
  } catch (e) { failNote(say('The settings in the backup could not be read: {0}', e.message), e); return; }
  const changes = Array.isArray(found && found.changes) ? found.changes : [];
  if (!changes.length) { toast(say('The settings in the backup are the same as these.')); return; }
  const text = v => (v === true ? say('On') : v === false ? say('Off') : v == null || v === '' ? '—' : typeof v === 'object' ? JSON.stringify(v) : String(v));
  const boxes = changes.map(c => ({ c, box: h('input', { type: 'checkbox', checked: true }) }));
  dialog(say('The settings in the backup'), [h('p', { cls: 'hint', translate: 'no' }, say('Tick what to import from the backup; the rest stays as it is.')),
    h('div', { cls: 'saa-backup-list', translate: 'no' }, boxes.map(({ c, box }) => h('label', { cls: 'saa-backup-row' }, box, h('span', null, settingName(c.id) + ': ' + text(c.from) + ' → ' + text(c.to)))))],
  close => [button(en('Cancel'), close), dataButton(say('Import the ticked'), async () => {
    const ids = boxes.filter(b => b.box.checked).map(b => b.c.id);
    if (!ids.length) { close(); return; }
    try { settingsLoaded(await api('/api/settings/import', { method: 'POST', body: { pkset, ids }, seconds: 60 })); close(); toast(say('Settings imported from the backup.')); }
    catch (e) { failNote(say('The settings could not be imported: {0}', e.message), e); }
  }, 'primary')]);
}
/** A program of before (no preview): the experiments of the backup one by one, only those missing here. */
async function restoreOneByOne() {
  const list = h('div', { cls: 'saa-backup-list', translate: 'no' }, skeletonRows(4));
  const search = h('input', { type: 'search', cls: 'saa-wide-input', placeholder: say('Search the backup'), 'aria-label': say('Search the backup'), oninput: () => draw() });
  let items = null, error = '';
  const MOST = 300;
  function draw() {
    if (error) { list.replaceChildren(h('p', { cls: 'saa-err' }, say('The backup could not be read: {0}', error))); return; }
    if (!items) return;
    if (!items.length) { list.replaceChildren(emptyState(say('The backup holds no experiments yet.'), [])); return; }
    const words = X.searchWords(search.value);
    const found = items.filter(i => !words.length || words.every(w => [i.name, i.file, i.instrument, i.startedAt, X.statusText(i.status)].some(t => String(t || '').toLowerCase().includes(w))));
    list.replaceChildren(...found.slice(0, MOST).map(i => h('div', { cls: 'saa-backup-row' },
      h('div', { cls: 'saa-backup-name' }, h('b', null, String(i.name || i.file)),
        h('span', { cls: 'hint' }, [i.startedAt ? String(i.startedAt).replace('T', ' ').slice(0, 16) : '', i.instrument || '', X.statusText(i.status)].filter(Boolean).join(' · '))),
      i.here ? h('span', { cls: 'hint' }, say('On this PC'))
        : h('span', { cls: 'saa-backup-act' }, i.goneSince ? h('span', { cls: 'hint' }, say('Deleted on this PC')) : null, dataButton(say('Restore'), () => restoreOne(i), 'sm primary')))),
      ...(found.length > MOST ? [h('p', { cls: 'hint' }, say('Showing the first {0} of {1}.', MOST, found.length))] : []),
      ...(!found.length ? [h('p', { cls: 'hint' }, say('No experiment matches the search'))] : []));
  }
  async function restoreOne(i) {
    try {
      const got = await api('/api/backup/restore?file=' + enc(i.file), { method: 'POST', body: {}, seconds: 120 });
      i.here = true;
      toast(say('Restored: {0}', got && got.file ? got.file : i.name));
      draw();
      loadFiles();
    } catch (e) { failNote(say('The experiment could not be restored: {0}', e.message), e); }
  }
  dialog(en('Restore an experiment from the backup'), [h('p', { cls: 'hint' }, en('Experiments that are on this PC now are not replaced: only those that are missing here can be restored. The restored file goes back into the Experiments folder.')), search, list],
    close => [button(en('Close'), close)], null, true);
  try { const got = await api('/api/backup/list', { seconds: 60 }); items = got && Array.isArray(got.items) ? got.items : []; }
  catch (e) { error = e.message; }
  draw();
}
function versionsList() {
  return h('div', { cls: 'saa-kv', translate: 'no' }, versionFacts().flatMap(([label, value]) => [h('span', null, label), h(label === say('Program') ? 'b' : 'span', null, value)]));
}
/** The facts of the versions, as About shows them and "Copy version information" copies them: [label, value]. */
function versionFacts() {
  const hl = health || {}, meta = name => (document.querySelector('meta[name="' + name + '"]') || {}).content || '';
  let released = '';
  try { const list = app && app.S && typeof app.S.history === 'function' ? app.S.history() : []; released = list && list[0] ? String(list[0].date || '') : ''; } catch (e) { released = ''; }
  let zone = '';
  try { zone = Intl.DateTimeFormat().resolvedOptions().timeZone || ''; } catch (e) { zone = ''; }
  return [[say('Program'), [hl.program || X.ME.name, X.shortVersion(hl.version)].filter(Boolean).join(' ')],
    [say('Edition'), X.editionText(edition()) || '—'],
    [say('Analysis page'), [hl.pageVersion || meta('application-version'), meta('application-build')].filter(Boolean).join(' · ') || '—'],
    ...(released ? [[say('Released'), released]] : []),
    [say('Time zone'), X.timeZoneText(zone, new Date().getTimezoneOffset())]];
}
/** "Copy version information": the facts of the versions as text, for whoever helps (nothing about the experiments). */
async function copyVersions() {
  await copyText(versionFacts().map(([label, value]) => label + ': ' + value).concat(['Windows: ' + (/Windows NT [\d.]+/.exec(navigator.userAgent) || ['?'])[0]]).join(LF));
  toast(say('The version information was copied.'));
}
/** How to cite the software (About): the author, the year, the name, the version that is running (the page's own
    number, the same for every program) and the DOI, as one line to paste into a paper. */
function citation() {
  const meta = (document.querySelector('meta[name="application-version"]') || {}).content || '';
  const version = X.shortVersion(String(meta || (health && health.version) || '').replace(/^v/i, ''));
  return 'hx_mao (2026). Plate Kinetics Analysis (Version ' + version + ') [Computer software]. https://doi.org/10.13140/RG.2.2.10226.06081';
}
async function copyCitation() {
  await copyText(citation());
  toast(say('The citation was copied.'));
}
/** A text onto the clipboard: the browser's own way, or the old one where it is missing or refused. */
async function copyText(text) {
  try {
    if (navigator.clipboard && navigator.clipboard.writeText) await navigator.clipboard.writeText(text);
    else throw new Error('no clipboard');
  } catch (e) {
    const area = h('textarea', { style: 'position:fixed;left:-9999px' });
    area.value = text;
    document.body.appendChild(area);
    area.select();
    try { document.execCommand('copy'); } catch (err) { /* nothing more to try */ }
    area.remove();
  }
}
async function supportBundle() {
  try {
    const got = await api('/api/support-bundle?data=' + (ps.withData && ps.withData.checked ? '1' : '0'), { as: 'blob', seconds: 300 });
    saveBlob(got.blob, got.name || 'PlateKineticsLive-support.zip');
  } catch (e) { failNote(say('The support file could not be made: {0}', e.message), e); }
}

/* ===================== About ===================== */
const about = { body: null };
function buildAbout() {
  about.body = h('div', { cls: 'saa-settings saa-about' });
  aboutView = h('section', { cls: 'saa-view saa-list', 'data-saa': true, 'aria-label': en('About'), hidden: true }, about.body);
}
async function renderAbout(fetch) {
  if (!about.body) return;
  // (online the program's health is for one who is signed in: the checks of the PC are shown here, as Settings shows them)
  if (fetch && (!online || editor())) await loadHealth();
  if (online && !editor()) health = null;
  const research = en('For research use only, not for diagnostic use.');
  // what changed, by version and date: the page's own list (app.S.history, in the language in use), the newest first
  let history = [];
  try { history = app && app.S && typeof app.S.history === 'function' ? app.S.history() || [] : []; } catch (e) { history = []; }
  about.body.replaceChildren(...[
    card(h('span', { translate: 'no' }, (health && health.program) || X.ME.name), versionsList(),
      h('div', { cls: 'saa-card-actions' }, button(en('Copy version information'), () => copyVersions(), 'sm ghost'),
        !online && host() && hostInfo().rollback && hostInfo().rollback.version ? dataButton(say('Go back to v{0}…', X.shortVersion(String(hostInfo().rollback.version))), () => tellHost({ cmd: 'rollback' }), 'sm ghost') : null),
      // how to cite the software in a paper: the line itself (it can be selected), and a button that copies it
      h('div', { cls: 'saa-cite' }, h('h3', null, en('How to cite')), h('p', { cls: 'saa-path', translate: 'no' }, citation()),
        h('div', { cls: 'saa-card-actions' }, button(en('Copy citation'), () => copyCitation(), 'sm ghost'))),
      host() && !online ? updateCheck() : null,
      app && app.S && typeof app.S.showTour === 'function' ? h('div', { cls: 'saa-card-actions' }, button(en('Show the tour again'), () => showTourAgain(), 'sm')) : null,
      h('p', { cls: 'saa-notice', translate: 'no' }, h('b', null, X.chineseOf(research)), h('br'), h('span', null, research))),
    history.length ? card(en('What is new: the versions'), h('div', { cls: 'saa-history', translate: 'no' },
      history.slice(0, 10).flatMap(v => [h('h3', null, String(v.v || ''), ' ', h('span', { cls: 'hint' }, String(v.date || ''))),
        h('ul', { cls: 'saa-plain' }, (Array.isArray(v.items) ? v.items : []).map(t => h('li', null, String(t))))]))) : null,
    online && editor() ? card(en('Checks of this PC'),
      health ? h('ul', { cls: 'saa-checklist', translate: 'no' }, X.checkLines(health, inChinese()).map(c => h('li', { 'data-ok': c.ok ? '1' : '0' }, icon(c.ok ? 'check' : 'alert'), h('span', null, c.text))))
        : h('p', { cls: 'hint', translate: 'no' }, say('The checks could not be read.')),
      h('div', { cls: 'saa-card-actions' }, button(en('Check again'), () => renderAbout(true), 'sm'))) : null,
    card(en('Licence'),
      h('p', { translate: 'no' }, 'Copyright (c) 2026 hx_mao'),
      h('p', null, en('MIT License. Free to use, copy, change and pass on, also in other laboratories, provided the copyright and licence notice is kept.')),
      h('p', null, en('The program is provided as is, without warranty of any kind. The results of an analysis are the user\'s to check.')),
      online ? null : h('div', { cls: 'saa-card-actions' }, button(en('Read the licences'), () => openHelp('about'), 'sm ghost'))),
    card(en('Instrument makers'),
      h('p', null, en('This program reads the files of the instrument software; it does not control the instruments. It is not made, endorsed or supported by BMG LABTECH, RocGene or Bio-Rad. Omega and MARS are trademarks of BMG LABTECH; Archimed is a trademark of RocGene; CFX and CFX Manager are trademarks of Bio-Rad.'))),
    card(en('Privacy'),
      h('p', null, en('The program works on this PC only. By default it connects nowhere: it sends no data and no usage figures. Only “Check for updates” (and the automatic check, when you turn it on) asks GitHub for the latest version number; no data are sent. Its page is served on this PC and opens only in its own window.'))),
    card(en('Third-party software'),
      h('ul', { cls: 'saa-plain', translate: 'no' },
        h('li', null, 'SheetJS Community Edition 0.20.3 (Apache License 2.0)', ' - ', say('reads the workbooks in the analysis page')),
        h('li', null, 'Microsoft Edge WebView2', ' - ', say('the window of the installed and portable editions (Microsoft)')),
        h('li', null, 'Microsoft .NET Framework 4.8', ' - ', say('part of Windows')))),
    card(en('The analysis page on the web'),
      h('p', null, en('The same analysis, without the instruments, for files from anywhere:')),
      h('p', null, h('a', { href: 'https://kinetics.synsaa.com/', target: '_blank', rel: 'noopener noreferrer', translate: 'no' }, 'https://kinetics.synsaa.com/')))].filter(Boolean));
}

/* ===================== updates of the program: its window only, never online ===================== */
/* The window checks GitHub for a newer version (when the user asks in About, or at its start when the automatic check
   is on) and says how it went with { cmd: 'updateInfo', ... } (web/live.js updateTaken), which the page hands to
   updateInfo() here, showing nothing itself. A notice at the top of the main column, in every view, offers the version
   ("Update now" where the window can install it, else its download page); About says what the last check came to,
   beside the choice of the check at the window's start. The window is asked only { cmd: 'checkUpdate', manual: true },
   { cmd: 'installUpdate', version }, { cmd: 'dismissUpdate', version }, { cmd: 'setAutoUpdate', on }: what it installs
   is what its own check found. */
const upd = { info: null, hidden: false, checking: false, timer: 0, auto: null, asking: false, sig: '', el: null, line: null, box: null, autoLabel: null, lastCheck: '' };
const updating = () => !online && !!host();
/** Whether the window checks at its start, as it said last (PKHost.autoUpdate, then the "auto" of its messages); null:
    a window that does not say. */
const autoUpdate = () => (typeof upd.auto === 'boolean' ? upd.auto : typeof hostInfo().autoUpdate === 'boolean' ? hostInfo().autoUpdate : null);
/** An "updateInfo" of the window, handed over by the page. Every message shows the notice again (a check the user
    asked for, the steps of an update). */
function updateInfo(m) {
  if (!updating() || !m || typeof m !== 'object') return;
  if (typeof m.auto === 'boolean') upd.auto = m.auto;
  // when the window checked: "Last checked" in Settings (the settings of the service never get the window's check)
  if (typeof m.lastCheck === 'string' && m.lastCheck) { upd.lastCheck = m.lastCheck; settingsChanged(); }
  // a download the user cancelled: nothing to show but that
  if (m.state === 'error' && m.cancelled === true) { upd.info = null; upd.hidden = true; upd.checking = false; clearTimeout(upd.timer); renderUpdate(); toast(say('The download of the update was cancelled.')); return; }
  upd.info = X.updateTaken(upd.info, m);
  tellUpdate(upd.info);
  upd.hidden = false;
  upd.checking = false;
  clearTimeout(upd.timer);
  renderUpdate();
  // a check the user asked for that found nothing new (or failed): said where About is not in view (About says it
  // beside its button)
  if (upd.info.manual && !X.updateBanner(upd.info, inChinese()) && !(mode === 'shell' && view === 'about')) toast(updateLineText(), 4500);
}
/** What the last check for updates came to (About). */
const updateLineText = () => X.updateLine(upd.info, { checking: upd.checking, current: X.shortVersion(hostInfo().version || (health && health.version) || ''), zh: inChinese() });
/** "Check for updates" (About; Retry of the notice). The window answers every check the user asks for. */
function checkUpdates() {
  upd.checking = true;
  clearTimeout(upd.timer);
  // (within its own deadlines; a window that does not answer leaves no "Checking…" for ever)
  upd.timer = setTimeout(() => { upd.checking = false; renderUpdate(); }, 60000);
  tellHost({ cmd: 'checkUpdate', manual: true });
  renderUpdate();
}
/** "Update now": the window downloads the installer, checks it, runs it and closes. While an instrument is measuring the
    user is told first what that means for the recording. */
async function installUpdate(version) {
  if (upd.asking || !version) return;
  if (readers().some(i => i.state === 'measuring')) {
    upd.asking = true;
    let yes = false;
    try {
      yes = await confirmDialog(en('Update now'), [say('An instrument is measuring. The recording pauses for about 10 seconds during the update and loses nothing (missed readings are read back from the instrument software\'s files). Update now?')], en('Update now'));
    } finally { upd.asking = false; }
    if (!yes) return;
  }
  tellHost({ cmd: 'installUpdate', version: String(version) });
}
/** A button of the notice (X.UPDATE_ACTIONS). */
function updateAction(a) {
  const u = upd.info;
  if (!u) return;
  if (a === 'install') installUpdate(u.version);
  else if ((a === 'notes' || a === 'page') && u.url) window.open(u.url, '_blank', 'noopener');
  else if (a === 'retry') { upd.hidden = true; toast(say('Checking for updates…'), 2500); checkUpdates(); }
  // "Later" puts this version off (the window does not offer it again by itself); a failed update is only hidden
  else if (a === 'later') { upd.hidden = true; if (u.state !== 'error') tellHost({ cmd: 'dismissUpdate', version: u.version }); renderUpdate(); if (u.state !== 'error') setTimeout(loadSettings, 1500); }
  else if (a === 'cancel') tellHost({ cmd: 'cancelUpdate' });
}
/** About: "Check for updates", what the last check came to, and the check at the window's start. Made once and put
    into About each time it is drawn, so that an answer that comes while About is shown changes them in place. */
function updateCheck() {
  if (!upd.line) {
    upd.line = h('span', { cls: 'hint saa-update-line', translate: 'no', role: 'status' });
    upd.box = h('input', { type: 'checkbox', onchange: () => { upd.auto = upd.box.checked; tellHost({ cmd: 'setAutoUpdate', on: upd.auto }); } });
    upd.autoLabel = h('label', { cls: 'chk saa-check' }, upd.box, h('span', null, en('Check automatically when the window opens')));
  }
  renderUpdate();
  // (how often and which versions are in Settings, Updates; a program of before has only the window's own choice here)
  return [h('div', { cls: 'saa-card-actions' }, button(en('Check for updates'), checkUpdates, 'sm'), upd.line), upd.autoLabel,
    ps.has.has('update') ? h('div', { cls: 'saa-card-actions' }, button(en('Update settings…'), () => openSettings('updates'), 'sm ghost')) : null];
}
/** The notice (after the banners of the problems) and the line in About, as the last message says; made again in
    another language. */
function renderUpdate() {
  if (!updating()) return;
  const zh = inChinese();
  if (upd.line) {
    setText(upd.line, updateLineText());
    const auto = autoUpdate();
    show(upd.autoLabel, auto !== null && !ps.has.has('update'));
    upd.box.checked = auto === true;
  }
  if (!bannerBox) return;                          // (a message before mount(): shown from start() on)
  if (!upd.el) upd.el = h('div', { cls: 'saa-banner', role: 'status', translate: 'no', hidden: true });
  if (!upd.el.isConnected) bannerBox.appendChild(upd.el);
  const b = upd.hidden ? null : X.updateBanner(upd.info, zh), sig = b ? JSON.stringify(b) : '';
  show(upd.el, !!b);
  if (!b || sig === upd.sig) return;
  upd.sig = sig;
  setAttr(upd.el, 'data-sev', b.sev);
  setAttr(upd.el, 'role', b.sev === 'error' ? 'alert' : 'status');
  upd.el.replaceChildren(icon(b.sev === 'error' ? 'alert' : 'info'), h('span', null, b.text),
    // (a download under way can be cancelled: the window stops it)
    h('span', { cls: 'saa-banner-acts' }, b.actions.concat(upd.info && upd.info.state === 'downloading' ? ['cancel'] : []).map(a => dataButton(a === 'cancel' ? say('Cancel the download') : say(X.UPDATE_ACTIONS[a]), () => updateAction(a), a === 'notes' || a === 'later' || a === 'cancel' ? 'sm ghost' : 'sm primary'))));
}

/* ---------- the window's title bar, drawn here (P 0.1-5; program.md 9) ----------
   When the window lets the page be its title bar (PKHost.titleBar "custom", the setting general.titleBar), the shell
   draws it at the very top: the program's name, a search that opens the command palette (commands, settings,
   experiments), how the instruments stand. Dragging, double-click and the system menu are Windows' own (CSS app-region:
   drag); the minimize, maximize and close buttons are the window's (its snap layouts too): the bar leaves their room
   free ({ cmd: 'titleBarInfo', height, buttonsWidth, maximized, active, fullscreen }, in px at zoom 1) and gives them its
   colours ({ cmd: 'titleBar', background, foreground }). */
const bar = { el: null, info: null, zoom: 1, state: null, sig: '' };
function buildTitleBar() {
  if (online || hostInfo().titleBar !== 'custom' || bar.el) return;
  bar.zoom = Number(hostInfo().zoom) || 1;
  bar.el = h('div', { cls: 'saa-titlebar', 'data-saa': true },
    h('span', { cls: 'saa-tb-app', translate: 'no' }, h('span', { cls: 'saa-tb-mark', 'aria-hidden': 'true' }, icon('analysis')), h('b', null, X.ME.name)),
    h('button', { cls: 'saa-tb-search', type: 'button', title: en('Search commands, settings and experiments (Ctrl+K)'), onclick: () => openPalette() },
      icon('search'), h('span', null, en('Search commands, settings and experiments')), h('kbd', { translate: 'no' }, 'Ctrl+K')),
    bar.state = h('button', { cls: 'saa-tb-state', type: 'button', translate: 'no', onclick: () => go('overview') }));
  document.body.prepend(bar.el);
  document.documentElement.classList.add('saa-has-titlebar');
  titleBarInfo({ height: 32, buttonsWidth: 138, active: true });
  titleBarColours();
}
/** The window's room for its buttons, and how it stands (maximized, active, full screen). */
function titleBarInfo(m) {
  if (!bar.el || !m || typeof m !== 'object') return;
  bar.info = m;
  const z = bar.zoom || 1, root = document.documentElement.style;
  root.setProperty('--saa-tb-h', Math.round((Number(m.height) || 32) / z) + 'px');
  root.setProperty('--saa-tb-room', Math.round((Number(m.buttonsWidth) || 138) / z) + 'px');
  show(bar.el, m.mode !== 'system' && !m.fullscreen);
  document.documentElement.classList.toggle('saa-has-titlebar', m.mode !== 'system' && !m.fullscreen);
  bar.el.classList.toggle('inactive', m.active === false);
}
/** The opening of the command palette (the page's; its Ctrl+K where it has no hook). */
function openPalette() {
  if (app && app.S && typeof app.S.openPalette === 'function') { app.S.openPalette(); return; }
  document.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', code: 'KeyK', ctrlKey: true, bubbles: true, cancelable: true }));
}
/** The buttons of the window take the bar's colours (again when the theme changes). */
function titleBarColours() {
  if (!bar.el) return;
  const hex = c => { const m = /rgba?\((\d+),\s*(\d+),\s*(\d+)/.exec(c || ''); return m ? '#' + [m[1], m[2], m[3]].map(n => (+n).toString(16).padStart(2, '0')).join('') : ''; };
  const st = getComputedStyle(bar.el), background = hex(st.backgroundColor), foreground = hex(st.color);
  if (background && foreground) tellHost({ cmd: 'titleBar', background, foreground });
}
/** How the instruments stand, at the right of the bar: measuring, or a problem, or the program not answering. */
function renderTitleBar() {
  if (!bar.el || !bar.state) return;
  const list = readers(), measuring = list.filter(i => i.state === 'measuring').length;
  const sev = offline ? 'error' : state && Array.isArray(state.problems) && state.problems.some(p => p.severity === 'error') ? 'error' : measuring ? 'ok' : '';
  const text = offline ? say('The background program does not answer') : measuring ? say('{0} measuring', measuring) : say('No run in progress');
  const sig = sev + text;
  if (sig === bar.sig) return;
  bar.sig = sig;
  setAttr(bar.state, 'data-sev', sev);
  bar.state.replaceChildren(h('i', { 'aria-hidden': 'true' }), h('span', null, text));
  setAttr(bar.state, 'title', say('Show the overview of the instruments'));
}

/* ---------- after an update: the first start says what is new (P 10-4), once; About lists every version ---------- */
let newNote = null;
function whatsNew(from, to) {
  if (mode !== 'shell' || online || !app || !app.S || typeof app.S.history !== 'function' || !bannerBox || (newNote && newNote.isConnected)) return;
  const now = X.shortVersion(String(to || (document.querySelector('meta[name="application-version"]') || {}).content || '').replace(/^v/i, ''));
  if (!now) return;
  // (the window says which version it came from at the first start of a newer one; else this browser's own note)
  const seen = from ? X.shortVersion(String(from).replace(/^v/i, '')) : prefs.seenVersion;
  if (seen !== now) { prefs.seenVersion = now; savePrefs(); }
  // (the first start of the program on this PC has nothing to compare with: nothing is said)
  if (!seen || X.compareVersions(seen, now) >= 0) return;
  let fresh = [];
  try { fresh = X.newSince(app.S.history(), seen, now); } catch (e) { fresh = []; }
  if (!fresh.length) return;
  newNote = h('div', { cls: 'saa-banner', 'data-sev': 'info', role: 'status', translate: 'no' }, icon('info'),
    h('span', null, say('Updated to v{0}.', now)),
    h('span', { cls: 'saa-banner-acts' }, dataButton(say('What is new'), () => { showWhatsNew(fresh, now); newNote.remove(); }, 'sm primary')),
    h('button', { cls: 'saa-banner-x', type: 'button', title: say('Close this message'), 'aria-label': say('Close this message'), onclick: () => newNote.remove() }, icon('close')));
  bannerBox.prepend(newNote);
}
function showWhatsNew(fresh, now) {
  dialog(say('What is new in v{0}', now), [h('div', { cls: 'saa-history', translate: 'no' }, fresh.slice(0, 5).flatMap(v => [h('h3', null, String(v.v || ''), ' ', h('span', { cls: 'hint' }, String(v.date || ''))),
    h('ul', { cls: 'saa-plain' }, (Array.isArray(v.items) ? v.items : []).map(t => h('li', null, String(t))))])),
    h('p', { cls: 'hint', translate: 'no' }, say('Every version is listed under About.'))],
  close => [button(en('Close'), close), dataButton(say('Open About'), () => { close(); go('about'); }, 'sm ghost')], null, true);
}

/* ---------- the window ended unexpectedly last time ({ cmd: 'lastRunEnded', unclean, crash }): a notice at the top
   with "Save a support file…" ({ cmd: 'packReport' } -> { cmd: 'reportPacked', ok, path, name | error, errorZh }: a zip
   on the Desktop with the logs, the crash reports, the settings and the versions, without paths or names) ---------- */
let crashNote = null;
function lastRunEnded(m) {
  if (!m || m.unclean !== true || !bannerBox) return;
  const at = m.crash && X.stampMs(m.crash.at);
  if (!crashNote) crashNote = h('div', { cls: 'saa-banner', 'data-sev': 'warning', role: 'status', translate: 'no' });
  crashNote.replaceChildren(icon('alert'), h('span', null, say('The program ended unexpectedly last time{0}. If it happens again, save a support file and pass it on.', fin(at) ? ' (' + X.clockText(at, Date.now()) + ')' : '')),
    h('span', { cls: 'saa-banner-acts' }, dataButton(say('Save a support file…'), () => { tellHost({ cmd: 'packReport', preview: true }); }, 'sm primary')),
    h('button', { cls: 'saa-banner-x', type: 'button', title: say('Close this message'), 'aria-label': say('Close this message'), onclick: () => { crashNote.remove(); } }, icon('close')));
  if (!crashNote.isConnected) bannerBox.prepend(crashNote);
}
/** What the support file will hold ({ cmd: 'reportPreview', files, note }): shown first, packed on the user's word. */
function reportPreview(m) {
  const list = Array.isArray(m && m.files) ? m.files : [];
  dialog(say('Save a support file'), [h('p', { cls: 'hint', translate: 'no' }, String((m && (inChinese() ? m.noteZh || m.note : m.note || m.noteZh)) || say('A zip file on the Desktop: the logs, the crash reports, the settings and the versions, without paths or names.'))),
    h('ul', { cls: 'saa-plain', translate: 'no' }, list.slice(0, 30).map(f => h('li', null, typeof f === 'string' ? f : String(f.name || f.path || '')))),
    list.length > 30 ? h('p', { cls: 'hint', translate: 'no' }, say('{0} more.', list.length - 30)) : null],
  close => [button(en('Cancel'), close), dataButton(say('Save to the Desktop'), () => { close(); tellHost({ cmd: 'packReport' }); }, 'primary')]);
}
function reportPacked(m) {
  if (m && m.ok) { if (crashNote) crashNote.remove(); note(say('The support file is on the Desktop: {0}', String(m.name || m.path || '')), { sticky: true }); }
  else failNote(say('The support file could not be made: {0}', String((m && (inChinese() ? m.errorZh || m.error : m.error || m.errorZh)) || '')));
}

/* ---------- the program's window: a .pkd file opened with a double click comes as a message { cmd: 'openRun', name, run, path, analysis } ---------- */
let running = false;               // start() has run: the feed is there
const waiting = [];                // messages that came before
let waitingView = '';              // a part of the shell the window asked for before start()
/** A part of the shell the window asks for (the tray's menu): settings, about, update (About and a check), help. */
function showView(v) {
  if (mode !== 'shell') { if (v === 'help') openHelp(); return; }
  const at = String(v || '').indexOf(':'), kind = at < 0 ? String(v || '') : String(v).slice(0, at), arg = at < 0 ? '' : String(v).slice(at + 1);
  if (kind === 'settings') openSettings(arg);
  else if (kind === 'experiment' && X.isRunId(arg)) openRecorded(arg.replace(/-\d{8}-\d{6}$/, ''), arg, null);
  else if (kind === 'instrument' && arg) openReader(arg);
  else if (kind === 'notifications') { go(view === 'settings' ? 'overview' : view); toggleInbox(true); }
  else if (v === 'overview') go('overview');
  else if (v === 'about') go(v);
  else if (v === 'update') { go('about'); if (updating()) checkUpdates(); }
  else if (v === 'help') openHelp();
}
function windowMessage(e) {
  let msg = e && e.data;
  if (typeof msg === 'string') { try { msg = JSON.parse(msg); } catch (err) { return; } }
  if (!msg || typeof msg !== 'object') return;
  if (msg.cmd === 'recycled' || msg.cmd === 'analysisSaved' || msg.cmd === 'oldDataFolderOpened') {
    const id = msg.cmd + '|' + (msg.cmd === 'recycled' ? msg.file : msg.cmd === 'analysisSaved' ? msg.path : ''), done = answers.get(id);
    if (done) { answers.delete(id); done(msg); }
    return;
  }
  if (msg.cmd === 'focus') { if (running) { poll(); syncSoon(); } return; }
  if (msg.cmd === 'backupFolderPicked') { if (typeof msg.path === 'string' && msg.path) putSetting('backup.folder', msg.path); return; }
  if (msg.cmd === 'folderPicked') { const take = picks[msg.purpose]; if (take && typeof msg.path === 'string' && msg.path) take(msg.path); return; }
  if (msg.cmd === 'serviceRestarted') { serviceRestarted(msg); return; }
  if (msg.cmd === 'lastRunEnded') { lastRunEnded(msg); return; }
  if (msg.cmd === 'titleBarInfo') { titleBarInfo(msg); return; }
  if (msg.cmd === 'updatedTo') { whatsNew(msg.from, msg.to); return; }
  // (the version before is back; the window closes and opens again by itself, as after an update)
  if (msg.cmd === 'rolledBack') { if (msg.ok) toast(say('The version before is back: the window opens again in a moment.'), 8000); else if (!msg.cancelled) failNote(say('The version before could not be put back: {0}', String((inChinese() ? msg.errorZh || msg.error : msg.error || msg.errorZh) || ''))); return; }
  if (msg.cmd === 'reportPreview') { reportPreview(msg); return; }
  if (msg.cmd === 'zoomChanged') { bar.zoom = Number(msg.zoom) || 1; titleBarInfo(bar.info); return; }
  if (msg.cmd === 'reportPacked') { reportPacked(msg); return; }
  // the tray's "Settings", "About", "Check for updates": a part of the shell to show
  if (msg.cmd === 'showView') { if (running) showView(msg.view); else waitingView = msg.view; return; }
  if (msg.cmd !== 'openRun') return;
  if (running) openPk(msg); else waiting.push(msg);
}

/** A new point for the dataset in view makes the page rebuild its results table, which would jump back to its top:
    put it back where the user was reading. (The page's own redraw runs in the animation frame it has asked for
    before this call or within it, so ours comes after it.) */
function redrawKeepingPlace(...parts) {
  const box = $('#resBody .table-wrap'), top = box ? box.scrollTop : 0, left = box ? box.scrollLeft : 0;
  app.inv(...parts);
  if (top || left) requestAnimationFrame(() => { const now = $('#resBody .table-wrap'); if (now) { now.scrollTop = top; now.scrollLeft = left; } });
}

/* ===================== start ===================== */
/** The page's own shortcuts act on the dataset of the analysis view; while that view is not showing they are kept
    from it. Ctrl+S saves the annotation of an experiment at once (the page's own Ctrl+S saves a project file of an
    imported table). */
function guardKeys(e) {
  if (mode !== 'shell') return;
  const ctrl = e.ctrlKey || e.metaKey, k = e.key.length === 1 ? e.key.toLowerCase() : e.key;
  if (ctrl && !e.altKey && k === 's' && !document.querySelector('.modal-back')) {
    const x = view === 'analysis' ? expOf(app.curDS()) : null;
    if (x || view !== 'analysis') { e.preventDefault(); e.stopImmediatePropagation(); }
    if (e.shiftKey) return;              // Ctrl+Shift+S: the page's "Save as…", for imported tables in the analysis view
    if (x) saveExperiment();
    else if (view === 'settings') flushSettings();
    return;
  }
  // Ctrl+F: the search of the list in view (the analysis has the page's own; the settings the center's)
  if (ctrl && !e.altKey && !e.shiftKey && k === 'f' && !document.querySelector('.modal-back')) {
    const box = view === 'experiments' ? files.search : view === 'bmg' ? omega.search : view === 'settings' ? (ps.center ? settingsView.querySelector('input[type="search"]') : ps.fb.search) : null;
    if (box) { e.preventDefault(); e.stopImmediatePropagation(); box.focus(); box.select(); return; }
  }
  if (view === 'analysis' || document.querySelector('.modal-back')) return;
  const el = document.activeElement, typing = X.isEntry(el);
  // Undo, Redo and Select all by the page's keys as its settings have them (Ctrl+Shift+Z stays Redo; a page of before:
  // Ctrl+Z, Y, A); digits and G group the selection, ? opens the help (also the fullwidth one a Chinese input method types)
  const edits = app && typeof app.isKey === 'function' ? ['undo', 'redo', 'selectAll'].some(id => app.isKey(e, id)) || (ctrl && e.shiftKey && !e.altKey && k === 'z')
    : ctrl && (k === 'z' || k === 'y' || k === 'a');
  const pages = edits || (!ctrl && !e.altKey && !typing && (/^[0-9g?\uff1f]$/.test(k)));
  if (pages && !(typing && own(el))) e.stopImmediatePropagation();
}
function start() {
  document.addEventListener('pointerdown', () => { ui.pointerDown = true; ui.lastInput = Date.now(); }, true);
  for (const type of ['pointerup', 'pointercancel']) document.addEventListener(type, () => { ui.pointerDown = false; lay.dragging = false; }, true);
  window.addEventListener('blur', () => { ui.pointerDown = false; });
  for (const type of ['keydown', 'input']) document.addEventListener(type, () => { ui.lastInput = Date.now(); }, true);
  window.addEventListener('keydown', guardKeys, true);
  // the tiles' colours are read from the page's theme when they are drawn
  const redraw = () => { for (const t of tiles.values()) { t.sig = t.plateSig = ''; t.groupSig = null; } render(); setTimeout(titleBarColours, 0); };
  new MutationObserver(redraw).observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme'] });
  if (window.matchMedia) matchMedia('(prefers-color-scheme: dark)').addEventListener('change', redraw);
  // the page sets the lang attribute of <html> whenever it switches its language (and at its start)
  new MutationObserver(relang).observe(document.documentElement, { attributes: true, attributeFilter: ['lang'] });
  if (app) feed = X.createFeed({ app, auto: autoOn, busy, toast, changed: kick, redraw: redrawKeepingPlace, created,
    protocol: (runId, details, dsRunId) => { noteProtocol(runId, details); if (dsRunId !== runId) noteProtocol(dsRunId, details); },
    fetchRun: (key, id) => api('/api/run?key=' + enc(key) + '&id=' + enc(id)) });
  // the shell follows the user: the experiment shown is noted (for the folded list and the downloads' folder)
  setInterval(() => {
    if (mode !== 'shell' || view !== 'analysis') return;
    const ds = app.curDS();
    if (ds && X.isRunId(realRunId(ds.id))) {
      // every channel of the experiment in view counts as opened
      const run = X.runOfDataset(ds.id).runId;
      for (const d of app.S.ds) if (X.runOfDataset(d.id).runId === run) prefs.seen[d.id] = Date.now();
      // what is no longer on the page is forgotten
      for (const id of Object.keys(prefs.seen)) if (!app.S.ds.some(d => d.id === id)) delete prefs.seen[id];
      for (const id of Object.keys(prefs.sync)) if (!app.S.ds.some(d => d.id === id)) delete prefs.sync[id];
      savePrefsSoon();
    }
    tellCurrent();
  }, 5000);
  // the annotation of the experiment in view: every second, and shortly after the user did something; a dataset that
  // is being closed is looked at once more before it goes
  if (app) {
    setInterval(syncNow, 1000);
    for (const type of ['pointerup', 'keyup', 'change']) document.addEventListener(type, syncSoon, true);
    document.addEventListener('pointerdown', e => { if (e.target && e.target.closest && e.target.closest('#dsTabs [data-close]')) syncNow(); }, true);
    document.addEventListener('click', guardClose, true);
    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible') syncSoon(); });
  }
  // back in front: what changed meanwhile is asked for at once (in the background the program is asked every 15 s)
  document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible' && running) poll(); });
  if (app) {
    // closing the page: what is changed goes now, with a request that outlives the page
    window.addEventListener('pagehide', () => { try { sync.flush(); } catch (e) { /* the page is going */ } });
    // online: signed in or out of editing (online.js)
    if (online) window.addEventListener('saaonline:me', () => { sync.signedIn(); stripSig = ''; syncNow(); });
  }
  // online: the views and the PC's status of one who is signed in come and go with the sign-in
  if (online) window.addEventListener('saaonline:me', signedInChanged);
  if (!online) {
    if (mode === 'shell') setUpSettings();
    loadSettings().then(() => { applyStartView(); tellLanguage(); render(); });
    loadHealth().then(() => render());
    api('/api/layouts').then(l => { layoutList = Array.isArray(l) ? l : []; render(); }).catch(() => { /* none */ });
  }
  relang();
  renderBell();
  poll();
  running = true;
  whatsNew();
  // the experiments, read once soon after the start: the command palette finds them the first time it is opened
  if (!online) setTimeout(() => { if (!files.list && !files.loading) loadFiles(); }, 4000);
  for (const msg of waiting.splice(0)) openPk(msg);
  if (waitingView) { showView(waitingView); waitingView = ''; }
  window.addEventListener('beforeunload', savePrefs);
}

// the program's window (WebView2) hands over the runs of the .pkd files it is asked to open, and answers what the page
// asks of it; heard from the start, so that a message sent while the page is still loading is not lost
if (window.chrome && window.chrome.webview && typeof window.chrome.webview.addEventListener === 'function') window.chrome.webview.addEventListener('message', windowMessage);
window.SAAShell = { mount, updateInfo };
// a page the server did not recognise never calls mount(): show the instruments above it once it is there
document.addEventListener('DOMContentLoaded', () => { if (!mode) mount(null); });
})();
