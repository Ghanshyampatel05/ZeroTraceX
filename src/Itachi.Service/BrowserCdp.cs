using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Itachi.Core.Guardian;

namespace Itachi.Service;

/// <summary>
/// Lightweight Chrome / Edge DevTools Protocol (CDP) controller (NOCA-inspired browser controller).
/// Connects strictly to localhost (127.0.0.1) so it never exposes a port or sends browser state off-PC.
/// Start Chrome/Edge with --remote-debugging-port=9222 to enable live DOM indexing, clicks, and form fills.
/// </summary>
public static class BrowserCdp
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    public sealed record Tab(string Id, string Title, string Url, string WsUrl);

    static int SafePort(int port) => Math.Clamp(port, 1024, 65535);

    public static async Task<List<Tab>> Tabs(int port = 9222, CancellationToken c = default)
    {
        var p = SafePort(port);
        var json = await Http.GetStringAsync($"http://127.0.0.1:{p}/json/list", c);
        var doc = JsonNode.Parse(json)?.AsArray() ?? [];
        var list = new List<Tab>();
        foreach (var item in doc)
        {
            if (item?["type"]?.GetValue<string>() != "page") continue;
            var ws = item["webSocketDebuggerUrl"]?.GetValue<string>();
            var id = item["id"]?.GetValue<string>() ?? "";
            if (string.IsNullOrEmpty(ws) || !ws.StartsWith($"ws://127.0.0.1:{p}/", StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(new(id, item["title"]?.GetValue<string>() ?? "", item["url"]?.GetValue<string>() ?? "", ws));
        }
        return list;
    }

    static async Task<Tab> Pick(int port, string? tabId, CancellationToken c)
    {
        var tabs = await Tabs(port, c);
        if (tabs.Count == 0) throw new InvalidOperationException($"No Chrome/Edge tabs found on 127.0.0.1:{SafePort(port)}. Start the browser with --remote-debugging-port={SafePort(port)}.");
        if (!string.IsNullOrWhiteSpace(tabId))
            return tabs.FirstOrDefault(t => t.Id.Equals(tabId, StringComparison.OrdinalIgnoreCase))
                   ?? throw new InvalidOperationException($"Tab “{tabId}” not found.");
        return tabs[0];
    }

    static async Task<JsonNode?> Send(Tab tab, string method, object @params, CancellationToken c)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(c);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        using var ws = new ClientWebSocket();
        try
        {
            await ws.ConnectAsync(new Uri(tab.WsUrl), limit.Token);
            var payload = JsonSerializer.Serialize(new { id = 1, method, @params });
            await ws.SendAsync(Encoding.UTF8.GetBytes(payload), WebSocketMessageType.Text, true, limit.Token);

            var buf = new byte[64 * 1024];
            using var ms = new MemoryStream();
            while (ws.State == WebSocketState.Open)
            {
                ms.SetLength(0);
                WebSocketReceiveResult res;
                do
                {
                    res = await ws.ReceiveAsync(buf, limit.Token);
                    if (res.MessageType == WebSocketMessageType.Close) return null;
                    ms.Write(buf, 0, res.Count);
                } while (!res.EndOfMessage);

                JsonNode? node;
                try { node = JsonNode.Parse(Encoding.UTF8.GetString(ms.ToArray())); }
                catch (JsonException) { continue; }
                if (node?["id"] is { } idNode && int.TryParse(idNode.ToString(), out var id) && id == 1)
                {
                    if (node["error"] is { } err)
                        throw new InvalidOperationException(err["message"]?.ToString() ?? "CDP error.");
                    return node["result"];
                }
            }
            return null;
        }
        catch (OperationCanceledException) when (!c.IsCancellationRequested)
        {
            throw new TimeoutException($"Chrome/Edge CDP timed out after 15s on {method}.");
        }
        finally
        {
            if (ws.State == WebSocketState.Open)
                try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None); } catch { }
        }
    }

    static async Task<string> Eval(Tab tab, string js, CancellationToken c)
    {
        var r = await Send(tab, "Runtime.evaluate", new { expression = js, returnByValue = true, awaitPromise = true }, c);
        if (r?["exceptionDetails"] != null)
            throw new InvalidOperationException(r["exceptionDetails"]?["text"]?.GetValue<string>() ?? "Page script failed.");
        return r?["result"]?["value"]?.ToString() ?? "";
    }

    const string IndexScript = """
        (() => {
          const sel = 'a,button,input,textarea,select,[role="button"],[role="link"],[role="textbox"],[contenteditable="true"]';
          const ok = el => {
            const r = el.getBoundingClientRect();
            const st = getComputedStyle(el);
            return r.width > 4 && r.height > 4 && st.visibility !== 'hidden' && st.display !== 'none' && !el.disabled;
          };
          const found = [];
          const walk = (root, depth) => {
            if (depth > 4 || found.length >= 80) return;
            for (const el of root.querySelectorAll(sel)) { if (ok(el)) { found.push(el); if (found.length >= 80) return; } }
            for (const el of root.querySelectorAll('*')) {
              if (found.length >= 80) return;
              if (el.shadowRoot) walk(el.shadowRoot, depth + 1);
              else if (el.tagName === 'IFRAME') { try { if (el.contentDocument) walk(el.contentDocument, depth + 1); } catch (e) { } }
            }
          };
          walk(document, 0);
          const nodes = found.slice(0, 80);
          window.__ztCdpNodes = nodes;
          window.__ztCdpMeta = nodes.map(el => ({
            tag: el.tagName.toLowerCase(),
            label: (el.innerText || el.getAttribute('aria-label') || el.getAttribute('placeholder') || el.getAttribute('name') || el.getAttribute('title') || '').replace(/\s+/g, ' ').trim().slice(0, 60)
          }));
          const out = nodes.map((el, idx) => {
            const tag = el.tagName.toLowerCase();
            const type = (el.getAttribute('type') || '').toLowerCase();
            const pw = tag === 'input' && type === 'password';
            const label = pw ? '[password field]' : window.__ztCdpMeta[idx].label;
            return `[${idx + 1}] ${tag}${type ? '(' + type + ')' : ''}${pw ? ' [PASSWORD]' : ''} ${label}`;
          });
          return `TITLE: ${document.title}\nURL: ${location.href}\nELEMENTS (${out.length}):\n` + out.join('\n');
        })()
        """;

    public static async Task<string> Snapshot(int port = 9222, string? tabId = null, CancellationToken c = default)
    {
        try
        {
            var tab = await Pick(port, tabId, c);
            return await Eval(tab, IndexScript, c);
        }
        catch (HttpRequestException)
        {
            return $"NOT CONNECTED. Chrome/Edge CDP is not listening on 127.0.0.1:{SafePort(port)}. Launch Chrome or Edge with --remote-debugging-port={SafePort(port)} to enable direct DOM control.";
        }
        catch (Exception ex)
        {
            return $"CDP ERROR: {ex.Message}";
        }
    }

    public static async Task<Outcome> Click(int index, int port = 9222, string? tabId = null, CancellationToken c = default)
    {
        if (index < 1 || index > 80) return new(false, "Element index must be between 1 and 80.");
        try
        {
            var tab = await Pick(port, tabId, c);
            var js = $"(() => {{ const el = (window.__ztCdpNodes || [])[{index - 1}]; const m = (window.__ztCdpMeta || [])[{index - 1}]; if (!el || !el.isConnected) return 'MISSING'; const curLbl = (el.innerText || el.getAttribute('aria-label') || el.getAttribute('placeholder') || el.getAttribute('name') || el.getAttribute('title') || '').replace(/\\s+/g, ' ').trim().slice(0, 60); if (m && (el.tagName.toLowerCase() !== m.tag || (m.label && curLbl !== m.label))) return 'STALE'; if (el.tagName === 'INPUT' && (el.type||'').toLowerCase() === 'password') return 'PASSWORD'; el.scrollIntoView({{block:'center'}}); el.click(); return 'OK:' + (curLbl || el.tagName).slice(0,60); }})()";
            var res = await Eval(tab, js, c);
            if (res == "MISSING") return new(false, $"Element [{index}] is no longer present. Call browser_read again first.");
            if (res == "STALE") return new(false, $"Element [{index}] changed since browser_read (page DOM updated). Call browser_read again before clicking.");
            if (res == "PASSWORD") return new(false, "That's a password field; please handle it yourself.");
            return new(res.StartsWith("OK:"), res.StartsWith("OK:") ? $"Clicked [{index}] {res[3..].Trim()}." : res, res.StartsWith("OK:"), new { tab = tab.Id, index });
        }
        catch (Exception ex) { return new(false, $"CDP click failed: {ex.Message}", false); }
    }

    public static async Task<Outcome> Fill(int index, string text, bool submit = false, int port = 9222, string? tabId = null, CancellationToken c = default)
    {
        if (index < 1 || index > 80) return new(false, "Element index must be between 1 and 80.");
        try
        {
            var tab = await Pick(port, tabId, c);
            var valJson = JsonSerializer.Serialize(text);
            var sub = submit ? "true" : "false";
            var js = $$"""
                (() => {
                  const el = (window.__ztCdpNodes || [])[{{index - 1}}];
                  const m = (window.__ztCdpMeta || [])[{{index - 1}}];
                  if (!el || !el.isConnected) return 'MISSING';
                  if (m && el.tagName.toLowerCase() !== m.tag) return 'STALE';
                  if (el.tagName === 'INPUT' && (el.type||'').toLowerCase() === 'password') return 'PASSWORD';
                  el.scrollIntoView({block:'center'});
                  el.focus();
                  const v = {{valJson}};
                  if (el.isContentEditable) {
                    el.innerText = v;
                  } else {
                    const proto = el.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
                    const setter = Object.getOwnPropertyDescriptor(proto, 'value')?.set;
                    if (setter) setter.call(el, v); else el.value = v;
                  }
                  el.dispatchEvent(new Event('input', { bubbles: true }));
                  el.dispatchEvent(new Event('change', { bubbles: true }));
                  if ({{sub}}) {
                    el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true }));
                    el.dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true }));
                    if (el.form && typeof el.form.requestSubmit === 'function') el.form.requestSubmit();
                  }
                  return 'OK';
                })()
                """;
            var res = await Eval(tab, js, c);
            if (res == "MISSING") return new(false, $"Element [{index}] is no longer present. Call browser_read again first.");
            if (res == "STALE") return new(false, $"Element [{index}] changed since browser_read (page DOM updated). Call browser_read again first.");
            if (res == "PASSWORD") return new(false, "That's a password field; please type it yourself.");
            return new(res == "OK", res == "OK" ? (submit ? $"Filled [{index}] and submitted." : $"Filled [{index}].") : res, res == "OK", new { tab = tab.Id, index, submit });
        }
        catch (Exception ex) { return new(false, $"CDP fill failed: {ex.Message}", false); }
    }

    public static async Task<Outcome> Navigate(string url, int port = 9222, string? tabId = null, CancellationToken c = default)
    {
        if (!Uri.TryCreate(url.Contains("://") ? url : "https://" + url, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http"))
            return new(false, "Only http:// and https:// URLs are allowed.");
        try
        {
            var tab = await Pick(port, tabId, c);
            await Send(tab, "Page.navigate", new { url = u.AbsoluteUri }, c);
            return new(true, $"Navigated to {u.Host}.", true, new { tab = tab.Id, url = u.AbsoluteUri });
        }
        catch (Exception ex) { return new(false, $"CDP navigate failed: {ex.Message}", false); }
    }
}
