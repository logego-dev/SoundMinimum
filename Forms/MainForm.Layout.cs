using SoundMinimum.Models;
using SoundMinimum.Themes;

namespace SoundMinimum.Forms;

public partial class MainForm
{
    private string _lastTooltipText = "";

    // Unified TitleBar Geometry (shared across Paint, Input, WndProc, and Tooltips)
    private (Rectangle Settings, Rectangle Min, Rectangle Max, Rectangle Close, int RightButtonsStart) GetTitleButtonRects()
    {
        var cx = ClientSize.Width - DarkTheme.S(10);
        int bh = TitleRect.Height - DarkTheme.S(12);
        int by = DarkTheme.S(6);
        int btnW = DarkTheme.S(30);
        int gap = DarkTheme.S(4);

        var closeR = new Rectangle(cx - btnW, by, btnW, bh);
        var maxR = new Rectangle(cx - (btnW * 2 + gap), by, btnW, bh);
        var minR = new Rectangle(cx - (btnW * 3 + gap * 2), by, btnW, bh);
        var setR = new Rectangle(cx - (btnW * 4 + gap * 3), by, btnW, bh);
        int rightStart = setR.Left - DarkTheme.S(8);
        return (setR, minR, maxR, closeR, rightStart);
    }

    private Rectangle[] GetProfileTabRects()
    {
        var (_, _, _, _, rightStart) = GetTitleButtonRects();
        int profStartX = DarkTheme.S(230);
        int profAreaW = rightStart - profStartX;
        if (profAreaW <= DarkTheme.S(160)) return Array.Empty<Rectangle>();

        int bh = TitleRect.Height - DarkTheme.S(12);
        int by = DarkTheme.S(6);
        int gap = DarkTheme.S(6);
        int tabW = Math.Clamp((profAreaW - gap * 3) / 4, DarkTheme.S(55), DarkTheme.S(130));
        var tabs = new Rectangle[4];
        for (int i = 0; i < 4; i++)
            tabs[i] = new Rectangle(profStartX + i * (tabW + gap), by, tabW, bh);
        return tabs;
    }

    // Unified Right Stage Panel Geometry
    private (Rectangle Screen, Rectangle Blackout, Rectangle Slides) GetRightTopButtonRects()
    {
        var r = RightRect;
        var topY = r.Y + DarkTheme.S(8);
        int gap = DarkTheme.S(6);
        int btnW = Math.Max(DarkTheme.S(58), (r.Width - DarkTheme.S(16) - gap * 2) / 3);
        int btnH = DarkTheme.S(28);

        var screenR = new Rectangle(r.X + DarkTheme.S(8), topY, btnW, btnH);
        var blackR = new Rectangle(screenR.Right + gap, topY, btnW, btnH);
        var slidesR = new Rectangle(blackR.Right + gap, topY, Math.Max(DarkTheme.S(58), r.Right - DarkTheme.S(8) - blackR.Right - gap), btnH);
        return (screenR, blackR, slidesR);
    }

    private Rectangle GetRightMiniPreviewRect()
    {
        var r = RightRect;
        var (screenR, _, _) = GetRightTopButtonRects();
        int previewY = screenR.Bottom + DarkTheme.S(8);
        int previewW = Math.Min(r.Width - DarkTheme.S(16), DarkTheme.S(240));
        int previewH = Math.Max(DarkTheme.S(78), (int)(previewW * 9.0 / 16.0));
        return new Rectangle(r.X + (r.Width - previewW) / 2, previewY, previewW, previewH);
    }

    private (Rectangle Default, Rectangle Add, Rectangle Clear, Rectangle Prev, Rectangle Stop, Rectangle Next) GetRightActionButtonRects()
    {
        var r = RightRect;
        var mini = GetRightMiniPreviewRect();
        int actY = mini.Bottom + DarkTheme.S(8);
        int actH = DarkTheme.S(26);
        int gap = DarkTheme.S(4);

        int avail = r.Width - DarkTheme.S(16);
        int[] baseW = { 76, 72, 62, 28, 30, 28 };
        int sumBase = baseW.Sum() + gap * (baseW.Length - 1);
        double ratio = sumBase > avail && avail > 120 ? (double)avail / sumBase : 1.0;

        int x = r.X + DarkTheme.S(8);
        var rects = new Rectangle[baseW.Length];
        for (int i = 0; i < baseW.Length; i++)
        {
            int w = Math.Max(DarkTheme.S(22), (int)Math.Round(DarkTheme.S(baseW[i]) * ratio));
            rects[i] = new Rectangle(x, actY, w, actH);
            x += w + gap;
        }
        return (rects[0], rects[1], rects[2], rects[3], rects[4], rects[5]);
    }

