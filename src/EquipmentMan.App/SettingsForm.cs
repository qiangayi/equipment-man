using EquipmentMan.App.Controls;
using EquipmentMan.Core;

namespace EquipmentMan.App;

/// <summary>设置窗口：环境管理、按环境配置设备、告警阈值与通用选项。</summary>
internal sealed class SettingsForm : Form
{
    private const int MaxEnvironments = 4;

    private readonly List<DeviceSnapshot> _devices;
    private readonly List<EnvironmentProfile> _environments;
    private readonly List<SettingsRow> _items = [];
    private readonly FlowLayoutPanel _rows = new();
    private readonly EnvironmentBar _envBar = new();
    private readonly Label _editingLabel = new();
    private readonly ToggleSwitch _autoStart = new();
    private readonly ToggleSwitch _notify = new();
    private readonly Slider _warning = new();
    private readonly Slider _critical = new();
    private readonly Label _warningValue = new();
    private readonly Label _criticalValue = new();
    private readonly Slider _offset = new();
    private readonly Label _offsetValue = new();
    private readonly Button _renameEnv;
    private readonly Button _addEnv;
    private readonly Button _deleteEnv;
    private readonly Dictionary<string, string> _deviceNames = new(StringComparer.OrdinalIgnoreCase);

    private string _activeId;
    private string _editingId;
    private SettingsRow? _selected;

    private SettingsForm(IReadOnlyList<DeviceSnapshot> devices, AppSettings settings)
    {
        _devices = [.. devices];
        _environments = settings.Environments.Select(environment => environment.Clone()).ToList();
        SettingsStore.Normalize(new AppSettings { Environments = _environments, ActiveEnvironmentId = settings.ActiveEnvironmentId });
        _activeId = settings.ActiveEnvironmentId;
        _editingId = _activeId;

        foreach (var pair in settings.DeviceNames)
        {
            _deviceNames[pair.Key] = pair.Value;
        }

        Text = "设备面板 · 设置";
        Icon = AppIcon.Create();
        Theme.UseDarkTitleBar(this);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 904);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = new Font("Microsoft YaHei UI", 9.5f);

        var hint = new Label
        {
            Text = "每个环境记住一组要显示在任务栏的设备。",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Bounds = new Rectangle(16, 12, 408, 22),
            BackColor = Theme.Surface,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        };

        var envLabel = MakeSectionLabel("环境", 42);

        _envBar.Bounds = new Rectangle(16, 62, 280, 34);
        _envBar.EnvironmentSelected += (_, id) => SwitchEditing(id);

        var addEnv = MakeButton("＋ 新建", 306, 62, 98);
        _addEnv = addEnv;
        addEnv.Height = 34;
        addEnv.Click += (_, _) => AddEnvironment();

        _editingLabel.ForeColor = Theme.TextMuted;
        _editingLabel.AutoSize = false;
        _editingLabel.Bounds = new Rectangle(16, 106, 240, 24);
        _editingLabel.BackColor = Theme.Surface;
        _editingLabel.Font = new Font("Microsoft YaHei UI", 9f);

        _renameEnv = MakeChipButton("重命名", 292, 104, 56);
        _renameEnv.Click += (_, _) => RenameEnvironment();
        _deleteEnv = MakeChipButton("删除", 352, 104, 52);
        _deleteEnv.Click += (_, _) => DeleteEnvironment();

        var envNote = new Label
        {
            Text = "切换环境只影响任务栏显示哪些设备。",
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Bounds = new Rectangle(16, 136, 408, 20),
            BackColor = Theme.Surface,
            Font = new Font("Microsoft YaHei UI", 8.5f),
        };

        var deviceLabel = MakeSectionLabel("任务栏显示", 166);

        var listCard = new Card { Bounds = new Rectangle(16, 188, 408, 300) };
        _rows.Dock = DockStyle.Fill;
        _rows.FlowDirection = FlowDirection.TopDown;
        _rows.WrapContents = false;
        _rows.AutoScroll = true;
        _rows.Padding = new Padding(8, 8, 4, 8);
        _rows.BackColor = Theme.Surface2;
        listCard.Controls.Add(_rows);
        Theme.UseDarkScrollbars(_rows);

