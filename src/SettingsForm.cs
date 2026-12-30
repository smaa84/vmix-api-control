namespace VmixSync;

internal sealed class SettingsForm : Form
{
    private readonly TextBox _main;
    private readonly TextBox[] _remotes = new TextBox[AppSettings.RemoteCount];
    private readonly DataGridView _grid;

    public string MainAddress => _main.Text.Trim();
    public List<RemoteDevice> Remotes { get; } = new();
    public List<ButtonConfig> Buttons { get; } = new();

    public SettingsForm(AppSettings s)
    {
        Theme.Apply(this);
        Text = "تنظیمات";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 760);
        MinimumSize = new Size(800, 560);
        MinimizeBox = false;
        ShowInTaskbar = false;
        Padding = new Padding(12);

        var dev = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 6, Padding = new Padding(0, 0, 0, 8) };
        _main = Field(s.MainAddress);
        AddDevice(dev, 0, "IP دستگاه اول", _main);
        for (var i = 0; i < AppSettings.RemoteCount; i++)
        {
            _remotes[i] = Field(s.Remotes[i].Address);
            AddDevice(dev, i + 1, "IP " + AppSettings.RemoteName(i), _remotes[i]);
        }

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            BackgroundColor = Theme.Panel,
            BorderStyle = BorderStyle.None,
            GridColor = Theme.Border,
            EnableHeadersVisualStyles = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            EditMode = DataGridViewEditMode.EditOnEnter,
        };
        _grid.DefaultCellStyle.BackColor = Theme.Field;
        _grid.DefaultCellStyle.ForeColor = Theme.Text;
        _grid.DefaultCellStyle.SelectionBackColor = Theme.Accent;
        _grid.DefaultCellStyle.SelectionForeColor = Color.White;
        _grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Bg;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
        _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Bg;
        _grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4);

        var name = TextColumn("دکمه", 70);
        name.ReadOnly = true;
        name.DefaultCellStyle.BackColor = Theme.Panel;
        var device = ComboColumn("و دستگاه", Enumerable.Range(0, AppSettings.RemoteCount).Select(AppSettings.RemoteName));
        var output = ComboColumn("اوتپوت", AppSettings.Outputs.Select(o => o.Name));
        _grid.Columns.AddRange(name, TextColumn("دستگاه اول سورس", 100), device, output, TextColumn("سورس اوتپوت", 100));

        foreach (var b in s.Buttons)
            _grid.Rows.Add(b.Label, b.MainSource, AppSettings.RemoteName(b.Device),
                AppSettings.Outputs.First(o => o.Function == b.Output).Name, b.Source);

        _grid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_grid.CurrentCell is DataGridViewComboBoxCell && _grid.IsCurrentCellDirty)
                _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };

        var hint = new Label
        {
            Dock = DockStyle.Bottom, Height = 28, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft,
            Text = "هر ردیف: دستگاه اول به این سورس کات می‌کند و همزمان اوتپوت دستگاه انتخاب‌شده به سورس اوتپوت تغییر می‌کند.",
        };

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        var save = Theme.Button("ذخیره", Theme.Accent);
        save.Click += (_, _) => Commit();
        var cancel = Theme.Button("انصراف");
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        var fill = Theme.Button("کپی این مقدار به ردیف‌های پایین");
        fill.Click += (_, _) => FillDown();
        bottom.Controls.AddRange(new Control[] { save, cancel, fill });

        Controls.Add(_grid);
        Controls.Add(hint);
        Controls.Add(bottom);
        Controls.Add(dev);
        Theme.Finish(this);

        var h = LogicalToDeviceUnits(24);
        _grid.RowTemplate.Height = h;
        foreach (DataGridViewRow r in _grid.Rows) r.Height = h;
        Shown += (_, _) => { _grid.EndEdit(); _main.Focus(); };
    }

    private void AddDevice(TableLayoutPanel t, int index, string label, TextBox box)
    {
        var col = (index % 2) * 3;
        var row = index / 2;
        t.Controls.Add(Theme.Label(label, Theme.Text), col, row);
        t.Controls.Add(box, col + 1, row);
        t.Controls.Add(TestButton(box), col + 2, row);
    }

    private static DataGridViewTextBoxColumn TextColumn(string header, float weight) => new()
    {
        HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable,
    };

    private static DataGridViewComboBoxColumn ComboColumn(string header, IEnumerable<string> items)
    {
        var c = new DataGridViewComboBoxColumn { HeaderText = header, FlatStyle = FlatStyle.Flat, SortMode = DataGridViewColumnSortMode.NotSortable };
        foreach (var i in items) c.Items.Add(i);
        return c;
    }

    private static TextBox Field(string text)
    {
        var t = Theme.TextBox(text, 170);
        t.RightToLeft = RightToLeft.No;
        t.Margin = new Padding(3, 5, 3, 3);
        return t;
    }

    private Button TestButton(TextBox address)
    {
        var b = Theme.Button("تست");
        b.Margin = new Padding(3, 3, 16, 3);
        b.Click += async (_, _) =>
        {
            b.Enabled = false;
            b.ForeColor = Theme.Text;
            b.Text = "...";
            try
            {
                using var c = VmixClient.FromAddress(address.Text);
                var st = await c.GetStateAsync();
                if (IsDisposed) return;
                b.Text = $"✓ {st.Inputs.Count} ورودی";
                b.ForeColor = Theme.Ok;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                b.Text = "✗ خطا";
                b.ForeColor = Theme.Err;
                MessageBox.Show(this, ex.Message, address.Text);
            }
            b.Enabled = true;
        };
        return b;
    }

    private string Cell(int row, int col) => Convert.ToString(_grid.Rows[row].Cells[col].Value)?.Trim() ?? "";

    private void FillDown()
    {
        _grid.EndEdit();
        var cur = _grid.CurrentCell;
        if (cur == null || cur.ColumnIndex == 0) return;
        var value = Cell(cur.RowIndex, cur.ColumnIndex);
        for (var r = cur.RowIndex + 1; r < _grid.Rows.Count; r++) _grid.Rows[r].Cells[cur.ColumnIndex].Value = value;
    }

    private void Commit()
    {
        _grid.EndEdit();
        Remotes.Clear();
        Buttons.Clear();
        foreach (var r in _remotes) Remotes.Add(new RemoteDevice { Address = r.Text.Trim() });
        for (var r = 0; r < _grid.Rows.Count; r++)
        {
            var dev = Cell(r, 2);
            var outName = Cell(r, 3);
            Buttons.Add(new ButtonConfig
            {
                Label = Cell(r, 0),
                MainSource = Cell(r, 1),
                Device = Enumerable.Range(0, AppSettings.RemoteCount).FirstOrDefault(i => AppSettings.RemoteName(i) == dev),
                Output = AppSettings.Outputs.FirstOrDefault(o => o.Name == outName).Function ?? AppSettings.Outputs[0].Function,
                Source = Cell(r, 4),
            });
        }
        DialogResult = DialogResult.OK;
    }
}
