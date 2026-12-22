using SoundMinimum.Models;
using SoundMinimum.Themes;

namespace SoundMinimum.Forms;

public partial class MainForm
{
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (_volPopup != null && !_volPopup.Bounds.Contains(e.Location))
            CloseVolumePopup();

        if (e.Button == MouseButtons.Right && TitleRect.Contains(e.Location))
        {
            var (tabs, _, _, _, _) = GetProfileBarLayout();
            foreach (var (pIdx, rect) in tabs)
            {
                if (rect.Contains(e.Location))
                {
                    ShowProfileContextMenu(pIdx, e.Location);
                    return;
                }
            }
        }

        if (e.Button == MouseButtons.Right && PlaylistRect.Contains(e.Location))
        {
            int idx = GetRowAt(e.Y);
            if (idx >= 0 && idx < _playlist.Count)
            {
                _playlist.SetCurrent(idx);
                OpenTrackSettings(idx);
            }
            return;
        }

        if (SplitterRect.Contains(e.Location))
        {
            _dragSplitter = true;
            return;
        }

        if (TransportRect.Contains(e.Location))
        {
            var (_, _, _, _, mvolR, _) = GetTransportControlRects();
            if (mvolR.Contains(e.Location))
            {
                _dragVolume = true;
                UpdateMasterVolumeFromX(e.X, mvolR);
                return;
            }
        }

        // Progress bar seek (works for both audio and paused/playing priority video)
        if (NowPlayingRect.Contains(e.Location) && ActivePlayingTrack != null)
        {
            var t = ActivePlayingTrack;
            bool isVid = t.PlayAsVideo && _stageDisplay.IsPriorityVideoActive;
            double totDur = isVid ? _stageDisplay.PriorityVideoDuration : _audio.TotalDuration;
            if (totDur > 0)
            {
                var progR = GetMainProgressRect();
                var hitR = new Rectangle(progR.X, progR.Y - 6, progR.Width, progR.Height + 12);
                if (hitR.Contains(e.Location))
                {
                    _dragMainProgress = true;
                    SeekMainFromX(e.X, progR, isVid, totDur);
                    return;
                }
            }
        }

        if (BgRect.Contains(e.Location) && _bgAudio.TotalDuration > 0)
        {
            var pw = Math.Max(40, BgRect.Width - DarkTheme.S(165));
            var hitR = new Rectangle(BgRect.X + DarkTheme.S(12), BgRect.Y + DarkTheme.S(26), pw, DarkTheme.S(18));
            if (hitR.Contains(e.Location))
            {
                _dragBgProgress = true;
                var ratio = Math.Clamp((double)(e.X - hitR.X) / hitR.Width, 0, 1);
                _bgAudio.Seek(ratio * _bgAudio.TotalDuration);
                Invalidate();
                return;
            }
        }

        // Start potential drag-and-drop reorder in Left Playlist
        if (e.Button == MouseButtons.Left && PlaylistRect.Contains(e.Location))
        {
            int row = GetRowAt(e.Y);
            int col = GetColumnAt(e.X);
            if (row >= 0 && row < _playlist.Count && col <= 1)
            {
                _dragPlaylistIndex = row;
                _dragRowStart = e.Location;
                _isReorderingPlaylist = false;
            }
        }