        var up = MakeButton("上移", 16, 496, 90);
        var down = MakeButton("下移", 112, 496, 90);
        var rename = MakeButton("重命名", 208, 496, 90);
        up.Click += (_, _) => MoveItem(-1);
        down.Click += (_, _) => MoveItem(1);
        rename.Click += (_, _) => RenameDevice();

        var batteryLabel = MakeSectionLabel("电量提醒", 544);
        var batteryCard = new Card { Bounds = new Rectangle(16, 566, 408, 106) };
        BuildSliderRow(batteryCard, "偏低", _warning, _warningValue, 8, Theme.Accent);
        BuildSliderRow(batteryCard, "告急", _critical, _criticalValue, 56, Theme.Critical);

        var generalLabel = MakeSectionLabel("通用", 688);
        var generalCard = new Card { Bounds = new Rectangle(16, 710, 408, 146) };
        BuildToggleRow(generalCard, "开机自动启动", _autoStart, 0);
        BuildToggleRow(generalCard, "低电量时弹提醒", _notify, 46);
        BuildOffsetRow(generalCard, 92);

        var ok = MakeButton("保存", 248, 866, 84);
        var cancel = MakeButton("取消", 340, 866, 84);
        ok.Kind = ButtonKind.Primary;
        ok.Click += (_, _) => Save();
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        AcceptButton = ok;
        CancelButton = cancel;

        Controls.AddRange(
        [
            hint, envLabel, _envBar, addEnv, _editingLabel, _renameEnv, _deleteEnv, envNote,
            deviceLabel, listCard, up, down, rename, batteryLabel, batteryCard,
            generalLabel, generalCard, ok, cancel,
        ]);

        _autoStart.Checked = settings.StartWithWindows;
        _notify.Checked = settings.NotifyOnLowBattery;
        _warning.Value = Math.Clamp(settings.WarningThreshold, 5, 60);
        _critical.Value = Math.Clamp(settings.CriticalThreshold, 1, 45);
        _offset.Value = Math.Clamp(settings.StripOffset, 0, 600);
        _offsetValue.Text = $"{_offset.Value} px";
        UpdateSliderLabels();

