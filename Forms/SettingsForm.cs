using System.Windows.Forms;
using SoundMinimum.Models;
using SoundMinimum.Services;
using SoundMinimum.Themes;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;

namespace SoundMinimum.Forms;

public class SettingsForm : Form
{
    private readonly MasterSettingsService _master;
    private readonly Action? _onScaleChanged;
    private readonly ComboBox _scaleCombo;
    private readonly TextBox _defaultSlideBox;
    private readonly ComboBox _screenCombo;
    private readonly CheckBox _topMostCheck;
    private readonly CheckBox _screenEnabledCheck;
    private readonly ComboBox _bgBehaviorCombo;
    private readonly TextBox[] _profileBoxes = new TextBox[4];

    private readonly double[] _scales = { 0.8, 0.9, 1.0, 1.1, 1.25, 1.4, 1.5, 1.75, 2.0 };

    public SettingsForm(MasterSettingsService master, Action? onScaleChanged = null)
    {
        _master = master;
        _onScaleChanged = onScaleChanged;

        EnsureProfiles();

        Text = Loc.Get("Settings_Title") + " — Sound Minimum v2";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = DarkTheme.BgPanel;
        ForeColor = DarkTheme.FgText;
        Font = DarkTheme.FontNormal;
        ClientSize = new System.Drawing.Size(480, 560);

        int pad = 16;
        int y = pad;

        // Title Header
        var titleLbl = new Label
        {
            Text = "⚙ " + Loc.Get("Settings_Title") + " (v2.0)",
            Font = DarkTheme.FontTitle,
            ForeColor = DarkTheme.FgAccent,
            Location = new Point(pad, y),
            AutoSize = true
        };
        Controls.Add(titleLbl);
        y += 32;

        // 1. Four Profiles Renaming Section (F2)
        var profHeaderLbl = new Label
        {
            Text = Loc.Get("Settings_Profiles"),
            Font = DarkTheme.FontBold,
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgOrange
        };
        Controls.Add(profHeaderLbl);
        y += 24;

        int profColW = 216;
        for (int i = 0; i < 4; i++)
        {
            var pEntry = _master.Settings.Profiles[i];
            int col = i % 2;
            int row = i / 2;
            int px = pad + col * (profColW + 16);
            int py = y + row * 28;

            var pLbl = new Label
            {
                Text = $"#{i + 1}:",
                Location = new Point(px, py + 3),
                Width = 24,
                ForeColor = (pEntry.Id == _master.Settings.ActiveProfileId) ? DarkTheme.FgAccent : DarkTheme.FgDim
            };
            Controls.Add(pLbl);

            var pBox = new TextBox
            {
                Location = new Point(px + 26, py),
                Width = profColW - 26,
                BackColor = DarkTheme.BgInput,
                ForeColor = DarkTheme.FgText,
                BorderStyle = BorderStyle.FixedSingle,
                Text = pEntry.Name
            };
            _profileBoxes[i] = pBox;
            Controls.Add(pBox);
        }
        y += 62;

        // 2. UI Scale Multiplier
        var scaleLbl = new Label
        {
            Text = Loc.Get("Settings_UiScale"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        };
        Controls.Add(scaleLbl);
        y += 20;

        _scaleCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(pad, y),
            Width = 448,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        foreach (var s in _scales)
        {
            string label = $"{Math.Round(s * 100)}%";
            if (Math.Abs(s - 1.0) < 0.01) label += " (100% - Default)";
            _scaleCombo.Items.Add(label);
        }

        int bestIdx = 2; // 1.0
        double minDiff = double.MaxValue;
        for (int i = 0; i < _scales.Length; i++)
        {
            double diff = Math.Abs(_scales[i] - _master.Settings.UiScale);
            if (diff < minDiff)
            {
                minDiff = diff;
                bestIdx = i;
            }
        }
        _scaleCombo.SelectedIndex = bestIdx;
        _scaleCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_scaleCombo.SelectedIndex >= 0)
            {
                double chosen = _scales[_scaleCombo.SelectedIndex];
                _master.Settings.UiScale = chosen;
                DarkTheme.ApplyScale(chosen);
                _onScaleChanged?.Invoke();
            }
        };
        Controls.Add(_scaleCombo);
        y += 34;

        // 3. Default Splash / Slide Image
        var defLbl = new Label
        {
            Text = Loc.Get("Settings_DefaultSlide"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        };
        Controls.Add(defLbl);
        y += 20;

        _defaultSlideBox = new TextBox
        {
            Location = new Point(pad, y),
            Width = 288,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            BorderStyle = BorderStyle.FixedSingle,
            ReadOnly = true,
            Text = _master.Settings.Stage.DefaultSlidePath
        };
        Controls.Add(_defaultSlideBox);

        var btnBrowse = new Button
        {
            Text = Loc.Get("Settings_Browse"),
            Location = new Point(pad + 294, y - 1),
            Width = 86,
            Height = 24,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        btnBrowse.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        btnBrowse.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select Default Splash / Slide Image",
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.webp|All Files|*.*"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _defaultSlideBox.Text = ofd.FileName;
                _master.Settings.Stage.DefaultSlidePath = ofd.FileName;
            }
        };
        Controls.Add(btnBrowse);