    private Rectangle GetRightListContentRect()
    {
        var r = RightRect;
        var (defR, _, _, _, _, _) = GetRightActionButtonRects();
        var statY = r.Bottom - DarkTheme.S(28);
        var contentTop = defR.Bottom + DarkTheme.S(6);
        return new Rectangle(r.X + DarkTheme.S(8), contentTop, r.Width - DarkTheme.S(16), Math.Max(40, statY - contentTop - DarkTheme.S(6)));
    }

    // Unified Background Music Bar Geometry
    private (Rectangle Edit, Rectangle Play, Rectangle Next, Rectangle Prev, Rectangle VolPlus, Rectangle VolText, Rectangle VolMinus, Rectangle Progress) GetBgControlRects()
    {
        var r = BgRect;
        var br = r.Right - DarkTheme.S(8);
        var btnY = r.Y + DarkTheme.S(5);
        int btnH = DarkTheme.S(22);

        var editR = new Rectangle(br - DarkTheme.S(60), btnY, DarkTheme.S(60), btnH);
        var playR = new Rectangle(br - DarkTheme.S(92), btnY, DarkTheme.S(28), btnH);
        var nextR = new Rectangle(br - DarkTheme.S(118), btnY, DarkTheme.S(22), btnH);
        var prevR = new Rectangle(br - DarkTheme.S(144), btnY, DarkTheme.S(22), btnH);
        var volPlusR = new Rectangle(br - DarkTheme.S(168), btnY, DarkTheme.S(20), btnH);
        var volTextR = new Rectangle(br - DarkTheme.S(208), btnY, DarkTheme.S(38), btnH);
        var volMinusR = new Rectangle(br - DarkTheme.S(230), btnY, DarkTheme.S(20), btnH);

        var pw = Math.Max(40, r.Width - DarkTheme.S(165));
        var progR = new Rectangle(r.X + DarkTheme.S(12), r.Y + DarkTheme.S(34), pw, DarkTheme.S(8));
        return (editR, playR, nextR, prevR, volPlusR, volTextR, volMinusR, progR);
    }

    // Unified Transport Geometry
    private (Rectangle Prev, Rectangle Play, Rectangle Stop, Rectangle Next, Rectangle MasterVol, Rectangle Auto) GetTransportControlRects()
    {
        var rect = TransportRect;
        int bx = rect.X + DarkTheme.S(10);
        int bw = DarkTheme.S(32);
        int bh = rect.Height - DarkTheme.S(12);
        int by = rect.Y + DarkTheme.S(6);
        int gap = DarkTheme.S(4);

        var rPrev = new Rectangle(bx, by, bw, bh); bx += bw + gap;
        var rPlay = new Rectangle(bx, by, bw, bh); bx += bw + gap;
        var rStop = new Rectangle(bx, by, bw, bh); bx += bw + gap;
        var rNext = new Rectangle(bx, by, bw, bh);

        int rx = rect.Right - DarkTheme.S(10);
        var autoR = new Rectangle(rx - DarkTheme.S(64), rect.Y + DarkTheme.S(11), DarkTheme.S(64), DarkTheme.S(22));
        int mvolW = Math.Min(DarkTheme.S(115), Math.Max(DarkTheme.S(60), rect.Width - DarkTheme.S(360)));
        int mvolX = autoR.Left - DarkTheme.S(10) - mvolW;
        var mvolR = new Rectangle(mvolX, rect.Y + DarkTheme.S(13), mvolW, DarkTheme.S(18));

        return (rPrev, rPlay, rStop, rNext, mvolR, autoR);
    }

    private void UpdateHoverTooltip(Point p)
    {
        if (!_master.Settings.ShowTooltips || _dragSplitter || _dragVolume || _dragMainProgress || _dragBgProgress)
        {
            ClearHoverTooltip();
            return;
        }

        string tip = GetTooltipAt(p);
        if (!string.Equals(tip, _lastTooltipText, StringComparison.Ordinal))
        {
            _lastTooltipText = tip;
            _toolTip.SetToolTip(this, tip);
        }
    }

    private void ClearHoverTooltip()
    {
        if (!string.IsNullOrEmpty(_lastTooltipText))
        {
            _lastTooltipText = "";
            _toolTip.SetToolTip(this, "");
        }
    }