        // Start potential drag-and-drop reorder in Right Stage List
        if (e.Button == MouseButtons.Left && RightRect.Contains(e.Location))
        {
            var contentRect = GetRightListContentRect();
            if (contentRect.Contains(e.Location))
            {
                int row = GetStageRowAt(e.Y, contentRect);
                if (row >= 0 && row < _master.Settings.Stage.MediaItems.Count)
                {
                    _dragStageIndex = row;
                    _dragRowStart = e.Location;
                    _isReorderingStage = false;
                }
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hoverPos = e.Location;

        if (_dragSplitter)
        {
            int maxLimit = _slidePreviewExpanded ? ClientSize.Width - DarkTheme.S(650) : ClientSize.Width - DarkTheme.S(280);
            _splitterX = Math.Clamp(e.X, FavRect.Right + DarkTheme.S(280), Math.Max(FavRect.Right + DarkTheme.S(280), maxLimit));
            Invalidate();
            return;
        }

        Cursor = SplitterRect.Contains(e.Location) ? Cursors.VSplit : Cursors.Default;

        if (_dragVolume)
        {
            var (_, _, _, _, mvolR, _) = GetTransportControlRects();
            UpdateMasterVolumeFromX(e.X, mvolR);
            return;
        }

        if (_dragMainProgress && ActivePlayingTrack != null)
        {
            var t = ActivePlayingTrack;
            bool isVid = t.PlayAsVideo && _stageDisplay.IsPriorityVideoActive;
            double totDur = isVid ? _stageDisplay.PriorityVideoDuration : _audio.TotalDuration;
            if (totDur > 0)
                SeekMainFromX(e.X, GetMainProgressRect(), isVid, totDur);
            return;
        }

        if (_dragBgProgress && _bgAudio.TotalDuration > 0)
        {
            var pw = Math.Max(40, BgRect.Width - DarkTheme.S(165));
            var hitX = BgRect.X + DarkTheme.S(12);
            var ratio = Math.Clamp((double)(e.X - hitX) / pw, 0, 1);
            _bgAudio.Seek(ratio * _bgAudio.TotalDuration);
            Invalidate();
            return;
        }

        if (_dragPlaylistIndex >= 0 && e.Button == MouseButtons.Left)
        {
            if (Math.Abs(e.Y - _dragRowStart.Y) > 6)
            {
                _isReorderingPlaylist = true;
                int target = Math.Clamp(GetRowAt(e.Y), 0, _playlist.Count);
                if (target != _dragPlaylistTarget)
                {
                    _dragPlaylistTarget = target;
                    Invalidate();
                }
            }
        }

        if (_dragStageIndex >= 0 && e.Button == MouseButtons.Left)
        {
            if (Math.Abs(e.Y - _dragRowStart.Y) > 6)
            {
                _isReorderingStage = true;
                var cr = GetRightListContentRect();
                int target = Math.Clamp(GetStageRowAt(e.Y, cr), 0, _master.Settings.Stage.MediaItems.Count);
                if (target != _dragStageTarget)
                {
                    _dragStageTarget = target;
                    Invalidate();
                }
            }
            return;
        }

        UpdateHoverTooltip(e.Location);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragVolume = false;
        _dragMainProgress = false;
        _dragBgProgress = false;

        if (_dragSplitter)
        {
            _dragSplitter = false;
            _master.Settings.Stage.SplitterPosition = _splitterX;
            _master.Save();
        }

        _justFinishedDrag = _isReorderingPlaylist || _isReorderingStage;

        if (_isReorderingPlaylist && _dragPlaylistIndex >= 0 && _dragPlaylistTarget >= 0)
        {
            ReorderPlaylist(_dragPlaylistIndex, _dragPlaylistTarget);
        }
        _dragPlaylistIndex = -1;
        _dragPlaylistTarget = -1;
        _isReorderingPlaylist = false;

        if (_isReorderingStage && _dragStageIndex >= 0 && _dragStageTarget >= 0)
        {
            ReorderStageMedia(_dragStageIndex, _dragStageTarget);
        }
        _dragStageIndex = -1;
        _dragStageTarget = -1;
        _isReorderingStage = false;
    }

    private void ReorderPlaylist(int from, int to)
    {
        if (from < 0 || from >= _playlist.Count) return;
        if (to > from) to--;
        to = Math.Clamp(to, 0, _playlist.Count - 1);
        if (from == to) { Invalidate(); return; }

        var list = _playlist.Tracks.ToList();
        var item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);

        if (_playingIndex == from) _playingIndex = to;
        else if (from < _playingIndex && to >= _playingIndex) _playingIndex--;
        else if (from > _playingIndex && to <= _playingIndex) _playingIndex++;

        _playlist.SetTracks(list);
        _playlist.SetCurrent(to);
        Invalidate();
    }

