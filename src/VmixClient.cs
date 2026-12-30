using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;

namespace VmixSync;

public sealed record VmixInput(string Key, int Number, string Title, string Type)
{
    public override string ToString() => $"{Number}. {Title}";
}

public sealed record VmixOutput(string Type, int Number, string Source, int? Input);

public sealed class VmixState
{
    public string Version { get; init; } = "";
    public string Edition { get; init; } = "";
    public List<VmixInput> Inputs { get; init; } = new();
    public List<VmixOutput> Outputs { get; init; } = new();
    public int Active { get; init; }
    public int Preview { get; init; }
    public bool External { get; init; }

    public VmixInput? ByNumber(int n) => Inputs.FirstOrDefault(i => i.Number == n);
    public VmixInput? ByKey(string? key) => key == null ? null : Inputs.FirstOrDefault(i => i.Key == key);
    public VmixInput? ByTitle(string? title) =>
        title == null ? null : Inputs.FirstOrDefault(i => string.Equals(i.Title, title, StringComparison.OrdinalIgnoreCase));

    public static VmixState Parse(string xml)
    {
        var root = XDocument.Parse(xml).Root ?? throw new InvalidDataException("Empty XML");
        if (root.Name.LocalName != "vmix") throw new InvalidDataException("Not a vMix response");

        static int Int(string? s) => int.TryParse(s, out var v) ? v : 0;

        var inputs = root.Element("inputs")?.Elements("input").Select(e => new VmixInput(
            (string?)e.Attribute("key") ?? "",
            Int((string?)e.Attribute("number")),
            (string?)e.Attribute("title") ?? "",
            (string?)e.Attribute("type") ?? "")).ToList() ?? new();

        var outputs = root.Element("outputs")?.Elements("output").Select(e => new VmixOutput(
            (string?)e.Attribute("type") ?? "",
            Int((string?)e.Attribute("number")),
            (string?)e.Attribute("source") ?? "",
            int.TryParse((string?)e.Attribute("inputNumber"), out var n) ? n : null)).ToList() ?? new();

        return new VmixState
        {
            Version = (string?)root.Element("version") ?? "",
            Edition = (string?)root.Element("edition") ?? "",
            Inputs = inputs,
            Outputs = outputs,
            Active = Int((string?)root.Element("active")),
            Preview = Int((string?)root.Element("preview")),
            External = string.Equals((string?)root.Element("external"), "True", StringComparison.OrdinalIgnoreCase),
        };
    }
}

public sealed class VmixClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly Uri _api;

    public string Address { get; }

    public static VmixClient FromAddress(string address)
    {
        var a = address.Trim();
        if (a.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) a = a[7..];
        a = a.TrimEnd('/');
        var port = 8088;
        var colon = a.LastIndexOf(':');
        if (colon > 0 && int.TryParse(a[(colon + 1)..], out var p) && p is > 0 and < 65536)
        {
            port = p;
            a = a[..colon];
        }
        return new VmixClient(a, port);
    }

    public VmixClient(string host, int port, string? user = null, string? password = null)
    {
        host = host.Trim();
        if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) host = host[7..];
        host = host.TrimEnd('/');
        Address = $"{host}:{port}";
        _api = new UriBuilder("http", host, port, "/api").Uri;
        _http = new HttpClient(new SocketsHttpHandler
        {
            UseProxy = false,
            ConnectTimeout = TimeSpan.FromSeconds(2),
            PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30),
        })
        {
            Timeout = TimeSpan.FromSeconds(3),
        };
        if (!string.IsNullOrEmpty(user))
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}"));
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);
        }
    }

    public async Task<VmixState> GetStateAsync(CancellationToken ct = default)
    {
        var xml = await GetAsync(_api, ct).ConfigureAwait(false);
        return VmixState.Parse(xml);
    }

    public Task FunctionAsync(string function, params (string Name, string? Value)[] args)
    {
        var sb = new StringBuilder("?Function=").Append(Uri.EscapeDataString(function));
        foreach (var (name, value) in args)
        {
            if (value == null) continue;
            sb.Append('&').Append(name).Append('=').Append(Uri.EscapeDataString(value));
        }
        return GetAsync(new Uri(_api.AbsoluteUri + sb), CancellationToken.None);
    }

    private async Task<string> GetAsync(Uri uri, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.GetAsync(uri, ct).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                var msg = body.Trim();
                if (msg.Length > 160) msg = msg[..160];
                throw new HttpRequestException($"{(int)resp.StatusCode} {msg}".Trim());
            }
            return body;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("Timeout");
        }
    }

    public void Dispose() => _http.Dispose();
}
