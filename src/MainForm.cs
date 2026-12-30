namespace VmixSync;

internal sealed class MainForm : Form
{
    private readonly AppSettings _s;
    private readonly PadButton[] _pads = new PadButton[AppSettings.ButtonCount];
    private readonly SemaphoreSlim _queue = new(1, 1);
    private readonly Button _settingsButton;
    private readonly ToolTip _tip = new();
    private readonly Dictionary<string, VmixClient> _clients = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _poll;
    private VmixState? _mainState;
    private int _last = -1;

    public MainForm()
    {
        _s = AppSettings.Load();
        Theme.Apply(this);
        Text = "کنترل همزمان vMix";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1280, 800);
        MinimumSize = new Size(800, 560);
        Padding = new Padding(6);

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 4, RightToLeft = RightToLeft.No };
        for (var i = 0; i < 6; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6));
        for (var i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        for (var i = 0; i < _pads.Length; i++)
        {
            var pad = new PadButton(i, _s.Buttons[i]);
            pad.MouseClick += async (_, e) => { if (e.Button == MouseButtons.Left) await Fire(pad); };
            _pads[i] = pad;
            grid.Controls.Add(pad, i % 6, i / 6);
        }

        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(1) };
        _settingsButton = Theme.Button("⚙ تنظیمات");
        _settingsButton.Click += (_, _) => OpenSettings();
        bar.Controls.Add(_settingsButton);

        Controls.Add(grid);
        Controls.Add(bar);

        Shown += (_, _) =>
        {
            StartPolling();
            if (string.IsNullOrWhiteSpace(_s.MainAddress)) OpenSettings();
        };
        FormClosing += (_, _) => { _poll?.Cancel(); Save(); };
        Theme.Finish(this);
    }

    private void OpenSettings()
    {
        using var f = new SettingsForm(_s);
        if (f.ShowDialog(this) != DialogResult.OK) return;
        _s.MainAddress = f.MainAddress;
        _s.Remotes = f.Remotes.ToList();
        _s.Buttons = f.Buttons.ToList();
        for (var i = 0; i < _pads.Length; i++)
        {
            _pads[i].Config = _s.Buttons[i];
            _pads[i].Invalidate();
        }
        Save();
        StartPolling();
    }

    private void Save()
    {
        try { _s.Save(); }
        catch (Exception ex) { MessageBox.Show(this, "ذخیره تنظیمات ناموفق بود: " + ex.Message, Text); }
    }

    private VmixClient Client(string address)
    {
        address = address.Trim();
        if (!_clients.TryGetValue(address, out var c))
            _clients[address] = c = VmixClient.FromAddress(address);
        return c;
    }

    private void StartPolling()
    {
        _poll?.Cancel();
        _mainState = null;
        UpdateLive();
        if (string.IsNullOrWhiteSpace(_s.MainAddress)) return;
        VmixClient client;
        try { client = Client(_s.MainAddress); }
        catch (Exception ex) { SetMainStatus(ex.Message); return; }
        _poll = new CancellationTokenSource();
        _ = PollAsync(client, _poll.Token);
    }

    private async Task PollAsync(VmixClient client, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var delay = 500;
            try
            {
                var st = await client.GetStateAsync(ct);
                if (ct.IsCancellationRequested) return;
                _mainState = st;
                SetMainStatus(null);
            }
            catch (Exception ex)
            {
                if (ct.IsCancellationRequested) return;
                _mainState = null;
                SetMainStatus("دستگاه اول: " + ex.Message);
                delay = 2000;
            }
            UpdateLive();
            try { await Task.Delay(delay, ct); }
            catch (TaskCanceledException) { return; }
        }
    }

    private void SetMainStatus(string? error)
    {
        _settingsButton.ForeColor = error == null ? Theme.Text : Theme.Err;
        var tip = error ?? "دستگاه اول متصل است";
        if (_tip.GetToolTip(_settingsButton) != tip) _tip.SetToolTip(_settingsButton, tip);
    }

    private async Task Fire(PadButton pad)
    {
        _last = pad.Index;
        UpdateLive();
        pad.Flash = Theme.Warn;
        pad.Invalidate();
        var errors = await Run(pad.Config.Clone());
        _tip.SetToolTip(pad, string.Join("\n", errors));
        pad.Flash = errors.Count == 0 ? Theme.Ok : Theme.Err;
        pad.Invalidate();
        await Task.Delay(errors.Count == 0 ? 500 : 2000);
        pad.Flash = null;
        pad.Invalidate();
    }

    private async Task<List<string>> Run(ButtonConfig cfg)
    {
        await _queue.WaitAsync();
        try
        {
            var remote = _s.Remotes[cfg.Device];
            if (string.IsNullOrWhiteSpace(_s.MainAddress)) return new() { "IP دستگاه اول وارد نشده است" };
            if (string.IsNullOrWhiteSpace(remote.Address)) return new() { $"IP {AppSettings.RemoteName(cfg.Device)} وارد نشده است" };
            if (string.IsNullOrWhiteSpace(cfg.MainSource) || string.IsNullOrWhiteSpace(cfg.Source))
                return new() { "سورس این دکمه کامل وارد نشده است" };
            var jobs = new List<Task<string?>>
            {
                Send(_s.MainAddress, "دستگاه اول", "CutDirect", ("Input", cfg.MainSource.Trim())),
                Send(remote.Address, AppSettings.RemoteName(cfg.Device), cfg.Output,
                    ("Value", "Input"), ("Input", cfg.Source.Trim())),
            };
            var results = await Task.WhenAll(jobs);
            return results.Where(r => r != null).Select(r => r!).ToList();
        }
        finally { _queue.Release(); }
    }

    private async Task<string?> Send(string address, string name, string function, params (string, string?)[] args)
    {
        try
        {
            await Client(address).FunctionAsync(function, args);
            return null;
        }
        catch (Exception ex) { return $"{name}: {ex.Message}"; }
    }

    private void UpdateLive()
    {
        var active = _mainState?.ByNumber(_mainState.Active);
        foreach (var p in _pads)
        {
            var src = p.Config.MainSource.Trim();
            var live = p.Index == _last && active != null && src.Length > 0 && (src == active.Number.ToString()
                || src.Equals(active.Key, StringComparison.OrdinalIgnoreCase)
                || src.Equals(active.Title, StringComparison.OrdinalIgnoreCase));
            if (live != p.Live) { p.Live = live; p.Invalidate(); }
        }
    }
}