    private void ReorderStageMedia(int from, int to)
    {
        var items = _master.Settings.Stage.MediaItems;
        if (from < 0 || from >= items.Count) return;
        if (to > from) to--;
        to = Math.Clamp(to, 0, items.Count - 1);
        if (from == to) { Invalidate(); return; }

        var item = items[from];
        items.RemoveAt(from);
        items.Insert(to, item);

        int act = _master.Settings.Stage.ActiveMediaIndex;
        if (act == from) _master.Settings.Stage.ActiveMediaIndex = to;
        else if (from < act && to >= act) _master.Settings.Stage.ActiveMediaIndex--;
        else if (from > act && to <= act) _master.Settings.Stage.ActiveMediaIndex++;

        SyncActiveProfileFromRuntime();
        _master.Save();
        Invalidate();
    }

    private void UpdateMasterVolumeFromX(int mouseX, Rectangle mvolR)
    {
        _audio.MasterVolume = Math.Clamp((double)(mouseX - mvolR.X) / mvolR.Width, 0, 1);
        var active = ActivePlayingTrack;
        if (_stageDisplay.IsPriorityVideoActive && active != null)
            _stageDisplay.SetPriorityVideoVolume(active.Volume * _audio.MasterVolume);
        Invalidate();
    }

    private void SeekMainFromX(int mouseX, Rectangle progR, bool isVid, double totDur)
    {
        var ratio = Math.Clamp((double)(mouseX - progR.X) / progR.Width, 0, 1);
        var target = ratio * totDur;
        if (isVid) _stageDisplay.SeekPriorityVideo(target);
        else _audio.Seek(target);
        Invalidate();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);

