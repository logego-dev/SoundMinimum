using System.Globalization;
using NAudio.Wave;
using SoundMinimum.Audio;
using SoundMinimum.Controls;
using SoundMinimum.Models;
using SoundMinimum.Themes;

namespace SoundMinimum.Forms;

public class TrackSettingsForm : Form
{
    private readonly string _filePath;
    private readonly bool _isVideo;
    private readonly double _totalDuration;

    private readonly ModernTrackBar _volSlider;
    private readonly Label _volValueLbl;
    private readonly ModernTrackBar _fadeSlider;
    private readonly Label _fadeValueLbl;
    private readonly CheckBox _loopCheck;
    private readonly CheckBox _crossfadeCheck;
    private readonly CheckBox _favCheck;
    private readonly CheckBox? _audioOnlyCheck;

    private readonly TrimRangeBar _trimBar;
    private readonly TextBox _trimStartBox;
    private readonly TextBox _trimEndBox;
    private readonly Label _trimDurLbl;
    private readonly Button _previewBtn;

    private WaveOutEvent? _auditionOut;
    private AudioFileReader? _auditionReader;
    private SoftLimiterSampleProvider? _auditionGain;
    private readonly System.Windows.Forms.Timer _auditionTimer = new() { Interval = 50 };
    private bool _isPreviewing;
    private bool _suppressBoxEvents;

    public double VolumeValue { get; private set; }
    public double FadeDurationValue { get; private set; }
    public bool LoopValue { get; private set; }
    public bool CrossfadeValue { get; private set; }
    public bool FavoriteValue { get; private set; }
    public bool AudioOnlyValue { get; private set; }
    public double TrimStartValue { get; private set; }
    public double? TrimEndValue { get; private set; }