        RefreshEnvironmentBar();
        RebuildRows();
    }

    public List<EnvironmentProfile> Environments { get; private set; } = [];

    public string ActiveEnvironmentId { get; private set; } = string.Empty;

    public bool StartWithWindows { get; private set; }

    public bool NotifyOnLowBattery { get; private set; } = true;

    public int WarningThreshold { get; private set; } = 20;

    public int CriticalThreshold { get; private set; } = 10;

    public int StripOffset { get; private set; } = 56;

    public Dictionary<string, string> DeviceNames { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public static SettingsForm Create(IReadOnlyList<DeviceSnapshot> devices, AppSettings settings)
    {
        SettingsStore.Normalize(settings);
        return new SettingsForm(devices, settings);
    }

    private EnvironmentProfile Editing =>
        _environments.FirstOrDefault(environment => environment.Id == _editingId) ?? _environments[0];

    private static Label MakeSectionLabel(string text, int y) => new()
    {
        Text = text,
        ForeColor = Theme.TextMuted,
        AutoSize = false,
        Bounds = new Rectangle(16, y, 408, 18),
        BackColor = Theme.Surface,
        Font = new Font("Microsoft YaHei UI", 9f),
    };

    private static RoundedButton MakeButton(string text, int x, int y, int width) => new()
    {
        Text = text,
        Bounds = new Rectangle(x, y, width, 32),
    };

    private static RoundedButton MakeChipButton(string text, int x, int y, int width) => new()
    {
        Text = text,
        Bounds = new Rectangle(x, y, width, 26),
        Kind = ButtonKind.Ghost,
    };

    private void RefreshEnvironmentBar()
    {
        _envBar.SetEnvironments(_environments, _editingId);

        var editing = Editing;
        _editingLabel.Text = $"当前编辑「{editing.Name}」";
        _addEnv.Left = Math.Min(_envBar.Right + 10, 300);
        _deleteEnv.Enabled = _environments.Count > 1;
        _renameEnv.Enabled = true;
    }

    private void SwitchEditing(string id)
    {
        if (_editingId == id)
        {
            return;
        }

        CommitRowsToEnvironment();
        _editingId = id;
        RefreshEnvironmentBar();
        RebuildRows();
    }

    private void CommitRowsToEnvironment()
    {
        var environment = _environments.FirstOrDefault(item => item.Id == _editingId);
        if (environment is null)
        {
            return;
        }

        environment.Devices = _items.Where(item => item.Checked).Select(item => item.Device.Address).ToList();
    }

    private void RebuildRows()
    {
        var environment = Editing;
        var ordered = new List<DeviceSnapshot>();

        foreach (var address in environment.Devices)
        {
            var match = _devices.FirstOrDefault(d => string.Equals(d.Address, address, StringComparison.OrdinalIgnoreCase));
            if (match is not null && !ordered.Contains(match))
            {
                ordered.Add(match);
            }
        }

        foreach (var device in _devices)
        {
            if (!ordered.Contains(device))
            {
                ordered.Add(device);
            }
        }

        _rows.SuspendLayout();
        foreach (var control in _rows.Controls.Cast<Control>().ToArray())
        {
            control.Dispose();
        }

        _rows.Controls.Clear();
        _items.Clear();

        foreach (var device in ordered)
        {
            var display = _deviceNames.TryGetValue(device.Address, out var custom) && !string.IsNullOrWhiteSpace(custom)
                ? custom
                : device.Name;

            var row = new SettingsRow { Width = 372, Margin = new Padding(0, 0, 0, 4) };
            row.SetDevice(device, display, environment.Devices.Contains(device.Address, StringComparer.OrdinalIgnoreCase));
            row.Click += async (_, _) => await Task.CompletedTask;
            row.Click += (_, _) => SelectRow(row);
            _items.Add(row);
            _rows.Controls.Add(row);
        }

        _rows.ResumeLayout();
        Theme.ApplyScrollbarTheme(_rows);
        _selected = null;
    }

    private void SelectRow(SettingsRow row)
    {
        _selected = row;
        foreach (var item in _items)
        {
            item.Selected = ReferenceEquals(item, row);
        }
    }

    private void AddEnvironment()
    {
        if (_environments.Count >= MaxEnvironments)
        {
            MessageBox.Show(this, $"最多 {MaxEnvironments} 个环境。", "设备面板", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var name = Prompt("新建环境", $"环境 {_environments.Count + 1}");
        if (name is null)
        {
            return;
        }

        CommitRowsToEnvironment();
        var environment = new EnvironmentProfile { Name = name, Devices = [] };
        _environments.Add(environment);
        _editingId = environment.Id;
        RefreshEnvironmentBar();
        RebuildRows();
    }

    private void RenameEnvironment()
    {
        var editing = Editing;
        var name = Prompt("重命名环境", editing.Name);
        if (name is null)
        {
            return;
        }

        editing.Name = name;
        RefreshEnvironmentBar();
    }

    private void DeleteEnvironment()
    {
        if (_environments.Count <= 1)
        {
            return;
        }

        var editing = Editing;
        if (MessageBox.Show(this, $"删除环境「{editing.Name}」？", "设备面板",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
        {
            return;
        }

        var wasActive = editing.Id == _activeId;
        _environments.Remove(editing);

        if (wasActive)
        {
            // 删掉正在使用的环境时，自动切到列表里的第一个。
            _activeId = _environments[0].Id;
        }

        _editingId = _environments[0].Id;
        RefreshEnvironmentBar();
        RebuildRows();
    }

    private void BuildSliderRow(Card card, string title, Slider slider, Label value, int top, Color accent)
    {
        card.Controls.Add(new Label
        {
            Text = title,
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(14, top),
            BackColor = Theme.Surface2,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        });

        value.ForeColor = Theme.Text;
        value.AutoSize = true;
        value.BackColor = Theme.Surface2;
        value.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        value.Location = new Point(352, top);

        slider.Minimum = 1;
        slider.Maximum = title == "偏低" ? 60 : 45;
        slider.Accent = accent;
        slider.Bounds = new Rectangle(14, top + 26, 380, 18);
        slider.ValueChanged += (_, _) => UpdateSliderLabels();

        card.Controls.Add(value);
        card.Controls.Add(slider);
    }

    private void BuildToggleRow(Card card, string title, ToggleSwitch toggle, int top)
    {
        card.Controls.Add(new Label
        {
            Text = title,
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(14, top + 10),
            BackColor = Theme.Surface2,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        });

        toggle.Location = new Point(352, top + 6);
        card.Controls.Add(toggle);
    }

    private void BuildOffsetRow(Card card, int top)
    {
        card.Controls.Add(new Label
        {
            Text = "任务栏条左侧偏移",
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(14, top + 2),
            BackColor = Theme.Surface2,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        });

        _offsetValue.ForeColor = Theme.Text;
        _offsetValue.AutoSize = true;
        _offsetValue.BackColor = Theme.Surface2;
        _offsetValue.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        _offsetValue.Location = new Point(338, top + 2);
        _offsetValue.Text = "56 px";

        _offset.Minimum = 0;
        _offset.Maximum = 600;
        _offset.Bounds = new Rectangle(14, top + 28, 380, 18);
        _offset.ValueChanged += (_, _) => _offsetValue.Text = $"{_offset.Value} px";

        card.Controls.Add(_offsetValue);
        card.Controls.Add(_offset);
    }

    private void UpdateSliderLabels()
    {
        _warningValue.Text = $"{_warning.Value}%";
        _criticalValue.Text = $"{_critical.Value}%";
    }

    private void RenameDevice()
    {
        if (_selected is null)
        {
            return;
        }

        var name = Prompt("重命名设备", _selected.DisplayName);
        if (name is null)
        {
            return;
        }

        _selected.DisplayName = name;
        if (string.Equals(name, _selected.Device.Name, StringComparison.Ordinal))
        {
            _deviceNames.Remove(_selected.Device.Address);
        }
        else
        {
            _deviceNames[_selected.Device.Address] = name;
        }

        _selected.Invalidate();
    }

    private void MoveItem(int delta)
    {
        if (_selected is null)
        {
            return;
        }

        var index = _items.IndexOf(_selected);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= _items.Count)
        {
            return;
        }

        (_items[index], _items[target]) = (_items[target], _items[index]);

        _rows.SuspendLayout();
        _rows.Controls.Clear();
        foreach (var item in _items)
        {
            _rows.Controls.Add(item);
        }

        _rows.ResumeLayout();
        SelectRow(_selected);
    }

    private string? Prompt(string title, string initial)
    {
        using var dialog = new Form
        {
            Text = title,
            Icon = Icon,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(340, 130),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Font,
        };

        var box = new TextBox
        {
            Text = initial,
            Bounds = new Rectangle(16, 22, 308, 28),
            BackColor = Theme.Surface2,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Microsoft YaHei UI", 9.5f),
        };

        var ok = new RoundedButton { Text = "确定", Bounds = new Rectangle(156, 76, 80, 32), Kind = ButtonKind.Primary };
        ok.DialogResult = DialogResult.OK;
        var cancel = new RoundedButton { Text = "取消", Bounds = new Rectangle(244, 76, 80, 32) };
        cancel.DialogResult = DialogResult.Cancel;

        dialog.Controls.AddRange([box, ok, cancel]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return null;
        }

        var trimmed = box.Text.Trim();
        return trimmed.Length == 0 ? initial : trimmed;
    }

    private void Save()
    {
        CommitRowsToEnvironment();

        Environments = _environments.Select(environment => environment.Clone()).ToList();
        ActiveEnvironmentId = _activeId;
        DeviceNames = new Dictionary<string, string>(_deviceNames, StringComparer.OrdinalIgnoreCase);

        StartWithWindows = _autoStart.Checked;
        NotifyOnLowBattery = _notify.Checked;

        var thresholds = AlertThresholds.Normalize(_warning.Value, _critical.Value);
        WarningThreshold = thresholds.Warning;
        CriticalThreshold = thresholds.Critical;
        StripOffset = _offset.Value;

        DialogResult = DialogResult.OK;
    }
}