        if (TitleRect.Contains(e.Location))
        {
            var (tabs, _, _, _, _) = GetProfileBarLayout();
            foreach (var (pIdx, rect) in tabs)
            {
                if (rect.Contains(e.Location) && pIdx >= 0 && pIdx < _master.Settings.Profiles.Count)
                {
                    RenameProfilePrompt(_master.Settings.Profiles[pIdx].Id);
                    return;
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
            var items = _master.Settings.Stage.MediaItems;
            int actIdx = _master.Settings.Stage.ActiveMediaIndex;
            if (actIdx >= 0 && actIdx < items.Count &&
                items[actIdx].Type is StageMediaType.Presentation or StageMediaType.Pdf &&
                !_slidePreviewExpanded)
            {
                ToggleSlidePreview();
            }
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (_justFinishedDrag)
        {
            _justFinishedDrag = false;
            return;
        }

        if (TitleRect.Contains(e.Location))
        {
            var (setR, minR, maxR, closeR, _) = GetTitleButtonRects();
            if (closeR.Contains(e.Location)) { Close(); return; }
            if (maxR.Contains(e.Location))
            {
                WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                Invalidate();
                return;
            }
            if (minR.Contains(e.Location)) { WindowState = FormWindowState.Minimized; return; }
            if (setR.Contains(e.Location)) { OpenSettings(); return; }

            var (tabs, prevR, nextR, addR, _) = GetProfileBarLayout();
            if (!prevR.IsEmpty && prevR.Contains(e.Location))
            {
                _profileTabOffset = Math.Max(0, _profileTabOffset - 1);
                Invalidate();
                return;
            }
            if (!nextR.IsEmpty && nextR.Contains(e.Location))
            {
                _profileTabOffset = Math.Min(Math.Max(0, _master.Settings.Profiles.Count - Math.Max(1, tabs.Count)), _profileTabOffset + 1);
                Invalidate();
                return;
            }
            if (!addR.IsEmpty && addR.Contains(e.Location))
            {
                CreateNewProfile();
                return;
            }
            foreach (var (pIdx, rect) in tabs)
            {
                if (rect.Contains(e.Location) && pIdx >= 0 && pIdx < _master.Settings.Profiles.Count)
                {
                    SwitchProfile(_master.Settings.Profiles[pIdx].Id);
                    return;
                }
            }
            return;
        }

        if (ToolbarRect.Contains(e.Location))
        {
            var rects = GetToolbarButtonRects();
            if (rects[0].Contains(e.Location)) { AddFiles(); return; }
            if (rects[1].Contains(e.Location)) { RemoveSelected(); return; }
            if (rects[2].Contains(e.Location)) { MoveSelectedUp(); return; }
            if (rects[3].Contains(e.Location)) { MoveSelectedDown(); return; }
            if (rects[4].Contains(e.Location)) { ClearPlaylist(); return; }
            if (rects[5].Contains(e.Location))
            {
                using var pmf = new ProjectManagerForm(_project);
                pmf.ShowDialog(this);
                _playlist.SetTracks(_project.Current.Tracks);
                Invalidate();
                return;
            }
            if (rects[6].Contains(e.Location)) { OpenSettings(); return; }
            return;
        }

        if (PlaylistRect.Contains(e.Location))
        {
            var clicked = GetRowAt(e.Y);
            if (clicked >= 0 && clicked < _playlist.Count)
            {
                var col = GetColumnAt(e.X);
                _playlist.SetCurrent(clicked);
                if (col == 1 && _playlist.Tracks[clicked].IsVideo && GetVideoBadgeRect(clicked).Contains(e.Location))
                {
                    var tr = _playlist.Tracks[clicked];
                    tr.AudioOnly = !tr.AudioOnly;
                    if (clicked == _playingIndex)
                    {
                        if (_stageDisplay.IsPriorityVideoActive)
                            _stageDisplay.StopPriorityVideo();
                        PlayAt(clicked);
                    }
                    _playlist.NotifyChanged();
                }
                else if (col == 2)
                {
                    var cellR = GetCellRect(clicked, 2);
                    OpenVolumePopup(clicked, cellR);
                }
                else if (col == 3)
                {
                    OpenTrackSettings(clicked);
                }
                else if (col == 7)
                {
                    ToggleFavorite(clicked);
                }
                else if (col == 8)
                {
                    MoveTrackToTop(clicked);
                }
                else if (col >= 4 && col <= 6)
                {
                    ToggleProperty(clicked, col);
                }
            }
            return;
        }

        if (TransportRect.Contains(e.Location))
        {
            var (rPrev, rPlay, rStop, rNext, _, autoR) = GetTransportControlRects();
            if (rPrev.Contains(e.Location)) { PlayPrev(); return; }
            if (rPlay.Contains(e.Location)) { TogglePlayPause(); return; }
            if (rStop.Contains(e.Location)) { StopAll(); return; }
            if (rNext.Contains(e.Location)) { PlayNext(); return; }

            if (autoR.Contains(e.Location))
            {
                _project.Current.AutoPlay = !_project.Current.AutoPlay;
                SyncActiveProfileFromRuntime();
                _project.MarkDirty();
                Invalidate();
                return;
            }
            return;
        }

        if (BgRect.Contains(e.Location))
        {
            var (editR, playR, nextR, prevR, volPlusR, _, volMinusR, _) = GetBgControlRects();
            if (editR.Contains(e.Location))
            {
                using var editor = new PlaylistEditorForm(_master, _cache);
                editor.ShowDialog(this);
                _bgAudio.SetTracks(_master.Settings.BackgroundMusic.Tracks);
                _bgAudio.Volume = _master.Settings.BackgroundMusic.Volume;
                SyncActiveProfileFromRuntime();
                Invalidate();
                return;
            }
            if (playR.Contains(e.Location))
            {
                if (_bgAudio.IsPlaying) _bgAudio.Pause(); else _bgAudio.Play();
                return;
            }
            if (nextR.Contains(e.Location)) { _bgAudio.Next(); return; }
            if (prevR.Contains(e.Location)) { _bgAudio.Previous(); return; }
            if (volPlusR.Contains(e.Location))
            {
                _bgAudio.Volume = Math.Min(1, _bgAudio.Volume + 0.05);
                _master.Settings.BackgroundMusic.Volume = _bgAudio.Volume;
                SyncActiveProfileFromRuntime();
                Invalidate();
                return;
            }
            if (volMinusR.Contains(e.Location))
            {
                _bgAudio.Volume = Math.Max(0, _bgAudio.Volume - 0.05);
                _master.Settings.BackgroundMusic.Volume = _bgAudio.Volume;
                SyncActiveProfileFromRuntime();
                Invalidate();
                return;
            }
            return;
        }

        if (FavRect.Contains(e.Location))
        {
            var y = DarkTheme.TitleBarHeight + DarkTheme.S(30);
            int itemH = DarkTheme.S(26);
            int stepH = DarkTheme.S(30);

            foreach (var fav in _favorites.Favorites)
            {
                if (new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH).Contains(e.Location))
                {
                    AddFavoriteToPlaylist(fav);
                    return;
                }
                y += stepH;
            }

            if (_favorites.Favorites.Count == 0) y += DarkTheme.S(46);
            y += DarkTheme.S(36);

            if (new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH).Contains(e.Location))
            {
                _master.Settings.OutputDevices.Clear();
                _master.Save();
                _audio.SetDevices(new List<string>());
                _bgAudio.SetDeviceId(-1);
                Invalidate();
                return;
            }
            y += stepH;

            foreach (var d in _devices.GetDevices())
            {
                if (new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH).Contains(e.Location))
                {
                    var sel = _master.Settings.OutputDevices;
                    if (sel.Contains(d)) sel.Remove(d); else sel.Add(d);
                    _master.Save();
                    _audio.SetDevices(sel.ToList());
                    UpdateBgAudioDevice();
                    Invalidate();
                    return;
                }
                y += stepH;
            }
            return;
        }

