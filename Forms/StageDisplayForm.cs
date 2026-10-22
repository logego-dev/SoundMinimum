using System.IO;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LibVLCSharp.Shared;
using SoundMinimum.Models;
using SoundMinimum.Services;
using Color = System.Drawing.Color;
using Point = System.Drawing.Point;

using VlcMediaPlayer = LibVLCSharp.Shared.MediaPlayer;

namespace SoundMinimum.Forms;

public class StageDisplayForm : Form
{
    private readonly MasterSettingsService _master;
    private readonly PresentationService _presentation;
    private readonly ElementHost _elementHost;
    private readonly System.Windows.Controls.Grid _wpfGrid;
    private readonly System.Windows.Controls.Image _wpfImage;
    private readonly System.Windows.Controls.MediaElement _mediaElement;
    private readonly Panel _vlcPanel;

    private LibVLC? _libVLC;
    private VlcMediaPlayer? _mediaPlayer;

    private bool _isPriorityVideo;
    private bool _priorityVideoLoop;
    private bool _currentBgVideoLoop = true;
    private bool _isBlackout;

    private System.Windows.Forms.Timer? _preRollTimer;
    private Form? _fadeOverlayForm;
    private System.Windows.Forms.Timer? _dipTimer;
    private Action? _dipPendingAction;
    private int _dipPhase = 0; // 0: idle, 1: fading to black, 2: hold/action, 3: fading in
    private double _dipOpacity = 0.0;
    private int _dipHoldCounter = 0;
    private bool _videoNeedsUnpause = false;

    public bool IsPriorityVideoActive => _isPriorityVideo;
    public bool IsPriorityVideoPaused { get; private set; }
    public bool IsPriorityVideoPlaying => _isPriorityVideo && !IsPriorityVideoPaused;
    public bool IsBlackout => _isBlackout;

    public event Action<KeyEventArgs>? OnForwardKey;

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

    public event Action? OnPriorityVideoEnded;
    public event Action? OnBackgroundMediaEnded;

    public StageDisplayForm(MasterSettingsService master, PresentationService presentation)
    {
        _master = master;
        _presentation = presentation;

        Text = "Sound Minimum Stage Display";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.Black;
        KeyPreview = true;

        // 1. Native WinForms Panel for LibVLC hardware-accelerated video rendering
        _vlcPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            Visible = false,
            Enabled = false
        };
        Controls.Add(_vlcPanel);

        // 2. WPF Host for High Quality Images, PDF/PPTX Slides & Fallback Video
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
        _mediaElement.MediaEnded += (_, _) =>
        {
            InvokeEndReached();
        };
        _wpfGrid.Children.Add(_mediaElement);

