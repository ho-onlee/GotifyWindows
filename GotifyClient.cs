using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace GotifyWindows;

public record GotifyMessage(string Title, string Message, int Priority, string AppName);

public class GotifyClient : IDisposable
{
    readonly AppSettings _s;
    readonly CancellationTokenSource _cts = new();
    readonly Dictionary<long, string> _apps = new();
    public event Action<GotifyMessage>? MessageReceived;
    public event Action<string>? StatusChanged;

    public GotifyClient(AppSettings s) => _s = s;

    public void Start() => Task.Run(Loop);

    string Base => _s.ServerUrl.Trim().TrimEnd('/');

    async Task Loop()
    {
        var ct = _cts.Token;
        if (string.IsNullOrWhiteSpace(_s.ServerUrl) || string.IsNullOrWhiteSpace(_s.ClientToken))
        {
            StatusChanged?.Invoke("Not configured");
            return;
        }
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await LoadApps(ct);
                var wsUrl = new Uri(Base.Replace("https://", "wss://").Replace("http://", "ws://") + "/stream");
                using var ws = new ClientWebSocket();
                ws.Options.SetRequestHeader("X-Gotify-Key", _s.ClientToken.Trim());
                StatusChanged?.Invoke("Connecting...");
                await ws.ConnectAsync(wsUrl, ct);
                StatusChanged?.Invoke("Connected");
                var buf = new byte[16384];
                while (ws.State == WebSocketState.Open)
                {
                    var sb = new StringBuilder();
                    WebSocketReceiveResult r;
                    do
                    {
                        r = await ws.ReceiveAsync(buf, ct);
                        if (r.MessageType == WebSocketMessageType.Close) break;
                        sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
                    } while (!r.EndOfMessage);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    Handle(sb.ToString());
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { StatusChanged?.Invoke("Disconnected: " + ex.Message); }
            try { await Task.Delay(5000, ct); } catch { return; }
        }
    }

    async Task LoadApps(CancellationToken ct)
    {
        try
        {
            using var http = new HttpClient();
            http.DefaultRequestHeaders.Add("X-Gotify-Key", _s.ClientToken.Trim());
            var json = await http.GetStringAsync(Base + "/application", ct);
            using var doc = JsonDocument.Parse(json);
            foreach (var a in doc.RootElement.EnumerateArray())
                _apps[a.GetProperty("id").GetInt64()] = a.GetProperty("name").GetString() ?? "";
        }
        catch (OperationCanceledException) { throw; }
        catch { }
    }

    void Handle(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            var appId = r.TryGetProperty("appid", out var a) ? a.GetInt64() : 0;
            _apps.TryGetValue(appId, out var app);
            var pri = r.TryGetProperty("priority", out var p) ? p.GetInt32() : 0;
            if (pri < _s.MinPriority) return;
            MessageReceived?.Invoke(new GotifyMessage(
                r.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "",
                r.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "",
                pri, app ?? "Gotify"));
        }
        catch { }
    }

    public static async Task<(bool ok, string message)> TestAsync(string url, string token)
    {
        try
        {
            url = url.Trim().TrimEnd('/');
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "http" && u.Scheme != "https"))
                return (false, "Invalid URL (must start with http:// or https://)");
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var ver = await http.GetAsync(url + "/version");
            if (!ver.IsSuccessStatusCode) return (false, $"Server responded {(int)ver.StatusCode} on /version");
            using var vdoc = JsonDocument.Parse(await ver.Content.ReadAsStringAsync());
            var version = vdoc.RootElement.TryGetProperty("version", out var v) ? v.GetString() : "?";
            if (string.IsNullOrWhiteSpace(token)) return (false, $"Server reachable (Gotify {version}) but token is empty");
            var req = new HttpRequestMessage(HttpMethod.Get, url + "/current/user");
            req.Headers.Add("X-Gotify-Key", token.Trim());
            var r = await http.SendAsync(req);
            if (r.StatusCode == System.Net.HttpStatusCode.Unauthorized || r.StatusCode == System.Net.HttpStatusCode.Forbidden)
                return (false, $"Server OK (Gotify {version}) but the client token was rejected");
            if (!r.IsSuccessStatusCode) return (false, $"Token check failed: {(int)r.StatusCode}");
            using var udoc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
            var name = udoc.RootElement.TryGetProperty("name", out var n) ? n.GetString() : "";
            return (true, $"Connected to Gotify {version} as '{name}'");
        }
        catch (Exception ex) { return (false, "Connection failed: " + ex.Message); }
    }

    public void Dispose() => _cts.Cancel();
}