        if (RightRect.Contains(e.Location))
        {
            HandleRightPanelClick(e.Location);
            return;
        }

        if (_slidePreviewExpanded && SlidePreviewRect.Contains(e.Location))
        {
            HandleSlidePreviewClick(e.Location);
        }
    }

    private int GetStageRowAt(int y, Rectangle contentRect)
    {
        int rowH = DarkTheme.S(38) + 4;
        int startY = contentRect.Y + 4 - _rightScrollOffset + GetSharedStageSectionHeight();
        if (y < startY) return -1;
        return (y - startY) / rowH;
    }

    private void HandleRightPanelClick(Point p)
    {
        var (btnScreenRect, btnBlackRect, btnPreviewRect) = GetRightTopButtonRects();
        if (btnScreenRect.Contains(p))
        {
            _stageDisplay.SetScreenActive(!_master.Settings.Stage.ScreenEnabled);
            Invalidate();
            return;
        }

        if (btnBlackRect.Contains(p))
        {
            _stageDisplay.SetBlackout(!_stageDisplay.IsBlackout);
            Invalidate();
            return;
        }

        if (btnPreviewRect.Contains(p))
        {
            ToggleSlidePreview();
            return;
        }

        var (btnDefRect, btnAddR, btnClrR, btnPrevMedia, btnStopMedia, btnNextMedia) = GetRightActionButtonRects();
        if (btnDefRect.Contains(p))
        {
            using var ofd = new OpenFileDialog
            {
                Title = Loc.Get("Settings_DefaultSlide"),
                Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp|All Files|*.*"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                var cached = _cache.CacheFile(ofd.FileName, isFavorite: true);
                _master.Settings.Stage.DefaultSlidePath = cached;
                SyncActiveProfileFromRuntime();
                if (_master.Settings.Stage.ActiveMediaIndex < 0)
                    _stageDisplay.ShowDefaultOrBlank();
                Invalidate();
            }
            return;
        }

        if (btnAddR.Contains(p))
        {
            using var ofd = new OpenFileDialog
            {
                Title = Loc.Get("Stage_AddMedia"),
                Filter = "All Supported|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.gif;*.mp4;*.wmv;*.avi;*.mkv;*.mov;*.webm;*.pptx;*.ppt;*.odp;*.pdf|All Files|*.*",
                Multiselect = true
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
                HandleRightSideDrop(ofd.FileNames);
            return;
        }

        if (btnClrR.Contains(p))
        {
            _master.Settings.Stage.MediaItems.Clear();
            _master.Settings.Stage.ActiveMediaIndex = -1;
            SyncActiveProfileFromRuntime();
            _stageDisplay.StopAndShowDefault(withTransition: true);
            Invalidate();
            return;
        }

        if (btnPrevMedia.Contains(p)) { ActivatePrevMediaItem(); return; }
        if (btnStopMedia.Contains(p)) { StopStageMedia(); return; }
        if (btnNextMedia.Contains(p)) { ActivateNextMediaItem(); return; }

        var contentRect = GetRightListContentRect();
        if (!contentRect.Contains(p)) return;

        var shared = _master.Settings.StageFavorites;
        int y = contentRect.Y + 4 - _rightScrollOffset;

        if (shared.Count > 0)
        {
            y += DarkTheme.S(20);
            int sRowH = DarkTheme.S(32);
            for (int i = 0; i < shared.Count; i++)
            {
                var itemR = new Rectangle(contentRect.X, y, contentRect.Width, sRowH);
                if (itemR.Contains(p))
                {
                    var unpinR = new Rectangle(itemR.Right - DarkTheme.S(26), y, DarkTheme.S(26), sRowH);
                    if (unpinR.Contains(p))
                    {
                        ToggleStageFavorite(shared[i]);
                        return;
                    }
                    ActivateSharedStageFavorite(shared[i]);
                    return;
                }
                y += sRowH + 4;
            }
            y += DarkTheme.S(8);
        }

        var items = _master.Settings.Stage.MediaItems;
        int activeIdx = _master.Settings.Stage.ActiveMediaIndex;
        int rowH = DarkTheme.S(38);

        for (int i = 0; i < items.Count; i++)
        {
            var itemR = new Rectangle(contentRect.X, y, contentRect.Width, rowH);
            if (itemR.Contains(p))
            {
                var delR = new Rectangle(itemR.Right - DarkTheme.S(24), y, DarkTheme.S(24), rowH);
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
                    SyncActiveProfileFromRuntime();
                    Invalidate();
                    return;
                }

                if (items[i].Type == StageMediaType.Video)
                {
                    int rx = itemR.Right - DarkTheme.S(22) - DarkTheme.S(82);
                    var loopR = new Rectangle(rx, y + DarkTheme.S(9), DarkTheme.S(78), DarkTheme.S(20));
                    if (loopR.Contains(p))
                    {
                        items[i].Loop = !items[i].Loop;
                        SyncActiveProfileFromRuntime();
                        if (i == activeIdx)
                            _stageDisplay.SetCurrentBgVideoLoop(items[i].Loop);
                        Invalidate();
                        return;
                    }
                }
                else if (items[i].Type == StageMediaType.Image)
                {
                    int starX = itemR.Right - DarkTheme.S(22) - DarkTheme.S(24);
                    var starR = new Rectangle(starX, y + DarkTheme.S(6), DarkTheme.S(24), DarkTheme.S(26));
                    if (starR.Contains(p))
                    {
                        var resolved = _cache.ResolvePath(items[i].FilePath);
                        if (resolved.Equals(_cache.ResolvePath(_master.Settings.Stage.DefaultSlidePath), StringComparison.OrdinalIgnoreCase))
                            _master.Settings.Stage.DefaultSlidePath = "";
                        else
                            _master.Settings.Stage.DefaultSlidePath = _cache.SetFavorite(resolved, true);
                        SyncActiveProfileFromRuntime();
                        Invalidate();
                        return;
                    }

                    int favX = starX - DarkTheme.S(24);
                    var favR = new Rectangle(favX, y + DarkTheme.S(6), DarkTheme.S(24), DarkTheme.S(26));
                    if (favR.Contains(p))
                    {
                        ToggleStageFavorite(items[i]);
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

        var hdrY = r.Y + DarkTheme.S(8);
        int rx = r.Right - DarkTheme.S(26);
        if (new Rectangle(rx, hdrY, DarkTheme.S(24), DarkTheme.S(24)).Contains(p))
        {
            ToggleSlidePreview();
            return;
        }

        if (_presentation.SlideCount > 0)
        {
            rx -= DarkTheme.S(34);
            if (new Rectangle(rx, hdrY + 2, DarkTheme.S(28), DarkTheme.S(24)).Contains(p))
            {
                if (_stageDisplay.IsPriorityVideoActive) { _stageDisplay.StopPriorityVideo(); _playingIndex = -1; CheckResumeBgAfterSound(); }
                if (_presentation.NextSlide())
                {
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                    Invalidate();
                }
                return;
            }

            rx -= DarkTheme.S(74) + DarkTheme.S(32);
            if (new Rectangle(rx, hdrY + 2, DarkTheme.S(28), DarkTheme.S(24)).Contains(p))
            {
                if (_stageDisplay.IsPriorityVideoActive) { _stageDisplay.StopPriorityVideo(); _playingIndex = -1; CheckResumeBgAfterSound(); }
                if (_presentation.PrevSlide())
                {
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                    Invalidate();
                }
                return;
            }
        }

        var contentR = new Rectangle(r.X + DarkTheme.S(8), hdrY + DarkTheme.S(34), r.Width - DarkTheme.S(16), Math.Max(40, r.Height - DarkTheme.S(48)));
        if (!contentR.Contains(p)) return;

        if (_presentation.SlideCount == 0)
        {
            if (new Rectangle(contentR.X + 12, contentR.Y + 72, DarkTheme.S(170), DarkTheme.S(32)).Contains(p))
            {
                using var ofd = new OpenFileDialog { Filter = "Presentations & PDF|*.pptx;*.ppt;*.odp;*.pdf|All Files|*.*" };
                if (ofd.ShowDialog(this) == DialogResult.OK)
                    HandleRightSideDrop(new[] { ofd.FileName });
            }
            return;
        }

        int cols = 2;
        int gap = DarkTheme.S(8);
        int cardW = Math.Max(DarkTheme.S(120), (contentR.Width - gap * (cols - 1)) / cols);
        int cardH = (int)(cardW * 9.0 / 16.0) + DarkTheme.S(24);
        int y = contentR.Y + 4 - _slidePreviewScroll;

        for (int i = 0; i < _presentation.SlideCount; i++)
        {
            int col = i % cols;
            int row = i / cols;
            var cardR = new Rectangle(contentR.X + col * (cardW + gap), y + row * (cardH + gap), cardW, cardH);
            if (cardR.Contains(p))
            {
                _presentation.CurrentSlideIndex = i;
                _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                Invalidate();
                return;
            }
        }
    }

    private int GetRowAt(int y)
    {
        var hdrH = DarkTheme.S(24);
        var rowY = PlaylistRect.Y + DarkTheme.S(4) + hdrH + 4;
        return (y - rowY + _scrollOffset) / RowHeight;
    }

    private int GetColumnAt(int x)
    {
        var cw = GetPlaylistColumnWidths(PlaylistRect.Width);
        var cx = PlaylistRect.X + DarkTheme.Padding;
        for (int i = 0; i < cw.Length; i++)
        {
            if (x >= cx && x < cx + cw[i]) return i;
            cx += cw[i];
        }
        return -1;
    }

    private Rectangle GetCellRect(int row, int col)
    {
        var cw = GetPlaylistColumnWidths(PlaylistRect.Width);
        int x = PlaylistRect.X + DarkTheme.Padding;
        for (int i = 0; i < col; i++) x += cw[i];
        int hdrH = DarkTheme.S(24);
        int y = PlaylistRect.Y + DarkTheme.S(4) + hdrH + 4 - _scrollOffset + row * RowHeight;
        return new Rectangle(x, y, cw[col], RowHeight);
    }

    private void ToggleProperty(int index, int col)
    {
        if (index < 0 || index >= _playlist.Count) return;
        var track = _playlist.Tracks[index];
        switch (col)
        {
            case 4:
                track.Loop = !track.Loop;
                if (index == _playingIndex && !track.IsVideo) _audio.SetLoop(track.Loop);
                break;
            case 5:
                track.Crossfade = !track.Crossfade;
                break;
            case 6:
                track.FadeDuration = track.FadeDuration >= 5.0 ? 1.0 : track.FadeDuration + 1.0;
                break;
        }
        _playlist.NotifyChanged();
    }

    private void OnMouseWheel(object? sender, MouseEventArgs e)
    {
        if (TitleRect.Contains(e.Location))
        {
            var (tabs, prevR, _, _, _) = GetProfileBarLayout();
            if (!prevR.IsEmpty && tabs.Count > 0)
            {
                int delta = e.Delta > 0 ? -1 : 1;
                int maxOff = Math.Max(0, _master.Settings.Profiles.Count - tabs.Count);
                _profileTabOffset = Math.Clamp(_profileTabOffset + delta, 0, maxOff);
                Invalidate();
            }
            return;
        }
        if (PlaylistRect.Contains(e.Location))
        {
            _scrollOffset -= e.Delta / 120 * RowHeight;
            ClampScroll();
            Invalidate();
        }
        else if (_slidePreviewExpanded && SlidePreviewRect.Contains(e.Location))
        {
            _slidePreviewScroll = Math.Max(0, _slidePreviewScroll - e.Delta / 120 * DarkTheme.S(45));
            Invalidate();
        }
        else if (RightRect.Contains(e.Location))
        {
            _rightScrollOffset = Math.Max(0, _rightScrollOffset - e.Delta / 120 * DarkTheme.S(40));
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
                _audio.MasterVolume = Math.Min(1.0, _audio.MasterVolume + 0.05);
                if (_stageDisplay.IsPriorityVideoActive && ActivePlayingTrack != null)
                    _stageDisplay.SetPriorityVideoVolume(ActivePlayingTrack.Volume * _audio.MasterVolume);
                Invalidate();
                break;
            case Keys.OemMinus:
            case Keys.Subtract:
                _audio.MasterVolume = Math.Max(0, _audio.MasterVolume - 0.05);
                if (_stageDisplay.IsPriorityVideoActive && ActivePlayingTrack != null)
                    _stageDisplay.SetPriorityVideoVolume(ActivePlayingTrack.Volume * _audio.MasterVolume);
                Invalidate();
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
            case Keys.D1 when e.Control: SwitchProfileByIndex(0); break;
            case Keys.D2 when e.Control: SwitchProfileByIndex(1); break;
            case Keys.D3 when e.Control: SwitchProfileByIndex(2); break;
            case Keys.D4 when e.Control: SwitchProfileByIndex(3); break;
            case Keys.D5 when e.Control: SwitchProfileByIndex(4); break;
            case Keys.D6 when e.Control: SwitchProfileByIndex(5); break;
            case Keys.D7 when e.Control: SwitchProfileByIndex(6); break;
            case Keys.D8 when e.Control: SwitchProfileByIndex(7); break;
            case Keys.D9 when e.Control: SwitchProfileByIndex(8); break;
            case Keys.PageDown:
                if (_stageDisplay.IsPriorityVideoActive) { _stageDisplay.StopPriorityVideo(); _playingIndex = -1; CheckResumeBgAfterSound(); }
                if (_presentation.NextSlide())
                {
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                    Invalidate();
                }
                break;
            case Keys.PageUp:
                if (_stageDisplay.IsPriorityVideoActive) { _stageDisplay.StopPriorityVideo(); _playingIndex = -1; CheckResumeBgAfterSound(); }
                if (_presentation.PrevSlide())
                {
                    _stageDisplay.ShowSlide(_presentation.CurrentSlidePath, withTransition: true);
                    Invalidate();
                }
                break;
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
                int b = 8;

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
                var (_, _, _, _, rightStart) = GetTitleButtonRects();
                if (p.X >= rightStart)
                {
                    m.Result = (IntPtr)HTCLIENT;
                    return;
                }

                var (_, _, _, _, totalProfileArea) = GetProfileBarLayout();
                if (!totalProfileArea.IsEmpty && totalProfileArea.Contains(p))
                {
                    m.Result = (IntPtr)HTCLIENT;
                    return;
                }

                m.Result = (IntPtr)HTCAPTION;
                return;
            }
            return;
        }

        base.WndProc(ref m);
    }
}
