using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.Json;
using SoundMinimum.Audio;
using SoundMinimum.Controls;
using SoundMinimum.Models;
using SoundMinimum.Services;
using SoundMinimum.Themes;

namespace SoundMinimum.Forms;

public class MainForm : Form
{
    private readonly MasterSettingsService _master;
    private readonly ProjectManager _project;
    private readonly PlaylistManager _playlist;
    private readonly FavoritesManager _favorites;
    private readonly AudioEngine _audio;
    private readonly BackgroundAudioEngine _bgAudio;
    private readonly AudioDeviceManager _devices;
    private readonly PresentationService _presentation;
    private readonly StageDisplayForm _stageDisplay;

    private const int RowHeight = 34;
    private bool _dragTitle;
    private bool _dragVolume;
    private bool _dragMainProgress;
    private bool _dragBgProgress;
    private bool _dragSplitter;
    private Point _dragStart;
    private int _playingIndex = -1;
    private int _scrollOffset = 0;       // Left playlist scroll
    private int _rightScrollOffset = 0;  // Right stage panel scroll
    private int _slidePreviewScroll = 0; // Slide preview panel scroll
    private int _splitterX = 0;

    private bool _slidePreviewExpanded = false;
    private int _savedNormalWidth = 1100;

    private static readonly string _queuePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "queue.json");
    private static readonly JsonSerializerOptions _jsonOpts = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 250 };
    private readonly string _appTitle;
    private readonly string _appSubtitle;

    public MainForm(string[]? initialFiles = null)
    {
        var basePath = AppDomain.CurrentDomain.BaseDirectory;
        var masterPath = Path.Combine(basePath, "master.json");

        _master = new MasterSettingsService(masterPath);
        if (_master.Settings.UiScale > 0)
        {
            DarkTheme.ApplyScale(_master.Settings.UiScale);
        }
        _project = new ProjectManager(_master);
        _playlist = new PlaylistManager();
        _favorites = new FavoritesManager(_master);
        _audio = new AudioEngine();
        _bgAudio = new BackgroundAudioEngine();
        _devices = new AudioDeviceManager();
        _presentation = new PresentationService();
        _stageDisplay = new StageDisplayForm(_master, _presentation);

        _splitterX = _master.Settings.Stage.SplitterPosition;

        // Migrate legacy items into unified MediaItems if empty
        var stage = _master.Settings.Stage;
        if (stage.MediaItems.Count == 0)
        {
            foreach (var img in stage.SavedImages)
            {
                if (File.Exists(img))
                    stage.MediaItems.Add(new StageMediaItem { FilePath = img, DisplayName = Path.GetFileName(img), Type = StageMediaType.Image });
            }
            foreach (var ppt in stage.SavedPresentations)
            {
                if (File.Exists(ppt))
                    stage.MediaItems.Add(new StageMediaItem { FilePath = ppt, DisplayName = Path.GetFileName(ppt), Type = StageMediaItem.DetectType(ppt) });
            }
            foreach (var vid in stage.SavedBgVideos)
            {
                if (File.Exists(vid))
                    stage.MediaItems.Add(new StageMediaItem { FilePath = vid, DisplayName = Path.GetFileName(vid), Type = StageMediaType.Video, Loop = true });
            }
            if (stage.MediaItems.Count > 0) _master.Save();
        }

        _playlist.SetTracks(_project.Current.Tracks);
        _bgAudio.SetTracks(_master.Settings.BackgroundMusic.Tracks);
        _bgAudio.Volume = _master.Settings.BackgroundMusic.Volume;

        if (_master.Settings.OutputDevices.Count > 0)
        {
            _audio.SetDevices(_master.Settings.OutputDevices);
            UpdateBgAudioDevice();
        }

        InitForm();
        SetupEvents();
        AutoLoadQueue();

        _uiTimer.Tick += (_, _) => RefreshUI();
        _uiTimer.Start();

        // Always reset active media index on startup so default configured splash / slide opens
        stage.ActiveMediaIndex = -1;
        stage.ActiveFilePath = "";
        _master.Save();

        EnsureProfiles();
        var activeProf = _master.Settings.Profiles.FirstOrDefault(p => p.Id == _master.Settings.ActiveProfileId);
        if (activeProf != null && activeProf.Tracks != null && activeProf.Tracks.Count > 0 && _playlist.Count == 0)
        {
            _project.Current.Tracks = activeProf.Tracks.ToList();
            _playlist.SetTracks(_project.Current.Tracks);
        }
        if (activeProf != null && activeProf.StageMedia != null && activeProf.StageMedia.Count > 0 && stage.MediaItems.Count == 0)
        {
            stage.MediaItems = activeProf.StageMedia.ToList();
        }

        if (_master.Settings.Stage.ScreenEnabled)
        {
            _stageDisplay.SetScreenActive(true);
        }

        if (initialFiles != null && initialFiles.Length > 0)
            AddFiles(initialFiles);

        var cfgPath = Path.Combine(basePath, "app.txt");
        if (File.Exists(cfgPath))
        {
            var lines = File.ReadAllLines(cfgPath);
            _appTitle = lines.Length > 0 ? lines[0].Trim() : "Sound Minimum";
            _appSubtitle = lines.Length > 1 ? lines[1].Trim() : "";
        }
        else
        {
            _appTitle = "Sound Minimum";
            _appSubtitle = "";
        }
    }

    private void InitForm()
    {
        Text = "Sound Minimum";
        var icoPath = Path.Combine(Application.StartupPath, "SoundMinimum.ico");
        if (File.Exists(icoPath)) Icon = new Icon(icoPath);
        var ws = _master.Settings.Window;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(ws.X, ws.Y, ws.Width, ws.Height);
        MinimumSize = new Size(DarkTheme.S(850), DarkTheme.S(550));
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
                if (p.X < EffectiveSplitterX)
                {
                    AddFiles(files);
                }
                else
                {
                    HandleRightSideDrop(files);
                }
            }
        };

        Paint += OnMainPaint;
        MouseWheel += OnMouseWheel;
        KeyDown += OnHotkey;
        Resize += (_, _) => Invalidate();
        FormClosing += OnClosing;
    }

    private void SetupEvents()
    {
        _playlist.OnChanged += () =>
        {
            _project.Current.Tracks = _playlist.Tracks.ToList();
            _project.MarkDirty();
            ClampScroll();
            Invalidate();
        };
        _project.OnProjectChanged += () => Invalidate();
        _audio.OnTrackStarted += () => Invalidate();
        _audio.OnTrackEnded += () =>
        {
            if (_project.Current.AutoPlay)
            {
                var next = _playlist.GetNextIndex();
                if (next >= 0) { PlayAt(next); Invalidate(); return; }
                _audio.Stop();
            }
            CheckResumeBgAfterSound();
            Invalidate();
        };
        _audio.OnAllStopped += () => { _playingIndex = -1; CheckResumeBgAfterSound(); Invalidate(); };
        _audio.OnPositionUpdated += _ =>
        {
            if (!_uiTimer.Enabled) _uiTimer.Start();
        };
        _audio.OnPauseChanged += paused =>
        {
            if (paused)
                CheckResumeBgAfterSound();
            else
                CheckSoundBehaviorOnPlay();
            Invalidate();
        };

        _bgAudio.OnStarted += () => { CheckBgBehaviorOnStart(); Invalidate(); };
        _bgAudio.OnStopped += () => { CheckBgBehaviorOnStop(); Invalidate(); };
        _bgAudio.OnTrackChanged += () => Invalidate();

        _stageDisplay.OnPriorityVideoEnded += () =>
        {
            if (IsDisposed) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (_project.Current.AutoPlay)
                    {
                        var next = _playlist.GetNextIndex();
                        if (next >= 0) { PlayAt(next); Invalidate(); return; }
                    }
                    _stageDisplay.StopPriorityVideo();
                    _playingIndex = -1;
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
                        if (next < items.Count)
                        {
                            ActivateMediaItem(next);
                            return;
                        }
                        else if (items.Count > 1)
                        {
                            ActivateMediaItem(0);
                            return;
                        }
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
        var behavior = _master.Settings.BackgroundMusic.Behavior;
        if (behavior == "soundsPauseMusic")
            _bgAudio.Resume();
    }

    private int LeftContentLeft => FavRect.Right + DarkTheme.Padding;

    private int EffectiveSplitterX
    {
        get
        {
            var minX = FavRect.Right + 280;
            int rightNeeded = _slidePreviewExpanded ? 680 : 340;
            var maxX = Math.Max(minX, ClientSize.Width - rightNeeded);
            if (maxX <= minX) return Math.Max(FavRect.Right + 240, ClientSize.Width / 2);
            if (_splitterX < minX || _splitterX > maxX)
            {
                var avail = ClientSize.Width - FavRect.Right - DarkTheme.Padding * 2;
                _splitterX = FavRect.Right + (int)(avail * (_slidePreviewExpanded ? 0.40 : 0.52));
            }
            return Math.Clamp(_splitterX, minX, maxX);
        }
    }

    private Rectangle SplitterRect =>
        new(EffectiveSplitterX - 3, DarkTheme.TitleBarHeight + 6, 7, Math.Max(100, ClientSize.Height - DarkTheme.TitleBarHeight - 12));

    private int LeftContentWidth => Math.Max(240, EffectiveSplitterX - LeftContentLeft - 4);

    private Rectangle SlidePreviewRect
    {
        get
        {
            if (!_slidePreviewExpanded) return Rectangle.Empty;
            int previewW = Math.Min(450, Math.Max(340, (ClientSize.Width - FavRect.Right) * 35 / 100));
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
            int width = Math.Max(180, rightBound - left);
            return new Rectangle(left, DarkTheme.TitleBarHeight + 6,
                width, Math.Max(100, ClientSize.Height - DarkTheme.TitleBarHeight - 12));
        }
    }

    private Rectangle TitleRect => new(0, 0, ClientSize.Width, DarkTheme.TitleBarHeight);
    private Rectangle FavRect => new(0, DarkTheme.TitleBarHeight, DarkTheme.S(190),
        Math.Max(0, ClientSize.Height - DarkTheme.TitleBarHeight));
    private Rectangle ToolbarRect => new(LeftContentLeft, DarkTheme.TitleBarHeight + 6,
        LeftContentWidth, DarkTheme.ToolbarHeight);
    private int PlaylistTop => ToolbarRect.Bottom + 6;
    private int PlaylistBottomSpace => NowPlayingHeight + 4 + TransportHeight + 6 + BgHeight + 6;
    private int NowPlayingHeight => DarkTheme.S(64);
    private int TransportHeight => DarkTheme.S(44);
    private int BgHeight => DarkTheme.S(80);
    private Rectangle PlaylistRect => new(LeftContentLeft, PlaylistTop, LeftContentWidth,
        Math.Max(DarkTheme.S(60), ClientSize.Height - PlaylistTop - PlaylistBottomSpace - 6));
    private Rectangle NowPlayingRect => new(LeftContentLeft, PlaylistRect.Bottom + 4,
        LeftContentWidth, NowPlayingHeight);
    private Rectangle TransportRect => new(LeftContentLeft, NowPlayingRect.Bottom + 4,
        LeftContentWidth, TransportHeight);
    private Rectangle BgRect => new(LeftContentLeft, TransportRect.Bottom + 6,
        LeftContentWidth, BgHeight);

    private void ToggleSlidePreview()
    {
        _slidePreviewExpanded = !_slidePreviewExpanded;
        var screenArea = Screen.FromControl(this).WorkingArea;

        if (_slidePreviewExpanded)
        {
            _savedNormalWidth = Width;
            int desiredWidth = Math.Max(1350, Width + 420);
            int targetWidth = Math.Min(screenArea.Width - 40, desiredWidth);
            Width = targetWidth;
            MinimumSize = new Size(1300, 600);
            if (Right > screenArea.Right)
            {
                Location = new Point(Math.Max(screenArea.Left, screenArea.Right - Width), Location.Y);
            }
        }
        else
        {
            MinimumSize = new Size(960, 600);
            int restoreWidth = _savedNormalWidth > 0 ? _savedNormalWidth : 1000;
            Width = Math.Max(960, Math.Min(screenArea.Width - 40, restoreWidth));
        }
        Invalidate();
    }

    private void OnMainPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(DarkTheme.BgMain);

        DrawTitleBar(g);
        DrawFavPanel(g);
        DrawToolbar(g);
        DrawPlaylist(g);
        DrawNowPlaying(g);
        DrawTransport(g);
        DrawBgMusic(g);
        DrawSplitter(g);
        DrawRightPanel(g);

        if (_slidePreviewExpanded)
        {
            DrawSlidePreviewPanel(g);
        }
    }

    private void DrawTitleBar(Graphics g)
    {
        using var bg = new SolidBrush(DarkTheme.BgTitleBar);
        g.FillRectangle(bg, TitleRect);

        using var accent = new SolidBrush(DarkTheme.FgAccent);
        g.DrawString(_appTitle, DarkTheme.FontTitle, accent, 14, 8);

        var cx = ClientSize.Width - 12;
        int bh = TitleRect.Height - 14;

        // Draw 4 Profile Tabs in TitleBar
        EnsureProfiles();
        int profStartX = 175;
        int profAreaW = cx - 145 - profStartX;
        if (profAreaW > 180)
        {
            int tabW = Math.Clamp((profAreaW - 18) / 4, 55, 110);
            using var activeBg = new SolidBrush(Color.FromArgb(32, 90, 55));
            using var activePen = new Pen(Color.FromArgb(60, 205, 115), 1.5f);
            using var normalBg = new SolidBrush(DarkTheme.BgInput);
            using var normalPen = new Pen(DarkTheme.BorderColor);
            using var dimText = new SolidBrush(DarkTheme.FgDim);
            using var whiteText = new SolidBrush(Color.White);
            using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            using var boldF = new Font("Segoe UI", 8.5f, FontStyle.Bold);

            for (int i = 0; i < 4; i++)
            {
                var p = _master.Settings.Profiles[i];
                var tabR = new Rectangle(profStartX + i * (tabW + 6), 7, tabW, bh);
                bool isActive = p.Id == _master.Settings.ActiveProfileId;

                g.FillRoundedRect(isActive ? activeBg : normalBg, tabR, 4);
                g.DrawRoundedRect(isActive ? activePen : normalPen, tabR, 4);

                string tabText = $"#{i + 1} {p.Name}";
                g.DrawString(tabText, isActive ? boldF : DarkTheme.FontSmall, isActive ? whiteText : dimText, tabR, sfCenter);
            }
        }

        DrawTitleBtn(g, new Rectangle(cx - 32, 7, 30, bh), "✕", DarkTheme.FgRed);
        string maxSymbol = WindowState == FormWindowState.Maximized ? "❐" : "□";
        DrawTitleBtn(g, new Rectangle(cx - 66, 7, 30, bh), maxSymbol, DarkTheme.FgDim);
        DrawTitleBtn(g, new Rectangle(cx - 100, 7, 30, bh), "─", DarkTheme.FgDim);
        DrawTitleBtn(g, new Rectangle(cx - 134, 7, 30, bh), "⚙", DarkTheme.FgAccent);
    }

    private void DrawTitleBtn(Graphics g, Rectangle r, string text, Color fg)
    {
        using var brush = new SolidBrush(fg);
        using var font = new Font("Segoe UI", text is "✕" or "─" ? 11f : 9f, FontStyle.Regular);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, font, brush, r, sf);
    }

    private void DrawFavPanel(Graphics g)
    {
        using var bg = new SolidBrush(DarkTheme.BgFavPanel);
        g.FillRectangle(bg, FavRect);
        using var border = new Pen(DarkTheme.BorderColor);
        g.DrawLine(border, FavRect.Right, FavRect.Top, FavRect.Right, FavRect.Bottom);

        var y = DarkTheme.TitleBarHeight + 10;
        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var fg = new SolidBrush(DarkTheme.FgText);
        using var accent = new SolidBrush(DarkTheme.FgAccent);

        g.DrawString(Loc.Get("Favorites_Header"), DarkTheme.FontSmall, dim, 10, y);
        y += 20;

        foreach (var fav in _favorites.Favorites)
        {
            var rect = new Rectangle(8, y, FavRect.Width - 16, 26);
            using var favBg = new SolidBrush(DarkTheme.BgInput);
            g.FillRoundedRect(favBg, rect, 4);
            var display = fav.DisplayName.Length > 20 ? fav.DisplayName[..18] + ".." : fav.DisplayName;
            g.DrawString(display, DarkTheme.FontSmall, fg, 14, y + 5);
            y += 30;
        }

        if (_favorites.Favorites.Count == 0)
        {
            g.DrawString(Loc.Get("Favorites_Empty"), DarkTheme.FontSmall, dim, 10, y + 2);
            y += 50;
        }

        y += 6;
        using var sep = new Pen(DarkTheme.BorderLight);
        g.DrawLine(sep, 8, y, FavRect.Right - 8, y);
        y += 10;

        g.DrawString(Loc.Get("Devices_Header"), DarkTheme.FontSmall, dim, 10, y);
        y += 20;

        var allDevs = _devices.GetDevices();
        var selected = _master.Settings.OutputDevices;

        var defR = new Rectangle(8, y, FavRect.Width - 16, 26);
        using var defBg = new SolidBrush(DarkTheme.BgInput);
        g.FillRoundedRect(defBg, defR, 4);
        g.DrawString(selected.Count == 0 ? "✓ " + Loc.Get("Devices_Default") : "☐ " + Loc.Get("Devices_Default"), DarkTheme.FontSmall, selected.Count == 0 ? accent : dim, 14, y + 5);
        y += 30;

        foreach (var d in allDevs)
        {
            var isOn = selected.Contains(d);
            var devR = new Rectangle(8, y, FavRect.Width - 16, 26);
            using var devBg = new SolidBrush(isOn ? DarkTheme.BgSelected : DarkTheme.BgInput);
            g.FillRoundedRect(devBg, devR, 4);
            var label = d.Length > 18 ? d[..16] + ".." : d;
            g.DrawString($"{(isOn ? "✓" : "☐")} {label}", DarkTheme.FontSmall, isOn ? accent : fg, 14, y + 5);
            y += 30;
        }

        if (selected.Count == 0)
        {
            g.DrawString("♪ " + Loc.Get("Devices_Default"), DarkTheme.FontSmall, dim, 10, FavRect.Bottom - 18);
        }
        else if (selected.Count == 1)
        {
            var label = selected[0].Length > 18 ? selected[0][..16] + ".." : selected[0];
            g.DrawString($"♪ {label}", DarkTheme.FontSmall, dim, 10, FavRect.Bottom - 18);
        }
        else
        {
            int lineH = 16;
            var list = selected.Take(8).ToList();
            int startY = FavRect.Bottom - 4 - list.Count * lineH;
            for (int i = 0; i < list.Count; i++)
            {
                var label = list[i].Length > 18 ? list[i][..16] + ".." : list[i];
                g.DrawString($"♪ {label}", DarkTheme.FontSmall, dim, 10, startY + i * lineH);
            }
        }
    }

    private void DrawToolbar(Graphics g)
    {
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, ToolbarRect, DarkTheme.ButtonRadius);

        var x = ToolbarRect.X + 8;
        var btnRect = new Rectangle(x, ToolbarRect.Y + 4, 56, ToolbarRect.Height - 8);
        DrawTbBtn(g, btnRect, Loc.Get("Toolbar_Add"));
        btnRect.X += 60; DrawTbBtn(g, btnRect, Loc.Get("Toolbar_Del"));
        btnRect.X += 60; btnRect.Width = 44; DrawTbBtn(g, btnRect, Loc.Get("Toolbar_Up"));
        btnRect.X += 48; DrawTbBtn(g, btnRect, Loc.Get("Toolbar_Dn"));
        btnRect.X += 52; btnRect.Width = 64; DrawTbBtn(g, btnRect, Loc.Get("Toolbar_Clear"));
        btnRect.X += 68; btnRect.Width = 74; DrawTbBtn(g, btnRect, "📁 Project");
        btnRect.X += 78; btnRect.Width = 74; DrawTbBtn(g, btnRect, "⚙ " + Loc.Get("Settings_Title"));

        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var accent = new SolidBrush(DarkTheme.FgAccent);
        if (ToolbarRect.Right - 55 > btnRect.Right + 6)
        {
            g.DrawString($"({_playlist.Count})", DarkTheme.FontSmall, accent, ToolbarRect.Right - 50, ToolbarRect.Y + 9);
        }
    }

    private void DrawTbBtn(Graphics g, Rectangle r, string text)
    {
        using var bg = new SolidBrush(DarkTheme.BgInput);
        g.FillRoundedRect(bg, r, 4);
        using var pen = new Pen(DarkTheme.BorderColor);
        g.DrawRoundedRect(pen, r, 4);
        using var brush = new SolidBrush(DarkTheme.FgText);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, DarkTheme.FontSmall, brush, r, sf);
    }

    private void DrawPlaylist(Graphics g)
    {
        var rect = PlaylistRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, rect, DarkTheme.ButtonRadius);

        var cols = new[] { Loc.Get("Playlist_ColNum"), Loc.Get("Playlist_ColTrack"), Loc.Get("Playlist_ColVol"), Loc.Get("Playlist_ColLoop"), Loc.Get("Playlist_ColXfd"), Loc.Get("Playlist_ColFade"), Loc.Get("Playlist_ColFav") };
        var cw = new[] { 28, Math.Max(50, rect.Width - 306), 56, 46, 42, 50, 34 };
        var x = rect.X + DarkTheme.Padding;
        var hdrY = rect.Y + 4;

        using var headerBg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRectangle(headerBg, rect.X, hdrY - 4, rect.Width, 30);

        using var hdrBg = new SolidBrush(DarkTheme.BgHeader);
        using var hdrBrush = new SolidBrush(DarkTheme.FgDim);
        for (int i = 0; i < cols.Length; i++)
        {
            var r = new Rectangle(x, hdrY, cw[i], 22);
            g.FillRoundedRect(hdrBg, r, 3);
            g.DrawString(cols[i], DarkTheme.FontSmall, hdrBrush, r.X + 6, r.Y + 4);
            x += cw[i];
        }

        var rowClip = new Rectangle(rect.X, hdrY + 26, rect.Width, rect.Height - 26);
        g.SetClip(rowClip);
        var y = hdrY + 26 - _scrollOffset;
        var totW = rect.Width - DarkTheme.Padding * 2;
        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var bright = new SolidBrush(DarkTheme.FgBright);
        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var vidBrush = new SolidBrush(Color.FromArgb(80, 205, 255));
        using var selBg = new SolidBrush(DarkTheme.BgSelected);
        using var playBg = new SolidBrush(DarkTheme.BgPlaying);
        using var pen = new Pen(DarkTheme.BorderColor);

        for (int i = 0; i < _playlist.Tracks.Count; i++)
        {
            if (y + RowHeight < rect.Y || y > rect.Bottom) { y += RowHeight; continue; }
            var row = new Rectangle(rect.X + DarkTheme.Padding, y, totW, RowHeight);
            if (y >= rect.Bottom) break;

            var isPlay = i == _playingIndex;
            var isSel = i == _playlist.CurrentIndex;
            if (isPlay) g.FillRectangle(playBg, row);
            else if (isSel) g.FillRectangle(selBg, row);

            var cx = rect.X + DarkTheme.Padding;
            var t = _playlist.Tracks[i];

            g.DrawString((i + 1).ToString(), DarkTheme.FontSmall, dim, cx + 8, y + 12);
            cx += cw[0];

            var nm = t.DisplayName;
            if (string.IsNullOrEmpty(nm)) nm = Path.GetFileName(t.FilePath);
            var exists = File.Exists(t.FilePath);
            if (!exists)
            {
                using var red = new SolidBrush(Color.FromArgb(200, 60, 60));
                g.DrawString("✕", DarkTheme.FontSmall, red, cx + 4, y + 12);
            }
            using var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
            var nameX = cx + (exists ? 4 : 18);
            var availW = cw[1] - (exists ? 12 : 26);

            if (t.IsVideo)
            {
                var vidR = new Rectangle(nameX, y + 8, 32, 18);
                using var vBg = new SolidBrush(Color.FromArgb(25, 55, 95));
                using var vPen = new Pen(Color.FromArgb(50, 120, 200));
                using var vFg = new SolidBrush(Color.FromArgb(70, 190, 255));
                using var vFont = new Font("Segoe UI", 7.5f, FontStyle.Bold);
                using var sfC = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.FillRoundedRect(vBg, vidR, 3);
                g.DrawRoundedRect(vPen, vidR, 3);
                g.DrawString("VID", vFont, vFg, vidR, sfC);

                nameX += 36;
                availW -= 36;
            }

            var trackColor = isPlay ? accent : (t.IsVideo ? vidBrush : bright);
            g.DrawString(nm, DarkTheme.FontNormal, trackColor, new RectangleF(nameX, y + 6, Math.Max(20, availW), 24), sf);
            cx += cw[1];

            g.DrawString($"{(int)(t.Volume * 100)}%", DarkTheme.FontSmall, dim, cx + 4, y + 12);
            cx += cw[2];

            g.DrawString(t.Loop ? "✓" : "☐", DarkTheme.FontSmall, t.Loop ? accent : dim, cx + 10, y + 12);
            cx += cw[3];

            g.DrawString(t.Crossfade ? "✓" : "☐", DarkTheme.FontSmall, t.Crossfade ? accent : dim, cx + 8, y + 12);
            cx += cw[4];

            g.DrawString(t.Crossfade ? t.FadeDuration.ToString("0.0") : "—", DarkTheme.FontSmall, dim, cx + 4, y + 12);
            cx += cw[5];

            var fav = _favorites.IsFavorite(t.FilePath);
            g.DrawString(fav ? "★" : "☆", DarkTheme.FontSmall, fav ? new SolidBrush(DarkTheme.FgOrange) : dim, cx + 8, y + 12);

            y += RowHeight;
        }
        g.ResetClip();

        if (_playlist.Count == 0)
            g.DrawString(Loc.Get("Playlist_Empty"), DarkTheme.FontNormal, dim, rect.X + 20, rect.Y + rect.Height / 2 - 8);
    }

    private void DrawNowPlaying(Graphics g)
    {
        var rect = NowPlayingRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, rect, DarkTheme.ButtonRadius);

        if (_playingIndex >= 0 && _playingIndex < _playlist.Tracks.Count)
        {
            var t = _playlist.Tracks[_playingIndex];
            var nm = t.DisplayName;
            if (string.IsNullOrEmpty(nm)) nm = Path.GetFileName(t.FilePath);

            bool isVid = t.IsVideo && _stageDisplay.IsPriorityVideoPlaying;
            var icon = isVid ? "▶ 🎬" :
                       (_audio.State == PlayerState.Playing ? "▶" :
                        _audio.State == PlayerState.Paused ? "⏸" : "■");

            using var accent = new SolidBrush(isVid ? Color.FromArgb(80, 210, 255) : DarkTheme.FgAccent);
            g.DrawString($"{icon} {nm}", DarkTheme.FontBold, accent, rect.X + 12, rect.Y + 4);

            var pw = Math.Max(30, rect.Width - 170);
            var progR = new Rectangle(rect.X + 12, rect.Y + 28, pw, 8);
            using var progBg = new SolidBrush(DarkTheme.BgInput);
            g.FillRoundedRect(progBg, progR, 4);

            double curPos = isVid ? _stageDisplay.PriorityVideoPosition : _audio.CurrentPosition;
            double totDur = isVid ? _stageDisplay.PriorityVideoDuration : _audio.TotalDuration;

            if (!isVid && _audio.State == PlayerState.Fading && _audio.CurrentFadeDuration > 0)
            {
                using var progFill = new SolidBrush(Color.Gold);
                var fill = (int)(progR.Width * _audio.CurrentFadeProgress);
                if (fill > 0)
                    g.FillRoundedRect(progFill, new Rectangle(progR.X, progR.Y, fill, progR.Height), 4);
            }
            else if (totDur > 0)
            {
                var fill = (int)(progR.Width * Math.Clamp(curPos / totDur, 0, 1));
                if (fill > 0)
                {
                    using var progFill = new SolidBrush(isVid ? Color.FromArgb(40, 160, 220) : DarkTheme.FgAccentDim);
                    g.FillRoundedRect(progFill, new Rectangle(progR.X, progR.Y, fill, progR.Height), 4);
                }
            }

            using var dim = new SolidBrush(DarkTheme.FgDim);
            string time = $"{FormatTime(curPos)} / {FormatTime(totDur)}";
            g.DrawString(time, DarkTheme.FontMono, dim, progR.Right + 6, rect.Y + 24);

            string prevName = (_playingIndex > 0 && _playingIndex - 1 < _playlist.Count)
                ? _playlist.Tracks[_playingIndex - 1].DisplayName : "—";
            string nextName = (_playingIndex + 1 < _playlist.Count)
                ? _playlist.Tracks[_playingIndex + 1].DisplayName
                : (_project.Current.AutoPlay && _playlist.Count > 1 ? _playlist.Tracks[0].DisplayName : "—");

            var prevText = string.Format(Loc.Get("NowPlaying_Prev"), prevName);
            var nextText = string.Format(Loc.Get("NowPlaying_Next"), nextName);
            var halfW = (rect.Width - 24) / 2;
            using var sfL = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
            using var sfR = new StringFormat { Alignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter };
            g.DrawString($"⏮ {prevText}", DarkTheme.FontSmall, dim, new RectangleF(rect.X + 12, rect.Y + 44, halfW - 10, 16), sfL);
            g.DrawString($"⏭ {nextText}", DarkTheme.FontSmall, dim, new RectangleF(rect.X + 12 + halfW, rect.Y + 44, halfW - 10, 16), sfR);
        }
        else
        {
            using var dim = new SolidBrush(DarkTheme.FgDim);
            g.DrawString(Loc.Get("NowPlaying_Ready"), DarkTheme.FontNormal, dim, rect.X + 12, rect.Y + 12);
            string nextName = _playlist.Count > 0 ? _playlist.Tracks[0].DisplayName : "—";
            g.DrawString($"⏭ {string.Format(Loc.Get("NowPlaying_Next"), nextName)}", DarkTheme.FontSmall, dim, rect.X + 12, rect.Y + 40);
        }
    }

    private void DrawTransport(Graphics g)
    {
        var rect = TransportRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, rect, DarkTheme.ButtonRadius);

        int bx = rect.X + 10;
        int bh = rect.Height - 12;
        DrawTpBtn(g, new Rectangle(bx, rect.Y + 6, 32, bh), "⏮"); bx += 36;

        bool isPlaying = (_playingIndex >= 0 && _playingIndex < _playlist.Count && _playlist.Tracks[_playingIndex].IsVideo)
            ? _stageDisplay.IsPriorityVideoPlaying
            : (_audio.State == PlayerState.Playing);

        DrawTpBtn(g, new Rectangle(bx, rect.Y + 6, 32, bh), isPlaying ? "⏸" : "▶"); bx += 36;
        DrawTpBtn(g, new Rectangle(bx, rect.Y + 6, 32, bh), "⏹"); bx += 36;
        DrawTpBtn(g, new Rectangle(bx, rect.Y + 6, 32, bh), "⏭"); bx += 40;

        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var accent = new SolidBrush(DarkTheme.FgAccent);

        // Right side: Auto Checkbox + Master Volume Slider
        int rx = rect.Right - 10;
        var autoR = new Rectangle(rx - 54, rect.Y + 11, 54, 22);
        var autoT = _project.Current.AutoPlay ? "✓ Auto" : "☐ Auto";
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(autoT, DarkTheme.FontSmall, _project.Current.AutoPlay ? accent : dim, autoR, sfCenter);

        int mvolW = Math.Min(110, Math.Max(60, (rect.Width - 360)));
        int mvolX = autoR.Left - mvolW - 8;
        var mvolR = new Rectangle(mvolX, rect.Y + 13, mvolW, 18);
        using var vBg = new SolidBrush(DarkTheme.BgInput);
        g.FillRoundedRect(vBg, mvolR, 4);
        using var vFill = new SolidBrush(DarkTheme.FgAccent);
        g.FillRectangle(vFill, mvolR.X, mvolR.Y, (int)(mvolR.Width * _audio.MasterVolume), mvolR.Height);
        using var vPen = new Pen(DarkTheme.BorderColor);
        g.DrawRoundedRect(vPen, mvolR, 4);

        g.DrawString("Vol", DarkTheme.FontSmall, dim, mvolX - 26, rect.Y + 13);

        // Middle: status text safely constrained between transport buttons and volume
        var status = (_playingIndex >= 0 && _playingIndex < _playlist.Count && _playlist.Tracks[_playingIndex].IsVideo)
            ? $"Video ({_playingIndex + 1}/{_playlist.Count})"
            : _audio.State switch
            {
                PlayerState.Playing => $"{Loc.Get("Transport_Playing")} ({_playingIndex + 1}/{_playlist.Count})",
                PlayerState.Paused => Loc.Get("Transport_Paused"),
                PlayerState.Fading => Loc.Get("NowPlaying_Crossfade") + "...",
                _ => "Stopped"
            };

        int statusLeft = bx + 6;
        int statusRight = mvolX - 32;
        int statusW = Math.Max(20, statusRight - statusLeft);
        if (statusW > 30)
        {
            using var sfStatus = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            g.DrawString(status, DarkTheme.FontSmall, dim, new RectangleF(statusLeft, rect.Y + 12, statusW, 20), sfStatus);
        }
    }

    private void DrawTpBtn(Graphics g, Rectangle r, string text)
    {
        using var bg = new SolidBrush(DarkTheme.BgInput);
        g.FillRoundedRect(bg, r, 4);
        using var pen = new Pen(DarkTheme.BorderColor);
        g.DrawRoundedRect(pen, r, 4);
        using var brush = new SolidBrush(DarkTheme.FgText);
        using var font = new Font("Segoe UI", 10f);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, font, brush, r, sf);
    }

    private void DrawBgMusic(Graphics g)
    {
        var rect = BgRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, rect, DarkTheme.ButtonRadius);

        var br = rect.Right - 8;
        var btnY = rect.Y + 5;

        // Right side controls on top row:
        DrawTpBtn(g, new Rectangle(br - 42, btnY, 40, 22), "Edit");
        DrawTpBtn(g, new Rectangle(br - 74, btnY, 28, 22), _bgAudio.IsPlaying ? "⏸" : "▶");
        DrawTpBtn(g, new Rectangle(br - 100, btnY, 22, 22), "⏭");
        DrawTpBtn(g, new Rectangle(br - 124, btnY, 22, 22), "⏮");
        DrawTpBtn(g, new Rectangle(br - 148, btnY, 20, 22), "+");
        g.DrawString($"{(int)(_bgAudio.Volume * 100)}%", DarkTheme.FontSmall,
            new SolidBrush(DarkTheme.FgText), br - 182, btnY + 3);
        DrawTpBtn(g, new Rectangle(br - 206, btnY, 20, 22), "−");

        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var dim = new SolidBrush(DarkTheme.FgDim);
        g.DrawString(Loc.Get("BgMusic_Header"), DarkTheme.FontBold, accent, rect.X + 10, btnY + 2);

        var behMap = new Dictionary<string, string>
        {
            ["mix"] = Loc.Get("BgBehavior_Mix"), ["musicPausesSounds"] = Loc.Get("BgBehavior_MusicPausesSounds"),
            ["musicStopsSounds"] = Loc.Get("BgBehavior_MusicStopsSounds"), ["soundsPauseMusic"] = Loc.Get("BgBehavior_SoundsPauseMusic"),
            ["soundsStopMusic"] = Loc.Get("BgBehavior_SoundsStopMusic")
        };
        var behText = behMap.GetValueOrDefault(_master.Settings.BackgroundMusic.Behavior, Loc.Get("BgBehavior_Mix"));
        int behLeft = rect.X + 115;
        int behW = Math.Max(20, br - 212 - behLeft);
        if (behW > 30)
        {
            using var sfBeh = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            g.DrawString(behText, DarkTheme.FontSmall, dim, new RectangleF(behLeft, btnY + 3, behW, 18), sfBeh);
        }

        var pw = Math.Max(30, rect.Width - 170);
        var progR = new Rectangle(rect.X + 12, rect.Y + 33, pw, 8);
        using var progBg = new SolidBrush(DarkTheme.BgInput);
        g.FillRoundedRect(progBg, progR, 4);

        if (_bgAudio.TotalDuration > 0)
        {
            var fill = (int)(progR.Width * Math.Clamp(_bgAudio.CurrentPosition / _bgAudio.TotalDuration, 0, 1));
            if (fill > 0)
            {
                using var progFill = new SolidBrush(DarkTheme.FgAccentDim);
                g.FillRoundedRect(progFill, new Rectangle(progR.X, progR.Y, fill, progR.Height), 4);
            }
        }

        var bgTime = $"{FormatTime(_bgAudio.CurrentPosition)} / {FormatTime(_bgAudio.TotalDuration)}";
        g.DrawString(bgTime, DarkTheme.FontMono, dim, progR.Right + 6, rect.Y + 29);

        using var bright = new SolidBrush(DarkTheme.FgBright);
        var currentNm = !string.IsNullOrEmpty(_bgAudio.CurrentTrack) ? _bgAudio.CurrentTrack : Loc.Get("NowPlaying_Stopped");
        var thirdW = (rect.Width - 24) / 3;
        using var sfL = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
        using var sfC = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
        using var sfR = new StringFormat { Alignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter };

        g.DrawString($"♪ {currentNm}", DarkTheme.FontSmall, _bgAudio.IsPlaying ? accent : bright, new RectangleF(rect.X + 12, rect.Y + 52, thirdW, 18), sfL);
        g.DrawString($"⏮ {string.Format(Loc.Get("BgMusic_Prev"), _bgAudio.PreviousTrackName)}", DarkTheme.FontSmall, dim, new RectangleF(rect.X + 12 + thirdW, rect.Y + 52, thirdW, 18), sfC);
        g.DrawString($"⏭ {string.Format(Loc.Get("BgMusic_Next"), _bgAudio.NextTrackName)}", DarkTheme.FontSmall, dim, new RectangleF(rect.X + 12 + thirdW * 2, rect.Y + 52, thirdW - 6, 18), sfR);
    }

    private void DrawSplitter(Graphics g)
    {
        var sr = SplitterRect;
        using var bg = new SolidBrush(_dragSplitter ? DarkTheme.BgSelected : DarkTheme.BgMain);
        g.FillRectangle(bg, sr);

        int midX = sr.X + sr.Width / 2;
        using var linePen = new Pen(_dragSplitter ? DarkTheme.FgAccent : DarkTheme.BorderColor);
        g.DrawLine(linePen, midX, sr.Y + 10, midX, sr.Bottom - 10);

        int cy = sr.Y + sr.Height / 2;
        using var dotBrush = new SolidBrush(_dragSplitter ? DarkTheme.FgAccent : DarkTheme.FgDim);
        g.FillRectangle(dotBrush, midX - 1, cy - 8, 3, 3);
        g.FillRectangle(dotBrush, midX - 1, cy - 2, 3, 3);
        g.FillRectangle(dotBrush, midX - 1, cy + 4, 3, 3);
    }

    private void DrawRightPanel(Graphics g)
    {
        var r = RightRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, r, DarkTheme.ButtonRadius);

        // --- TOP ROW: Screen 2 Toggle + Blackout + Slide Preview Toggle ---
        var topY = r.Y + 8;
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var sfLeft = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

        int btnW = Math.Max(65, (r.Width - 28) / 3);

        // 1. Screen 2 Toggle
        var isScreenOn = _master.Settings.Stage.ScreenEnabled;
        var btnScreenRect = new Rectangle(r.X + 8, topY, btnW, 28);
        using var screenBg = new SolidBrush(isScreenOn ? Color.FromArgb(35, 140, 75) : Color.FromArgb(48, 50, 58));
        g.FillRoundedRect(screenBg, btnScreenRect, 4);
        using var screenPen = new Pen(isScreenOn ? Color.FromArgb(60, 200, 110) : DarkTheme.BorderColor);
        g.DrawRoundedRect(screenPen, btnScreenRect, 4);
        using var screenTextBrush = new SolidBrush(isScreenOn ? Color.White : DarkTheme.FgDim);
        using var boldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        g.DrawString(isScreenOn ? Loc.Get("Stage_ScreenOn") : Loc.Get("Stage_ScreenOff"), boldFont, screenTextBrush, btnScreenRect, sfCenter);

        // 2. Blackout Button
        var isBlack = _stageDisplay.IsBlackout;
        var btnBlackRect = new Rectangle(btnScreenRect.Right + 6, topY, btnW, 28);
        using var blackBg = new SolidBrush(isBlack ? Color.FromArgb(170, 45, 45) : Color.FromArgb(48, 50, 58));
        g.FillRoundedRect(blackBg, btnBlackRect, 4);
        using var blackPen = new Pen(isBlack ? Color.FromArgb(240, 80, 80) : DarkTheme.BorderColor);
        g.DrawRoundedRect(blackPen, btnBlackRect, 4);
        using var blackTextBrush = new SolidBrush(isBlack ? Color.White : DarkTheme.FgText);
        g.DrawString(isBlack ? Loc.Get("Stage_BlackoutOnAir") : Loc.Get("Stage_Blackout"), DarkTheme.FontSmall, blackTextBrush, btnBlackRect, sfCenter);

        // 3. Slide Preview Toggle Button
        var btnPreviewRect = new Rectangle(btnBlackRect.Right + 6, topY, r.Right - 8 - btnBlackRect.Right - 6, 28);
        using var prevBg = new SolidBrush(_slidePreviewExpanded ? Color.FromArgb(35, 95, 155) : DarkTheme.BgInput);
        g.FillRoundedRect(prevBg, btnPreviewRect, 4);
        using var prevPen = new Pen(_slidePreviewExpanded ? Color.FromArgb(70, 160, 245) : DarkTheme.BorderColor);
        g.DrawRoundedRect(prevPen, btnPreviewRect, 4);
        using var prevTextBrush = new SolidBrush(_slidePreviewExpanded ? Color.White : DarkTheme.FgAccent);
        g.DrawString(_slidePreviewExpanded ? Loc.Get("Stage_SlidePreviewHide") : Loc.Get("Stage_SlidePreview"), DarkTheme.FontSmall, prevTextBrush, btnPreviewRect, sfCenter);

        // --- ROW 2: [★ Заставка] [+ Медиа] [✕ Очист] [⏮] [⏹] [⏭] ---
        var actY = topY + 34;
        var hasDefault = !string.IsNullOrEmpty(_master.Settings.Stage.DefaultSlidePath) && File.Exists(_master.Settings.Stage.DefaultSlidePath);
        var defText = hasDefault ? $"★ {Path.GetFileNameWithoutExtension(_master.Settings.Stage.DefaultSlidePath)}" : "☆ Заставка";
        int defW = Math.Min(75, Math.Max(46, r.Width - 275));
        var btnDefRect = new Rectangle(r.X + 8, actY, defW, 26);
        using var defBg = new SolidBrush(hasDefault ? Color.FromArgb(32, 48, 64) : DarkTheme.BgInput);
        g.FillRoundedRect(defBg, btnDefRect, 4);
        using var defPen = new Pen(hasDefault ? Color.FromArgb(70, 150, 240) : DarkTheme.BorderColor);
        g.DrawRoundedRect(defPen, btnDefRect, 4);
        using var defTextBrush = new SolidBrush(hasDefault ? Color.FromArgb(110, 190, 255) : DarkTheme.FgDim);
        using var sfDef = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        g.DrawString(defText, DarkTheme.FontSmall, defTextBrush, btnDefRect, sfDef);

        var btnAddR = new Rectangle(btnDefRect.Right + 5, actY, 68, 26);
        DrawTbBtn(g, btnAddR, "+ " + Loc.Get("Stage_AddMedia"));

        var btnClrR = new Rectangle(btnAddR.Right + 5, actY, 50, 26);
        DrawTbBtn(g, btnClrR, Loc.Get("Stage_ClearMedia"));

        // Stage Transport: Back [⏮], Stop [⏹], Next [⏭]
        var btnPrevMedia = new Rectangle(btnClrR.Right + 7, actY, 28, 26);
        DrawTbBtn(g, btnPrevMedia, "⏮");

        var btnStopMedia = new Rectangle(btnPrevMedia.Right + 4, actY, 30, 26);
        using var stopBg = new SolidBrush(Color.FromArgb(60, 25, 25));
        g.FillRoundedRect(stopBg, btnStopMedia, 4);
        using var stopPen = new Pen(Color.FromArgb(200, 60, 60));
        g.DrawRoundedRect(stopPen, btnStopMedia, 4);
        using var stopFg = new SolidBrush(Color.FromArgb(255, 95, 95));
        g.DrawString("⏹", DarkTheme.FontSmall, stopFg, btnStopMedia, sfCenter);

        var btnNextMedia = new Rectangle(btnStopMedia.Right + 4, actY, 28, 26);
        DrawTbBtn(g, btnNextMedia, "⏭");

        int activeIdx = _master.Settings.Stage.ActiveMediaIndex;
        var items = _master.Settings.Stage.MediaItems;
        bool isActivePpt = activeIdx >= 0 && activeIdx < items.Count &&
                           (items[activeIdx].Type is StageMediaType.Presentation or StageMediaType.Pdf) &&
                           _presentation.SlideCount > 0;

        int infoX = btnNextMedia.Right + 6;
        int infoW = Math.Max(10, r.Right - infoX - 4);
        if (infoW > 25)
        {
            if (isActivePpt)
            {
                using var accentBrush = new SolidBrush(DarkTheme.FgAccent);
                g.DrawString($"{_presentation.CurrentSlideIndex + 1}/{_presentation.SlideCount}", DarkTheme.FontSmall, accentBrush, new RectangleF(infoX, actY + 4, infoW, 20), sfLeft);
            }
            else
            {
                using var dimBrush = new SolidBrush(DarkTheme.FgDim);
                g.DrawString($"({items.Count})", DarkTheme.FontSmall, dimBrush, new RectangleF(infoX, actY + 4, infoW, 20), sfLeft);
            }
        }

        // --- UNIFIED MEDIA QUEUE CONTENT AREA ---
        var contentRect = new Rectangle(r.X + 8, actY + 32, r.Width - 16, Math.Max(40, r.Height - (actY + 32 - r.Y) - 10));
        var oldClip = g.Clip;
        g.SetClip(contentRect);

        DrawUnifiedMediaList(g, contentRect);

        g.Clip = oldClip;

        // --- BOTTOM STATUS BAR (On Air display) ---
        var statY = r.Bottom - 28;
        var statR = new Rectangle(r.X + 8, statY, r.Width - 16, 22);
        using var statBg = new SolidBrush(DarkTheme.BgInput);
        g.FillRoundedRect(statBg, statR, 3);
        DrawStageOnAirStatus(g, statR);
    }

    private void DrawUnifiedMediaList(Graphics g, Rectangle rect)
    {
        var items = _master.Settings.Stage.MediaItems;
        if (items.Count == 0)
        {
            using var dim = new SolidBrush(DarkTheme.FgDim);
            g.DrawString(Loc.Get("Stage_DropMedia"), DarkTheme.FontNormal, dim, rect.X + 10, rect.Y + 20);
            return;
        }

        int activeIdx = _master.Settings.Stage.ActiveMediaIndex;
        int y = rect.Y + 4 - _rightScrollOffset;
        int rowH = 40;

        using var dimBrush = new SolidBrush(DarkTheme.FgDim);
        using var brightBrush = new SolidBrush(DarkTheme.FgBright);
        using var greenBrush = new SolidBrush(Color.FromArgb(60, 215, 110));
        using var airBgBrush = new SolidBrush(Color.FromArgb(20, 80, 45));
        using var goldBrush = new SolidBrush(Color.Gold);
        using var badgeFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var sfEllipsis = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center };

        for (int i = 0; i < items.Count; i++)
        {
            if (y + rowH < rect.Y || y > rect.Bottom) { y += rowH + 4; continue; }
            var item = items[i];
            var itemR = new Rectangle(rect.X, y, rect.Width, rowH);

            bool isOnAir = (i == activeIdx) &&
                           !_stageDisplay.IsBlackout &&
                           !_stageDisplay.IsPriorityVideoPlaying &&
                           _master.Settings.Stage.ScreenEnabled;

            using var rowBg = new SolidBrush(isOnAir ? Color.FromArgb(28, 48, 38) : (i == activeIdx ? DarkTheme.BgSelected : DarkTheme.BgInput));
            g.FillRoundedRect(rowBg, itemR, 4);
            using var borderPen = new Pen(isOnAir ? Color.FromArgb(60, 200, 110) : (i == activeIdx ? DarkTheme.FgAccent : DarkTheme.BorderColor), isOnAir || i == activeIdx ? 1.5f : 1f);
            g.DrawRoundedRect(borderPen, itemR, 4);

            int cx = itemR.X + 6;

            // 1. Type Badge: [VID], [IMG], [PDF], [PPT]
            var badgeR = new Rectangle(cx, y + 9, 38, 22);
            Color badgeBgColor, badgeTextColor;
            switch (item.Type)
            {
                case StageMediaType.Video:
                    badgeBgColor = Color.FromArgb(25, 55, 95);
                    badgeTextColor = Color.FromArgb(70, 190, 255);
                    break;
                case StageMediaType.Image:
                    badgeBgColor = Color.FromArgb(25, 75, 45);
                    badgeTextColor = Color.FromArgb(70, 225, 130);
                    break;
                case StageMediaType.Pdf:
                    badgeBgColor = Color.FromArgb(85, 25, 35);
                    badgeTextColor = Color.FromArgb(255, 90, 105);
                    break;
                case StageMediaType.Presentation:
                    badgeBgColor = Color.FromArgb(85, 55, 20);
                    badgeTextColor = Color.FromArgb(255, 160, 50);
                    break;
                default:
                    badgeBgColor = DarkTheme.BgHeader;
                    badgeTextColor = DarkTheme.FgDim;
                    break;
            }
            using (var bBg = new SolidBrush(badgeBgColor)) g.FillRoundedRect(bBg, badgeR, 3);
            using (var bText = new SolidBrush(badgeTextColor)) g.DrawString(item.TypeBadge, badgeFont, bText, badgeR, sfCenter);
            cx += 44;

            // 2. Thumbnail or Icon
            var thumbR = new Rectangle(cx, y + 7, 36, 26);
            if (item.Type is StageMediaType.Presentation or StageMediaType.Pdf && i == activeIdx && _presentation.SlideCount > 0)
            {
                var thumb = _presentation.GetThumbnail(_presentation.CurrentSlideIndex, 36, 26);
                if (thumb != null) g.DrawImage(thumb, thumbR);
                else g.DrawString("📑", DarkTheme.FontNormal, brightBrush, cx + 6, y + 9);
            }
            else if (item.Type == StageMediaType.Image)
            {
                g.DrawString("🖼", DarkTheme.FontNormal, brightBrush, cx + 6, y + 9);
            }
            else if (item.Type == StageMediaType.Video)
            {
                g.DrawString("🎬", DarkTheme.FontNormal, brightBrush, cx + 6, y + 9);
            }
            else
            {
                g.DrawString("📄", DarkTheme.FontNormal, brightBrush, cx + 6, y + 9);
            }
            cx += 40;

            int rightSpace = 24;
            if (isOnAir) rightSpace += 46;
            if (item.Type == StageMediaType.Video) rightSpace += 64;
            else if (item.Type == StageMediaType.Image) rightSpace += 28;

            int titleW = Math.Max(40, itemR.Right - cx - rightSpace);
            var titleR = new RectangleF(cx, y + 8, titleW, 24);

            string title = item.DisplayName;
            if (string.IsNullOrEmpty(title)) title = Path.GetFileName(item.FilePath);
            if (item.Type is StageMediaType.Presentation or StageMediaType.Pdf && i == activeIdx && _presentation.SlideCount > 0)
            {
                title += $" ({_presentation.CurrentSlideIndex + 1}/{_presentation.SlideCount})";
            }
            g.DrawString(title, DarkTheme.FontNormal, isOnAir ? greenBrush : brightBrush, titleR, sfEllipsis);

            // Controls on the right side of the row:
            int rx = itemR.Right - 22;
            var delR = new Rectangle(rx, y + 9, 18, 20);
            g.DrawString("✕", DarkTheme.FontSmall, dimBrush, delR.X + 2, delR.Y + 1);

            if (isOnAir)
            {
                rx -= 44;
                var airR = new Rectangle(rx, y + 10, 40, 20);
                g.FillRoundedRect(airBgBrush, airR, 3);
                g.DrawString("AIR", DarkTheme.FontSmall, greenBrush, airR.X + 8, airR.Y + 2);
            }

            if (item.Type == StageMediaType.Video)
            {
                rx -= 62;
                var loopR = new Rectangle(rx, y + 10, 58, 20);
                using var loopBg = new SolidBrush(item.Loop ? Color.FromArgb(20, 60, 100) : DarkTheme.BgHeader);
                g.FillRoundedRect(loopBg, loopR, 3);
                using var loopPen = new Pen(item.Loop ? Color.FromArgb(50, 140, 220) : DarkTheme.BorderColor);
                g.DrawRoundedRect(loopPen, loopR, 3);
                using var loopBrush = new SolidBrush(item.Loop ? Color.FromArgb(70, 190, 255) : DarkTheme.FgDim);
                g.DrawString(item.Loop ? Loc.Get("Stage_LoopOn") : Loc.Get("Stage_LoopOff"), DarkTheme.FontSmall, loopBrush, loopR, sfCenter);
            }
            else if (item.Type == StageMediaType.Image)
            {
                rx -= 26;
                var starR = new Rectangle(rx, y + 10, 22, 20);
                bool isDef = item.FilePath.Equals(_master.Settings.Stage.DefaultSlidePath, StringComparison.OrdinalIgnoreCase);
                g.DrawString(isDef ? "★" : "☆", DarkTheme.FontNormal, isDef ? goldBrush : dimBrush, starR.X + 3, starR.Y);
            }

            y += rowH + 4;
        }
    }

    private void DrawSlidePreviewPanel(Graphics g)
    {
        var r = SlidePreviewRect;
        if (r.IsEmpty) return;

        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, r, DarkTheme.ButtonRadius);

        // Header
        var hdrY = r.Y + 8;
        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var bright = new SolidBrush(DarkTheme.FgBright);
        using var boldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        g.DrawString(Loc.Get("Stage_SlidePreviewTitle"), boldFont, accent, r.X + 10, hdrY + 4);

        // Slide navigation & close
        int rx = r.Right - 26;
        var btnClose = new Rectangle(rx, hdrY + 2, 20, 24);
        g.DrawString("✕", DarkTheme.FontNormal, dim, btnClose.X + 3, btnClose.Y + 2);

        if (_presentation.SlideCount > 0)
        {
            rx -= 34;
            var btnNext = new Rectangle(rx, hdrY + 2, 28, 24);
            DrawTbBtn(g, btnNext, "⏭");

            rx -= 74;
            var counterR = new Rectangle(rx, hdrY + 2, 70, 24);
            g.DrawString($"{_presentation.CurrentSlideIndex + 1}/{_presentation.SlideCount}", DarkTheme.FontSmall, accent, counterR, sfCenter);

            rx -= 32;
            var btnPrev = new Rectangle(rx, hdrY + 2, 28, 24);
            DrawTbBtn(g, btnPrev, "⏮");
        }

        // Content Area
        var contentR = new Rectangle(r.X + 8, hdrY + 34, r.Width - 16, Math.Max(40, r.Height - (hdrY + 34 - r.Y) - 10));
        var oldClip = g.Clip;
        g.SetClip(contentR);

        if (_presentation.SlideCount == 0)
        {
            g.DrawString("Загрузите или выберите PPTX / PDF для предпросмотра", DarkTheme.FontNormal, dim, contentR.X + 12, contentR.Y + 30);
            var btnOpenR = new Rectangle(contentR.X + 12, contentR.Y + 65, 170, 32);
            DrawTbBtn(g, btnOpenR, "📁 " + Loc.Get("Stage_AddMedia"));
        }
        else
        {
            int cols = 2;
            int gap = 8;
            int cardW = Math.Max(120, (contentR.Width - gap * (cols - 1)) / cols);
            int cardH = (int)(cardW * 9.0 / 16.0) + 24;
            int y = contentR.Y + 4 - _slidePreviewScroll;

            using var greenBrush = new SolidBrush(Color.FromArgb(60, 215, 110));
            using var cardBg = new SolidBrush(DarkTheme.BgInput);

            for (int i = 0; i < _presentation.SlideCount; i++)
            {
                int col = i % cols;
                int row = i / cols;
                int cx = contentR.X + col * (cardW + gap);
                int cy = y + row * (cardH + gap);
                var cardR = new Rectangle(cx, cy, cardW, cardH);

                if (cy + cardH >= contentR.Y && cy <= contentR.Bottom)
                {
                    bool isCurrent = (i == _presentation.CurrentSlideIndex);
                    bool isOnAir = isCurrent && !_stageDisplay.IsBlackout && !_stageDisplay.IsPriorityVideoPlaying && _master.Settings.Stage.ScreenEnabled;

                    g.FillRoundedRect(cardBg, cardR, 4);

                    int thumbH = cardH - 22;
                    var thumb = _presentation.GetThumbnail(i, cardW - 4, thumbH);
                    if (thumb != null)
                    {
                        g.DrawImage(thumb, cx + 2, cy + 2, cardW - 4, thumbH);
                    }
                    else
                    {
                        using var phBg = new SolidBrush(Color.Black);
                        g.FillRectangle(phBg, cx + 2, cy + 2, cardW - 4, thumbH);
                        g.DrawString($"#{i + 1}", DarkTheme.FontNormal, dim, cx + cardW / 2 - 10, cy + thumbH / 2 - 6);
                    }

                    var botR = new Rectangle(cx, cy + cardH - 20, cardW, 20);
                    using var botBg = new SolidBrush(isOnAir ? Color.FromArgb(25, 75, 45) : (isCurrent ? DarkTheme.BgSelected : DarkTheme.BgHeader));
                    g.FillRectangle(botBg, botR);

                    string slideTitle = $"Слайд {i + 1}" + (isOnAir ? " [В ЭФИРЕ]" : "");
                    g.DrawString(slideTitle, DarkTheme.FontSmall, isOnAir ? greenBrush : (isCurrent ? accent : dim), cx + 4, cy + cardH - 17);

                    using var borderPen = new Pen(isOnAir ? Color.FromArgb(60, 215, 110) : (isCurrent ? DarkTheme.FgAccent : DarkTheme.BorderColor), isOnAir || isCurrent ? 2 : 1);
                    g.DrawRoundedRect(borderPen, cardR, 4);
                }
            }
        }

        g.Clip = oldClip;
    }

    private void DrawStageOnAirStatus(Graphics g, Rectangle r)
    {
        if (_stageDisplay.IsPriorityVideoPlaying)
        {
            using var red = new SolidBrush(Color.FromArgb(240, 70, 70));
            var trackName = _playingIndex >= 0 && _playingIndex < _playlist.Count ? _playlist.Tracks[_playingIndex].DisplayName : "Видео";
            g.DrawString(string.Format(Loc.Get("Stage_PriorityOnAir"), trackName), DarkTheme.FontSmall, red, r.X + 6, r.Y + 3);
        }
        else if (_stageDisplay.IsBlackout)
        {
            using var yellow = new SolidBrush(Color.FromArgb(240, 180, 50));
            g.DrawString(Loc.Get("Stage_BlackoutOnAir"), DarkTheme.FontSmall, yellow, r.X + 6, r.Y + 3);
        }
        else if (!_master.Settings.Stage.ScreenEnabled)
        {
            using var dim = new SolidBrush(DarkTheme.FgDim);
            g.DrawString(Loc.Get("Stage_ScreenOffStatus"), DarkTheme.FontSmall, dim, r.X + 6, r.Y + 3);
        }
        else
        {
            using var grn = new SolidBrush(Color.FromArgb(70, 215, 120));
            var items = _master.Settings.Stage.MediaItems;
            int idx = _master.Settings.Stage.ActiveMediaIndex;

            if (idx >= 0 && idx < items.Count)
            {
                var item = items[idx];
                var nm = item.DisplayName;
                if (string.IsNullOrEmpty(nm)) nm = Path.GetFileName(item.FilePath);

                if (item.Type is StageMediaType.Presentation or StageMediaType.Pdf)
                {
                    var cur = _presentation.SlideCount > 0 ? $"Слайд {_presentation.CurrentSlideIndex + 1} / {_presentation.SlideCount}" : nm;
                    g.DrawString($"📑 {Loc.Get("Stage_OnAir")}: [{item.TypeBadge}] {cur}", DarkTheme.FontSmall, grn, r.X + 6, r.Y + 3);
                }
                else if (item.Type == StageMediaType.Video)
                {
                    var loopText = item.Loop ? "loop" : "once";
                    g.DrawString($"🎬 {Loc.Get("Stage_OnAir")}: [{item.TypeBadge}] {nm} ({loopText})", DarkTheme.FontSmall, grn, r.X + 6, r.Y + 3);
                }
                else
                {
                    g.DrawString($"🖼 {Loc.Get("Stage_OnAir")}: [{item.TypeBadge}] {nm}", DarkTheme.FontSmall, grn, r.X + 6, r.Y + 3);
                }
            }
            else
            {
                var hasDef = !string.IsNullOrEmpty(_master.Settings.Stage.DefaultSlidePath) && File.Exists(_master.Settings.Stage.DefaultSlidePath);
                if (hasDef)
                {
                    using var blue = new SolidBrush(Color.FromArgb(100, 180, 255));
                    g.DrawString($"★ {Loc.Get("Stage_OnAir")}: Фон по умолчанию ({Path.GetFileName(_master.Settings.Stage.DefaultSlidePath)})", DarkTheme.FontSmall, blue, r.X + 6, r.Y + 3);
                }
                else
                {
                    using var dim = new SolidBrush(DarkTheme.FgDim);
                    g.DrawString("⚪ Эфир: Черный экран (готов)", DarkTheme.FontSmall, dim, r.X + 6, r.Y + 3);
                }
            }
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (TitleRect.Contains(e.Location))
        {
            if (HandleTitleBarButton(e.Location)) return;
            _dragTitle = true;
            _dragStart = e.Location;
            return;
        }

        if (SplitterRect.Contains(e.Location))
        {
            _dragSplitter = true;
            return;
        }

        if (TransportRect.Contains(e.Location))
        {
            var mvolX = TransportRect.Right - 226;
            var mvolR = new Rectangle(mvolX, TransportRect.Y + 10, 120, 18);
            if (mvolR.Contains(e.Location))
            {
                _dragVolume = true;
                _audio.MasterVolume = Math.Clamp((double)(e.X - mvolR.X) / mvolR.Width, 0, 1);
                if (_stageDisplay.IsPriorityVideoPlaying && _playingIndex >= 0 && _playingIndex < _playlist.Count)
                {
                    _stageDisplay.SetPriorityVideoVolume(_playlist.Tracks[_playingIndex].Volume * _audio.MasterVolume);
                }
                Invalidate();
            }
        }

        if (NowPlayingRect.Contains(e.Location) && _playingIndex >= 0)
        {
            var t = _playlist.Tracks[_playingIndex];
            bool isVid = t.IsVideo && _stageDisplay.IsPriorityVideoPlaying;
            double totDur = isVid ? _stageDisplay.PriorityVideoDuration : _audio.TotalDuration;
            if (totDur > 0)
            {
                var pw = Math.Max(30, NowPlayingRect.Width - 170);
                var hitR = new Rectangle(NowPlayingRect.X + 12, NowPlayingRect.Y + 22, pw, 16);
                if (hitR.Contains(e.Location))
                {
                    _dragMainProgress = true;
                    var ratio = Math.Clamp((double)(e.X - hitR.X) / hitR.Width, 0, 1);
                    if (isVid) _stageDisplay.SeekPriorityVideo(ratio * totDur);
                    else _audio.Seek(ratio * totDur);
                    Invalidate();
                }
            }
        }

        if (BgRect.Contains(e.Location) && _bgAudio.TotalDuration > 0)
        {
            var pw = Math.Max(30, BgRect.Width - 170);
            var hitR = new Rectangle(BgRect.X + 12, BgRect.Y + 28, pw, 16);
            if (hitR.Contains(e.Location))
            {
                _dragBgProgress = true;
                var ratio = Math.Clamp((double)(e.X - hitR.X) / hitR.Width, 0, 1);
                _bgAudio.Seek(ratio * _bgAudio.TotalDuration);
                Invalidate();
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_dragTitle)
        {
            Location = new Point(Location.X + e.X - _dragStart.X, Location.Y + e.Y - _dragStart.Y);
            return;
        }

        if (_dragSplitter)
        {
            int maxLimit = _slidePreviewExpanded ? ClientSize.Width - 650 : ClientSize.Width - 280;
            _splitterX = Math.Clamp(e.X, FavRect.Right + 260, maxLimit);
            Invalidate();
            return;
        }

        if (SplitterRect.Contains(e.Location))
        {
            Cursor = Cursors.VSplit;
        }
        else
        {
            Cursor = Cursors.Default;
        }

        if (_dragVolume && TransportRect.Contains(e.Location))
        {
            var mvolX = TransportRect.Right - 226;
            var mvolR = new Rectangle(mvolX, TransportRect.Y + 10, 120, 18);
            _audio.MasterVolume = Math.Clamp((double)(e.X - mvolR.X) / mvolR.Width, 0, 1);
            if (_stageDisplay.IsPriorityVideoPlaying && _playingIndex >= 0 && _playingIndex < _playlist.Count)
            {
                _stageDisplay.SetPriorityVideoVolume(_playlist.Tracks[_playingIndex].Volume * _audio.MasterVolume);
            }
            Invalidate();
        }

        if (_dragMainProgress && _playingIndex >= 0)
        {
            var t = _playlist.Tracks[_playingIndex];
            bool isVid = t.IsVideo && _stageDisplay.IsPriorityVideoPlaying;
            double totDur = isVid ? _stageDisplay.PriorityVideoDuration : _audio.TotalDuration;
            if (totDur > 0)
            {
                var pw = Math.Max(30, NowPlayingRect.Width - 170);
                var hitX = NowPlayingRect.X + 12;
                var ratio = Math.Clamp((double)(e.X - hitX) / pw, 0, 1);
                if (isVid) _stageDisplay.SeekPriorityVideo(ratio * totDur);
                else _audio.Seek(ratio * totDur);
                Invalidate();
            }
        }

        if (_dragBgProgress && _bgAudio.TotalDuration > 0)
        {
            var pw = Math.Max(30, BgRect.Width - 170);
            var hitX = BgRect.X + 12;
            var ratio = Math.Clamp((double)(e.X - hitX) / pw, 0, 1);
            _bgAudio.Seek(ratio * _bgAudio.TotalDuration);
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragTitle = false;
        _dragVolume = false;
        _dragMainProgress = false;
        _dragBgProgress = false;

        if (_dragSplitter)
        {
            _dragSplitter = false;
            _master.Settings.Stage.SplitterPosition = _splitterX;
            _master.Save();
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (TitleRect.Contains(e.Location))
        {
            var cx = ClientSize.Width - 12;
            int profStartX = 175;
            int profAreaW = cx - 145 - profStartX;
            if (profAreaW > 180)
            {
                int tabW = Math.Clamp((profAreaW - 18) / 4, 55, 110);
                for (int i = 0; i < 4; i++)
                {
                    var tabR = new Rectangle(profStartX + i * (tabW + 6), 7, tabW, TitleRect.Height - 14);
                    if (tabR.Contains(e.Location))
                    {
                        OpenSettings();
                        return;
                    }
                }
            }
        }
        if (PlaylistRect.Contains(e.Location))
        {
            var idx = GetRowAt(e.Y);
            if (idx >= 0 && idx < _playlist.Count)
                PlayAt(idx);
        }
        else if (RightRect.Contains(e.Location))
        {
            // If double clicked a presentation or PDF, expand slide preview!
            var items = _master.Settings.Stage.MediaItems;
            int actIdx = _master.Settings.Stage.ActiveMediaIndex;
            if (actIdx >= 0 && actIdx < items.Count)
            {
                if (items[actIdx].Type is StageMediaType.Presentation or StageMediaType.Pdf && !_slidePreviewExpanded)
                {
                    ToggleSlidePreview();
                }
            }
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);

        if (TitleRect.Contains(e.Location))
        {
            var cx = ClientSize.Width - 12;
            var bh = TitleRect.Height - 14;
            if (new Rectangle(cx - 32, 7, 30, bh).Contains(e.Location)) { Close(); return; }
            if (new Rectangle(cx - 66, 7, 30, bh).Contains(e.Location))
            {
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                Invalidate();
                return;
            }
            if (new Rectangle(cx - 100, 7, 30, bh).Contains(e.Location)) { WindowState = FormWindowState.Minimized; return; }
            if (new Rectangle(cx - 134, 7, 30, bh).Contains(e.Location)) { OpenSettings(); return; }

            // Check Profile Tabs
            EnsureProfiles();
            int profStartX = 175;
            int profAreaW = cx - 145 - profStartX;
            if (profAreaW > 180)
            {
                int tabW = Math.Clamp((profAreaW - 18) / 4, 55, 110);
                for (int i = 0; i < 4; i++)
                {
                    var tabR = new Rectangle(profStartX + i * (tabW + 6), 7, tabW, bh);
                    if (tabR.Contains(e.Location))
                    {
                        SwitchProfile(i + 1);
                        return;
                    }
                }
            }
            return;
        }

        // Toolbar clicks
        if (ToolbarRect.Contains(e.Location))
        {
            var x = ToolbarRect.X + 8;
            var bh = ToolbarRect.Height - 8;
            if (new Rectangle(x, ToolbarRect.Y + 4, 56, bh).Contains(e.Location)) { AddFiles(); return; }
            x += 60; if (new Rectangle(x, ToolbarRect.Y + 4, 56, bh).Contains(e.Location)) { RemoveSelected(); return; }
            x += 60; if (new Rectangle(x, ToolbarRect.Y + 4, 44, bh).Contains(e.Location)) { MoveSelectedUp(); return; }
            x += 48; if (new Rectangle(x, ToolbarRect.Y + 4, 44, bh).Contains(e.Location)) { MoveSelectedDown(); return; }
            x += 52; if (new Rectangle(x, ToolbarRect.Y + 4, 64, bh).Contains(e.Location)) { ClearPlaylist(); return; }
            x += 68; if (new Rectangle(x, ToolbarRect.Y + 4, 74, bh).Contains(e.Location))
            {
                using var pmf = new ProjectManagerForm(_project);
                pmf.ShowDialog(this);
                _playlist.SetTracks(_project.Current.Tracks);
                Invalidate();
                return;
            }
            x += 78; if (new Rectangle(x, ToolbarRect.Y + 4, 74, bh).Contains(e.Location))
            {
                OpenSettings();
                return;
            }
            return;
        }

        // Playlist click
        if (PlaylistRect.Contains(e.Location))
        {
            var clicked = GetRowAt(e.Y);
            if (clicked >= 0 && clicked < _playlist.Count)
            {
                var col = GetColumnAt(e.X);
                if (col == 6) ToggleFavorite(clicked);
                else if (col >= 2 && col <= 5) { ToggleProperty(clicked, col); _playlist.SetCurrent(clicked); }
                else _playlist.SetCurrent(clicked);
            }
            return;
        }

        // Now Playing — progress bar seek click
        if (NowPlayingRect.Contains(e.Location) && _playingIndex >= 0)
        {
            var t = _playlist.Tracks[_playingIndex];
            bool isVid = t.IsVideo && _stageDisplay.IsPriorityVideoPlaying;
            double totDur = isVid ? _stageDisplay.PriorityVideoDuration : _audio.TotalDuration;
            if (totDur > 0)
            {
                var rect = NowPlayingRect;
                var pw = Math.Max(30, rect.Width - 170);
                var hitR = new Rectangle(rect.X + 12, rect.Y + 20, pw, 18);
                if (hitR.Contains(e.Location))
                {
                    var ratio = Math.Clamp((double)(e.X - hitR.X) / hitR.Width, 0, 1);
                    if (isVid) _stageDisplay.SeekPriorityVideo(ratio * totDur);
                    else _audio.Seek(ratio * totDur);
                }
            }
            return;
        }

        // Transport clicks
        if (TransportRect.Contains(e.Location))
        {
            int bx = TransportRect.X + 10;
            int bh = TransportRect.Height - 12;
            if (new Rectangle(bx, TransportRect.Y + 6, 32, bh).Contains(e.Location)) { PlayPrev(); return; } bx += 36;
            if (new Rectangle(bx, TransportRect.Y + 6, 32, bh).Contains(e.Location)) { TogglePlayPause(); return; } bx += 36;
            if (new Rectangle(bx, TransportRect.Y + 6, 32, bh).Contains(e.Location)) { StopAll(); return; } bx += 36;
            if (new Rectangle(bx, TransportRect.Y + 6, 32, bh).Contains(e.Location)) { PlayNext(); return; }

            int rx = TransportRect.Right - 10;
            var autoR = new Rectangle(rx - 54, TransportRect.Y + 11, 54, 22);
            if (autoR.Contains(e.Location))
            {
                _project.Current.AutoPlay = !_project.Current.AutoPlay;
                _project.MarkDirty();
                Invalidate();
                return;
            }

            int mvolW = Math.Min(110, Math.Max(60, (TransportRect.Width - 360)));
            int mvolX = autoR.Left - mvolW - 8;
            var mvolR = new Rectangle(mvolX, TransportRect.Y + 13, mvolW, 18);
            if (mvolR.Contains(e.Location))
            {
                _audio.MasterVolume = Math.Clamp((double)(e.X - mvolR.X) / mvolR.Width, 0, 1);
                if (_stageDisplay.IsPriorityVideoPlaying && _playingIndex >= 0 && _playingIndex < _playlist.Count)
                {
                    _stageDisplay.SetPriorityVideoVolume(_playlist.Tracks[_playingIndex].Volume * _audio.MasterVolume);
                }
                Invalidate();
                return;
            }
            return;
        }

        // Background music clicks
        if (BgRect.Contains(e.Location))
        {
            var r = BgRect;
            var br = r.Right - 8;
            var btnY = r.Y + 5;

            if (new Rectangle(br - 42, btnY, 40, 22).Contains(e.Location))
            {
                using var editor = new PlaylistEditorForm(_master);
                editor.ShowDialog(this);
                _bgAudio.SetTracks(_master.Settings.BackgroundMusic.Tracks);
                _bgAudio.Volume = _master.Settings.BackgroundMusic.Volume;
                Invalidate();
                return;
            }
            if (new Rectangle(br - 74, btnY, 28, 22).Contains(e.Location))
            {
                if (_bgAudio.IsPlaying) _bgAudio.Pause();
                else _bgAudio.Play();
                return;
            }
            if (new Rectangle(br - 100, btnY, 22, 22).Contains(e.Location))
            {
                _bgAudio.Next();
                return;
            }
            if (new Rectangle(br - 124, btnY, 22, 22).Contains(e.Location))
            {
                _bgAudio.Previous();
                return;
            }
            if (new Rectangle(br - 148, btnY, 20, 22).Contains(e.Location))
            {
                _bgAudio.Volume = Math.Min(1, _bgAudio.Volume + 0.05);
                _master.Settings.BackgroundMusic.Volume = _bgAudio.Volume;
                _master.Save();
                Invalidate();
                return;
            }
            if (new Rectangle(br - 206, btnY, 20, 22).Contains(e.Location))
            {
                _bgAudio.Volume = Math.Max(0, _bgAudio.Volume - 0.05);
                _master.Settings.BackgroundMusic.Volume = _bgAudio.Volume;
                _master.Save();
                Invalidate();
                return;
            }

            var pw = Math.Max(30, r.Width - 170);
            var hitR = new Rectangle(r.X + 12, r.Y + 28, pw, 16);
            if (hitR.Contains(e.Location) && _bgAudio.TotalDuration > 0)
            {
                var ratio = Math.Clamp((double)(e.X - hitR.X) / hitR.Width, 0, 1);
                _bgAudio.Seek(ratio * _bgAudio.TotalDuration);
                Invalidate();
                return;
            }
            return;
        }

        // Favorites panel clicks
        if (FavRect.Contains(e.Location))
        {
            var y = DarkTheme.TitleBarHeight + 30;
            foreach (var fav in _favorites.Favorites)
            {
                var rect = new Rectangle(8, y, FavRect.Width - 16, 26);
                if (rect.Contains(e.Location))
                {
                    AddFavoriteToPlaylist(fav);
                    return;
                }
                y += 30;
            }

            if (_favorites.Favorites.Count == 0) y += 50;
            y += 36;

            var devR = new Rectangle(8, y, FavRect.Width - 16, 26);
            if (devR.Contains(e.Location))
            {
                _master.Settings.OutputDevices.Clear();
                _master.Save();
                _audio.SetDevices(new List<string>());
                _bgAudio.SetDeviceId(-1);
                Invalidate();
                return;
            }
            y += 30;

            var allDevs = _devices.GetDevices();
            foreach (var d in allDevs)
            {
                devR = new Rectangle(8, y, FavRect.Width - 16, 26);
                if (devR.Contains(e.Location))
                {
                    var sel = _master.Settings.OutputDevices;
                    if (sel.Contains(d)) sel.Remove(d); else sel.Add(d);
                    _master.Save();
                    _audio.SetDevices(sel.ToList());
                    UpdateBgAudioDevice();
                    Invalidate();
                    return;
                }
                y += 30;
            }
            return;
        }

        // Right panel (Stage Control) clicks
        if (RightRect.Contains(e.Location))
        {
            HandleRightPanelClick(e.Location);
            return;
        }

        // Slide Preview Panel clicks
        if (_slidePreviewExpanded && SlidePreviewRect.Contains(e.Location))
        {
            HandleSlidePreviewClick(e.Location);
            return;
        }
    }

    private void HandleRightPanelClick(Point p)
    {
        var r = RightRect;
        var topY = r.Y + 8;
        int btnW = Math.Max(65, (r.Width - 28) / 3);

        // Row 1: Screen 2, Blackout, Slide Preview
        var btnScreenRect = new Rectangle(r.X + 8, topY, btnW, 28);
        if (btnScreenRect.Contains(p))
        {
            _stageDisplay.SetScreenActive(!_master.Settings.Stage.ScreenEnabled);
            Invalidate();
            return;
        }

        var btnBlackRect = new Rectangle(btnScreenRect.Right + 6, topY, btnW, 28);
        if (btnBlackRect.Contains(p))
        {
            _stageDisplay.SetBlackout(!_stageDisplay.IsBlackout);
            Invalidate();
            return;
        }

        var btnPreviewRect = new Rectangle(btnBlackRect.Right + 6, topY, r.Right - 8 - btnBlackRect.Right - 6, 28);
        if (btnPreviewRect.Contains(p))
        {
            ToggleSlidePreview();
            return;
        }

        // Row 2: Default Slide, Add Media, Clear, Prev, Stop, Next
        var actY = topY + 34;
        int defW = Math.Min(75, Math.Max(46, r.Width - 275));
        var btnDefRect = new Rectangle(r.X + 8, actY, defW, 26);
        if (btnDefRect.Contains(p))
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Select Default Slide Image (Фон по умолчанию)",
                Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.webp|All Files|*.*"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _master.Settings.Stage.DefaultSlidePath = ofd.FileName;
                _master.Save();
                if (_master.Settings.Stage.ActiveMediaIndex < 0)
                    _stageDisplay.ShowDefaultOrBlank();
                Invalidate();
            }
            return;
        }

        var btnAddR = new Rectangle(btnDefRect.Right + 5, actY, 68, 26);
        if (btnAddR.Contains(p))
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Add Media Files (Images, Videos, Presentations, PDFs)",
                Filter = "All Supported Files|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.gif;*.mp4;*.wmv;*.avi;*.mkv;*.mov;*.webm;*.pptx;*.ppt;*.pdf|Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp|Videos|*.mp4;*.wmv;*.avi;*.mkv;*.mov;*.webm|Presentations & PDF|*.pptx;*.ppt;*.pdf|All Files|*.*",
                Multiselect = true
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                HandleRightSideDrop(ofd.FileNames);
            }
            return;
        }

        var btnClrR = new Rectangle(btnAddR.Right + 5, actY, 50, 26);
        if (btnClrR.Contains(p))
        {
            _master.Settings.Stage.MediaItems.Clear();
            _master.Settings.Stage.ActiveMediaIndex = -1;
            _master.Save();
            _stageDisplay.StopAndShowDefault(withTransition: true);
            Invalidate();
            return;
        }

        var btnPrevMedia = new Rectangle(btnClrR.Right + 7, actY, 28, 26);
        if (btnPrevMedia.Contains(p))
        {
            ActivatePrevMediaItem();
            return;
        }

        var btnStopMedia = new Rectangle(btnPrevMedia.Right + 4, actY, 30, 26);
        if (btnStopMedia.Contains(p))
        {
            StopStageMedia();
            return;
        }

        var btnNextMedia = new Rectangle(btnStopMedia.Right + 4, actY, 28, 26);
        if (btnNextMedia.Contains(p))
        {
            ActivateNextMediaItem();
            return;
        }

        var items = _master.Settings.Stage.MediaItems;
        int activeIdx = _master.Settings.Stage.ActiveMediaIndex;

        // Unified Media List clicks
        var contentRect = new Rectangle(r.X + 8, actY + 32, r.Width - 16, Math.Max(40, r.Height - (actY + 32 - r.Y) - 10));
        if (!contentRect.Contains(p)) return;

        int y = contentRect.Y + 4 - _rightScrollOffset;
        int rowH = 40;

        for (int i = 0; i < items.Count; i++)
        {
            var itemR = new Rectangle(contentRect.X, y, contentRect.Width, rowH);
            if (itemR.Contains(p))
            {
                var delR = new Rectangle(itemR.Right - 22, y + 9, 18, 20);
                if (delR.Contains(p))
                {
                    items.RemoveAt(i);
                    if (_master.Settings.Stage.ActiveMediaIndex == i)
                    {
                        _master.Settings.Stage.ActiveMediaIndex = -1;
                        _stageDisplay.ShowDefaultOrBlank();
                    }
                    else if (_master.Settings.Stage.ActiveMediaIndex > i)
                    {
                        _master.Settings.Stage.ActiveMediaIndex--;
                    }
                    _master.Save();
                    Invalidate();
                    return;
                }

                if (items[i].Type == StageMediaType.Video)
                {
                    int rx = itemR.Right - 22;
                    bool isOnAir = (i == activeIdx) && !_stageDisplay.IsBlackout && !_stageDisplay.IsPriorityVideoPlaying && _master.Settings.Stage.ScreenEnabled;
                    if (isOnAir) rx -= 44;
                    rx -= 62;
                    var loopR = new Rectangle(rx, y + 10, 58, 20);
                    if (loopR.Contains(p))
                    {
                        items[i].Loop = !items[i].Loop;
                        _master.Save();
                        if (i == activeIdx)
                            _stageDisplay.SetCurrentBgVideoLoop(items[i].Loop);
                        Invalidate();
                        return;
                    }
                }
                else if (items[i].Type == StageMediaType.Image)
                {
                    int rx = itemR.Right - 22;
                    bool isOnAir = (i == activeIdx) && !_stageDisplay.IsBlackout && !_stageDisplay.IsPriorityVideoPlaying && _master.Settings.Stage.ScreenEnabled;
                    if (isOnAir) rx -= 44;
                    rx -= 26;
                    var starR = new Rectangle(rx, y + 10, 22, 20);
                    if (starR.Contains(p))
                    {
                        if (items[i].FilePath.Equals(_master.Settings.Stage.DefaultSlidePath, StringComparison.OrdinalIgnoreCase))
                            _master.Settings.Stage.DefaultSlidePath = "";
                        else
                            _master.Settings.Stage.DefaultSlidePath = items[i].FilePath;
                        _master.Save();
                        Invalidate();
                        return;
                    }
                }

                ActivateMediaItem(i);
                return;
            }
            y += rowH + 4;
        }
    }

    private void HandleSlidePreviewClick(Point p)
    {
        var r = SlidePreviewRect;
        if (r.IsEmpty) return;

        var hdrY = r.Y + 8;
        int rx = r.Right - 26;
        var btnClose = new Rectangle(rx, hdrY + 2, 20, 24);
        if (btnClose.Contains(p))
        {
            ToggleSlidePreview();
            return;
        }

        if (_presentation.SlideCount > 0)
        {
            rx -= 34;
            var btnNext = new Rectangle(rx, hdrY + 2, 28, 24);
            if (btnNext.Contains(p))
            {
                if (_stageDisplay.IsPriorityVideoActive)
                {
                    _stageDisplay.StopPriorityVideo();
                    _playingIndex = -1;
                    CheckResumeBgAfterSound();
                }
                if (_presentation.NextSlide())
                {
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                    Invalidate();
                }
                return;
            }

            rx -= 74; // counter
            rx -= 32;
            var btnPrev = new Rectangle(rx, hdrY + 2, 28, 24);
            if (btnPrev.Contains(p))
            {
                if (_stageDisplay.IsPriorityVideoActive)
                {
                    _stageDisplay.StopPriorityVideo();
                    _playingIndex = -1;
                    CheckResumeBgAfterSound();
                }
                if (_presentation.PrevSlide())
                {
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                    Invalidate();
                }
                return;
            }
        }

        var contentR = new Rectangle(r.X + 8, hdrY + 34, r.Width - 16, Math.Max(40, r.Height - (hdrY + 34 - r.Y) - 10));
        if (!contentR.Contains(p)) return;

        if (_presentation.SlideCount == 0)
        {
            var btnOpenR = new Rectangle(contentR.X + 12, contentR.Y + 65, 170, 32);
            if (btnOpenR.Contains(p))
            {
                using var ofd = new OpenFileDialog
                {
                    Title = "Open Presentation (PPTX / PDF)",
                    Filter = "Presentations & PDF|*.pptx;*.ppt;*.pdf|All Files|*.*"
                };
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    HandleRightSideDrop(new[] { ofd.FileName });
                }
            }
            return;
        }

        int cols = 2;
        int gap = 8;
        int cardW = Math.Max(120, (contentR.Width - gap * (cols - 1)) / cols);
        int cardH = (int)(cardW * 9.0 / 16.0) + 24;
        int y = contentR.Y + 4 - _slidePreviewScroll;

        for (int i = 0; i < _presentation.SlideCount; i++)
        {
            int col = i % cols;
            int row = i / cols;
            int cx = contentR.X + col * (cardW + gap);
            int cy = y + row * (cardH + gap);
            var cardR = new Rectangle(cx, cy, cardW, cardH);

            if (cardR.Contains(p))
            {
                _presentation.CurrentSlideIndex = i;
                _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                Invalidate();
                return;
            }
        }
    }

    private void ActivateMediaItem(int index)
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
        _master.Settings.Stage.ActiveFilePath = item.FilePath;
        _master.Save();

        switch (item.Type)
        {
            case StageMediaType.Image:
                _stageDisplay.ShowImage(item.FilePath, withTransition: true);
                break;
            case StageMediaType.Video:
                _stageDisplay.PlayBackgroundVideo(item.FilePath, item.Loop, withTransition: true);
                break;
            case StageMediaType.Presentation:
            case StageMediaType.Pdf:
                try
                {
                    _presentation.LoadPresentation(item.FilePath);
                    item.SlideCount = _presentation.SlideCount;
                    if (item.CurrentSlide >= 0 && item.CurrentSlide < _presentation.SlideCount)
                        _presentation.CurrentSlideIndex = item.CurrentSlide;
                    else
                        _presentation.CurrentSlideIndex = 0;
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                }
                catch { }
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
        if (items.Count == 0)
        {
            StopStageMedia();
            return;
        }

        int cur = _master.Settings.Stage.ActiveMediaIndex;
        // If presentation/PDF is active and not on the last slide, step to next slide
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

        int next = cur + 1;
        if (next >= items.Count) next = 0;
        ActivateMediaItem(next);
    }

    private void ActivatePrevMediaItem()
    {
        var items = _master.Settings.Stage.MediaItems;
        if (items.Count == 0)
        {
            StopStageMedia();
            return;
        }

        int cur = _master.Settings.Stage.ActiveMediaIndex;
        // If presentation/PDF is active and not on first slide, step to prev slide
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

        int prev = cur - 1;
        if (prev < 0) prev = items.Count - 1;
        ActivateMediaItem(prev);
    }

    private void HandleRightSideDrop(string[] files)
    {
        var items = _master.Settings.Stage.MediaItems;
        int firstAdded = -1;
        foreach (var file in files)
        {
            if (!File.Exists(file)) continue;
            var type = StageMediaItem.DetectType(file);
            var item = new StageMediaItem
            {
                FilePath = file,
                DisplayName = Path.GetFileName(file),
                Type = type,
                Loop = true
            };
            items.Add(item);
            if (firstAdded == -1) firstAdded = items.Count - 1;
        }
        _master.Save();
        if (firstAdded != -1)
            ActivateMediaItem(firstAdded);
        Invalidate();
    }

    private bool HandleTitleBarButton(Point location)
    {
        var cx = ClientSize.Width - 12;
        var bh = TitleRect.Height - 14;
        if (new Rectangle(cx - 34, 7, 30, bh).Contains(location)) { Close(); return true; }
        if (new Rectangle(cx - 70, 7, 30, bh).Contains(location)) { WindowState = FormWindowState.Minimized; return true; }
        return false;
    }

    private int GetRowAt(int y)
    {
        var hdrHeight = 26;
        var rowY = PlaylistRect.Y + 4 + hdrHeight;
        return (y - rowY + _scrollOffset) / RowHeight;
    }

    private int GetColumnAt(int x)
    {
        var cw = new[] { 28, Math.Max(50, PlaylistRect.Width - 306), 56, 46, 42, 50, 34 };
        var cx = PlaylistRect.X + DarkTheme.Padding;
        for (int i = 0; i < cw.Length; i++)
        {
            if (x >= cx && x < cx + cw[i]) return i;
            cx += cw[i];
        }
        return -1;
    }

    private void ToggleFavorite(int index)
    {
        if (index < 0 || index >= _playlist.Count) return;
        var track = _playlist.Tracks[index];
        _favorites.Toggle(track.FilePath);
        Invalidate();
    }

    private void ToggleProperty(int index, int col)
    {
        if (index < 0 || index >= _playlist.Count) return;
        var track = _playlist.Tracks[index];
        switch (col)
        {
            case 2: // volume
                track.Volume = Math.Clamp(track.Volume + 0.1 > 1.0 ? 0.1 : track.Volume + 0.1, 0, 1);
                if (index == _playingIndex)
                {
                    if (track.IsVideo && _stageDisplay.IsPriorityVideoPlaying)
                        _stageDisplay.SetPriorityVideoVolume(track.Volume * _audio.MasterVolume);
                    else
                        _audio.SetVolume(track.Volume);
                }
                break;
            case 3:
                track.Loop = !track.Loop;
                if (index == _playingIndex && !track.IsVideo)
                    _audio.SetLoop(track.Loop);
                break;
            case 4: track.Crossfade = !track.Crossfade; break;
            case 5:
                track.FadeDuration = track.FadeDuration >= 5.0 ? 1.0 : track.FadeDuration + 1.0;
                break;
        }
        _playlist.NotifyChanged();
    }

    private void AddFiles(string[]? files = null)
    {
        if (files == null)
        {
            using var ofd = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "Media Files|*.mp3;*.wav;*.mp4;*.wmv;*.avi;*.mkv;*.mov;*.webm|Audio Files|*.mp3;*.wav|Video Files|*.mp4;*.wmv;*.avi;*.mkv;*.mov;*.webm|All Files|*.*"
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;
            files = ofd.FileNames;
        }
        foreach (var file in files)
        {
            if (!_playlist.CanAdd) break;
            _playlist.Add(new PlaylistItem
            {
                FilePath = file,
                DisplayName = Path.GetFileNameWithoutExtension(file),
                IsVideo = PlaylistItem.IsVideoFile(file),
                Volume = _master.Settings.Defaults.Volume,
                FadeDuration = _master.Settings.Defaults.FadeDuration
            });
        }
        Invalidate();
        AutoSaveQueue();
    }

    private void RemoveSelected()
    {
        if (_playlist.CurrentIndex >= 0)
            _playlist.RemoveAt(_playlist.CurrentIndex);
        AutoSaveQueue();
    }

    private void MoveSelectedUp() { _playlist.MoveUp(_playlist.CurrentIndex); AutoSaveQueue(); Invalidate(); }
    private void MoveSelectedDown() { _playlist.MoveDown(_playlist.CurrentIndex); AutoSaveQueue(); Invalidate(); }

    private void AddFavoriteToPlaylist(FavoriteItem fav)
    {
        if (!_playlist.CanAdd) return;
        _playlist.Add(new PlaylistItem
        {
            FilePath = fav.FilePath,
            DisplayName = fav.DisplayName,
            IsVideo = PlaylistItem.IsVideoFile(fav.FilePath),
            Volume = _master.Settings.Defaults.Volume,
            FadeDuration = _master.Settings.Defaults.FadeDuration
        });
    }

    private void PlayAt(int index, bool halfFade = false)
    {
        if (index < 0 || index >= _playlist.Count) return;
        _playingIndex = index;
        _playlist.SetCurrent(index);
        var track = _playlist.Tracks[index];

        if (track.IsVideo)
        {
            _audio.Stop();
            _stageDisplay.PlayPriorityVideo(track.FilePath, track.Volume * _audio.MasterVolume, track.Loop);
            CheckSoundBehaviorOnPlay();
        }
        else
        {
            if (_stageDisplay.IsPriorityVideoActive)
            {
                _stageDisplay.StopPriorityVideo();
            }
            _audio.SetVolume(track.Volume);
            _audio.Play(track, halfFade);
            CheckSoundBehaviorOnPlay();
        }
        Invalidate();
    }

    private void TogglePlayPause()
    {
        if (_playingIndex >= 0 && _playingIndex < _playlist.Count && _playlist.Tracks[_playingIndex].IsVideo)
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
            if (_playlist.CurrentIndex >= 0)
                PlayAt(_playlist.CurrentIndex);
            else if (_playlist.Count > 0)
                PlayAt(0);
        }
        else
        {
            _audio.Pause();
        }
    }

    private void StopAll()
    {
        _audio.Stop();
        if (_stageDisplay.IsPriorityVideoActive)
        {
            _stageDisplay.StopPriorityVideo();
        }
        _playingIndex = -1;
        CheckResumeBgAfterSound();
        Invalidate();
    }

    private void PlayNext()
    {
        if (_playlist.CurrentIndex >= 0 && _playlist.CurrentIndex != _playingIndex)
        {
            PlayAt(_playlist.CurrentIndex);
            return;
        }
        var next = _playingIndex + 1;
        if (next < _playlist.Count) PlayAt(next);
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

    private void ClampScroll()
    {
        var h = PlaylistRect.Height;
        var maxScroll = 30 + _playlist.Tracks.Count * RowHeight - h;
        _scrollOffset = Math.Max(0, Math.Min(_scrollOffset, Math.Max(0, maxScroll)));
    }

    private void OnMouseWheel(object? sender, MouseEventArgs e)
    {
        if (PlaylistRect.Contains(e.Location))
        {
            _scrollOffset -= e.Delta / 120 * RowHeight;
            ClampScroll();
            Invalidate();
        }
        else if (_slidePreviewExpanded && SlidePreviewRect.Contains(e.Location))
        {
            _slidePreviewScroll = Math.Max(0, _slidePreviewScroll - e.Delta / 120 * 45);
            Invalidate();
        }
        else if (RightRect.Contains(e.Location))
        {
            _rightScrollOffset = Math.Max(0, _rightScrollOffset - e.Delta / 120 * 40);
            Invalidate();
        }
    }

    private void OnHotkey(object? sender, KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Space: TogglePlayPause(); break;
            case Keys.Right: PlayNext(); break;
            case Keys.Left: PlayPrev(); break;
            case Keys.Up: MoveSelectedUp(); break;
            case Keys.Down: MoveSelectedDown(); break;
            case Keys.Oemplus:
            case Keys.Add:
                _project.Current.GlobalVolume = Math.Min(1.0, _project.Current.GlobalVolume + 0.05);
                _audio.SetVolume(_project.Current.GlobalVolume);
                _project.MarkDirty();
                break;
            case Keys.OemMinus:
            case Keys.Subtract:
                _project.Current.GlobalVolume = Math.Max(0, _project.Current.GlobalVolume - 0.05);
                _audio.SetVolume(_project.Current.GlobalVolume);
                _project.MarkDirty();
                break;
            case Keys.Delete: RemoveSelected(); break;
            case Keys.F2: OpenSettings(); break;
            case Keys.F10: ToggleSlidePreview(); break;
            case Keys.F11:
                _stageDisplay.SetScreenActive(!_master.Settings.Stage.ScreenEnabled);
                Invalidate();
                break;
            case Keys.B:
                _stageDisplay.SetBlackout(!_stageDisplay.IsBlackout);
                Invalidate();
                break;
            case Keys.D1 when e.Control: SwitchProfile(1); break;
            case Keys.D2 when e.Control: SwitchProfile(2); break;
            case Keys.D3 when e.Control: SwitchProfile(3); break;
            case Keys.D4 when e.Control: SwitchProfile(4); break;
            case Keys.PageDown:
                if (_stageDisplay.IsPriorityVideoActive)
                {
                    _stageDisplay.StopPriorityVideo();
                    _playingIndex = -1;
                    CheckResumeBgAfterSound();
                }
                if (_presentation.NextSlide())
                {
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                    Invalidate();
                }
                break;
            case Keys.PageUp:
                if (_stageDisplay.IsPriorityVideoActive)
                {
                    _stageDisplay.StopPriorityVideo();
                    _playingIndex = -1;
                    CheckResumeBgAfterSound();
                }
                if (_presentation.PrevSlide())
                {
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                    Invalidate();
                }
                break;
        }
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_master, onScaleChanged: () =>
        {
            Invalidate();
        });
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            DarkTheme.ApplyScale(_master.Settings.UiScale);
            _stageDisplay.ApplyScreenPlacement();
            Invalidate();
        }
    }

    private const int WM_NCHITTEST = 0x84;
    private const int HTCLIENT = 1;
    private const int HTCAPTION = 2;
    private const int HTLEFT = 10;
    private const int HTRIGHT = 11;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int HTBOTTOM = 15;
    private const int HTBOTTOMLEFT = 16;
    private const int HTBOTTOMRIGHT = 17;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_NCHITTEST)
        {
            base.WndProc(ref m);
            if (WindowState == FormWindowState.Normal)
            {
                short x = (short)(m.LParam.ToInt64() & 0xFFFF);
                short y = (short)((m.LParam.ToInt64() >> 16) & 0xFFFF);
                var pt = PointToClient(new Point(x, y));
                int b = 8; // Resize grip border size

                bool left = pt.X <= b;
                bool right = pt.X >= ClientSize.Width - b;
                bool top = pt.Y <= b;
                bool bottom = pt.Y >= ClientSize.Height - b;

                if (top && left) { m.Result = (IntPtr)HTTOPLEFT; return; }
                if (top && right) { m.Result = (IntPtr)HTTOPRIGHT; return; }
                if (bottom && left) { m.Result = (IntPtr)HTBOTTOMLEFT; return; }
                if (bottom && right) { m.Result = (IntPtr)HTBOTTOMRIGHT; return; }
                if (left) { m.Result = (IntPtr)HTLEFT; return; }
                if (right) { m.Result = (IntPtr)HTRIGHT; return; }
                if (top) { m.Result = (IntPtr)HTTOP; return; }
                if (bottom) { m.Result = (IntPtr)HTBOTTOM; return; }
            }

            short px = (short)(m.LParam.ToInt64() & 0xFFFF);
            short py = (short)((m.LParam.ToInt64() >> 16) & 0xFFFF);
            var p = PointToClient(new Point(px, py));
            if (TitleRect.Contains(p))
            {
                var cx = ClientSize.Width - 12;
                var btnBox = new Rectangle(cx - 150, 0, 160, TitleRect.Height);
                if (btnBox.Contains(p))
                {
                    m.Result = (IntPtr)HTCLIENT;
                    return;
                }

                // Profile tabs area delivers normal mouse clicks
                int profStartX = 175;
                int profAreaW = cx - 145 - profStartX;
                if (profAreaW > 180)
                {
                    var profBox = new Rectangle(profStartX, 0, profAreaW, TitleRect.Height);
                    if (profBox.Contains(p))
                    {
                        m.Result = (IntPtr)HTCLIENT;
                        return;
                    }
                }

                m.Result = (IntPtr)HTCAPTION;
                return;
            }
            return;
        }

        base.WndProc(ref m);
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        _uiTimer.Stop();
        _master.Settings.Window = new WindowSettings
        {
            X = Location.X, Y = Location.Y, Width = Width, Height = Height
        };
        _master.Settings.Stage.SplitterPosition = _splitterX;
        _master.Save();
        if (!string.IsNullOrEmpty(_project.CurrentPath))
            _project.Save();
        AutoSaveQueue();
        _audio.Dispose();
        _bgAudio.Dispose();
        _stageDisplay.Dispose();
        _presentation.Dispose();
    }

    private void RefreshUI()
    {
        if (!IsDisposed) Invalidate();
    }

    private static string FormatTime(double seconds)
    {
        if (double.IsNaN(seconds) || seconds < 0) return "00:00";
        var ts = TimeSpan.FromSeconds(seconds);
        return ts.TotalHours >= 1
            ? $"{ts.Hours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}"
            : $"{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    private void ClearPlaylist()
    {
        if (_playlist.Count == 0) return;
        if (MessageBox.Show("Clear all tracks?", "Clear", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        StopAll();
        _playlist.Clear();
        AutoSaveQueue();
    }

    private void AutoSaveQueue()
    {
        try { File.WriteAllText(_queuePath, JsonSerializer.Serialize(_playlist.Tracks, _jsonOpts)); } catch { }
    }

    private void AutoLoadQueue()
    {
        try
        {
            if (!File.Exists(_queuePath)) return;
            var data = JsonSerializer.Deserialize<List<PlaylistItem>>(File.ReadAllText(_queuePath), _jsonOpts);
            if (data == null || data.Count == 0) return;
            _playlist.Clear();
            foreach (var item in data)
            {
                if (File.Exists(item.FilePath))
                {
                    item.DisplayName = Path.GetFileName(item.FilePath);
                    item.IsVideo = PlaylistItem.IsVideoFile(item.FilePath);
                    _playlist.Add(item);
                }
            }
        }
        catch { }
    }

    private void EnsureProfiles()
    {
        if (_master.Settings.Profiles == null || _master.Settings.Profiles.Count == 0)
        {
            _master.Settings.Profiles = new List<ProfileEntry>
            {
                new ProfileEntry { Id = 1, Name = "Profile 1", Tracks = _project.Current.Tracks.ToList(), StageMedia = _master.Settings.Stage.MediaItems.ToList(), DefaultSlidePath = _master.Settings.Stage.DefaultSlidePath },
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

    public void SwitchProfile(int targetId)
    {
        if (targetId < 1 || targetId > 4) return;
        EnsureProfiles();
        if (targetId == _master.Settings.ActiveProfileId) return;

        // 1. Save current state to active profile
        var cur = _master.Settings.Profiles.FirstOrDefault(p => p.Id == _master.Settings.ActiveProfileId);
        if (cur != null)
        {
            cur.Tracks = _project.Current.Tracks.ToList();
            cur.StageMedia = _master.Settings.Stage.MediaItems.ToList();
            cur.DefaultSlidePath = _master.Settings.Stage.DefaultSlidePath;
        }

        // 2. Stop playback cleanly
        StopAll();

        // 3. Set new active profile ID
        _master.Settings.ActiveProfileId = targetId;

        // 4. Load target profile
        var target = _master.Settings.Profiles.FirstOrDefault(p => p.Id == targetId);
        if (target != null)
        {
            _project.Current.Tracks = target.Tracks != null ? target.Tracks.ToList() : new();
            _playlist.SetTracks(_project.Current.Tracks);
            _master.Settings.Stage.MediaItems = target.StageMedia != null ? target.StageMedia.ToList() : new();
            _master.Settings.Stage.ActiveMediaIndex = -1;
            _master.Settings.Stage.ActiveFilePath = "";
            if (!string.IsNullOrEmpty(target.DefaultSlidePath))
            {
                _master.Settings.Stage.DefaultSlidePath = target.DefaultSlidePath;
            }
        }

        _master.Save();
        _project.MarkDirty();
        _stageDisplay.RefreshDisplay(withTransition: false);
        Invalidate();
    }

}