    public TrackSettingsForm(
        string displayName,
        string filePath,
        bool isVideo,
        double volume,
        double fadeDuration,
        bool loop,
        bool crossfade,
        bool isFavorite,
        double trimStart,
        double? trimEnd,
        bool showAudioOptions = true,
        bool showTooltips = true,
        bool audioOnly = false)
    {
        _filePath = filePath;
        _isVideo = isVideo;
        AudioOnlyValue = audioOnly;
        _totalDuration = ProbeDuration(filePath, isVideo);

        VolumeValue = Math.Clamp(volume, 0.25, 2.0);
        FadeDurationValue = Math.Clamp(fadeDuration, 0.0, 5.0);
        LoopValue = loop;
        CrossfadeValue = crossfade;
        FavoriteValue = isFavorite;
        TrimStartValue = Math.Clamp(trimStart, 0, Math.Max(0, _totalDuration - 0.1));
        TrimEndValue = trimEnd.HasValue
            ? Math.Clamp(trimEnd.Value, TrimStartValue + 0.1, _totalDuration)
            : null;

        Text = $"{Loc.Get("TrackSettings_Title")} — {displayName}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = DarkTheme.BgPanel;
        ForeColor = DarkTheme.FgText;
        Font = DarkTheme.FontNormal;
        ClientSize = new Size(490, 445);

        int pad = 16;
        int y = 14;

        var titleLbl = new Label
        {
            Text = displayName,
            Font = DarkTheme.FontBold,
            ForeColor = DarkTheme.FgAccent,
            Location = new Point(pad, y),
            Size = new Size(458, 22),
            AutoEllipsis = true
        };
        Controls.Add(titleLbl);
        y += 28;

        // Volume section (25% - 200%)
        var volLbl = new Label
        {
            Text = Loc.Get("TrackSettings_Volume"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim
        };
        Controls.Add(volLbl);

        _volValueLbl = new Label
        {
            Text = $"{Math.Round(VolumeValue * 100)}%",
            Location = new Point(390, y),
            Size = new Size(84, 20),
            TextAlign = ContentAlignment.MiddleRight,
            Font = DarkTheme.FontBold,
            ForeColor = DarkTheme.FgBright
        };
        Controls.Add(_volValueLbl);
        y += 22;

        _volSlider = new ModernTrackBar
        {
            Min = 25,
            Max = 200,
            Location = new Point(pad, y),
            Size = new Size(458, 24)
        };
        _volSlider.SetValueSilent((int)Math.Round(VolumeValue * 100));
        _volSlider.ValueChanged += (_, _) =>
        {
            VolumeValue = _volSlider.Value / 100.0;
            _volValueLbl.Text = $"{_volSlider.Value}%";
            if (_auditionGain != null)
                _auditionGain.Gain = (float)VolumeValue;
        };
        Controls.Add(_volSlider);
        y += 26;

        // Quick volume preset buttons
        int[] presets = { 50, 100, 150, 200 };
        int px = pad;
        foreach (int p in presets)
        {
            var btn = new Button
            {
                Text = $"{p}%",
                Location = new Point(px, y),
                Size = new Size(58, 24),
                BackColor = DarkTheme.BgInput,
                ForeColor = p == 100 ? DarkTheme.FgAccent : DarkTheme.FgText,
                FlatStyle = FlatStyle.Flat,
                Font = DarkTheme.FontSmall
            };
            btn.FlatAppearance.BorderColor = DarkTheme.BorderColor;
            int val = p;
            btn.Click += (_, _) => _volSlider.Value = val;
            Controls.Add(btn);
            px += 64;
        }
        y += 34;

        bool showFadeAndCrossfade = showAudioOptions || isVideo;
        // Fade duration (0.0 - 5.0 sec)
        var fadeLbl = new Label
        {
            Text = Loc.Get("TrackSettings_Fade"),
            Location = new Point(pad, y),
            AutoSize = true,
            ForeColor = DarkTheme.FgDim,
            Visible = showFadeAndCrossfade,
            Enabled = showAudioOptions
        };
        Controls.Add(fadeLbl);

        _fadeValueLbl = new Label
        {
            Text = $"{FadeDurationValue:0.0} s",
            Location = new Point(390, y),
            Size = new Size(84, 20),
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = DarkTheme.FgText,
            Visible = showFadeAndCrossfade,
            Enabled = showAudioOptions
        };
        Controls.Add(_fadeValueLbl);
        y += showFadeAndCrossfade ? 20 : 0;

        _fadeSlider = new ModernTrackBar
        {
            Min = 0,
            Max = 50,
            Location = new Point(pad, y),
            Size = new Size(458, 22),
            Visible = showFadeAndCrossfade,
            Enabled = showAudioOptions
        };
        _fadeSlider.SetValueSilent((int)Math.Round(FadeDurationValue * 10));
        _fadeSlider.ValueChanged += (_, _) =>
        {
            FadeDurationValue = _fadeSlider.Value / 10.0;
            _fadeValueLbl.Text = $"{FadeDurationValue:0.0} s";
        };
        Controls.Add(_fadeSlider);
        y += showFadeAndCrossfade ? 28 : 0;

        // Checkboxes
        _loopCheck = new CheckBox
        {
            Text = Loc.Get("TrackSettings_Loop"),
            Location = new Point(pad, y),
            AutoSize = true,
            Checked = LoopValue
        };
        Controls.Add(_loopCheck);

        _crossfadeCheck = new CheckBox
        {
            Text = Loc.Get("TrackSettings_Crossfade"),
            Location = new Point(pad + 220, y),
            AutoSize = true,
            Checked = CrossfadeValue,
            Visible = showFadeAndCrossfade,
            Enabled = showAudioOptions
        };
        Controls.Add(_crossfadeCheck);
        y += 24;

        _favCheck = new CheckBox
        {
            Text = Loc.Get("TrackSettings_Favorite"),
            Location = new Point(pad, y),
            AutoSize = true,
            Checked = FavoriteValue,
            ForeColor = DarkTheme.FgOrange
        };
        Controls.Add(_favCheck);

        if (_isVideo)
        {
            _audioOnlyCheck = new CheckBox
            {
                Text = Loc.Get("TrackSettings_AudioOnly"),
                Location = new Point(pad + 220, y),
                AutoSize = true,
                Checked = AudioOnlyValue,
                ForeColor = Color.FromArgb(80, 210, 255)
            };
            _audioOnlyCheck.CheckedChanged += (_, _) =>
            {
                AudioOnlyValue = _audioOnlyCheck.Checked;
                fadeLbl.Enabled = AudioOnlyValue;
                _fadeValueLbl.Enabled = AudioOnlyValue;
                _fadeSlider.Enabled = AudioOnlyValue;
                _crossfadeCheck.Enabled = AudioOnlyValue;
                if (_previewBtn != null)
                    _previewBtn.Enabled = AudioOnlyValue && File.Exists(filePath);
            };
            Controls.Add(_audioOnlyCheck);
            if (showTooltips)
            {
                var tt = new ToolTip { InitialDelay = 300, AutoPopDelay = 7000 };
                tt.SetToolTip(_audioOnlyCheck, Loc.GetTooltip("Tip_TrackAudioOnly"));
            }
        }
        y += 30;

        // Trim section
        var trimHeader = new Label
        {
            Text = "✂ " + Loc.Get("TrackSettings_TrimHeader"),
            Font = DarkTheme.FontBold,
            ForeColor = DarkTheme.FgAccent,
            Location = new Point(pad, y),
            AutoSize = true
        };
        Controls.Add(trimHeader);
        y += 22;

        _trimBar = new TrimRangeBar
        {
            Location = new Point(pad, y),
            Size = new Size(458, 38),
            TotalDuration = _totalDuration,
            TrimStart = TrimStartValue,
            TrimEnd = TrimEndValue ?? _totalDuration,
            Playhead = TrimStartValue
        };
        _trimBar.RangeChanged += () =>
        {
            TrimStartValue = _trimBar.TrimStart;
            TrimEndValue = _trimBar.TrimEnd >= _totalDuration - 0.15 ? null : _trimBar.TrimEnd;
            UpdateTrimTextBoxes();
        };
        _trimBar.PlayheadSeeked += sec =>
        {
            if (_auditionReader != null)
            {
                try { _auditionReader.CurrentTime = TimeSpan.FromSeconds(Math.Clamp(sec, 0, _auditionReader.TotalTime.TotalSeconds)); }
                catch { }
            }
        };
        Controls.Add(_trimBar);
        y += 44;

        var startLbl = new Label { Text = Loc.Get("TrackSettings_TrimStart"), Location = new Point(pad, y + 3), AutoSize = true, ForeColor = DarkTheme.FgDim };
        Controls.Add(startLbl);

        _trimStartBox = new TextBox
        {
            Location = new Point(pad + 64, y),
            Width = 76,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            BorderStyle = BorderStyle.FixedSingle
        };
        _trimStartBox.TextChanged += (_, _) => OnTrimTextEdited();
        Controls.Add(_trimStartBox);

        var endLbl = new Label { Text = Loc.Get("TrackSettings_TrimEnd"), Location = new Point(pad + 154, y + 3), AutoSize = true, ForeColor = DarkTheme.FgDim };
        Controls.Add(endLbl);

        _trimEndBox = new TextBox
        {
            Location = new Point(pad + 212, y),
            Width = 76,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            BorderStyle = BorderStyle.FixedSingle
        };
        _trimEndBox.TextChanged += (_, _) => OnTrimTextEdited();
        Controls.Add(_trimEndBox);

        var btnResetTrim = new Button
        {
            Text = Loc.Get("TrackSettings_ResetTrim"),
            Location = new Point(pad + 300, y - 1),
            Size = new Size(158, 25),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgDim,
            FlatStyle = FlatStyle.Flat,
            Font = DarkTheme.FontSmall
        };
        btnResetTrim.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        btnResetTrim.Click += (_, _) =>
        {
            TrimStartValue = 0;
            TrimEndValue = null;
            _trimBar.TrimStart = 0;
            _trimBar.TrimEnd = _totalDuration;
            UpdateTrimTextBoxes();
        };
        Controls.Add(btnResetTrim);
        y += 32;

        _trimDurLbl = new Label
        {
            Location = new Point(pad, y),
            Size = new Size(458, 18),
            ForeColor = DarkTheme.FgDim,
            Font = DarkTheme.FontSmall
        };
        Controls.Add(_trimDurLbl);
        y += 24;

        // Preview / Set In / Set Out row
        _previewBtn = new Button
        {
            Text = Loc.Get("TrackSettings_Preview"),
            Location = new Point(pad, y),
            Size = new Size(165, 26),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgAccent,
            FlatStyle = FlatStyle.Flat,
            Font = DarkTheme.FontSmall,
            Enabled = (!isVideo || AudioOnlyValue) && File.Exists(filePath)
        };
        _previewBtn.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        _previewBtn.Click += (_, _) => TogglePreview();
        Controls.Add(_previewBtn);

        var btnSetIn = new Button
        {
            Text = Loc.Get("TrackSettings_SetIn"),
            Location = new Point(pad + 172, y),
            Size = new Size(140, 26),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat,
            Font = DarkTheme.FontSmall
        };
        btnSetIn.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        btnSetIn.Click += (_, _) =>
        {
            _trimBar.TrimStart = _trimBar.Playhead;
            TrimStartValue = _trimBar.TrimStart;
            UpdateTrimTextBoxes();
        };
        Controls.Add(btnSetIn);

        var btnSetOut = new Button
        {
            Text = Loc.Get("TrackSettings_SetOut"),
            Location = new Point(pad + 318, y),
            Size = new Size(140, 26),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat,
            Font = DarkTheme.FontSmall
        };
        btnSetOut.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        btnSetOut.Click += (_, _) =>
        {
            _trimBar.TrimEnd = _trimBar.Playhead;
            TrimEndValue = _trimBar.TrimEnd >= _totalDuration - 0.15 ? null : _trimBar.TrimEnd;
            UpdateTrimTextBoxes();
        };
        Controls.Add(btnSetOut);
        y += 38;

        // Save / Cancel
        var btnSave = new Button
        {
            Text = Loc.Get("TrackSettings_Save"),
            Location = new Point(pad + 258, y),
            Size = new Size(96, 28),
            BackColor = Color.FromArgb(25, 110, 65),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnSave.FlatAppearance.BorderColor = Color.FromArgb(50, 180, 100);
        btnSave.Click += (_, _) =>
        {
            LoopValue = _loopCheck.Checked;
            CrossfadeValue = _crossfadeCheck.Checked;
            FavoriteValue = _favCheck.Checked;
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(btnSave);

        var btnCancel = new Button
        {
            Text = Loc.Get("TrackSettings_Cancel"),
            Location = new Point(pad + 362, y),
            Size = new Size(96, 28),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        btnCancel.FlatAppearance.BorderColor = DarkTheme.BorderColor;
        btnCancel.Click += (_, _) => Close();
        Controls.Add(btnCancel);

        ClientSize = new Size(490, y + 42);

        _auditionTimer.Tick += (_, _) =>
        {
            if (!_isPreviewing || _auditionReader == null) return;
            double pos = _auditionReader.CurrentTime.TotalSeconds;
            _trimBar.Playhead = pos;
            double end = TrimEndValue ?? _totalDuration;
            if (pos >= end - 0.05)
                StopPreview();
        };

        UpdateTrimTextBoxes();
        FormClosing += (_, _) => StopPreview();

        if (showTooltips)
        {
            var tip = new ToolTip { InitialDelay = 400, AutoPopDelay = 8000, ShowAlways = true };
            tip.SetToolTip(_volSlider, Loc.GetTooltip("Tip_TrackVol", Math.Round(VolumeValue * 100)));
            tip.SetToolTip(_trimBar, Loc.GetTooltip("Tip_TrackTrim"));
            tip.SetToolTip(_loopCheck, Loc.GetTooltip("Tip_TrackLoop"));
            tip.SetToolTip(_crossfadeCheck, Loc.GetTooltip("Tip_TrackXfd"));
            tip.SetToolTip(_favCheck, Loc.GetTooltip("Tip_TrackFav"));
        }
    }

    private void UpdateTrimTextBoxes()
    {
        _suppressBoxEvents = true;
        _trimStartBox.Text = FormatTime(TrimStartValue);
        double effectiveEnd = TrimEndValue ?? _totalDuration;
        _trimEndBox.Text = FormatTime(effectiveEnd);
        _trimDurLbl.Text = Loc.Get("TrackSettings_TrimDuration", FormatTime(Math.Max(0, effectiveEnd - TrimStartValue)));
        _suppressBoxEvents = false;
    }

    private void OnTrimTextEdited()
    {
        if (_suppressBoxEvents) return;
        if (TryParseTime(_trimStartBox.Text, out double s))
        {
            TrimStartValue = Math.Clamp(s, 0, Math.Max(0, _totalDuration - 0.1));
            _trimBar.TrimStart = TrimStartValue;
        }
        if (TryParseTime(_trimEndBox.Text, out double e))
        {
            double clamped = Math.Clamp(e, TrimStartValue + 0.1, _totalDuration);
            TrimEndValue = clamped >= _totalDuration - 0.15 ? null : clamped;
            _trimBar.TrimEnd = clamped;
        }
        double effectiveEnd = TrimEndValue ?? _totalDuration;
        _trimDurLbl.Text = Loc.Get("TrackSettings_TrimDuration", FormatTime(Math.Max(0, effectiveEnd - TrimStartValue)));
    }

    private void TogglePreview()
    {
        if (_isPreviewing)
        {
            StopPreview();
            return;
        }
        if (!File.Exists(_filePath)) return;

        try
        {
            _auditionReader = new AudioFileReader(_filePath) { Volume = 1.0f };
            _auditionReader.CurrentTime = TimeSpan.FromSeconds(TrimStartValue);
            _auditionGain = new SoftLimiterSampleProvider(_auditionReader, (float)VolumeValue);
            _auditionOut = new WaveOutEvent();
            _auditionOut.Init(_auditionGain);
            _auditionOut.Play();
            _isPreviewing = true;
            _previewBtn.Text = Loc.Get("TrackSettings_StopPreview");
            _auditionTimer.Start();
        }
        catch
        {
            StopPreview();
        }
    }

    private void StopPreview()
    {
        _auditionTimer.Stop();
        _isPreviewing = false;
        if (!_previewBtn.IsDisposed)
            _previewBtn.Text = Loc.Get("TrackSettings_Preview");

        try { _auditionOut?.Stop(); } catch { }
        try { _auditionOut?.Dispose(); } catch { }
        try { _auditionReader?.Dispose(); } catch { }
        _auditionOut = null;
        _auditionReader = null;
        _auditionGain = null;
    }

    private static double ProbeDuration(string path, bool isVideo)
    {
        if (!File.Exists(path)) return 60.0;
        if (!isVideo)
        {
            try
            {
                using var r = new AudioFileReader(path);
                return Math.Max(0.5, r.TotalTime.TotalSeconds);
            }
            catch { }
        }
        try
        {
            // Try TagLib/Shell or fallback to MediaFoundationReader for MP4/WMV
            using var mf = new MediaFoundationReader(path);
            return Math.Max(0.5, mf.TotalTime.TotalSeconds);
        }
        catch
        {
            return 120.0;
        }
    }

    private static string FormatTime(double seconds)
    {
        var ts = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return $"{(int)ts.TotalMinutes:D2}:{ts.Seconds:D2}.{ts.Milliseconds / 100}";
    }

    private static bool TryParseTime(string text, out double seconds)
    {
        seconds = 0;
        var parts = text.Trim().Split(':');
        if (parts.Length == 2 &&
            int.TryParse(parts[0], out int m) &&
            double.TryParse(parts[1].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double s))
        {
            seconds = m * 60.0 + s;
            return true;
        }
        return double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
    }
}
