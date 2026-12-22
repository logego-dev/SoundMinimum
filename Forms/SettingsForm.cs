using SoundMinimum.Models;
using SoundMinimum.Services;
using SoundMinimum.Themes;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;

namespace SoundMinimum.Forms;

public class SettingsForm : Form
{
    private readonly MasterSettingsService _master;
    private readonly MediaCacheService _cache;
    private readonly Action? _onScaleChanged;
    private readonly Action? _onLanguageChanged;
    private readonly Func<IEnumerable<string>>? _getActivePaths;
    private readonly Action? _onProfileImported;

    private readonly ComboBox _langCombo;
    private readonly ComboBox _scaleCombo;
    private readonly CheckBox _showTooltipsCheck;
    private readonly ComboBox _tooltipLangCombo;
    private readonly TextBox _defaultSlideBox;
    private readonly ComboBox _screenCombo;
    private readonly CheckBox _topMostCheck;
    private readonly CheckBox _screenEnabledCheck;
    private readonly NumericUpDown _transitionMsNum;
    private readonly ComboBox _bgBehaviorCombo;
    private readonly CheckBox _softStopCheck;
    private readonly NumericUpDown _softStopMsNum;
    private readonly CheckBox _confirmExitCheck;
    private readonly Label _cacheStatsLbl;
    private readonly ListBox _profileList;
    private readonly TextBox _profileNameBox;
    private readonly Button _btnDelProfile;

    private readonly double[] _scales = { 0.8, 0.9, 1.0, 1.1, 1.25, 1.4, 1.5, 1.75, 2.0 };

    public SettingsForm(
        MasterSettingsService master,
        MediaCacheService cache,
        Action? onScaleChanged = null,
        Action? onLanguageChanged = null,
        Func<IEnumerable<string>>? getActivePaths = null,
        Action? onProfileImported = null)
    {
        _master = master;
        _cache = cache;
        _onScaleChanged = onScaleChanged;
        _onLanguageChanged = onLanguageChanged;
        _getActivePaths = getActivePaths;
        _onProfileImported = onProfileImported;

        EnsureProfiles();

        Text = Loc.Get("Settings_Title") + " — Sound Minimum v3.2.1";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = DarkTheme.BgPanel;
        ForeColor = DarkTheme.FgText;
        Font = DarkTheme.FontNormal;
        ClientSize = new Size(560, 760);

        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = DarkTheme.BgPanel
        };
        Controls.Add(scroll);

        int pad = 16;
        int w = 512;
        int y = 14;

        var titleLbl = new Label
        {
            Text = "⚙ " + Loc.Get("Settings_Title") + " (v3.2.1)",
            Font = DarkTheme.FontTitle,
            ForeColor = DarkTheme.FgAccent,
            Location = new Point(pad, y),
            AutoSize = true
        };
        scroll.Controls.Add(titleLbl);
        y += 32;