        var btnReset = new Button
        {
            Text = Loc.Get("Settings_Reset"),
            Location = new Point(pad + 386, y - 1),
            Width = 62,
            Height = 24,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgDim,
            FlatStyle = FlatStyle.Flat
        };
        btnReset.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        btnReset.Click += (_, _) =>
        {
            _defaultSlideBox.Text = "";
            _master.Settings.Stage.DefaultSlidePath = "";
        };
        Controls.Add(btnReset);
        y += 34;

        // 4. Target Screen
        var screenLbl = new Label
        {
            Text = Loc.Get("Settings_ScreenTarget"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        };
        Controls.Add(screenLbl);
        y += 20;

        _screenCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(pad, y),
            Width = 448,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        var screens = Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
        {
            var s = screens[i];
            string primaryTag = s.Primary ? " [Primary]" : "";
            _screenCombo.Items.Add($"Screen {i + 1} ({s.Bounds.Width}x{s.Bounds.Height}){primaryTag}");
        }
        int curScreen = _master.Settings.Stage.ScreenIndex;
        if (curScreen >= 0 && curScreen < screens.Length)
            _screenCombo.SelectedIndex = curScreen;
        else
            _screenCombo.SelectedIndex = Math.Min(1, screens.Length - 1);

        Controls.Add(_screenCombo);
        y += 32;

        // 5. Checkboxes: TopMost & ScreenEnabled
        _topMostCheck = new CheckBox
        {
            Text = Loc.Get("Settings_ScreenTopMost"),
            Location = new Point(pad, y),
            AutoSize = true,
            Checked = _master.Settings.Stage.TopMost,
            ForeColor = DarkTheme.FgText
        };
        Controls.Add(_topMostCheck);

        _screenEnabledCheck = new CheckBox
        {
            Text = Loc.Get("Settings_ScreenEnabled"),
            Location = new Point(pad + 200, y),
            AutoSize = true,
            Checked = _master.Settings.Stage.ScreenEnabled,
            ForeColor = DarkTheme.FgText
        };
        Controls.Add(_screenEnabledCheck);
        y += 28;

        // 6. Background Music Behavior
        var bgLbl = new Label
        {
            Text = "Background Behavior / Режим фона:",
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        };
        Controls.Add(bgLbl);
        y += 20;

        _bgBehaviorCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(pad, y),
            Width = 448,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        var behOptions = new[]
        {
            ("mix", Loc.Get("BgBehavior_Mix")),
            ("musicPausesSounds", Loc.Get("BgBehavior_MusicPausesSounds")),
            ("musicStopsSounds", Loc.Get("BgBehavior_MusicStopsSounds")),
            ("soundsPauseMusic", Loc.Get("BgBehavior_SoundsPauseMusic")),
            ("soundsStopMusic", Loc.Get("BgBehavior_SoundsStopMusic"))
        };
        int selBeh = 0;
        for (int i = 0; i < behOptions.Length; i++)
        {
            _bgBehaviorCombo.Items.Add(behOptions[i].Item2);
            if (behOptions[i].Item1 == _master.Settings.BackgroundMusic.Behavior)
                selBeh = i;
        }
        _bgBehaviorCombo.SelectedIndex = selBeh;
        Controls.Add(_bgBehaviorCombo);
        y += 36;

        // Action Buttons
        var btnSave = new Button
        {
            Text = Loc.Get("Settings_Save"),
            Location = new Point(pad + 258, y),
            Width = 92,
            Height = 28,
            BackColor = Color.FromArgb(25, 110, 65),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnSave.FlatAppearance.BorderColor = Color.FromArgb(50, 180, 100);
        btnSave.Click += (_, _) =>
        {
            for (int i = 0; i < 4; i++)
            {
                if (!string.IsNullOrWhiteSpace(_profileBoxes[i].Text))
                    _master.Settings.Profiles[i].Name = _profileBoxes[i].Text.Trim();
            }

            _master.Settings.Stage.DefaultSlidePath = _defaultSlideBox.Text;
            _master.Settings.Stage.ScreenIndex = _screenCombo.SelectedIndex;
            _master.Settings.Stage.TopMost = _topMostCheck.Checked;
            _master.Settings.Stage.ScreenEnabled = _screenEnabledCheck.Checked;
            _master.Settings.BackgroundMusic.Behavior = behOptions[_bgBehaviorCombo.SelectedIndex].Item1;
            _master.Save();
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(btnSave);

        var btnCancel = new Button
        {
            Text = Loc.Get("Settings_Cancel"),
            Location = new Point(pad + 356, y),
            Width = 92,
            Height = 28,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        btnCancel.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        btnCancel.Click += (_, _) =>
        {
            Close();
        };
        Controls.Add(btnCancel);
    }

    private void EnsureProfiles()
    {
        if (_master.Settings.Profiles == null || _master.Settings.Profiles.Count == 0)
        {
            _master.Settings.Profiles = new List<ProfileEntry>
            {
                new ProfileEntry { Id = 1, Name = "Profile 1" },
                new ProfileEntry { Id = 2, Name = "Profile 2" },
                new ProfileEntry { Id = 3, Name = "Profile 3" },
                new ProfileEntry { Id = 4, Name = "Profile 4" }
            };
            _master.Settings.ActiveProfileId = 1;
            _master.Save();
        }
        while (_master.Settings.Profiles.Count < 4)
        {
            int id = _master.Settings.Profiles.Count + 1;
            _master.Settings.Profiles.Add(new ProfileEntry { Id = id, Name = $"Profile {id}" });
        }
    }
}
