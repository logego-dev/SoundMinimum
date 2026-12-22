using System.Drawing;
using System.IO;
using SoundMinimum.Audio;
using SoundMinimum.Controls;
using SoundMinimum.Models;
using SoundMinimum.Services;
using SoundMinimum.Themes;

namespace SoundMinimum.Forms;

public partial class MainForm : Form
{
    private readonly MasterSettingsService _master;
    private readonly MediaCacheService _cache;
    private readonly ProjectManager _project;
    private readonly PlaylistManager _playlist;
    private readonly FavoritesManager _favorites;
    private readonly AudioEngine _audio;
    private readonly BackgroundAudioEngine _bgAudio;
    private readonly AudioDeviceManager _devices;
    private readonly PresentationService _presentation;
    private readonly StageDisplayForm _stageDisplay;

    private bool _dragVolume;
    private bool _dragMainProgress;
    private bool _dragBgProgress;
    private bool _dragSplitter;
    private Point _hoverPos;

    // Row drag-and-drop reordering
    private int _dragPlaylistIndex = -1;
    private int _dragPlaylistTarget = -1;
    private Point _dragRowStart;
    private bool _isReorderingPlaylist;
    private bool _justFinishedDrag;

    private int _dragStageIndex = -1;
    private int _dragStageTarget = -1;
    private bool _isReorderingStage;
    private int _profileTabOffset = 0;

    // Inline Volume Popup (25% - 200%)
    private Panel? _volPopup;
    private ModernTrackBar? _volPopupBar;
    private Label? _volPopupLabel;
    private int _volPopupTrackIndex = -1;

    private int _playingIndex = -1;
    private PlaylistItem? _playingTrack;
    private int _playingProfileId = -1;
    private PlaylistItem? ActivePlayingTrack => (_playingIndex >= 0 && _playingIndex < _playlist.Count) ? _playlist.Tracks[_playingIndex] : _playingTrack;
    private int _scrollOffset = 0;
    private int _rightScrollOffset = 0;
    private int _slidePreviewScroll = 0;
    private int _splitterX = 0;