        // 1. Language & UI Scale row
        scroll.Controls.Add(new Label
        {
            Text = Loc.Get("Settings_Language"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        });
        scroll.Controls.Add(new Label
        {
            Text = Loc.Get("Settings_UiScale"),
            Location = new Point(pad + 262, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        });
        y += 20;

        _langCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(pad, y),
            Width = 248,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        _langCombo.Items.AddRange(new object[] { "Русский (RU)", "English (EN)" });
        _langCombo.SelectedIndex = string.Equals(_master.Settings.Language, "en", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        scroll.Controls.Add(_langCombo);

        _scaleCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(pad + 262, y),
            Width = 250,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        foreach (var s in _scales)
        {
            string label = $"{Math.Round(s * 100)}%";
            if (Math.Abs(s - 1.0) < 0.01) label += " (100%)";
            _scaleCombo.Items.Add(label);
        }
        int bestIdx = 2;
        double minDiff = double.MaxValue;
        for (int i = 0; i < _scales.Length; i++)
        {
            double diff = Math.Abs(_scales[i] - _master.Settings.UiScale);
            if (diff < minDiff) { minDiff = diff; bestIdx = i; }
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
        scroll.Controls.Add(_scaleCombo);
        y += 32;

        // 1b. Tooltips Toggle + Independent Tooltip Language
        _showTooltipsCheck = new CheckBox
        {
            Text = Loc.Get("Settings_ShowTooltips"),
            Location = new Point(pad, y + 3),
            AutoSize = true,
            Checked = _master.Settings.ShowTooltips
        };
        scroll.Controls.Add(_showTooltipsCheck);

        scroll.Controls.Add(new Label
        {
            Text = Loc.Get("Settings_TooltipLanguage"),
            Location = new Point(pad + 262, y + 4),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        });

        _tooltipLangCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(pad + 372, y),
            Width = 140,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat,
            Enabled = _master.Settings.ShowTooltips
        };
        _tooltipLangCombo.Items.AddRange(new object[]
        {
            Loc.Get("Settings_TooltipLangAuto"),
            "Русский (RU)",
            "English (EN)"
        });
        _tooltipLangCombo.SelectedIndex = _master.Settings.TooltipLanguage?.ToLowerInvariant() switch
        {
            "ru" => 1,
            "en" => 2,
            _ => 0
        };
        _showTooltipsCheck.CheckedChanged += (_, _) => _tooltipLangCombo.Enabled = _showTooltipsCheck.Checked;
        scroll.Controls.Add(_tooltipLangCombo);
        y += 34;

        // 2. Profiles (Unlimited) + Pack Export/Import
        scroll.Controls.Add(new Label
        {
            Text = Loc.Get("Settings_Profiles"),
            Font = DarkTheme.FontBold,
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgOrange
        });
        y += 22;

        _profileList = new ListBox
        {
            Location = new Point(pad, y),
            Size = new Size(256, 86),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false
        };
        scroll.Controls.Add(_profileList);

        _profileNameBox = new TextBox
        {
            Location = new Point(pad + 266, y),
            Width = 246,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            BorderStyle = BorderStyle.FixedSingle
        };
        scroll.Controls.Add(_profileNameBox);

        var btnAddProfile = MakeBtn("+ " + Loc.Get("Profile_Create"), pad + 266, y + 30, 120, 26);
        btnAddProfile.Click += (_, _) => CreateProfileInSettings();
        scroll.Controls.Add(btnAddProfile);

        var btnRenameProfile = MakeBtn(Loc.Get("Profile_Rename"), pad + 392, y + 30, 120, 26);
        btnRenameProfile.Click += (_, _) => ApplySelectedProfileName();
        scroll.Controls.Add(btnRenameProfile);

        _btnDelProfile = MakeBtn(Loc.Get("Profile_Delete"), pad + 266, y + 60, 246, 26);
        _btnDelProfile.ForeColor = DarkTheme.FgRed;
        _btnDelProfile.Click += (_, _) => DeleteSelectedProfileInSettings();
        scroll.Controls.Add(_btnDelProfile);

        _profileList.SelectedIndexChanged += (_, _) =>
        {
            int idx = _profileList.SelectedIndex;
            if (idx >= 0 && idx < _master.Settings.Profiles.Count)
                _profileNameBox.Text = _master.Settings.Profiles[idx].Name;
        };
        _profileNameBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                ApplySelectedProfileName();
                e.SuppressKeyPress = true;
            }
        };
        RefreshProfileList(_master.Settings.ActiveProfileId);
        y += 94;

        var btnExportPack = MakeBtn(Loc.Get("Settings_ExportPack"), pad, y, 256, 26);
        btnExportPack.Click += (_, _) => ExportSelectedProfile();
        scroll.Controls.Add(btnExportPack);

        var btnImportPack = MakeBtn(Loc.Get("Settings_ImportPack"), pad + 266, y, 246, 26);
        btnImportPack.Click += (_, _) => ImportProfilePack();
        scroll.Controls.Add(btnImportPack);
        y += 36;

        // 3. Default Splash Image
        scroll.Controls.Add(new Label
        {
            Text = Loc.Get("Settings_DefaultSlide"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        });
        y += 20;

        _defaultSlideBox = new TextBox
        {
            Location = new Point(pad, y),
            Width = 340,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            BorderStyle = BorderStyle.FixedSingle,
            ReadOnly = true,
            Text = _master.Settings.Stage.DefaultSlidePath
        };
        scroll.Controls.Add(_defaultSlideBox);

        var btnBrowse = MakeBtn(Loc.Get("Settings_Browse"), pad + 346, y - 1, 90, 24);
        btnBrowse.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = Loc.Get("Settings_DefaultSlide"),
                Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp|All Files|*.*"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                var cached = _cache.CacheFile(ofd.FileName, isFavorite: true);
                _defaultSlideBox.Text = cached;
                _master.Settings.Stage.DefaultSlidePath = cached;
            }
        };
        scroll.Controls.Add(btnBrowse);

