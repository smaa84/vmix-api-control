using System.Text.Json;
using System.Text.Json.Serialization;

namespace VmixSync;

public sealed class RemoteDevice
{
    public string Address { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MainSource { get; set; }
}

public sealed class ButtonConfig
{
    public string Label { get; set; } = "";
    public string MainSource { get; set; } = "";
    public int Device { get; set; }
    public string Output { get; set; } = "SetOutputExternal2";
    public string Source { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LegacyTarget>? Targets { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LegacyCommand>? Commands { get; set; }

    public ButtonConfig Clone() => (ButtonConfig)MemberwiseClone();

    public static ButtonConfig Default(int n) => new()
    {
        Label = $"CAM{n}",
        MainSource = ((n - 1) / 8 + 1).ToString(),
        Device = (n - 1) / 8,
        Source = ((n - 1) % 8 + 1).ToString(),
    };
}

public sealed class LegacyTarget
{
    public string Address { get; set; } = "";
    public string Source { get; set; } = "";
}

public sealed class LegacyCommand
{
    public int Device { get; set; }
    public string? Target { get; set; }
    public string Input { get; set; } = "";
}

public sealed class LegacyDevice
{
    public bool Enabled { get; set; } = true;
    public string Host { get; set; } = "";
    public int Port { get; set; } = 8088;

    public string Address => string.IsNullOrWhiteSpace(Host) ? "" : Port == 8088 ? Host : $"{Host}:{Port}";
}

public sealed class AppSettings
{
    public const int ButtonCount = 24;
    public const int RemoteCount = 3;

    public string MainAddress { get; set; } = "";
    public List<RemoteDevice> Remotes { get; set; } = new();
    public List<ButtonConfig> Buttons { get; set; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LegacyDevice>? Devices { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LegacyDevice? A { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LegacyDevice? B { get; set; }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VmixSync", "settings.json");

    public static string RemoteName(int i) => $"دستگاه {i + 2}";

    public static readonly (string Name, string Function)[] Outputs =
    {
        ("External 2", "SetOutputExternal2"),
        ("Output 2", "SetOutput2"),
        ("Output 3", "SetOutput3"),
        ("Output 4", "SetOutput4"),
        ("Fullscreen", "SetOutputFullscreen"),
        ("Fullscreen 2", "SetOutputFullscreen2"),
    };

    public static AppSettings Load(string? path = null)
    {
        path ??= FilePath;
        AppSettings? s = null;
        if (File.Exists(path))
        {
            try { s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json); }
            catch when (path == FilePath)
            {
                File.Copy(path, path + ".broken", true);
            }
        }
        s ??= new();
        s.Normalize();
        return s;
    }

    public void Normalize()
    {
        Remotes ??= new();
        Buttons ??= new();
        var legacy = Devices ?? (A != null || B != null ? new List<LegacyDevice> { A ?? new(), B ?? new() } : null);
        var isLegacy = Remotes.Count == 0 && Buttons.Any(b => b.Targets != null || b.Commands != null);

        if (legacy is { Count: > 0 } && string.IsNullOrWhiteSpace(MainAddress)) MainAddress = legacy[0].Address;
        if (Remotes.Count == 0)
        {
            if (legacy != null)
                Remotes.AddRange(legacy.Skip(1).Take(RemoteCount).Select(d => new RemoteDevice { Address = d.Enabled ? d.Address : "" }));
            else if (isLegacy)
                Remotes.AddRange(Buttons.SelectMany(b => b.Targets ?? new()).Select(t => t.Address.Trim())
                    .Where(a => a.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(RemoteCount)
                    .Select(a => new RemoteDevice { Address = a }));
        }
        if (isLegacy) Buttons.Clear();
        Devices = null;
        A = B = null;

        while (Remotes.Count < RemoteCount) Remotes.Add(new RemoteDevice());
        if (Remotes.Count > RemoteCount) Remotes.RemoveRange(RemoteCount, Remotes.Count - RemoteCount);

        while (Buttons.Count < ButtonCount) Buttons.Add(ButtonConfig.Default(Buttons.Count + 1));
        if (Buttons.Count > ButtonCount) Buttons.RemoveRange(ButtonCount, Buttons.Count - ButtonCount);
        for (var i = 0; i < Buttons.Count; i++)
        {
            var b = Buttons[i];
            if (string.IsNullOrWhiteSpace(b.Label)) b.Label = $"CAM{i + 1}";
            b.Device = Math.Clamp(b.Device, 0, RemoteCount - 1);
            b.Source ??= "";
            if (string.IsNullOrWhiteSpace(b.MainSource))
                b.MainSource = Remotes[b.Device].MainSource is { Length: > 0 } m ? m : (b.Device + 1).ToString();
            if (!Outputs.Any(o => o.Function == b.Output)) b.Output = Outputs[0].Function;
            b.Targets = null;
            b.Commands = null;
        }
        foreach (var r in Remotes) r.MainSource = null;
    }

    public void Save(string? path = null)
    {
        path ??= FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, true);
    }
}