    private bool _slidePreviewExpanded = false;
    private int _savedNormalWidth = 1140;
    private bool _isLoadingPresentation = false;
    private CancellationTokenSource? _presLoadCts;

    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 100 };
    private readonly string _appTitle;
    private readonly ToolTip _toolTip = new();

    public MainForm(string[]? initialFiles = null)
        : this(new MasterSettingsService(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "master.json")), initialFiles)
    {
    }

    public MainForm(MasterSettingsService master, string[]? initialFiles = null)
    {
        _master = master;
        if (_master.Settings.UiScale > 0)
            DarkTheme.ApplyScale(_master.Settings.UiScale);

        _cache = new MediaCacheService(AppDomain.CurrentDomain.BaseDirectory);
        _cache.PurgeExpired(45);

        _project = new ProjectManager(_master);
        _playlist = new PlaylistManager();
        _favorites = new FavoritesManager(_master, _cache);
        _audio = new AudioEngine();
        _bgAudio = new BackgroundAudioEngine();
        _devices = new AudioDeviceManager();
        _presentation = new PresentationService(_cache);
        _stageDisplay = new StageDisplayForm(_master, _presentation, _cache);

        _splitterX = _master.Settings.Stage.SplitterPosition;

        MigrateLegacyStageMedia();
        EnsureProfiles();
        LoadProfileIntoRuntime(_master.Settings.ActiveProfileId);

        _bgAudio.Volume = _master.Settings.BackgroundMusic.Volume;
        if (_master.Settings.OutputDevices.Count > 0)
        {
            _audio.SetDevices(_master.Settings.OutputDevices);
            UpdateBgAudioDevice();
        }

        InitForm();
        SetupEvents();

        _uiTimer.Tick += (_, _) => RefreshUI();
        _uiTimer.Start();

        _master.Settings.Stage.ActiveMediaIndex = -1;
        _master.Settings.Stage.ActiveFilePath = "";
        _master.Save();

        if (_master.Settings.Stage.ScreenEnabled)
        {
            _stageDisplay.SetScreenActive(true, isStartup: true);
        }

        if (initialFiles != null && initialFiles.Length > 0)
            AddFiles(initialFiles);

        var cfgPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.txt");
        if (File.Exists(cfgPath))
        {
            var lines = File.ReadAllLines(cfgPath);
            _appTitle = lines.Length > 0 ? lines[0].Trim() : Loc.Get("AppTitleDefault");
        }
        else
        {
            _appTitle = Loc.Get("AppTitleDefault");
        }
    }

    private void MigrateLegacyStageMedia()
    {
        var stage = _master.Settings.Stage;
        if (stage.MediaItems.Count == 0)
        {
            foreach (var img in stage.SavedImages)
            {
                if (File.Exists(img))
                    stage.MediaItems.Add(new StageMediaItem { FilePath = _cache.CacheFile(img), OriginalFilePath = img, DisplayName = Path.GetFileName(img), Type = StageMediaType.Image });
            }
            foreach (var ppt in stage.SavedPresentations)
            {
                if (File.Exists(ppt))
                    stage.MediaItems.Add(new StageMediaItem { FilePath = _cache.CacheFile(ppt), OriginalFilePath = ppt, DisplayName = Path.GetFileName(ppt), Type = StageMediaItem.DetectType(ppt) });
            }
            foreach (var vid in stage.SavedBgVideos)
            {
                if (File.Exists(vid))
                    stage.MediaItems.Add(new StageMediaItem { FilePath = _cache.CacheFile(vid), OriginalFilePath = vid, DisplayName = Path.GetFileName(vid), Type = StageMediaType.Video, Loop = true });
            }
            if (stage.MediaItems.Count > 0) _master.Save();
        }
    }

    private void InitForm()
    {
        Text = Loc.Get("WindowTitle");
        var icoPath = Path.Combine(Application.StartupPath, "SoundMinimum.ico");
        if (File.Exists(icoPath)) Icon = new Icon(icoPath);

        var ws = _master.Settings.Window;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(ws.X, ws.Y, Math.Max(DarkTheme.S(920), ws.Width), Math.Max(DarkTheme.S(580), ws.Height));
        MinimumSize = new Size(DarkTheme.S(900), DarkTheme.S(560));
        FormBorderStyle = FormBorderStyle.None;
        BackColor = DarkTheme.BgMain;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        KeyPreview = true;

        AllowDrop = true;
        DragEnter += (_, e) => { if (e.Data!.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
        DragDrop += (_, e) =>
        {
            if (e.Data!.GetData(DataFormats.FileDrop) is string[] files)
            {
                var p = PointToClient(new Point(e.X, e.Y));
                if (p.X < EffectiveSplitterX) AddFiles(files);
                else HandleRightSideDrop(files);
            }
        };

        Paint += OnMainPaint;
        MouseWheel += OnMouseWheel;
        MouseLeave += (_, _) => ClearHoverTooltip();
        KeyDown += OnHotkey;
        Resize += (_, _) => { CloseVolumePopup(); Invalidate(); };
        FormClosing += OnClosing;

        _toolTip.InitialDelay = 400;
        _toolTip.ReshowDelay = 150;
        _toolTip.AutoPopDelay = 9000;
        _toolTip.ShowAlways = true;
    }

    private void SetupEvents()
    {
        _playlist.OnChanged += () =>
        {
            _project.Current.Tracks = _playlist.Tracks.ToList();
            SyncActiveProfileFromRuntime();
            _project.MarkDirty();
            ClampScroll();
            Invalidate();
        };
        _project.OnProjectChanged += () => Invalidate();
        _audio.OnTrackStarted += () =>
        {
            if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(Invalidate));
        };
        _audio.OnTrackEnded += () =>
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (_project.Current.AutoPlay && _playingProfileId == _master.Settings.ActiveProfileId)
                    {
                        int next = GetNextPlayIndex();
                        if (next >= 0) { PlayAt(next); Invalidate(); return; }
                    }
                    _playingIndex = -1;
                    _playingTrack = null;
                    _playingProfileId = -1;
                    CheckResumeBgAfterSound();
                    Invalidate();
                }));
            }
            catch { }
        };
        _audio.OnAllStopped += () =>
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    _playingIndex = -1;
                    _playingTrack = null;
                    _playingProfileId = -1;
                    CheckResumeBgAfterSound();
                    Invalidate();
                }));
            }
            catch { }
        };
        _audio.OnPauseChanged += paused =>
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (paused) CheckResumeBgAfterSound();
                    else CheckSoundBehaviorOnPlay();
                    Invalidate();
                }));
            }
            catch { }
        };

        _bgAudio.OnStarted += () => { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => { CheckBgBehaviorOnStart(); Invalidate(); })); };
        _bgAudio.OnStopped += () => { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => { CheckBgBehaviorOnStop(); Invalidate(); })); };
        _bgAudio.OnTrackChanged += () => { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(Invalidate)); };

        _stageDisplay.OnPriorityVideoEnded += () =>
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (_project.Current.AutoPlay && _playingProfileId == _master.Settings.ActiveProfileId)
                    {
                        int next = GetNextPlayIndex();
                        if (next >= 0) { PlayAt(next); Invalidate(); return; }
                    }
                    _stageDisplay.StopPriorityVideo();
                    _playingIndex = -1;
                    _playingTrack = null;
                    _playingProfileId = -1;
                    CheckResumeBgAfterSound();
                    Invalidate();
                }));
            }
            catch { }
        };

        _stageDisplay.OnBackgroundMediaEnded += () =>
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    var items = _master.Settings.Stage.MediaItems;
                    if (items.Count > 0)
                    {
                        int cur = _master.Settings.Stage.ActiveMediaIndex;
                        int next = cur + 1;
                        if (next < items.Count) { ActivateMediaItem(next); return; }
                        if (items.Count > 1) { ActivateMediaItem(0); return; }
                    }
                    StopStageMedia();
                }));
            }
            catch { }
        };

        _presentation.OnSlideChanged += _ => Invalidate();
        _presentation.OnPresentationLoaded += () => Invalidate();
        _stageDisplay.OnForwardKey += e => OnHotkey(this, e);
    }

    private void CheckBgBehaviorOnStart()
    {
        var behavior = _master.Settings.BackgroundMusic.Behavior;
        if (behavior == "musicPausesSounds" && _audio.State == PlayerState.Playing)
            _audio.Pause();
        else if (behavior == "musicStopsSounds")
            _audio.Stop();
    }

    private void CheckBgBehaviorOnStop()
    {
        var behavior = _master.Settings.BackgroundMusic.Behavior;
        if (behavior == "musicPausesSounds" && _audio.State == PlayerState.Paused)
            _audio.Pause();
    }

    private void CheckSoundBehaviorOnPlay()
    {
        var behavior = _master.Settings.BackgroundMusic.Behavior;
        if (behavior == "soundsPauseMusic" && _bgAudio.IsPlaying)
            _bgAudio.Pause();
        else if (behavior == "soundsStopMusic" && _bgAudio.IsPlaying)
            _bgAudio.Stop();
    }

    private void CheckResumeBgAfterSound()
    {
        if (_master.Settings.BackgroundMusic.Behavior == "soundsPauseMusic")
            _bgAudio.Resume();
    }

    // Scaled Layout Geometry
    private int RowHeight => DarkTheme.S(34);
    private int LeftContentLeft => FavRect.Right + DarkTheme.Padding;

    private int EffectiveSplitterX
    {
        get
        {
            var minX = FavRect.Right + DarkTheme.S(320);
            int rightNeeded = _slidePreviewExpanded ? DarkTheme.S(660) : DarkTheme.S(320);
            var maxX = Math.Max(minX, ClientSize.Width - rightNeeded);
            if (maxX <= minX) return Math.Max(FavRect.Right + DarkTheme.S(260), ClientSize.Width / 2);
            if (_splitterX < minX || _splitterX > maxX)
            {
                var avail = ClientSize.Width - FavRect.Right - DarkTheme.Padding * 2;
                _splitterX = FavRect.Right + (int)(avail * (_slidePreviewExpanded ? 0.42 : 0.54));
            }
            return Math.Clamp(_splitterX, minX, maxX);
        }
    }

    private Rectangle SplitterRect =>
        new(EffectiveSplitterX - 3, DarkTheme.TitleBarHeight + 6, 7, Math.Max(100, ClientSize.Height - DarkTheme.TitleBarHeight - 12));

    private int LeftContentWidth => Math.Max(DarkTheme.S(260), EffectiveSplitterX - LeftContentLeft - 4);

    private Rectangle SlidePreviewRect
    {
        get
        {
            if (!_slidePreviewExpanded) return Rectangle.Empty;
            int previewW = Math.Min(DarkTheme.S(460), Math.Max(DarkTheme.S(320), (ClientSize.Width - FavRect.Right) * 34 / 100));
            int x = ClientSize.Width - previewW - DarkTheme.Padding;
            return new Rectangle(x, DarkTheme.TitleBarHeight + 6,
                previewW, Math.Max(100, ClientSize.Height - DarkTheme.TitleBarHeight - 12));
        }
    }

    private Rectangle RightRect
    {
        get
        {
            int rightBound = _slidePreviewExpanded ? SlidePreviewRect.Left - 6 : ClientSize.Width - DarkTheme.Padding;
            int left = EffectiveSplitterX + 4;
            int width = Math.Max(DarkTheme.S(200), rightBound - left);
            return new Rectangle(left, DarkTheme.TitleBarHeight + 6,
                width, Math.Max(100, ClientSize.Height - DarkTheme.TitleBarHeight - 12));
        }
    }

    private Rectangle TitleRect => new(0, 0, ClientSize.Width, DarkTheme.TitleBarHeight);
    private Rectangle FavRect => new(0, DarkTheme.TitleBarHeight, DarkTheme.S(195),
        Math.Max(0, ClientSize.Height - DarkTheme.TitleBarHeight));
    private Rectangle ToolbarRect => new(LeftContentLeft, DarkTheme.TitleBarHeight + 6,
        LeftContentWidth, DarkTheme.ToolbarHeight);
    private int PlaylistTop => ToolbarRect.Bottom + 6;
    private int NowPlayingHeight => DarkTheme.S(68);
    private int TransportHeight => DarkTheme.S(46);
    private int BgHeight => DarkTheme.S(82);
    private int PlaylistBottomSpace => NowPlayingHeight + 4 + TransportHeight + 6 + BgHeight + 6;
    private Rectangle PlaylistRect => new(LeftContentLeft, PlaylistTop, LeftContentWidth,
        Math.Max(DarkTheme.S(70), ClientSize.Height - PlaylistTop - PlaylistBottomSpace - 6));
    private Rectangle NowPlayingRect => new(LeftContentLeft, PlaylistRect.Bottom + 4,
        LeftContentWidth, NowPlayingHeight);
    private Rectangle TransportRect => new(LeftContentLeft, NowPlayingRect.Bottom + 4,
        LeftContentWidth, TransportHeight);
    private Rectangle BgRect => new(LeftContentLeft, TransportRect.Bottom + 6,
        LeftContentWidth, BgHeight);

    private int[] GetPlaylistColumnWidths(int totalW)
    {
        // #, Track, Vol, Trim, Loop, Xfd, Fade, Fav, MoveTop
        int c0 = DarkTheme.S(26);
        int c2 = DarkTheme.S(52);
        int c3 = DarkTheme.S(30);
        int c4 = DarkTheme.S(48);
        int c5 = DarkTheme.S(48);
        int c6 = DarkTheme.S(42);
        int c7 = DarkTheme.S(28);
        int c8 = DarkTheme.S(28);
        int fixedW = c0 + c2 + c3 + c4 + c5 + c6 + c7 + c8 + DarkTheme.Padding * 2;
        int c1 = Math.Max(DarkTheme.S(80), totalW - fixedW);
        return new[] { c0, c1, c2, c3, c4, c5, c6, c7, c8 };
    }

    private void ToggleSlidePreview()
    {
        _slidePreviewExpanded = !_slidePreviewExpanded;
        var screenArea = Screen.FromControl(this).WorkingArea;

        if (_slidePreviewExpanded)
        {
            _savedNormalWidth = Width;
            int desiredWidth = Math.Max(DarkTheme.S(1360), Width + DarkTheme.S(420));
            Width = Math.Min(screenArea.Width - 20, desiredWidth);
            MinimumSize = new Size(DarkTheme.S(1260), DarkTheme.S(580));
            if (Right > screenArea.Right)
                Location = new Point(Math.Max(screenArea.Left, screenArea.Right - Width), Location.Y);
        }
        else
        {
            MinimumSize = new Size(DarkTheme.S(900), DarkTheme.S(560));
            int restoreWidth = _savedNormalWidth > 0 ? _savedNormalWidth : DarkTheme.S(1140);
            Width = Math.Max(DarkTheme.S(900), Math.Min(screenArea.Width - 20, restoreWidth));
        }
        Invalidate();
    }

    private void OpenVolumePopup(int trackIndex, Rectangle cellRect)
    {
        CloseVolumePopup();
        if (trackIndex < 0 || trackIndex >= _playlist.Count) return;

        _volPopupTrackIndex = trackIndex;
        var track = _playlist.Tracks[trackIndex];

        _volPopup = new Panel
        {
            Size = new Size(DarkTheme.S(210), DarkTheme.S(58)),
            Location = new Point(
                Math.Clamp(cellRect.Left - DarkTheme.S(80), LeftContentLeft, ClientSize.Width - DarkTheme.S(220)),
                Math.Clamp(cellRect.Bottom + 2, PlaylistTop, ClientSize.Height - DarkTheme.S(70))),
            BackColor = DarkTheme.BgHeader,
            BorderStyle = BorderStyle.FixedSingle
        };

        _volPopupLabel = new Label
        {
            Text = $"{Loc.Get("Playlist_ColVol")}: {Math.Round(track.Volume * 100)}%",
            Location = new Point(8, 5),
            Size = new Size(DarkTheme.S(190), 18),
            ForeColor = DarkTheme.FgAccent,
            Font = DarkTheme.FontSmall
        };
        _volPopup.Controls.Add(_volPopupLabel);

        _volPopupBar = new ModernTrackBar
        {
            Min = 25,
            Max = 200,
            Location = new Point(8, 25),
            Size = new Size(DarkTheme.S(190), 24)
        };
        _volPopupBar.SetValueSilent((int)Math.Round(Math.Clamp(track.Volume, 0.25, 2.0) * 100));
        _volPopupBar.ValueChanged += (_, _) =>
        {
            if (_volPopupTrackIndex < 0 || _volPopupTrackIndex >= _playlist.Count) return;
            var tr = _playlist.Tracks[_volPopupTrackIndex];
            tr.Volume = _volPopupBar.Value / 100.0;
            if (_volPopupLabel != null)
                _volPopupLabel.Text = $"{Loc.Get("Playlist_ColVol")}: {_volPopupBar.Value}%";

            if (_volPopupTrackIndex == _playingIndex)
            {
                if (tr.PlayAsVideo && _stageDisplay.IsPriorityVideoActive)
                    _stageDisplay.SetPriorityVideoVolume(tr.Volume * _audio.MasterVolume);
                else
                    _audio.SetVolume(tr.Volume);
            }
            _playlist.NotifyChanged();
        };
        _volPopup.Controls.Add(_volPopupBar);

        Controls.Add(_volPopup);
        _volPopup.BringToFront();
    }

    private void CloseVolumePopup()
    {
        if (_volPopup != null)
        {
            Controls.Remove(_volPopup);
            _volPopup.Dispose();
            _volPopup = null;
            _volPopupBar = null;
            _volPopupLabel = null;
            _volPopupTrackIndex = -1;
        }
    }

    private void OpenTrackSettings(int index)
    {
        if (index < 0 || index >= _playlist.Count) return;
        var track = _playlist.Tracks[index];
        var resolved = _cache.ResolvePath(track.FilePath);
        bool isFav = _favorites.IsFavorite(resolved);

        bool wasAudioOnly = track.AudioOnly;
        using var dlg = new TrackSettingsForm(
            track.DisplayName,
            resolved,
            track.IsVideo,
            track.Volume,
            track.FadeDuration,
            track.Loop,
            track.Crossfade,
            isFav,
            track.TrimStartSeconds,
            track.TrimEndSeconds,
            showAudioOptions: !track.PlayAsVideo,
            showTooltips: _master.Settings.ShowTooltips,
            audioOnly: track.AudioOnly);

        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            track.Volume = dlg.VolumeValue;
            track.FadeDuration = dlg.FadeDurationValue;
            track.Loop = dlg.LoopValue;
            track.Crossfade = dlg.CrossfadeValue;
            track.TrimStartSeconds = dlg.TrimStartValue;
            track.TrimEndSeconds = dlg.TrimEndValue;
            track.AudioOnly = dlg.AudioOnlyValue;

            if (dlg.FavoriteValue != isFav)
                ToggleFavorite(index);

            if (index == _playingIndex)
            {
                if (track.AudioOnly != wasAudioOnly)
                {
                    if (_stageDisplay.IsPriorityVideoActive)
                        _stageDisplay.StopPriorityVideo();
                    PlayAt(index);
                }
                else if (track.PlayAsVideo && _stageDisplay.IsPriorityVideoActive)
                {
                    _stageDisplay.SetPriorityVideoVolume(track.Volume * _audio.MasterVolume);
                }
                else
                {
                    _audio.SetVolume(track.Volume);
                    _audio.SetLoop(track.Loop);
                    _audio.UpdateTrim(track.TrimStartSeconds, track.TrimEndSeconds);
                }
            }
            _playlist.NotifyChanged();
        }
    }

    private void AddFiles(string[]? files = null)
    {
        if (files == null)
        {
            using var ofd = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "Media Files|*.mp3;*.wav;*.ogg;*.flac;*.m4a;*.aac;*.mp4;*.wmv;*.avi;*.mkv;*.mov;*.webm|Audio Files|*.mp3;*.wav;*.ogg;*.flac;*.m4a;*.aac|Video Files|*.mp4;*.wmv;*.avi;*.mkv;*.mov;*.webm|All Files|*.*"
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;
            files = ofd.FileNames;
        }

        foreach (var file in files)
        {
            if (!File.Exists(file)) continue;
            bool isFav = _favorites.IsFavorite(file);
            var cached = _cache.CacheFile(file, isFavorite: isFav);
            _playlist.Add(new PlaylistItem
            {
                FilePath = cached,
                OriginalFilePath = file,
                DisplayName = Path.GetFileNameWithoutExtension(file),
                IsVideo = PlaylistItem.IsVideoFile(cached),
                Volume = Math.Clamp(_master.Settings.Defaults.Volume, 0.25, 2.0),
                FadeDuration = _master.Settings.Defaults.FadeDuration
            });
        }
        Invalidate();
    }

    private void RemoveSelected()
    {
        if (_playlist.CurrentIndex >= 0)
        {
            int idx = _playlist.CurrentIndex;
            if (idx == _playingIndex) StopAll();
            else if (idx < _playingIndex) _playingIndex--;
            _playlist.RemoveAt(idx);
        }
    }

    private void MoveSelectedUp()
    {
        int idx = _playlist.CurrentIndex;
        if (idx <= 0) return;
        _playlist.MoveUp(idx);
        if (_playingIndex == idx) _playingIndex--;
        else if (_playingIndex == idx - 1) _playingIndex++;
    }

    private void MoveSelectedDown()
    {
        int idx = _playlist.CurrentIndex;
        if (idx < 0 || idx >= _playlist.Count - 1) return;
        _playlist.MoveDown(idx);
        if (_playingIndex == idx) _playingIndex++;
        else if (_playingIndex == idx + 1) _playingIndex--;
    }

    private void MoveTrackToTop(int index)
    {
        if (index <= 0 || index >= _playlist.Count) return;
        ReorderPlaylist(index, 0);
        _scrollOffset = 0;
        Invalidate();
    }

    private void AddFavoriteToPlaylist(FavoriteItem fav)
    {
        var resolved = _cache.ResolvePath(fav.FilePath);
        _cache.Touch(resolved);
        _playlist.Add(new PlaylistItem
        {
            FilePath = resolved,
            OriginalFilePath = fav.OriginalFilePath,
            DisplayName = fav.DisplayName,
            IsVideo = PlaylistItem.IsVideoFile(resolved),
            Volume = Math.Clamp(_master.Settings.Defaults.Volume, 0.25, 2.0),
            FadeDuration = _master.Settings.Defaults.FadeDuration
        });
    }

    private void ToggleFavorite(int index)
    {
        if (index < 0 || index >= _playlist.Count) return;
        var track = _playlist.Tracks[index];
        var newPath = _favorites.Toggle(track.FilePath);
        if (!string.IsNullOrEmpty(newPath))
            track.FilePath = newPath;
        SyncActiveProfileFromRuntime();
        Invalidate();
    }

    private void PlayAt(int index, bool halfFade = false)
    {
        if (index < 0 || index >= _playlist.Count) return;
        _playingIndex = index;
        _playlist.SetCurrent(index);

        var track = _playlist.Tracks[index];
        var resolved = _cache.ResolvePath(track.FilePath);
        if (!File.Exists(resolved)) return;
        track.FilePath = resolved;
        _cache.Touch(resolved);

        _playingTrack = track;
        _playingProfileId = _master.Settings.ActiveProfileId;

        if (track.PlayAsVideo)
        {
            _audio.Stop();
            _stageDisplay.PlayPriorityVideo(resolved, track.Volume * _audio.MasterVolume, track.Loop, track.TrimStartSeconds, track.TrimEndSeconds);
            CheckSoundBehaviorOnPlay();
        }
        else
        {
            if (_stageDisplay.IsPriorityVideoActive)
                _stageDisplay.StopPriorityVideo();
            _audio.SetVolume(track.Volume);
            _audio.Play(track, halfFade);
            CheckSoundBehaviorOnPlay();
        }
        Invalidate();
    }

    private void TogglePlayPause()
    {
        var active = ActivePlayingTrack;
        if (active != null && active.PlayAsVideo && _stageDisplay.IsPriorityVideoActive)
        {
            if (_stageDisplay.IsPriorityVideoPaused)
                _stageDisplay.ResumePriorityVideo();
            else
                _stageDisplay.PausePriorityVideo();
            Invalidate();
            return;
        }

        if (_audio.State == PlayerState.Stopped)
        {
            if (_playlist.CurrentIndex >= 0) PlayAt(_playlist.CurrentIndex);
            else if (_playlist.Count > 0) PlayAt(0);
        }
        else
        {
            int fadeMs = _master.Settings.SoftStopFadeEnabled ? _master.Settings.SoftStopFadeMs : 0;
            _audio.Pause(fadeMs);
        }
    }

    private void StopAll()
    {
        int fadeMs = _master.Settings.SoftStopFadeEnabled ? _master.Settings.SoftStopFadeMs : 0;
        _audio.Stop(fadeMs);
        if (_stageDisplay.IsPriorityVideoActive)
            _stageDisplay.StopPriorityVideo();
        _playingIndex = -1;
        _playingTrack = null;
        _playingProfileId = -1;
        CheckResumeBgAfterSound();
        Invalidate();
    }

    private int GetNextPlayIndex()
    {
        if (_playlist.Count == 0) return -1;
        if (_playlist.CurrentIndex >= 0 && _playlist.CurrentIndex < _playlist.Count && _playlist.CurrentIndex != _playingIndex)
            return _playlist.CurrentIndex;
        int next = _playingIndex + 1;
        return next < _playlist.Count ? next : -1;
    }

    private void PlayNext()
    {
        int next = GetNextPlayIndex();
        if (next >= 0) PlayAt(next);
    }

    private void PlayPrev()
    {
        if (_playingIndex <= 0) return;
        PlayAt(_playingIndex - 1, true);
    }

    private void UpdateBgAudioDevice()
    {
        var devName = _master.Settings.OutputDevices.Count > 0 ? _master.Settings.OutputDevices[0] : null;
        _bgAudio.SetDeviceId(_devices.GetDeviceId(devName));
    }

    private async void ActivateMediaItem(int index)
    {
        var items = _master.Settings.Stage.MediaItems;
        if (index < 0 || index >= items.Count) return;

        if (_stageDisplay.IsPriorityVideoActive)
        {
            _stageDisplay.StopPriorityVideo();
            _playingIndex = -1;
            CheckResumeBgAfterSound();
        }

        _master.Settings.Stage.ActiveMediaIndex = index;
        var item = items[index];
        var resolved = _cache.ResolvePath(item.FilePath);
        item.FilePath = resolved;
        _cache.Touch(resolved);
        _master.Settings.Stage.ActiveFilePath = resolved;
        _master.Save();

        switch (item.Type)
        {
            case StageMediaType.Image:
                _stageDisplay.ShowImage(resolved, withTransition: true);
                break;
            case StageMediaType.Video:
                _stageDisplay.PlayBackgroundVideo(resolved, item.Loop, withTransition: true, item.TrimStartSeconds, item.TrimEndSeconds);
                break;
            case StageMediaType.Presentation:
            case StageMediaType.Pdf:
                _presLoadCts?.Cancel();
                _presLoadCts = new CancellationTokenSource();
                var ct = _presLoadCts.Token;
                _isLoadingPresentation = true;
                Invalidate();

                bool ok = await _presentation.LoadPresentationAsync(resolved, ct);
                _isLoadingPresentation = false;
                if (ct.IsCancellationRequested) return;

                if (ok && _presentation.SlideCount > 0)
                {
                    item.SlideCount = _presentation.SlideCount;
                    _presentation.CurrentSlideIndex = (item.CurrentSlide >= 0 && item.CurrentSlide < _presentation.SlideCount)
                        ? item.CurrentSlide : 0;
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                }
                else if (!string.IsNullOrEmpty(_presentation.LastError))
                {
                    MessageBox.Show(_presentation.LastError, Loc.Get("Stage_SlidePreviewTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                break;
        }
        Invalidate();
    }

    private void StopStageMedia()
    {
        _master.Settings.Stage.ActiveMediaIndex = -1;
        _master.Settings.Stage.ActiveFilePath = "";
        _master.Save();
        _stageDisplay.StopAndShowDefault(withTransition: true);
        Invalidate();
    }

    private void ActivateNextMediaItem()
    {
        var items = _master.Settings.Stage.MediaItems;
        if (items.Count == 0) { StopStageMedia(); return; }

        int cur = _master.Settings.Stage.ActiveMediaIndex;
        if (cur >= 0 && cur < items.Count &&
            (items[cur].Type is StageMediaType.Presentation or StageMediaType.Pdf) &&
            _presentation.SlideCount > 0 &&
            _presentation.CurrentSlideIndex < _presentation.SlideCount - 1)
        {
            if (_presentation.NextSlide())
            {
                items[cur].CurrentSlide = _presentation.CurrentSlideIndex;
                _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                Invalidate();
                return;
            }
        }

        int next = (cur + 1) >= items.Count ? 0 : cur + 1;
        ActivateMediaItem(next);
    }

    private void ActivatePrevMediaItem()
    {
        var items = _master.Settings.Stage.MediaItems;
        if (items.Count == 0) { StopStageMedia(); return; }

        int cur = _master.Settings.Stage.ActiveMediaIndex;
        if (cur >= 0 && cur < items.Count &&
            (items[cur].Type is StageMediaType.Presentation or StageMediaType.Pdf) &&
            _presentation.SlideCount > 0 &&
            _presentation.CurrentSlideIndex > 0)
        {
            if (_presentation.PrevSlide())
            {
                items[cur].CurrentSlide = _presentation.CurrentSlideIndex;
                _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                Invalidate();
                return;
            }
        }

        int prev = (cur - 1) < 0 ? items.Count - 1 : cur - 1;
        ActivateMediaItem(prev);
    }

    private void HandleRightSideDrop(string[] files)
    {
        var items = _master.Settings.Stage.MediaItems;
        int firstAdded = -1;
        foreach (var file in files)
        {
            if (!File.Exists(file)) continue;
            var cached = _cache.CacheFile(file, isFavorite: false);
            var type = StageMediaItem.DetectType(cached);
            items.Add(new StageMediaItem
            {
                FilePath = cached,
                OriginalFilePath = file,
                DisplayName = Path.GetFileName(file),
                Type = type,
                Loop = true
            });
            if (firstAdded == -1) firstAdded = items.Count - 1;
        }
        SyncActiveProfileFromRuntime();
        _master.Save();
        if (firstAdded != -1)
            ActivateMediaItem(firstAdded);
        Invalidate();
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(
            _master,
            _cache,
            onScaleChanged: () => Invalidate(),
            onLanguageChanged: () =>
            {
                Text = Loc.Get("WindowTitle");
                Invalidate();
            },
            getActivePaths: CollectAllActivePaths,
            onProfileImported: () =>
            {
                EnsureProfiles();
                LoadProfileIntoRuntime(_master.Settings.ActiveProfileId);
                EnsureActiveProfileTabVisible();
                _stageDisplay.RefreshDisplay(withTransition: false);
                Invalidate();
            });

        if (form.ShowDialog(this) == DialogResult.OK)
        {
            DarkTheme.ApplyScale(_master.Settings.UiScale);
            SyncActiveProfileFromRuntime();
            _stageDisplay.ApplyScreenPlacement();
            if (_master.Settings.Stage.ActiveMediaIndex < 0)
                _stageDisplay.ShowDefaultOrBlank();
            Invalidate();
        }
    }

    private IEnumerable<string> CollectAllActivePaths()
    {
        foreach (var fav in _master.Settings.StageFavorites)
            if (!string.IsNullOrEmpty(fav.FilePath)) yield return fav.FilePath;
        foreach (var p in _master.Settings.Profiles)
        {
            foreach (var t in p.Tracks) yield return t.FilePath;
            foreach (var m in p.StageMedia) yield return m.FilePath;
            foreach (var b in p.BackgroundMusic.Tracks) yield return b.FilePath;
            if (!string.IsNullOrEmpty(p.DefaultSlidePath)) yield return p.DefaultSlidePath;
        }
    }

    private bool IsStageFavorite(string filePath)
    {
        var resolved = _cache.ResolvePath(filePath);
        return _master.Settings.StageFavorites.Any(f =>
            _cache.ResolvePath(f.FilePath).Equals(resolved, StringComparison.OrdinalIgnoreCase));
    }

    private void ToggleStageFavorite(StageMediaItem item)
    {
        var resolved = _cache.ResolvePath(item.FilePath);
        int idx = _master.Settings.StageFavorites.FindIndex(f =>
            _cache.ResolvePath(f.FilePath).Equals(resolved, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
        {
            _master.Settings.StageFavorites.RemoveAt(idx);
            bool usedElsewhere = _favorites.IsFavorite(resolved) ||
                                 _master.Settings.Profiles.Any(p => _cache.ResolvePath(p.DefaultSlidePath).Equals(resolved, StringComparison.OrdinalIgnoreCase));
            if (!usedElsewhere)
                _cache.SetFavorite(resolved, false);
        }
        else
        {
            var pinned = _cache.SetFavorite(resolved, true);
            _master.Settings.StageFavorites.Add(new StageMediaItem
            {
                FilePath = pinned,
                OriginalFilePath = item.OriginalFilePath,
                DisplayName = string.IsNullOrEmpty(item.DisplayName) ? Path.GetFileName(resolved) : item.DisplayName,
                Type = StageMediaType.Image
            });
        }
        _master.Save();
        Invalidate();
    }

    private void ActivateSharedStageFavorite(StageMediaItem fav)
    {
        if (_stageDisplay.IsPriorityVideoActive)
        {
            _stageDisplay.StopPriorityVideo();
            _playingIndex = -1;
            _playingTrack = null;
            _playingProfileId = -1;
            CheckResumeBgAfterSound();
        }
        var resolved = _cache.ResolvePath(fav.FilePath);
        if (!File.Exists(resolved)) return;
        fav.FilePath = resolved;
        _cache.Touch(resolved);
        _master.Settings.Stage.ActiveMediaIndex = -1;
        _master.Settings.Stage.ActiveFilePath = resolved;
        _master.Save();
        _stageDisplay.ShowImage(resolved, withTransition: true);
        Invalidate();
    }

    private void EnsureProfiles()
    {
        if (_master.Settings.Profiles == null || _master.Settings.Profiles.Count == 0)
        {
            _master.Settings.Profiles = new List<ProfileEntry>
            {
                new() { Id = 1, Name = Loc.Get("Profile_1"), Tracks = _project.Current.Tracks.ToList(), StageMedia = _master.Settings.Stage.MediaItems.ToList(), DefaultSlidePath = _master.Settings.Stage.DefaultSlidePath, BackgroundMusic = _master.Settings.BackgroundMusic, AutoPlay = _project.Current.AutoPlay },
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

    private void SyncActiveProfileFromRuntime()
    {
        EnsureProfiles();
        var cur = _master.Settings.Profiles.FirstOrDefault(p => p.Id == _master.Settings.ActiveProfileId);
        if (cur == null) return;

        cur.Tracks = _playlist.Tracks.ToList();
        cur.StageMedia = _master.Settings.Stage.MediaItems.ToList();
        cur.DefaultSlidePath = _master.Settings.Stage.DefaultSlidePath;
        cur.BackgroundMusic = new BackgroundMusicData
        {
            Behavior = _master.Settings.BackgroundMusic.Behavior,
            Volume = _master.Settings.BackgroundMusic.Volume,
            Tracks = _master.Settings.BackgroundMusic.Tracks.ToList()
        };
        cur.AutoPlay = _project.Current.AutoPlay;
        _master.Save();
    }

    private void LoadProfileIntoRuntime(int profileId)
    {
        EnsureProfiles();
        var target = _master.Settings.Profiles.FirstOrDefault(p => p.Id == profileId) ?? _master.Settings.Profiles[0];

        foreach (var t in target.Tracks)
        {
            t.FilePath = _cache.ResolvePath(t.FilePath);
            t.IsVideo = PlaylistItem.IsVideoFile(t.FilePath);
        }
        foreach (var m in target.StageMedia)
            m.FilePath = _cache.ResolvePath(m.FilePath);
        foreach (var b in target.BackgroundMusic.Tracks)
            b.FilePath = _cache.ResolvePath(b.FilePath);

        _project.Current.Tracks = target.Tracks.ToList();
        _project.Current.AutoPlay = target.AutoPlay;
        _playlist.SetTracks(_project.Current.Tracks);

        _master.Settings.Stage.MediaItems = target.StageMedia.ToList();
        var currentDisplayed = _stageDisplay.CurrentDisplayedImagePath;
        int matchedStageIdx = -1;
        if (!string.IsNullOrEmpty(currentDisplayed))
        {
            matchedStageIdx = _master.Settings.Stage.MediaItems.FindIndex(m =>
                _cache.ResolvePath(m.FilePath).Equals(currentDisplayed, StringComparison.OrdinalIgnoreCase));
        }
        _master.Settings.Stage.ActiveMediaIndex = matchedStageIdx;
        _master.Settings.Stage.ActiveFilePath = currentDisplayed;
        _master.Settings.Stage.DefaultSlidePath = _cache.ResolvePath(target.DefaultSlidePath);

        double targetBgVol = target.BackgroundMusic.Volume > 0 ? target.BackgroundMusic.Volume : 0.5;
        _master.Settings.BackgroundMusic = new BackgroundMusicData
        {
            Behavior = string.IsNullOrEmpty(target.BackgroundMusic.Behavior) ? _master.Settings.BackgroundMusic.Behavior : target.BackgroundMusic.Behavior,
            Volume = targetBgVol,
            Tracks = target.BackgroundMusic.Tracks.ToList()
        };
        _bgAudio.SetTracks(_master.Settings.BackgroundMusic.Tracks);
        if (!_bgAudio.IsPlaying)
            _bgAudio.Volume = targetBgVol;
    }

    public void SwitchProfile(int targetId)
    {
        EnsureProfiles();
        if (!_master.Settings.Profiles.Any(p => p.Id == targetId)) return;
        if (targetId == _master.Settings.ActiveProfileId) return;

        CloseVolumePopup();
        SyncActiveProfileFromRuntime();

        _master.Settings.ActiveProfileId = targetId;
        LoadProfileIntoRuntime(targetId);

        if (_playingTrack != null && _playingProfileId == targetId)
        {
            _playingIndex = _playlist.Tracks.ToList().FindIndex(t =>
                ReferenceEquals(t, _playingTrack) ||
                (t.FilePath == _playingTrack.FilePath && t.DisplayName == _playingTrack.DisplayName));
        }
        else
        {
            _playingIndex = -1;
        }

        EnsureActiveProfileTabVisible();
        _master.Save();
        Invalidate();
    }

    public void SwitchProfileByIndex(int index)
    {
        EnsureProfiles();
        if (index < 0 || index >= _master.Settings.Profiles.Count) return;
        SwitchProfile(_master.Settings.Profiles[index].Id);
    }

    private void CreateNewProfile()
    {
        EnsureProfiles();
        SyncActiveProfileFromRuntime();
        int nextId = _master.Settings.Profiles.Count > 0 ? _master.Settings.Profiles.Max(p => p.Id) + 1 : 1;
        string defaultName = Loc.Get("Profile_NewName", _master.Settings.Profiles.Count + 1);
        var entry = new ProfileEntry { Id = nextId, Name = defaultName };
        _master.Settings.Profiles.Add(entry);
        _master.Save();
        SwitchProfile(nextId);
    }

    private void DeleteProfileById(int profileId)
    {
        EnsureProfiles();
        if (_master.Settings.Profiles.Count <= 1)
        {
            MessageBox.Show(Loc.Get("Profile_CannotDeleteLast"), Loc.Get("Settings_Title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        int idx = _master.Settings.Profiles.FindIndex(p => p.Id == profileId);
        if (idx < 0) return;

        var target = _master.Settings.Profiles[idx];
        if (MessageBox.Show(Loc.Get("Profile_DeleteConfirm", target.Name), Loc.Get("Settings_Title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        bool wasActive = target.Id == _master.Settings.ActiveProfileId;
        if (wasActive)
        {
            _audio.Stop();
            if (_stageDisplay.IsPriorityVideoActive) _stageDisplay.StopPriorityVideo();
            _bgAudio.Stop();
            _playingIndex = -1;
        }

        _master.Settings.Profiles.RemoveAt(idx);
        if (wasActive)
        {
            int nextIdx = Math.Clamp(idx, 0, _master.Settings.Profiles.Count - 1);
            _master.Settings.ActiveProfileId = _master.Settings.Profiles[nextIdx].Id;
            LoadProfileIntoRuntime(_master.Settings.ActiveProfileId);
            _stageDisplay.RefreshDisplay(withTransition: false);
        }
        EnsureActiveProfileTabVisible();
        _master.Save();
        Invalidate();
    }

    private void RenameProfilePrompt(int profileId)
    {
        EnsureProfiles();
        var profile = _master.Settings.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile == null) return;

        using var dlg = new Form
        {
            Text = Loc.Get("Profile_Rename"),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = DarkTheme.BgPanel,
            ForeColor = DarkTheme.FgText,
            Font = DarkTheme.FontNormal,
            ClientSize = new Size(340, 110)
        };
        var tb = new TextBox
        {
            Text = profile.Name,
            Location = new Point(14, 16),
            Width = 312,
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            BorderStyle = BorderStyle.FixedSingle
        };
        var btnOk = new Button
        {
            Text = Loc.Get("Settings_Save"),
            DialogResult = DialogResult.OK,
            Location = new Point(146, 62),
            Size = new Size(86, 28),
            BackColor = Color.FromArgb(25, 110, 65),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        var btnCancel = new Button
        {
            Text = Loc.Get("Settings_Cancel"),
            DialogResult = DialogResult.Cancel,
            Location = new Point(240, 62),
            Size = new Size(86, 28),
            BackColor = DarkTheme.BgInput,
            ForeColor = DarkTheme.FgText,
            FlatStyle = FlatStyle.Flat
        };
        dlg.Controls.AddRange(new Control[] { tb, btnOk, btnCancel });
        dlg.AcceptButton = btnOk;
        dlg.CancelButton = btnCancel;

        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(tb.Text))
        {
            profile.Name = tb.Text.Trim();
            _master.Save();
            Invalidate();
        }
    }

    private void ShowProfileContextMenu(int profileIndex, Point clientPos)
    {
        EnsureProfiles();
        if (profileIndex < 0 || profileIndex >= _master.Settings.Profiles.Count) return;
        var profile = _master.Settings.Profiles[profileIndex];

        var menu = new ContextMenuStrip
        {
            BackColor = DarkTheme.BgPanel,
            ForeColor = DarkTheme.FgText
        };
        var renameItem = new ToolStripMenuItem(Loc.Get("Profile_Rename"));
        renameItem.Click += (_, _) => RenameProfilePrompt(profile.Id);
        menu.Items.Add(renameItem);

        var exportItem = new ToolStripMenuItem(Loc.Get("Settings_ExportPack"));
        exportItem.Click += (_, _) =>
        {
            if (profile.Id == _master.Settings.ActiveProfileId) SyncActiveProfileFromRuntime();
            using var sfd = new SaveFileDialog
            {
                Filter = "Sound Minimum Profile Pack|*.smpack",
                FileName = $"{profile.Name}.smpack"
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    ProfilePackageService.ExportProfile(profile, _cache, sfd.FileName);
                    MessageBox.Show(Loc.Get("Settings_PackExported", sfd.FileName), Loc.Get("Settings_Title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        };
        menu.Items.Add(exportItem);

        menu.Items.Add(new ToolStripSeparator());

        var deleteItem = new ToolStripMenuItem(Loc.Get("Profile_Delete"))
        {
            Enabled = _master.Settings.Profiles.Count > 1
        };
        deleteItem.Click += (_, _) => DeleteProfileById(profile.Id);
        menu.Items.Add(deleteItem);

        menu.Show(this, clientPos);
    }

    private void ClearPlaylist()
    {
        if (_playlist.Count == 0) return;
        if (MessageBox.Show(Loc.Get("Confirm_ClearPlaylist"), Loc.Get("Confirm_ClearTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        StopAll();
        _playlist.Clear();
    }

    private void ClampScroll()
    {
        var h = PlaylistRect.Height;
        var maxScroll = 30 + _playlist.Tracks.Count * RowHeight - h;
        _scrollOffset = Math.Max(0, Math.Min(_scrollOffset, Math.Max(0, maxScroll)));
    }

    private static string FormatTime(double seconds)
    {
        if (double.IsNaN(seconds) || seconds < 0) return "00:00";
        var ts = TimeSpan.FromSeconds(seconds);
        return ts.TotalHours >= 1
            ? $"{ts.Hours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}"
            : $"{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    private void RefreshUI()
    {
        if (!IsDisposed) Invalidate();
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        bool isOnAir = _audio.State == PlayerState.Playing ||
                       _audio.State == PlayerState.Fading ||
                       _bgAudio.IsPlaying ||
                       _stageDisplay.IsPriorityVideoPlaying ||
                       (_master.Settings.Stage.ScreenEnabled && _stageDisplay.Visible);

        if (e.CloseReason == CloseReason.UserClosing && _master.Settings.ConfirmExitOnAir && isOnAir)
        {
            var res = MessageBox.Show(Loc.Get("Confirm_ExitOnAir"), Loc.Get("Confirm_ExitTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (res != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }

        _uiTimer.Stop();
        _presLoadCts?.Cancel();

        SyncActiveProfileFromRuntime();
        _master.Settings.Window = new WindowSettings
        {
            X = Location.X, Y = Location.Y, Width = Width, Height = Height
        };
        _master.Settings.Stage.SplitterPosition = _splitterX;
        _master.Save();

        if (!string.IsNullOrEmpty(_project.CurrentPath))
            _project.Save();

        _audio.Dispose();
        _bgAudio.Dispose();
        _stageDisplay.Dispose();
        _presentation.Dispose();
    }
}