        var btnReset = MakeBtn(Loc.Get("Settings_Reset"), pad + 442, y - 1, 70, 24);
        btnReset.ForeColor = DarkTheme.FgDim;
        btnReset.Click += (_, _) =>
        {
            _defaultSlideBox.Text = "";
            _master.Settings.Stage.DefaultSlidePath = "";
        };
        scroll.Controls.Add(btnReset);
        y += 34;

        // 4. Screen 2 Target & Transition
        scroll.Controls.Add(new Label
        {
            Text = Loc.Get("Settings_ScreenTarget"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        });
        y += 20;

        _screenCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(pad, y),
            Width = 418,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        PopulateScreens();
        scroll.Controls.Add(_screenCombo);

        var btnRefreshScreens = MakeBtn(Loc.Get("Settings_RefreshScreens"), pad + 424, y - 1, 88, 24);
        btnRefreshScreens.Click += (_, _) => PopulateScreens();
        scroll.Controls.Add(btnRefreshScreens);
        y += 30;

        _topMostCheck = new CheckBox
        {
            Text = Loc.Get("Settings_ScreenTopMost"),
            Location = new Point(pad, y),
            AutoSize = true,
            Checked = _master.Settings.Stage.TopMost
        };
        scroll.Controls.Add(_topMostCheck);

        _screenEnabledCheck = new CheckBox
        {
            Text = Loc.Get("Settings_ScreenEnabled"),
            Location = new Point(pad + 245, y),
            AutoSize = true,
            Checked = _master.Settings.Stage.ScreenEnabled
        };
        scroll.Controls.Add(_screenEnabledCheck);
        y += 28;

        scroll.Controls.Add(new Label
        {
            Text = Loc.Get("Settings_TransitionMs"),
            Location = new Point(pad, y + 3),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        });
        _transitionMsNum = new NumericUpDown
        {
            Location = new Point(pad + 260, y),
            Width = 90,
            Minimum = 0,
            Maximum = 2000,
            Increment = 50,
            Value = Math.Clamp(_master.Settings.Stage.TransitionDurationMs, 0, 2000),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText
        };
        scroll.Controls.Add(_transitionMsNum);
        y += 32;

        // 5. Audio Behavior & Soft Stop & Exit Protection
        scroll.Controls.Add(new Label
        {
            Text = Loc.Get("Settings_BgBehavior"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        });
        y += 20;

        _bgBehaviorCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(pad, y),
            Width = w,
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
        scroll.Controls.Add(_bgBehaviorCombo);
        y += 32;

        _softStopCheck = new CheckBox
        {
            Text = Loc.Get("Settings_SoftStop"),
            Location = new Point(pad, y + 2),
            AutoSize = true,
            Checked = _master.Settings.SoftStopFadeEnabled
        };
        scroll.Controls.Add(_softStopCheck);

        _softStopMsNum = new NumericUpDown
        {
            Location = new Point(pad + 340, y),
            Width = 80,
            Minimum = 100,
            Maximum = 1500,
            Increment = 50,
            Value = Math.Clamp(_master.Settings.SoftStopFadeMs, 100, 1500),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText
        };
        scroll.Controls.Add(_softStopMsNum);
        y += 28;

        _confirmExitCheck = new CheckBox
        {
            Text = Loc.Get("Settings_ConfirmExit"),
            Location = new Point(pad, y),
            AutoSize = true,
            Checked = _master.Settings.ConfirmExitOnAir
        };
        scroll.Controls.Add(_confirmExitCheck);
        y += 32;

        // 6. Media Cache Panel
        scroll.Controls.Add(new Label
        {
            Text = "💾 " + Loc.Get("Settings_CacheHeader"),
            Font = DarkTheme.FontBold,
            ForeColor = DarkTheme.FgAccent,
            Location = new Point(pad, y),
            AutoSize = true
        });
        y += 22;

        _cacheStatsLbl = new Label
        {
            Location = new Point(pad, y),
            Size = new Size(w, 20),
            ForeColor = DarkTheme.FgDim,
            Font = DarkTheme.FontSmall
        };
        scroll.Controls.Add(_cacheStatsLbl);
        RefreshCacheStats();
        y += 24;

        var btnClearCache = MakeBtn(Loc.Get("Settings_ClearCache"), pad, y, 220, 26);
        btnClearCache.Click += (_, _) =>
        {
            var keep = _getActivePaths?.Invoke();
            int removed = _cache.ClearTemporaryCache(keep);
            RefreshCacheStats();
            MessageBox.Show(Loc.Get("Settings_CacheCleared", removed), Loc.Get("Settings_Title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        scroll.Controls.Add(btnClearCache);
        y += 40;

        // Save / Cancel
        var btnSave = new Button
        {
            Text = Loc.Get("Settings_Save"),
            Location = new Point(pad + w - 200, y),
            Width = 96,
            Height = 30,
            BackColor = Color.FromArgb(25, 110, 65),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnSave.FlatAppearance.BorderColor = Color.FromArgb(50, 180, 100);
        btnSave.Click += (_, _) =>
        {
            ApplySelectedProfileName();

            string newLang = _langCombo.SelectedIndex == 1 ? "en" : "ru";
            string newTipLang = _tooltipLangCombo.SelectedIndex switch
            {
                1 => "ru",
                2 => "en",
                _ => "auto"
            };
            bool langChanged = !string.Equals(_master.Settings.Language, newLang, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(_master.Settings.TooltipLanguage, newTipLang, StringComparison.OrdinalIgnoreCase);

            _master.Settings.Language = newLang;
            _master.Settings.ShowTooltips = _showTooltipsCheck.Checked;
            _master.Settings.TooltipLanguage = newTipLang;

            _master.Settings.Stage.DefaultSlidePath = _defaultSlideBox.Text;
            _master.Settings.Stage.ScreenIndex = Math.Max(0, _screenCombo.SelectedIndex);
            _master.Settings.Stage.TopMost = _topMostCheck.Checked;
            _master.Settings.Stage.ScreenEnabled = _screenEnabledCheck.Checked;
            _master.Settings.Stage.TransitionDurationMs = (int)_transitionMsNum.Value;
            _master.Settings.BackgroundMusic.Behavior = behOptions[_bgBehaviorCombo.SelectedIndex].Item1;
            _master.Settings.SoftStopFadeEnabled = _softStopCheck.Checked;
            _master.Settings.SoftStopFadeMs = (int)_softStopMsNum.Value;
            _master.Settings.ConfirmExitOnAir = _confirmExitCheck.Checked;

            _master.Save();

            if (langChanged)
            {
                Loc.LoadLanguage(AppDomain.CurrentDomain.BaseDirectory, newLang, newTipLang);
                _onLanguageChanged?.Invoke();
            }

            DialogResult = DialogResult.OK;
            Close();
        };
        scroll.Controls.Add(btnSave);

        var btnCancel = MakeBtn(Loc.Get("Settings_Cancel"), pad + w - 96, y, 96, 30);
        btnCancel.Click += (_, _) => Close();
        scroll.Controls.Add(btnCancel);

        // Ensure bottom padding inside scroll
        scroll.Controls.Add(new Label { Location = new Point(pad, y + 40), Size = new Size(10, 10) });
    }

    private Button MakeBtn(string text, int x, int y, int w, int h)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat,
            Font = DarkTheme.FontSmall
        };
        b.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        return b;
    }

    private void PopulateScreens()
    {
        _screenCombo.Items.Clear();
        var screens = Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
        {
            var s = screens[i];
            string primaryTag = s.Primary ? " [Основной]" : "";
            _screenCombo.Items.Add($"Экран {i + 1} ({s.Bounds.Width}x{s.Bounds.Height}){primaryTag}");
        }
        int curScreen = _master.Settings.Stage.ScreenIndex;
        if (curScreen >= 0 && curScreen < screens.Length)
            _screenCombo.SelectedIndex = curScreen;
        else
            _screenCombo.SelectedIndex = Math.Min(1, Math.Max(0, screens.Length - 1));
    }

    private void RefreshCacheStats()
    {
        var st = _cache.GetStats();
        _cacheStatsLbl.Text = Loc.Get(
            "Settings_CacheStats",
            st.FavoriteCount,
            MediaCacheService.FormatBytes(st.FavoriteBytes),
            st.MediaCount,
            MediaCacheService.FormatBytes(st.MediaBytes));
    }

    private void RefreshProfileList(int selectProfileId = -1)
    {
        EnsureProfiles();
        _profileList.Items.Clear();
        int selIdx = 0;
        for (int i = 0; i < _master.Settings.Profiles.Count; i++)
        {
            var p = _master.Settings.Profiles[i];
            string mark = p.Id == _master.Settings.ActiveProfileId ? " ★" : "";
            _profileList.Items.Add($"#{i + 1}  {p.Name}{mark}");
            if (p.Id == selectProfileId) selIdx = i;
        }
        if (_profileList.Items.Count > 0)
            _profileList.SelectedIndex = Math.Clamp(selIdx, 0, _profileList.Items.Count - 1);
        _btnDelProfile.Enabled = _master.Settings.Profiles.Count > 1;
    }

    private void ApplySelectedProfileName()
    {
        int idx = _profileList.SelectedIndex;
        if (idx < 0 || idx >= _master.Settings.Profiles.Count) return;
        var trimmed = _profileNameBox.Text.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;
        if (_master.Settings.Profiles[idx].Name != trimmed)
        {
            _master.Settings.Profiles[idx].Name = trimmed;
            _master.Save();
            RefreshProfileList(_master.Settings.Profiles[idx].Id);
            _onProfileImported?.Invoke();
        }
    }

    private void CreateProfileInSettings()
    {
        EnsureProfiles();
        int nextId = _master.Settings.Profiles.Count > 0 ? _master.Settings.Profiles.Max(p => p.Id) + 1 : 1;
        string name = Loc.Get("Profile_NewName", _master.Settings.Profiles.Count + 1);
        var entry = new ProfileEntry { Id = nextId, Name = name };
        _master.Settings.Profiles.Add(entry);
        _master.Save();
        RefreshProfileList(nextId);
        _profileNameBox.Focus();
        _profileNameBox.SelectAll();
        _onProfileImported?.Invoke();
    }

    private void DeleteSelectedProfileInSettings()
    {
        EnsureProfiles();
        if (_master.Settings.Profiles.Count <= 1)
        {
            MessageBox.Show(Loc.Get("Profile_CannotDeleteLast"), Loc.Get("Settings_Title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        int idx = _profileList.SelectedIndex;
        if (idx < 0 || idx >= _master.Settings.Profiles.Count) return;

        var target = _master.Settings.Profiles[idx];
        if (MessageBox.Show(Loc.Get("Profile_DeleteConfirm", target.Name), Loc.Get("Settings_Title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        bool wasActive = target.Id == _master.Settings.ActiveProfileId;
        _master.Settings.Profiles.RemoveAt(idx);
        if (wasActive)
        {
            int nextIdx = Math.Clamp(idx, 0, _master.Settings.Profiles.Count - 1);
            _master.Settings.ActiveProfileId = _master.Settings.Profiles[nextIdx].Id;
        }
        _master.Save();
        RefreshProfileList(_master.Settings.ActiveProfileId);
        _onProfileImported?.Invoke();
    }

    private void ExportSelectedProfile()
    {
        int idx = _profileList.SelectedIndex;
        var selected = (idx >= 0 && idx < _master.Settings.Profiles.Count)
            ? _master.Settings.Profiles[idx]
            : _master.Settings.Profiles.FirstOrDefault(p => p.Id == _master.Settings.ActiveProfileId);
        if (selected == null) return;

        using var sfd = new SaveFileDialog
        {
            Filter = "Sound Minimum Profile Pack|*.smpack",
            FileName = $"{selected.Name}.smpack"
        };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                ProfilePackageService.ExportProfile(selected, _cache, sfd.FileName);
                MessageBox.Show(Loc.Get("Settings_PackExported", sfd.FileName), Loc.Get("Settings_Title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void ImportProfilePack()
    {
        using var ofd = new OpenFileDialog
        {
            Filter = "Sound Minimum Profile Pack|*.smpack"
        };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var imported = ProfilePackageService.ImportProfile(ofd.FileName, _cache);
            var choice = MessageBox.Show(
                Loc.Get("Settings_ImportModePrompt", imported.Name),
                Loc.Get("Settings_Title"),
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);

            if (choice == DialogResult.Cancel) return;

            if (choice == DialogResult.Yes)
            {
                int nextId = _master.Settings.Profiles.Count > 0 ? _master.Settings.Profiles.Max(p => p.Id) + 1 : 1;
                imported.Id = nextId;
                if (string.IsNullOrWhiteSpace(imported.Name))
                    imported.Name = Loc.Get("Profile_NewName", _master.Settings.Profiles.Count + 1);
                _master.Settings.Profiles.Add(imported);
                _master.Settings.ActiveProfileId = nextId;
                _master.Save();
                RefreshProfileList(nextId);
                _onProfileImported?.Invoke();
                RefreshCacheStats();
                MessageBox.Show(Loc.Get("Settings_PackImportedNew", imported.Name), Loc.Get("Settings_Title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                int idx = _profileList.SelectedIndex;
                if (idx < 0 || idx >= _master.Settings.Profiles.Count)
                    idx = _master.Settings.Profiles.FindIndex(p => p.Id == _master.Settings.ActiveProfileId);
                if (idx >= 0)
                {
                    int targetId = _master.Settings.Profiles[idx].Id;
                    imported.Id = targetId;
                    _master.Settings.Profiles[idx] = imported;
                    _master.Save();
                    RefreshProfileList(targetId);
                    _onProfileImported?.Invoke();
                    RefreshCacheStats();
                    MessageBox.Show(Loc.Get("Settings_PackImported", idx + 1), Loc.Get("Settings_Title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void EnsureProfiles()
    {
        if (_master.Settings.Profiles == null || _master.Settings.Profiles.Count == 0)
        {
            _master.Settings.Profiles = new List<ProfileEntry>
            {
                new() { Id = 1, Name = Loc.Get("Profile_1") },
                new() { Id = 2, Name = Loc.Get("Profile_2") },
                new() { Id = 3, Name = Loc.Get("Profile_3") },
                new() { Id = 4, Name = Loc.Get("Profile_4") }
            };
            _master.Settings.ActiveProfileId = 1;
            _master.Save();
        }
        if (!_master.Settings.Profiles.Any(p => p.Id == _master.Settings.ActiveProfileId))
        {
            _master.Settings.ActiveProfileId = _master.Settings.Profiles[0].Id;
        }
    }
}
