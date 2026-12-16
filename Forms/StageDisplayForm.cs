using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LibVLCSharp.Shared;
using Microsoft.Win32;
using SoundMinimum.Models;
using SoundMinimum.Services;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;

using VlcMediaPlayer = LibVLCSharp.Shared.MediaPlayer;

namespace SoundMinimum.Forms;

public class StageDisplayForm : Form
{
    private class NonActivatingOverlay : Form
    {
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000020; // WS_EX_NOACTIVATE | WS_EX_TRANSPARENT
                return cp;
            }
        }
    }

    private readonly MasterSettingsService _master;
    private readonly PresentationService _presentation;
    private readonly MediaCacheService? _cache;
    private readonly ElementHost _elementHost;
    private readonly System.Windows.Controls.Grid _wpfGrid;
    private readonly System.Windows.Controls.Image _wpfImage;
    private readonly System.Windows.Controls.MediaElement _mediaElement;
    private readonly System.Windows.Shapes.Rectangle _wpfFadeRect;
    private readonly Panel _vlcPanel;

    private LibVLC? _libVLC;
    private VlcMediaPlayer? _mediaPlayer;

    private bool _isPriorityVideo;
    private bool _priorityVideoLoop;
    private bool _currentBgVideoLoop = true;
    private bool _isBlackout;

    private double _videoTrimStart;
    private double? _videoTrimEnd;
    private bool _videoTrimSeekPending;
    private double _pendingVideoSeekTarget;
    private string _currentDisplayedImagePath = "";
    private readonly object _previewLock = new();
    private string _cachedPreviewPath = "";
    private Bitmap? _cachedPreviewBitmap;

    private NonActivatingOverlay? _vlcOverlayForm;
    private readonly System.Windows.Forms.Timer _dipTimer = new() { Interval = 15 };
    private readonly System.Windows.Forms.Timer _videoMonitorTimer = new() { Interval = 50 };
    private readonly Stopwatch _dipSw = new();
    private Action? _dipPendingAction;
    private int _dipPhase = 0; // 0: idle, 1: fade out, 2: hold/swap, 3: fade in
    private int _dipHalfDurationMs = 150;
    private double _dipHoldStartMs = 0;

    public bool IsPriorityVideoActive => _isPriorityVideo;
    public bool IsPriorityVideoPaused { get; private set; }
    public bool IsPriorityVideoPlaying => _isPriorityVideo && !IsPriorityVideoPaused;
    public bool IsBlackout => _isBlackout;
    public double VideoTrimStart => _videoTrimStart;
    public double? VideoTrimEnd => _videoTrimEnd;
    public string CurrentDisplayedImagePath => _currentDisplayedImagePath;

    public event Action<KeyEventArgs>? OnForwardKey;
    public event Action? OnPriorityVideoEnded;
    public event Action? OnBackgroundMediaEnded;

    public string CurrentMode
    {
        get
        {
            if (_isBlackout) return "Blackout";
            if (_isPriorityVideo) return "PriorityVideo";
            return "Media";
        }
    }

    public double PriorityVideoPosition
    {
        get
        {
            if (_mediaPlayer != null && _vlcPanel.Visible)
            {
                try
                {
                    var t = _mediaPlayer.Time;
                    return t > 0 ? t / 1000.0 : 0.0;
                }
                catch { }
            }
            try
            {
                return _mediaElement.Dispatcher.Invoke(() => _mediaElement.Position.TotalSeconds);
            }
            catch { return 0.0; }
        }
    }

    public double PriorityVideoDuration
    {
        get
        {
            if (_mediaPlayer != null && _vlcPanel.Visible)
            {
                try
                {
                    var l = _mediaPlayer.Length;
                    return l > 0 ? l / 1000.0 : 0.0;
                }
                catch { }
            }
            try
            {
                return _mediaElement.Dispatcher.Invoke(() =>
                    _mediaElement.NaturalDuration.HasTimeSpan ? _mediaElement.NaturalDuration.TimeSpan.TotalSeconds : 0.0);
            }
            catch { return 0.0; }
        }
    }

    protected override bool ShowWithoutActivation => true;

    public StageDisplayForm(MasterSettingsService master, PresentationService presentation, MediaCacheService? cache = null)
    {
        _master = master;
        _presentation = presentation;
        _cache = cache;

        Text = "Sound Minimum Stage Display";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.Black;
        KeyPreview = true;

        _vlcPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            Visible = false,
            Enabled = false
        };
        Controls.Add(_vlcPanel);

        _wpfGrid = new System.Windows.Controls.Grid
        {
            Background = System.Windows.Media.Brushes.Black
        };

        _wpfImage = new System.Windows.Controls.Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = System.Windows.VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        RenderOptions.SetBitmapScalingMode(_wpfImage, BitmapScalingMode.HighQuality);
        _wpfGrid.Children.Add(_wpfImage);

        _mediaElement = new System.Windows.Controls.MediaElement
        {
            LoadedBehavior = System.Windows.Controls.MediaState.Manual,
            UnloadedBehavior = System.Windows.Controls.MediaState.Manual,
            Stretch = Stretch.Uniform,
            Visibility = Visibility.Collapsed
        };
        _mediaElement.MediaEnded += (_, _) => InvokeEndReached();
        _wpfGrid.Children.Add(_mediaElement);

        _wpfFadeRect = new System.Windows.Shapes.Rectangle
        {
            Fill = System.Windows.Media.Brushes.Black,
            Opacity = 0.0,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };
        _wpfGrid.Children.Add(_wpfFadeRect);

        _elementHost = new ElementHost
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            Child = _wpfGrid
        };
        Controls.Add(_elementHost);

        InitLibVLC();

        _dipTimer.Tick += DipTimer_Tick;
        _videoMonitorTimer.Tick += VideoMonitorTimer_Tick;
        _videoMonitorTimer.Start();

        KeyDown += OnFormKeyDown;
        LocationChanged += (_, _) => SyncVlcOverlayBounds();
        SizeChanged += (_, _) => SyncVlcOverlayBounds();
        VisibleChanged += (_, _) =>
        {
            if (!Visible && _vlcOverlayForm != null && !_vlcOverlayForm.IsDisposed)
                _vlcOverlayForm.Hide();
        };

        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        _presentation.OnSlideChanged += _ =>
        {
            if (_isPriorityVideo)
                StopPriorityVideo();
            ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
        };

        ApplyScreenPlacement();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (IsHandleCreated && !IsDisposed)
        {
            try { BeginInvoke(new Action(ApplyScreenPlacement)); } catch { }
        }
    }

    private void InitLibVLC()
    {
        try
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var arch = Environment.Is64BitProcess ? "win-x64" : "win-x86";
            var vlcPath = Path.Combine(baseDir, "libvlc", arch);

            if (Directory.Exists(vlcPath))
                Core.Initialize(vlcPath);
            else
                Core.Initialize();

            _libVLC = new LibVLC(
                "--no-osd",
                "--no-video-title-show",
                "--quiet",
                "--avcodec-hw=any",
                "--avcodec-threads=0",
                "--network-caching=500",
                "--file-caching=400",
                "--live-caching=300",
                "--no-mouse-events",
                "--no-keyboard-events"
            );

            _mediaPlayer = new VlcMediaPlayer(_libVLC);
            _mediaPlayer.Hwnd = _vlcPanel.Handle;

            _mediaPlayer.Playing += (_, _) =>
            {
                if (_videoTrimSeekPending && _pendingVideoSeekTarget > 0.05)
                {
                    _videoTrimSeekPending = false;
                    try { _mediaPlayer.Time = (long)(_pendingVideoSeekTarget * 1000); } catch { }
                }
            };

            _mediaPlayer.EndReached += (_, _) =>
            {
                if (IsHandleCreated && !IsDisposed)
                {
                    try { BeginInvoke(new Action(InvokeEndReached)); }
                    catch { }
                }
            };
        }
        catch (Exception ex)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup.log"),
                    $"[VLC_WARN] Could not initialize LibVLC, falling back to MediaElement: {ex.Message}\n");
            }
            catch { }
            _mediaPlayer = null;
            _libVLC = null;
        }
    }

    private void VideoMonitorTimer_Tick(object? sender, EventArgs e)
    {
        if (!_videoTrimEnd.HasValue) return;
        if (!_vlcPanel.Visible && _mediaElement.Visibility != Visibility.Visible) return;
        if (_isPriorityVideo && IsPriorityVideoPaused) return;

        double pos = PriorityVideoPosition;
        if (pos > 0.05 && pos >= _videoTrimEnd.Value - 0.08)
        {
            InvokeEndReached();
        }
    }

    private void InvokeEndReached()
    {
        if (_isPriorityVideo)
        {
            if (_priorityVideoLoop)
            {
                RestartCurrentVideo();
            }
            else
            {
                OnPriorityVideoEnded?.Invoke();
            }
        }
        else
        {
            if (_currentBgVideoLoop)
            {
                RestartCurrentVideo();
            }
            else
            {
                TransitionDipToBlack(ShowDefaultOrBlank);
                OnBackgroundMediaEnded?.Invoke();
            }
        }
    }

    private void RestartCurrentVideo()
    {
        long startMs = (long)(Math.Max(0, _videoTrimStart) * 1000);
        if (_mediaPlayer != null && _vlcPanel.Visible)
        {
            try
            {
                if (!_isPriorityVideo) _mediaPlayer.Mute = true;
                if (_mediaPlayer.State == VLCState.Ended)
                {
                    _videoTrimSeekPending = _videoTrimStart > 0.05;
                    _pendingVideoSeekTarget = _videoTrimStart;
                    _mediaPlayer.Stop();
                    _mediaPlayer.Play();
                }
                else
                {
                    _mediaPlayer.Time = startMs;
                    _mediaPlayer.Play();
                }
            }
            catch { }
        }
        else
        {
            try
            {
                _mediaElement.Dispatcher.Invoke(() =>
                {
                    if (!_isPriorityVideo) _mediaElement.IsMuted = true;
                    _mediaElement.Position = TimeSpan.FromSeconds(Math.Max(0, _videoTrimStart));
                    _mediaElement.Play();
                });
            }
            catch { }
        }
    }

    public static Screen GetTargetScreen(int index)
    {
        var screens = Screen.AllScreens;
        if (screens.Length > 1)
        {
            if (index >= 0 && index < screens.Length)
                return screens[index];
            var second = screens.FirstOrDefault(s => !s.Primary);
            if (second != null) return second;
        }
        return Screen.PrimaryScreen ?? screens[0];
    }

    public void ApplyScreenPlacement()
    {
        var screens = Screen.AllScreens;
        var screen = GetTargetScreen(_master.Settings.Stage.ScreenIndex);
        Bounds = screen.Bounds;
        // On single-monitor setups, avoid TopMost locking out MainForm if user opens stage preview
        TopMost = screens.Length > 1 && _master.Settings.Stage.TopMost;
        SyncVlcOverlayBounds();
    }

    public void SetScreenActive(bool active, bool isStartup = false)
    {
        // On single-monitor setup, never auto-cover MainForm on startup
        if (isStartup && active && Screen.AllScreens.Length <= 1)
        {
            return;
        }

        _master.Settings.Stage.ScreenEnabled = active;
        _master.Save();

        if (active)
        {
            ApplyScreenPlacement();
            Show();
            if (_master.Settings.Stage.ActiveMediaIndex >= 0)
                RefreshDisplay(withTransition: false);
            else
                ShowDefaultOrBlank();
            UpdateOverlayVisual();
        }
        else
        {
            Hide();
            _vlcOverlayForm?.Hide();
        }
    }

    private NonActivatingOverlay GetOrCreateVlcOverlay()
    {
        if (_vlcOverlayForm == null || _vlcOverlayForm.IsDisposed)
        {
            _vlcOverlayForm = new NonActivatingOverlay
            {
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                BackColor = Color.Black,
                Bounds = Bounds,
                TopMost = TopMost,
                Opacity = 0.0
            };
        }
        SyncVlcOverlayBounds();
        return _vlcOverlayForm;
    }

    private void SyncVlcOverlayBounds()
    {
        if (_vlcOverlayForm != null && !_vlcOverlayForm.IsDisposed)
        {
            _vlcOverlayForm.Bounds = Bounds;
            _vlcOverlayForm.TopMost = TopMost;
        }
    }

    private void SetFadeOpacity(double opacity)
    {
        opacity = Math.Clamp(opacity, 0.0, 1.0);
        if (_vlcPanel.Visible)
        {
            _wpfFadeRect.Opacity = 0;
            _wpfFadeRect.Visibility = Visibility.Collapsed;

            if (Visible)
            {
                var ov = GetOrCreateVlcOverlay();
                if (opacity <= 0.01)
                {
                    ov.Opacity = 0.0;
                    ov.Hide();
                }
                else
                {
                    ov.Opacity = opacity;
                    if (!ov.Visible) ov.Show(this);
                }
            }
        }
        else
        {
            if (_vlcOverlayForm != null && !_vlcOverlayForm.IsDisposed && _vlcOverlayForm.Visible)
                _vlcOverlayForm.Hide();

            _wpfFadeRect.Visibility = opacity > 0.01 ? Visibility.Visible : Visibility.Collapsed;
            _wpfFadeRect.Opacity = opacity;
        }
    }

    private void UpdateOverlayVisual()
    {
        if (_isBlackout)
            SetFadeOpacity(1.0);
        else if (_dipPhase == 0)
            SetFadeOpacity(0.0);
    }

    public void SetBlackout(bool blackout)
    {
        _isBlackout = blackout;
        _master.Settings.Stage.IsBlackout = blackout;
        _master.Save();

        if (blackout)
        {
            _dipTimer.Stop();
            _dipPhase = 0;
            if (_dipPendingAction != null)
            {
                try { _dipPendingAction(); } catch { }
                _dipPendingAction = null;
            }
            SetFadeOpacity(1.0);
        }
        else
        {
            SetFadeOpacity(0.0);
        }
    }

    public void SetCurrentBgVideoLoop(bool loop)
    {
        _currentBgVideoLoop = loop;
    }

    public void TransitionDipToBlack(Action updateAction)
    {
        if (!IsHandleCreated || IsDisposed)
        {
            try { updateAction(); } catch { }
            return;
        }

        int totalMs = Math.Clamp(_master.Settings.Stage.TransitionDurationMs, 0, 2000);
        if (_isBlackout || !Visible || totalMs <= 20)
        {
            try { updateAction(); } catch { }
            UpdateOverlayVisual();
            return;
        }

        _dipPendingAction = updateAction;
        _dipHalfDurationMs = Math.Max(40, totalMs / 2);
        _dipPhase = 1;
        _dipSw.Restart();
        SetFadeOpacity(0.0);
        _dipTimer.Start();
    }

    private void DipTimer_Tick(object? sender, EventArgs e)
    {
        if (_isBlackout)
        {
            _dipTimer.Stop();
            _dipPhase = 0;
            SetFadeOpacity(1.0);
            return;
        }

        double elapsed = _dipSw.Elapsed.TotalMilliseconds;

        if (_dipPhase == 1)
        {
            double p = Math.Clamp(elapsed / _dipHalfDurationMs, 0.0, 1.0);
            SetFadeOpacity(p);
            if (p >= 1.0)
            {
                _dipPhase = 2;
                _dipHoldStartMs = elapsed;
                try { _dipPendingAction?.Invoke(); } catch { }
                _dipPendingAction = null;
                SetFadeOpacity(1.0);
            }
        }
        else if (_dipPhase == 2)
        {
            if (elapsed - _dipHoldStartMs >= 50)
            {
                _dipPhase = 3;
                _dipSw.Restart();
            }
        }
        else if (_dipPhase == 3)
        {
            double p = Math.Clamp(elapsed / _dipHalfDurationMs, 0.0, 1.0);
            SetFadeOpacity(1.0 - p);
            if (p >= 1.0)
            {
                SetFadeOpacity(0.0);
                _dipPhase = 0;
                _dipTimer.Stop();
            }
        }
    }

    private string ResolvePath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        return _cache != null ? _cache.ResolvePath(path) : path;
    }

    private void SetWpfImage(string? path)
    {
        var resolved = ResolvePath(path);
        _currentDisplayedImagePath = resolved;

        if (string.IsNullOrEmpty(resolved) || !File.Exists(resolved))
        {
            _wpfImage.Source = null;
            _wpfImage.Visibility = Visibility.Collapsed;
            _currentDisplayedImagePath = "";
            return;
        }

        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(Path.GetFullPath(resolved));
            bi.EndInit();
            bi.Freeze();
            _wpfImage.Source = bi;
            _wpfImage.Visibility = Visibility.Visible;
        }
        catch
        {
            _wpfImage.Source = null;
            _wpfImage.Visibility = Visibility.Collapsed;
            _currentDisplayedImagePath = "";
        }
    }

    public void StopAndShowDefault(bool withTransition = true)
    {
        _isPriorityVideo = false;
        IsPriorityVideoPaused = false;
        StopVideoInternal();
        if (withTransition)
            TransitionDipToBlack(ShowDefaultOrBlank);
        else
            ShowDefaultOrBlank();
    }

    public void ShowDefaultOrBlank()
    {
        StopVideoInternal();
        _vlcPanel.Visible = false;
        _mediaElement.Visibility = Visibility.Collapsed;
        _elementHost.BringToFront();

        var defaultPath = ResolvePath(_master.Settings.Stage.DefaultSlidePath);
        if (!string.IsNullOrEmpty(defaultPath) && File.Exists(defaultPath))
            SetWpfImage(defaultPath);
        else
        {
            _wpfImage.Source = null;
            _wpfImage.Visibility = Visibility.Collapsed;
            _currentDisplayedImagePath = "";
        }
    }

    public void ShowImage(string filePath, bool withTransition = true)
    {
        void action()
        {
            _isPriorityVideo = false;
            StopVideoInternal();
            _vlcPanel.Visible = false;
            _mediaElement.Visibility = Visibility.Collapsed;
            _elementHost.BringToFront();
            SetWpfImage(filePath);
        }

        if (withTransition)
            TransitionDipToBlack(action);
        else
            action();
    }

    public void ShowSlide(string? slidePath, bool withTransition = true)
    {
        void action()
        {
            _isPriorityVideo = false;
            StopVideoInternal();
            _vlcPanel.Visible = false;
            _mediaElement.Visibility = Visibility.Collapsed;
            _elementHost.BringToFront();

            var resolved = ResolvePath(slidePath);
            if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved))
                SetWpfImage(resolved);
            else
                ShowDefaultOrBlank();
        }

        if (withTransition)
            TransitionDipToBlack(action);
        else
            action();
    }

    private void StartVideo(string videoPath, double volume, bool isPriority, bool loop, double trimStart, double? trimEnd)
    {
        var resolved = ResolvePath(videoPath);
        if (!File.Exists(resolved)) return;

        _isPriorityVideo = isPriority;
        IsPriorityVideoPaused = false;
        _priorityVideoLoop = loop;
        _currentBgVideoLoop = loop;
        _videoTrimStart = Math.Max(0, trimStart);
        _videoTrimEnd = trimEnd;
        _currentDisplayedImagePath = "";

        TransitionDipToBlack(() =>
        {
            _wpfImage.Visibility = Visibility.Collapsed;
            _wpfImage.Source = null;

            if (_mediaPlayer != null && _libVLC != null)
            {
                try
                {
                    _mediaElement.Visibility = Visibility.Collapsed;
                    _vlcPanel.Visible = true;
                    _vlcPanel.BringToFront();

                    _mediaPlayer.Stop();
                    using var media = new Media(_libVLC, resolved, FromType.FromPath);
                    if (!isPriority)
                        media.AddOption(":no-audio");

                    _videoTrimSeekPending = _videoTrimStart > 0.05;
                    _pendingVideoSeekTarget = _videoTrimStart;

                    _mediaPlayer.Mute = !isPriority;
                    _mediaPlayer.Volume = isPriority ? (int)Math.Clamp(volume * 100, 0, 200) : 0;
                    _mediaPlayer.Media = media;
                    _mediaPlayer.Play();
                    return;
                }
                catch { }
            }

            PlayViaMediaElement(resolved, volume, isPriority, _videoTrimStart);
        });
    }

    private void PlayViaMediaElement(string videoPath, double volume, bool isPriority, double trimStart)
    {
        _vlcPanel.Visible = false;
        _elementHost.BringToFront();
        _mediaElement.Visibility = Visibility.Visible;
        _mediaElement.Source = new Uri(Path.GetFullPath(videoPath));
        _mediaElement.IsMuted = !isPriority;
        _mediaElement.Volume = isPriority ? Math.Clamp(volume, 0, 1) : 0;
        _mediaElement.Position = TimeSpan.FromSeconds(Math.Max(0, trimStart));
        _mediaElement.Play();
    }

    public void PlayBackgroundVideo(string videoPath, bool loop, bool withTransition = true, double trimStart = 0, double? trimEnd = null)
    {
        StartVideo(videoPath, 0, isPriority: false, loop: loop, trimStart: trimStart, trimEnd: trimEnd);
    }

    public void PlayPriorityVideo(string videoPath, double volume, bool loop, double trimStart = 0, double? trimEnd = null)
    {
        // Auto-activate Screen 2 if a secondary screen exists and Screen 2 isn't shown yet
        if (!Visible && Screen.AllScreens.Length > 1)
        {
            SetScreenActive(true);
        }
        StartVideo(videoPath, volume, isPriority: true, loop: loop, trimStart: trimStart, trimEnd: trimEnd);
    }

    public void StopPriorityVideo()
    {
        if (!_isPriorityVideo) return;
        _isPriorityVideo = false;
        IsPriorityVideoPaused = false;
        StopVideoInternal();
        RefreshDisplay(withTransition: true);
    }

    public void PausePriorityVideo()
    {
        if (_isPriorityVideo)
        {
            IsPriorityVideoPaused = true;
            if (_mediaPlayer != null && _vlcPanel.Visible)
            {
                try { _mediaPlayer.SetPause(true); } catch { }
            }
            else
            {
                try { _mediaElement.Pause(); } catch { }
            }
        }
    }

    public void ResumePriorityVideo()
    {
        if (_isPriorityVideo)
        {
            IsPriorityVideoPaused = false;
            if (_mediaPlayer != null && _vlcPanel.Visible)
            {
                try { _mediaPlayer.SetPause(false); } catch { }
            }
            else
            {
                try { _mediaElement.Play(); } catch { }
            }
        }
    }

    public void SeekPriorityVideo(double seconds)
    {
        if (_isPriorityVideo)
        {
            var dur = PriorityVideoDuration;
            var min = _videoTrimStart;
            var max = _videoTrimEnd.HasValue && dur > 0 ? Math.Min(_videoTrimEnd.Value, dur) : dur;
            var clamped = max > min ? Math.Clamp(seconds, min, max) : Math.Max(0, seconds);

            if (_mediaPlayer != null && _vlcPanel.Visible)
            {
                try
                {
                    _mediaPlayer.Time = (long)(clamped * 1000);
                    return;
                }
                catch { }
            }
            try
            {
                _mediaElement.Position = TimeSpan.FromSeconds(clamped);
            }
            catch { }
        }
    }

    public void SetPriorityVideoVolume(double volume)
    {
        if (_isPriorityVideo)
        {
            if (_mediaPlayer != null && _vlcPanel.Visible)
            {
                try
                {
                    _mediaPlayer.Volume = (int)Math.Clamp(volume * 100, 0, 200);
                    return;
                }
                catch { }
            }
            try
            {
                _mediaElement.Volume = Math.Clamp(volume, 0, 1);
            }
            catch { }
        }
    }

    public Bitmap? GetPreviewThumbnail(int w, int h)
    {
        var path = _currentDisplayedImagePath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

        lock (_previewLock)
        {
            if (_cachedPreviewBitmap != null &&
                _cachedPreviewPath.Equals(path, StringComparison.OrdinalIgnoreCase) &&
                _cachedPreviewBitmap.Width == w && _cachedPreviewBitmap.Height == h)
            {
                return _cachedPreviewBitmap;
            }

            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var orig = System.Drawing.Image.FromStream(fs);
                var bmp = new Bitmap(w, h);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.Clear(Color.Black);
                    float scale = Math.Min((float)w / orig.Width, (float)h / orig.Height);
                    int dw = Math.Max(1, (int)(orig.Width * scale));
                    int dh = Math.Max(1, (int)(orig.Height * scale));
                    g.DrawImage(orig, (w - dw) / 2, (h - dh) / 2, dw, dh);
                }
                _cachedPreviewBitmap?.Dispose();
                _cachedPreviewBitmap = bmp;
                _cachedPreviewPath = path;
                return _cachedPreviewBitmap;
            }
            catch
            {
                return null;
            }
        }
    }

    public void RefreshDisplay(bool withTransition = true)
    {
        if (_isBlackout)
        {
            SetBlackout(true);
            return;
        }

        if (_isPriorityVideo) return;

        var items = _master.Settings.Stage.MediaItems;
        var idx = _master.Settings.Stage.ActiveMediaIndex;

        if (idx >= 0 && idx < items.Count)
        {
            var item = items[idx];
            var resolved = ResolvePath(item.FilePath);
            if (File.Exists(resolved))
            {
                switch (item.Type)
                {
                    case StageMediaType.Image:
                        ShowImage(resolved, withTransition);
                        return;
                    case StageMediaType.Video:
                        PlayBackgroundVideo(resolved, item.Loop, withTransition, item.TrimStartSeconds, item.TrimEndSeconds);
                        return;
                    case StageMediaType.Presentation:
                    case StageMediaType.Pdf:
                        ShowSlide(_presentation.CurrentSlidePath, withTransition);
                        return;
                }
            }
        }

        void defaultAction() => ShowDefaultOrBlank();
        if (withTransition) TransitionDipToBlack(defaultAction);
        else defaultAction();
    }

    private void StopVideoInternal()
    {
        _videoTrimStart = 0;
        _videoTrimEnd = null;
        _videoTrimSeekPending = false;

        if (_mediaPlayer != null && _libVLC != null)
        {
            try { _mediaPlayer.Stop(); } catch { }
        }

        try
        {
            _mediaElement.Stop();
            _mediaElement.Source = null;
        }
        catch { }
    }

    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape)
        {
            SetScreenActive(false);
            return;
        }
        OnForwardKey?.Invoke(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _dipTimer.Stop();
            _dipTimer.Dispose();
            _videoMonitorTimer.Stop();
            _videoMonitorTimer.Dispose();
            StopVideoInternal();
            try { _mediaPlayer?.Dispose(); } catch { }
            try { _libVLC?.Dispose(); } catch { }
            try { _vlcOverlayForm?.Dispose(); } catch { }
            lock (_previewLock)
            {
                _cachedPreviewBitmap?.Dispose();
                _cachedPreviewBitmap = null;
            }
        }
        base.Dispose(disposing);
    }
}
