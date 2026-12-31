using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Itachi.Core.Guardian;

namespace Itachi.Service;

/// <summary>
/// Localhost bridge for the ZeroTraceX browser extension. The extension dials in to ws://127.0.0.1:<port>/zt,
/// so a normal Chrome/Edge works without --remote-debugging-port. Nothing listens beyond 127.0.0.1 and no
/// browser state leaves the PC. Every action still goes through Guardian approval in Tools, exactly like CDP.
/// </summary>
public static class BrowserBridge
{
    static readonly object Gate = new();
    static readonly SemaphoreSlim SendLock = new(1, 1);
    static readonly ConcurrentDictionary<int, TaskCompletionSource<JsonNode>> Pending = new();
    static HttpListener? _listener;
    static WebSocket? _socket;
    static int _next;

    public static int Port { get; private set; } = 8766;
    public static bool Connected => _socket is { State: WebSocketState.Open };

    /// <summary>Starts listening once per process. Safe to call from every browser tool use.</summary>
    public static void EnsureStarted(int port = 8766)
    {
        lock (Gate)
        {
            if (_listener != null) return;
            Port = Math.Clamp(port, 1024, 65535);
            var l = new HttpListener();
            l.Prefixes.Add($"http://127.0.0.1:{Port}/");
            try { l.Start(); }
            catch (HttpListenerException) { return; } // port taken or reserved; CDP fallback still works
            _listener = l;
            _ = Accept(l);
        }
    }

    static async Task Accept(HttpListener l)
    {
        while (l.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await l.GetContextAsync(); }
            catch (Exception) { return; }
            if (!ctx.Request.IsWebSocketRequest || ctx.Request.Url?.AbsolutePath != "/zt")
            {
                ctx.Response.StatusCode = 404; ctx.Response.Close(); continue;
            }
            WebSocket ws;
            try { ws = (await ctx.AcceptWebSocketAsync(null)).WebSocket; }
            catch (Exception) { continue; }
            var old = Interlocked.Exchange(ref _socket, ws);
            if (old != null) try { old.Abort(); } catch { }
            _ = Receive(ws);
        }
    }

    static async Task Receive(WebSocket ws)
    {
        var buf = new byte[256 * 1024];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult res;
                do
                {
                    res = await ws.ReceiveAsync(buf, default);
                    if (res.MessageType == WebSocketMessageType.Close) return;
                    ms.Write(buf, 0, res.Count);
                } while (!res.EndOfMessage);
                JsonNode? node;
                try { node = JsonNode.Parse(Encoding.UTF8.GetString(ms.ToArray())); }
                catch (JsonException) { continue; }
                if (node?["id"] is { } idNode && int.TryParse(idNode.ToString(), out var id) && Pending.TryRemove(id, out var tcs))
                    tcs.TrySetResult(node);
            }
        }
        catch (Exception) { }
        finally
        {
            foreach (var (_, tcs) in Pending) tcs.TrySetException(new InvalidOperationException("The browser extension disconnected."));
            Pending.Clear();
        }
    }

    static async Task<JsonNode> Command(object payload, CancellationToken c)
    {
        var s = _socket;
        if (s is not { State: WebSocketState.Open }) throw new InvalidOperationException("The ZeroTraceX browser extension is not connected.");
        var id = Interlocked.Increment(ref _next);
        var tcs = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously);
        Pending[id] = tcs;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(c);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        using var reg = limit.Token.Register(() => tcs.TrySetCanceled());
        var node = JsonSerializer.SerializeToNode(payload)!.AsObject();
        node["id"] = id;
        await SendLock.WaitAsync(limit.Token);
        try { await s.SendAsync(Encoding.UTF8.GetBytes(node.ToJsonString()), WebSocketMessageType.Text, true, limit.Token); }
        finally { SendLock.Release(); }
        try { return await tcs.Task; }
        catch (OperationCanceledException) when (!c.IsCancellationRequested) { throw new TimeoutException("The browser extension did not answer within 20s."); }
        finally { Pending.TryRemove(id, out _); }
    }

    static string? TabId(string? tabId) => int.TryParse(tabId, out var n) ? n.ToString() : null;

    public static async Task<string> Snapshot(string? tabId = null, CancellationToken c = default)
    {
        try
        {
            var r = await Command(new { cmd = "read", tabId = TabId(tabId) }, c);
            if (r["ok"]?.GetValue<bool>() == true) return r["text"]?.GetValue<string>() ?? "";
            return $"BRIDGE: {r["error"]?.GetValue<string>() ?? "the extension could not read that tab."}";
        }
        catch (Exception ex) { return $"BRIDGE ERROR: {ex.Message}"; }
    }

    static Outcome ActResult(JsonNode r, string what, int index, object evidence)
    {
        if (r["ok"]?.GetValue<bool>() != true) return new(false, $"Browser {what} failed: {r["error"]?.GetValue<string>() ?? "extension error"}", false);
        var res = r["text"]?.GetValue<string>() ?? "";
        return res switch
        {
            "MISSING" => new(false, $"Element [{index}] is no longer present. Call browser_read again first."),
            "STALE" => new(false, $"Element [{index}] changed since browser_read (page DOM updated). Call browser_read again before acting."),
            "PASSWORD" => new(false, "That's a password field; please handle it yourself."),
            _ => new(res.StartsWith("OK"), res.StartsWith("OK") ? $"{what} [{index}] {res[3..].Trim()}." : res, res.StartsWith("OK"), evidence)
        };
    }

    public static async Task<Outcome> Click(int index, string? tabId = null, CancellationToken c = default)
    {
        if (index < 1 || index > 80) return new(false, "Element index must be between 1 and 80.");
        try
        {
            var r = await Command(new { cmd = "click", tabId = TabId(tabId), index }, c);
            return ActResult(r, "Clicked", index, new { index, via = "extension" });
        }
        catch (Exception ex) { return new(false, $"Browser click failed: {ex.Message}", false); }
    }

    public static async Task<Outcome> Fill(int index, string text, bool submit = false, string? tabId = null, CancellationToken c = default)
    {
        if (index < 1 || index > 80) return new(false, "Element index must be between 1 and 80.");
        try
        {
            var r = await Command(new { cmd = "fill", tabId = TabId(tabId), index, text, submit }, c);
            return ActResult(r, "Filled", index, new { index, submit, via = "extension" });
        }
        catch (Exception ex) { return new(false, $"Browser fill failed: {ex.Message}", false); }
    }

    public static async Task<Outcome> Navigate(string url, string? tabId = null, CancellationToken c = default)
    {
        if (!Uri.TryCreate(url.Contains("://") ? url : "https://" + url, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http"))
            return new(false, "Only http:// and https:// URLs are allowed.");
        try
        {
            var r = await Command(new { cmd = "navigate", tabId = TabId(tabId), url = u.AbsoluteUri }, c);
            if (r["ok"]?.GetValue<bool>() == true) return new(true, $"Navigated to {u.Host}.", true, new { url = u.AbsoluteUri, via = "extension" });
            return new(false, $"Browser navigate failed: {r["error"]?.GetValue<string>() ?? "extension error"}", false);
        }
        catch (Exception ex) { return new(false, $"Browser navigate failed: {ex.Message}", false); }
    }
}