        _elementHost = new ElementHost
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            Child = _wpfGrid
        };
        Controls.Add(_elementHost);

        // 3. Initialize LibVLC engine (robust path discovery, hardware decode flags, all codecs)
        InitLibVLC();

        KeyDown += OnFormKeyDown;

        _presentation.OnSlideChanged += _ =>
        {
            if (_isPriorityVideo)
            {
                StopPriorityVideo();
            }
            ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
        };

        ApplyScreenPlacement();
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
                "--network-caching=1000",
                "--file-caching=600",
                "--live-caching=300",
                "--no-mouse-events",
                "--no-keyboard-events"
            );

            _mediaPlayer = new VlcMediaPlayer(_libVLC);
            _mediaPlayer.Hwnd = _vlcPanel.Handle;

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
                TransitionDipToBlack(() =>
                {
                    ShowDefaultOrBlank();
                });
                OnBackgroundMediaEnded?.Invoke();
            }
        }
    }

    private void RestartCurrentVideo()
    {
        if (_mediaPlayer != null && _vlcPanel.Visible)
        {
            try
            {
                if (!_isPriorityVideo) _mediaPlayer.Mute = true;
                _mediaPlayer.Position = 0;
                _mediaPlayer.Play();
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
                    _mediaElement.Position = TimeSpan.Zero;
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
        var screen = GetTargetScreen(_master.Settings.Stage.ScreenIndex);
        Bounds = screen.Bounds;
        TopMost = _master.Settings.Stage.TopMost;
        if (_fadeOverlayForm != null && !_fadeOverlayForm.IsDisposed)
        {
            _fadeOverlayForm.Bounds = screen.Bounds;
            _fadeOverlayForm.TopMost = _master.Settings.Stage.TopMost;
        }
    }

    public void SetScreenActive(bool active)
    {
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
        }
        else
        {
            Hide();
            _fadeOverlayForm?.Hide();
        }
    }

    private Form GetOrCreateFadeOverlay()
    {
        if (_fadeOverlayForm == null || _fadeOverlayForm.IsDisposed)
        {
            _fadeOverlayForm = new Form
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
        _fadeOverlayForm.Bounds = Bounds;
        _fadeOverlayForm.TopMost = TopMost;
        return _fadeOverlayForm;
    }

    public void SetBlackout(bool blackout)
    {
        _isBlackout = blackout;
        _master.Settings.Stage.IsBlackout = blackout;
        _master.Save();

        var overlay = GetOrCreateFadeOverlay();
        if (blackout)
        {
            overlay.Opacity = 1.0;
            overlay.Show();
            overlay.BringToFront();
        }
        else
        {
            overlay.Opacity = 0.0;
            overlay.Hide();
        }
    }

    public void SetCurrentBgVideoLoop(bool loop)
    {
        _currentBgVideoLoop = loop;
    }

    // Dip-to-Black transition (Fade out to black -> execute updateAction -> Fade back in)
    public void TransitionDipToBlack(Action updateAction, int durationMs = 140)
    {
        if (!IsHandleCreated || IsDisposed) return;

        if (_isBlackout)
        {
            try { updateAction(); } catch { }
            return;
        }

        var overlay = GetOrCreateFadeOverlay();
        overlay.BringToFront();
        overlay.Show();

        _dipPendingAction = updateAction;
        _dipPhase = 1;
        _dipOpacity = 0.0;
        _dipHoldCounter = 0;

        _dipTimer?.Stop();
        _dipTimer = new System.Windows.Forms.Timer { Interval = 15 };
        _dipTimer.Tick += DipTimer_Tick;
        _dipTimer.Start();
    }

    private void DipTimer_Tick(object? sender, EventArgs e)
    {
        var overlay = GetOrCreateFadeOverlay();

        if (_dipPhase == 1) // Fading to black
        {
            _dipOpacity = Math.Min(1.0, _dipOpacity + 0.18);
            overlay.Opacity = _dipOpacity;
            if (_dipOpacity >= 0.99)
            {
                overlay.Opacity = 1.0;
                _dipPhase = 2; // Execute action & hold
                try
                {
                    _dipPendingAction?.Invoke();
                }
                catch { }
                _dipPendingAction = null;
                _dipHoldCounter = 0;
            }
        }
        else if (_dipPhase == 2) // Hold on black / pre-roll frame 0
        {
            _dipHoldCounter++;
            // Hold for ~180-220ms on black frame
            if (_dipHoldCounter >= 12)
            {
                _dipPhase = 3; // Start fading back in
                if (_videoNeedsUnpause)
                {
                    _videoNeedsUnpause = false;
                    ResumeCurrentVideo();
                }
            }
        }
        else if (_dipPhase == 3) // Fading in from black
        {
            _dipOpacity = Math.Max(0.0, _dipOpacity - 0.16);
            overlay.Opacity = _dipOpacity;
            if (_dipOpacity <= 0.01)
            {
                overlay.Opacity = 0.0;
                overlay.Hide();
                _dipPhase = 0;
                _dipTimer?.Stop();
            }
        }
    }

    private void ResumeCurrentVideo()
    {
        if (_mediaPlayer != null && _vlcPanel.Visible)
        {
            try 
            { 
                if (!_isPriorityVideo) _mediaPlayer.Mute = true;
                _mediaPlayer.SetPause(false); 
            } catch { }
        }
        else
        {
            try 
            { 
                if (!_isPriorityVideo) _mediaElement.IsMuted = true;
                _mediaElement.Dispatcher.Invoke(() => _mediaElement.Play()); 
            } catch { }
        }
    }

    private void SetWpfImage(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            _wpfImage.Source = null;
            _wpfImage.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(Path.GetFullPath(path));
            bi.EndInit();
            bi.Freeze();
            _wpfImage.Source = bi;
            _wpfImage.Visibility = Visibility.Visible;
        }
        catch
        {
            _wpfImage.Source = null;
            _wpfImage.Visibility = Visibility.Collapsed;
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
        if (_mediaElement != null) _mediaElement.Visibility = Visibility.Collapsed;
        _elementHost.BringToFront();

        var defaultPath = _master.Settings.Stage.DefaultSlidePath;
        if (!string.IsNullOrEmpty(defaultPath) && File.Exists(defaultPath))
        {
            SetWpfImage(defaultPath);
        }
        else
        {
            _wpfImage.Source = null;
            _wpfImage.Visibility = Visibility.Collapsed;
        }
    }

    public void ShowImage(string filePath, bool withTransition = true)
    {
        void action()
        {
            _isPriorityVideo = false;
            StopVideoInternal();
            _vlcPanel.Visible = false;
            if (_mediaElement != null) _mediaElement.Visibility = Visibility.Collapsed;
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
            if (_mediaElement != null) _mediaElement.Visibility = Visibility.Collapsed;
            _elementHost.BringToFront();

            if (!string.IsNullOrEmpty(slidePath) && File.Exists(slidePath))
                SetWpfImage(slidePath);
            else
                ShowDefaultOrBlank();
        }

        if (withTransition)
            TransitionDipToBlack(action);
        else
            action();
    }

    // Video playback with pre-roll on first frame ("чуууток подумает")
    private void StartVideoWithPreRoll(string videoPath, double volume, bool isPriority, bool loop)
    {
        _preRollTimer?.Stop();
        _preRollTimer = null;

        try { _mediaPlayer?.Pause(); } catch { }
        try { _mediaElement?.Pause(); } catch { }

        _isPriorityVideo = isPriority;
        IsPriorityVideoPaused = false;
        _priorityVideoLoop = loop;
        _currentBgVideoLoop = loop;
        _videoNeedsUnpause = true;

        TransitionDipToBlack(() =>
        {
            _wpfImage.Visibility = Visibility.Collapsed;
            _wpfImage.Source = null;

            if (_mediaPlayer != null && _libVLC != null)
            {
                // LibVLC engine (all codecs supported: MKV, WebM, HEVC, AV1, MP4, etc.)
                try
                {
                    if (_mediaElement != null) _mediaElement.Visibility = Visibility.Collapsed;
                    _vlcPanel.Visible = true;
                    _vlcPanel.BringToFront();

                    _mediaPlayer.Stop();
                    var media = new Media(_libVLC!, videoPath, FromType.FromPath);
                    media.AddOption(":start-paused");
                    if (!isPriority)
                    {
                        media.AddOption(":no-audio");
                    }
                    _mediaPlayer.Mute = !isPriority;
                    _mediaPlayer.Volume = isPriority ? (int)Math.Clamp(volume * 100, 0, 100) : 0;
                    _mediaPlayer.Media = media;
                    _mediaPlayer.Play();
                }
                catch
                {
                    // Fallback to MediaElement if LibVLC playback throws
                    PlayViaMediaElement(videoPath, volume, isPriority);
                }
            }
            else
            {
                PlayViaMediaElement(videoPath, volume, isPriority);
            }
        });
    }

    private void PlayViaMediaElement(string videoPath, double volume, bool isPriority)
    {
        _vlcPanel.Visible = false;
        _elementHost.BringToFront();
        _mediaElement.Visibility = Visibility.Visible;
        _mediaElement.Source = new Uri(Path.GetFullPath(videoPath));
        _mediaElement.IsMuted = !isPriority;
        _mediaElement.Volume = isPriority ? Math.Clamp(volume, 0, 1) : 0;
        _mediaElement.Position = TimeSpan.Zero;
        _mediaElement.Pause();
    }

    public void PlayBackgroundVideo(string videoPath, bool loop, bool withTransition = true)
    {
        if (!File.Exists(videoPath)) return;
        StartVideoWithPreRoll(videoPath, 0, isPriority: false, loop: loop);
    }

    public void PlayPriorityVideo(string videoPath, double volume, bool loop)
    {
        if (!File.Exists(videoPath)) return;
        StartVideoWithPreRoll(videoPath, volume, isPriority: true, loop: loop);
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
            if (_mediaPlayer != null && _vlcPanel.Visible)
            {
                try
                {
                    _mediaPlayer.Time = (long)(seconds * 1000);
                    return;
                }
                catch { }
            }
            try
            {
                _mediaElement.Position = TimeSpan.FromSeconds(Math.Max(0, seconds));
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
                    _mediaPlayer.Volume = (int)Math.Clamp(volume * 100, 0, 100);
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
            if (File.Exists(item.FilePath))
            {
                switch (item.Type)
                {
                    case StageMediaType.Image:
                        ShowImage(item.FilePath, withTransition);
                        return;
                    case StageMediaType.Video:
                        PlayBackgroundVideo(item.FilePath, item.Loop, withTransition);
                        return;
                    case StageMediaType.Presentation:
                    case StageMediaType.Pdf:
                        var curPath = _presentation.CurrentSlidePath;
                        ShowSlide(curPath, withTransition);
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
        _preRollTimer?.Stop();
        _preRollTimer = null;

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

    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_NOACTIVATE = 3;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_MOUSEACTIVATE)
        {
            m.Result = (IntPtr)MA_NOACTIVATE;
            return;
        }
        base.WndProc(ref m);
    }

    protected override bool ShowWithoutActivation => true;

    private const int WS_EX_NOACTIVATE = 0x08000000;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            SetScreenActive(false);
            return;
        }

        StopVideoInternal();
        _fadeOverlayForm?.Dispose();
        _mediaPlayer?.Dispose();
        _libVLC?.Dispose();
        base.OnFormClosing(e);
    }
}
