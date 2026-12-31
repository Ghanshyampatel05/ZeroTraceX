import { readPage } from "./read.js";
import { indexPage, actPage } from "./bridge.js";

// ---- page saver (the original button): runs only when you press it
const badge = async (text, title) => { await chrome.action.setBadgeText({ text }); await chrome.action.setTitle({ title }); setTimeout(() => { chrome.action.setBadgeText({ text: "" }); chrome.action.setTitle({ title: "Save this page to ZeroTraceX" }); }, 6000); };

chrome.action.onClicked.addListener(async tab => {
  try {
    const [{ result }] = await chrome.scripting.executeScript({ target: { tabId: tab.id }, func: readPage });
    if (!result?.messages?.[0]?.text) return badge("!", "There was no text to save on this page.");
    const name = result.title.replace(/[^\p{L}\p{N} _-]+/gu, "").trim().slice(0, 60) || "page", url = "data:application/json;base64," + btoa(bytes(JSON.stringify(result)));
    await chrome.downloads.download({ url, filename: `ZeroTraceX/${name} ${Date.now()}.json`, saveAs: false });
    badge("✓", result.recognised ? "Saved the conversation." : "Saved the page as plain text.");
  } catch { badge("!", "Chrome doesn't allow reading this page."); }
});

/** UTF-8 as a binary string, in pieces, because long conversations are too many arguments for one call. */
function bytes(s) { const b = new TextEncoder().encode(s); let o = ""; for (let i = 0; i < b.length; i += 8192) o += String.fromCharCode(...b.subarray(i, i + 8192)); return o; }

// ---- control bridge: ZeroTraceX on this PC sends commands through a localhost WebSocket.
// Nothing here acts on its own; every command comes from the assistant, which asks the owner first.
const BRIDGE = "ws://127.0.0.1:8766/zt";
let ws = null, retry = 0;
let index = null; // { tabId, entries: [{ frameId, localIdx }] } from the last read; lost when the worker sleeps, which safely forces a fresh read

async function pickTab(tabId) {
  const tab = tabId ? await chrome.tabs.get(Number(tabId)) : (await chrome.tabs.query({ active: true, lastFocusedWindow: true }))[0];
  if (!tab?.id) throw new Error("No open tab to work with.");
  return tab;
}

async function readTab(tabId) {
  const tab = await pickTab(tabId);
  if (!/^https?:/.test(tab.url || "")) throw new Error("This page cannot be controlled (only http/https pages).");
  const frames = await chrome.scripting.executeScript({ target: { tabId: tab.id, allFrames: true }, func: indexPage });
  frames.sort((a, b) => (a.frameId === 0 ? -1 : b.frameId === 0 ? 1 : a.frameId - b.frameId));
  const entries = [], lines = [];
  for (const f of frames) {
    if (!f.result) continue;
    for (const it of f.result.items) {
      if (entries.length >= 80) break;
      entries.push({ frameId: f.frameId, localIdx: it.idx });
      lines.push(`[${entries.length}] ${it.tag}${it.type ? "(" + it.type + ")" : ""}${it.pw ? " [PASSWORD]" : ""} ${it.label}${f.frameId !== 0 ? " [frame]" : ""}`);
    }
  }
  index = { tabId: tab.id, entries };
  const main = frames.find(f => f.frameId === 0)?.result;
  return `TITLE: ${main?.title ?? tab.title ?? ""}\nURL: ${main?.url ?? tab.url ?? ""}\nELEMENTS (${entries.length}):\n` + lines.join("\n");
}

async function act(msg) {
  if (!index || (msg.tabId && Number(msg.tabId) !== index.tabId)) return { ok: false, error: "Call browser_read first." };
  const e = index.entries[msg.index - 1];
  if (!e) return { ok: false, error: "Element index out of range. Call browser_read again." };
  const [r] = await chrome.scripting.executeScript({ target: { tabId: index.tabId, frameIds: [e.frameId] }, func: actPage, args: [e.localIdx, msg.cmd, msg.text ?? "", !!msg.submit] });
  return { ok: true, text: r?.result ?? "MISSING" };
}

async function navigate(msg) {
  const url = new URL(msg.url);
  if (!["http:", "https:"].includes(url.protocol)) return { ok: false, error: "Only http/https URLs are allowed." };
  const tab = await pickTab(msg.tabId);
  await chrome.tabs.update(tab.id, { url: url.href });
  index = null;
  return { ok: true, text: "OK:" + url.host };
}

function connect() {
  if (ws && (ws.readyState === WebSocket.OPEN || ws.readyState === WebSocket.CONNECTING)) return;
  try { ws = new WebSocket(BRIDGE); } catch { schedule(); return; }
  ws.onopen = () => { retry = 0; try { ws.send(JSON.stringify({ type: "hello", name: "ZeroTraceX Browser Bridge", version: chrome.runtime.getManifest().version })); } catch { } };
  ws.onmessage = async ev => {
    let msg; try { msg = JSON.parse(ev.data); } catch { return; }
    if (!msg || typeof msg.id !== "number") return;
    let out;
    try {
      if (msg.cmd === "read") out = { ok: true, text: await readTab(msg.tabId) };
      else if (msg.cmd === "click" || msg.cmd === "fill") out = await act(msg);
      else if (msg.cmd === "navigate") out = await navigate(msg);
      else out = { ok: false, error: "Unknown command." };
    } catch (e) { out = { ok: false, error: String(e?.message || e) }; }
    try { ws.send(JSON.stringify({ id: msg.id, ...out })); } catch { }
  };
  ws.onclose = () => { ws = null; schedule(); };
  ws.onerror = () => { try { ws.close(); } catch { } };
}
function schedule() { setTimeout(connect, Math.min(30000, 1000 * 2 ** Math.min(retry++, 5))); }

// The service worker can sleep; the alarm wakes it and reconnects. WebSocket traffic also keeps it alive.
chrome.alarms.create("zt-bridge", { periodInMinutes: 0.5 });
chrome.alarms.onAlarm.addListener(a => { if (a.name === "zt-bridge") connect(); });
chrome.runtime.onStartup.addListener(connect);
chrome.runtime.onInstalled.addListener(connect);
connect();