    private string GetTooltipAt(Point p)
    {
        if (TitleRect.Contains(p))
        {
            var (setR, minR, maxR, closeR, _) = GetTitleButtonRects();
            if (closeR.Contains(p)) return Loc.GetTooltip("Tip_CloseBtn");
            if (maxR.Contains(p)) return Loc.GetTooltip("Tip_MaxBtn");
            if (minR.Contains(p)) return Loc.GetTooltip("Tip_MinBtn");
            if (setR.Contains(p)) return Loc.GetTooltip("Tip_SettingsBtn");

            var tabs = GetProfileTabRects();
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i].Contains(p)) return Loc.GetTooltip("Tip_ProfileTab", i + 1);
            }
            return "";
        }

        if (ToolbarRect.Contains(p))
        {
            var rects = GetToolbarButtonRects();
            string[] keys = { "Tip_TbAdd", "Tip_TbDel", "Tip_TbUp", "Tip_TbDn", "Tip_TbClear", "Tip_TbProject", "Tip_TbSettings" };
            for (int i = 0; i < rects.Length; i++)
            {
                if (rects[i].Contains(p)) return Loc.GetTooltip(keys[i]);
            }
            return "";
        }

        if (FavRect.Contains(p))
        {
            var y = DarkTheme.TitleBarHeight + DarkTheme.S(30);
            int itemH = DarkTheme.S(26);
            int stepH = DarkTheme.S(30);

            foreach (var fav in _favorites.Favorites)
            {
                if (new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH).Contains(p))
                    return Loc.GetTooltip("Tip_FavItem", fav.DisplayName);
                y += stepH;
            }

            if (_favorites.Favorites.Count == 0) y += DarkTheme.S(46);
            y += DarkTheme.S(36);

            if (new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH).Contains(p))
                return Loc.GetTooltip("Tip_DevDefault");
            y += stepH;

            foreach (var d in _devices.GetDevices())
            {
                if (new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH).Contains(p))
                    return Loc.GetTooltip("Tip_DevItem", d);
                y += stepH;
            }
            return "";
        }

        if (PlaylistRect.Contains(p))
        {
            int hdrBottom = PlaylistRect.Y + DarkTheme.S(4) + DarkTheme.S(24) + 4;
            if (p.Y < hdrBottom) return "";

            int row = GetRowAt(p.Y);
            if (row < 0 || row >= _playlist.Count) return "";

            int col = GetColumnAt(p.X);
            var t = _playlist.Tracks[row];
            return col switch
            {
                2 => Loc.GetTooltip("Tip_TrackVol", Math.Round(t.Volume * 100)),
                3 => Loc.GetTooltip("Tip_TrackTrim"),
                4 => Loc.GetTooltip("Tip_TrackLoop"),
                5 => Loc.GetTooltip("Tip_TrackXfd"),
                6 => Loc.GetTooltip("Tip_TrackFade"),
                7 => Loc.GetTooltip("Tip_TrackFav"),
                _ => Loc.GetTooltip("Tip_TrackRow")
            };
        }

        if (NowPlayingRect.Contains(p) && _playingIndex >= 0 && _playingIndex < _playlist.Count)
        {
            var t = _playlist.Tracks[_playingIndex];
            bool isVid = t.IsVideo && _stageDisplay.IsPriorityVideoActive;
            double totDur = isVid ? _stageDisplay.PriorityVideoDuration : _audio.TotalDuration;
            var progR = GetMainProgressRect();
            var hitR = new Rectangle(progR.X, progR.Y - 6, progR.Width, progR.Height + 12);
            if (totDur > 0 && hitR.Contains(p))
            {
                double ratio = Math.Clamp((double)(p.X - progR.X) / progR.Width, 0, 1);
                return Loc.GetTooltip("Tip_MainProgress", FormatTime(ratio * totDur));
            }
            return "";
        }

        if (TransportRect.Contains(p))
        {
            var (rPrev, rPlay, rStop, rNext, mvolR, autoR) = GetTransportControlRects();
            if (rPrev.Contains(p)) return Loc.GetTooltip("Tip_TpPrev");
            if (rPlay.Contains(p)) return Loc.GetTooltip("Tip_TpPlay");
            if (rStop.Contains(p)) return Loc.GetTooltip("Tip_TpStop");
            if (rNext.Contains(p)) return Loc.GetTooltip("Tip_TpNext");
            if (mvolR.Contains(p)) return Loc.GetTooltip("Tip_MasterVol", Math.Round(_audio.MasterVolume * 100));
            if (autoR.Contains(p)) return Loc.GetTooltip("Tip_AutoPlay");
            return "";
        }

        if (BgRect.Contains(p))
        {
            var (editR, playR, nextR, prevR, volPlusR, _, volMinusR, progR) = GetBgControlRects();
            if (editR.Contains(p)) return Loc.GetTooltip("Tip_BgEdit");
            if (playR.Contains(p)) return Loc.GetTooltip("Tip_BgPlay");
            if (nextR.Contains(p)) return Loc.GetTooltip("Tip_BgNext");
            if (prevR.Contains(p)) return Loc.GetTooltip("Tip_BgPrev");
            if (volPlusR.Contains(p)) return Loc.GetTooltip("Tip_BgVolUp");
            if (volMinusR.Contains(p)) return Loc.GetTooltip("Tip_BgVolDown");
            var hitR = new Rectangle(progR.X, progR.Y - 6, progR.Width, progR.Height + 12);
            if (hitR.Contains(p)) return Loc.GetTooltip("Tip_BgProgress");
            return "";
        }

        if (RightRect.Contains(p))
        {
            var (screenR, blackR, slidesR) = GetRightTopButtonRects();
            if (screenR.Contains(p)) return Loc.GetTooltip("Tip_StageScreen");
            if (blackR.Contains(p)) return Loc.GetTooltip("Tip_StageBlackout");
            if (slidesR.Contains(p)) return Loc.GetTooltip("Tip_StageSlides");

            if (GetRightMiniPreviewRect().Contains(p))
                return Loc.GetTooltip("Tip_StageMiniPreview");

            var (defR, addR, clrR, prevR, stopR, nextR) = GetRightActionButtonRects();
            if (defR.Contains(p)) return Loc.GetTooltip("Tip_StageDefault");
            if (addR.Contains(p)) return Loc.GetTooltip("Tip_StageAdd");
            if (clrR.Contains(p)) return Loc.GetTooltip("Tip_StageClear");
            if (prevR.Contains(p)) return Loc.GetTooltip("Tip_StagePrev");
            if (stopR.Contains(p)) return Loc.GetTooltip("Tip_StageStop");
            if (nextR.Contains(p)) return Loc.GetTooltip("Tip_StageNext");

            var contentRect = GetRightListContentRect();
            if (contentRect.Contains(p))
            {
                var items = _master.Settings.Stage.MediaItems;
                int y = contentRect.Y + 4 - _rightScrollOffset;
                int rowH = DarkTheme.S(38);
                for (int i = 0; i < items.Count; i++)
                {
                    var itemR = new Rectangle(contentRect.X, y, contentRect.Width, rowH);
                    if (itemR.Contains(p))
                    {
                        var delR = new Rectangle(itemR.Right - DarkTheme.S(24), y, DarkTheme.S(24), rowH);
                        if (delR.Contains(p)) return Loc.GetTooltip("Tip_StageDelete");

                        if (items[i].Type == StageMediaType.Video)
                        {
                            int rx = itemR.Right - DarkTheme.S(22) - DarkTheme.S(82);
                            if (new Rectangle(rx, y + DarkTheme.S(9), DarkTheme.S(78), DarkTheme.S(20)).Contains(p))
                                return Loc.GetTooltip("Tip_StageLoop");
                        }
                        else if (items[i].Type == StageMediaType.Image)
                        {
                            int rx = itemR.Right - DarkTheme.S(22) - DarkTheme.S(24);
                            if (new Rectangle(rx, y + DarkTheme.S(6), DarkTheme.S(24), DarkTheme.S(26)).Contains(p))
                                return Loc.GetTooltip("Tip_StageStar");
                        }
                        return Loc.GetTooltip("Tip_StageItem", items[i].DisplayName);
                    }
                    y += rowH + 4;
                }
            }
            return "";
        }

        if (_slidePreviewExpanded && SlidePreviewRect.Contains(p))
        {
            var r = SlidePreviewRect;
            var hdrY = r.Y + DarkTheme.S(8);
            int rx = r.Right - DarkTheme.S(26);
            if (new Rectangle(rx, hdrY, DarkTheme.S(24), DarkTheme.S(24)).Contains(p))
                return Loc.GetTooltip("Tip_SlideClose");

            if (_presentation.SlideCount > 0)
            {
                rx -= DarkTheme.S(34);
                if (new Rectangle(rx, hdrY + 2, DarkTheme.S(28), DarkTheme.S(24)).Contains(p))
                    return Loc.GetTooltip("Tip_SlideNext");
                rx -= DarkTheme.S(74) + DarkTheme.S(32);
                if (new Rectangle(rx, hdrY + 2, DarkTheme.S(28), DarkTheme.S(24)).Contains(p))
                    return Loc.GetTooltip("Tip_SlidePrev");
            }

            var contentR = new Rectangle(r.X + DarkTheme.S(8), hdrY + DarkTheme.S(34), r.Width - DarkTheme.S(16), Math.Max(40, r.Height - DarkTheme.S(48)));
            if (contentR.Contains(p) && _presentation.SlideCount > 0)
            {
                int cols = 2;
                int gap = DarkTheme.S(8);
                int cardW = Math.Max(DarkTheme.S(120), (contentR.Width - gap * (cols - 1)) / cols);
                int cardH = (int)(cardW * 9.0 / 16.0) + DarkTheme.S(24);
                int y = contentR.Y + 4 - _slidePreviewScroll;
                for (int i = 0; i < _presentation.SlideCount; i++)
                {
                    var cardR = new Rectangle(contentR.X + (i % cols) * (cardW + gap), y + (i / cols) * (cardH + gap), cardW, cardH);
                    if (cardR.Contains(p)) return Loc.GetTooltip("Tip_SlideCard", i + 1);
                }
            }
        }

        return "";
    }
}
