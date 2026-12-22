using System.Drawing;
using System.Drawing.Drawing2D;
using SoundMinimum.Models;
using SoundMinimum.Themes;

namespace SoundMinimum.Forms;

public partial class MainForm
{
    private void OnMainPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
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
            DrawSlidePreviewPanel(g);
    }

    private void DrawTitleBar(Graphics g)
    {
        using var bg = new SolidBrush(DarkTheme.BgTitleBar);
        g.FillRectangle(bg, TitleRect);

        var (setR, minR, maxR, closeR, _) = GetTitleButtonRects();
        var (tabs, prevR, nextR, addR, totalProfileArea) = GetProfileBarLayout();
        int titleX = DarkTheme.S(12);
        int maxTitleW = !totalProfileArea.IsEmpty ? totalProfileArea.Left - titleX - DarkTheme.S(10) : setR.Left - titleX - DarkTheme.S(10);

        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var sfTitle = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(_appTitle, DarkTheme.FontTitle, accent, new RectangleF(titleX, 0, Math.Max(60, maxTitleW), TitleRect.Height), sfTitle);

        EnsureProfiles();
        if (tabs.Count > 0)
        {
            using var activeBg = new SolidBrush(Color.FromArgb(32, 90, 55));
            using var activePen = new Pen(Color.FromArgb(60, 205, 115), 1.5f);
            using var normalBg = new SolidBrush(DarkTheme.BgInput);
            using var normalPen = new Pen(DarkTheme.BorderColor);
            using var dimText = new SolidBrush(DarkTheme.FgDim);
            using var whiteText = new SolidBrush(Color.White);
            using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

            if (!prevR.IsEmpty)
            {
                bool canPrev = _profileTabOffset > 0;
                using var pBg = new SolidBrush(canPrev && prevR.Contains(_hoverPos) ? DarkTheme.BgHover : DarkTheme.BgInput);
                g.FillRoundedRect(pBg, prevR, 4);
                g.DrawRoundedRect(normalPen, prevR, 4);
                g.DrawString("‹", DarkTheme.FontBold, canPrev ? whiteText : dimText, prevR, sfCenter);
            }

            foreach (var (pIdx, tabR) in tabs)
            {
                if (pIdx < 0 || pIdx >= _master.Settings.Profiles.Count) continue;
                var p = _master.Settings.Profiles[pIdx];
                bool isActive = p.Id == _master.Settings.ActiveProfileId;
                bool isHover = tabR.Contains(_hoverPos);

                if (isHover && !isActive)
                {
                    using var hoverBg = new SolidBrush(DarkTheme.BgHover);
                    g.FillRoundedRect(hoverBg, tabR, 4);
                }
                else
                {
                    g.FillRoundedRect(isActive ? activeBg : normalBg, tabR, 4);
                }
                g.DrawRoundedRect(isActive ? activePen : normalPen, tabR, 4);

                g.DrawString($"#{pIdx + 1} {p.Name}", isActive ? DarkTheme.FontBold : DarkTheme.FontSmall, isActive ? whiteText : dimText, tabR, sfCenter);
            }

            if (!nextR.IsEmpty)
            {
                bool canNext = _profileTabOffset + tabs.Count < _master.Settings.Profiles.Count;
                using var nBg = new SolidBrush(canNext && nextR.Contains(_hoverPos) ? DarkTheme.BgHover : DarkTheme.BgInput);
                g.FillRoundedRect(nBg, nextR, 4);
                g.DrawRoundedRect(normalPen, nextR, 4);
                g.DrawString("›", DarkTheme.FontBold, canNext ? whiteText : dimText, nextR, sfCenter);
            }

            if (!addR.IsEmpty)
            {
                bool addHover = addR.Contains(_hoverPos);
                using var aBg = new SolidBrush(addHover ? DarkTheme.BgHover : DarkTheme.BgInput);
                using var aPen = new Pen(addHover ? DarkTheme.FgAccent : DarkTheme.BorderColor);
                g.FillRoundedRect(aBg, addR, 4);
                g.DrawRoundedRect(aPen, addR, 4);
                g.DrawString("+", DarkTheme.FontBold, accent, addR, sfCenter);
            }
        }

        DrawTitleBtn(g, closeR, "✕", DarkTheme.FgRed);
        string maxSymbol = WindowState == FormWindowState.Maximized ? "❐" : "□";
        DrawTitleBtn(g, maxR, maxSymbol, DarkTheme.FgDim);
        DrawTitleBtn(g, minR, "─", DarkTheme.FgDim);
        DrawTitleBtn(g, setR, "⚙", DarkTheme.FgAccent);
    }

    private void DrawTitleBtn(Graphics g, Rectangle r, string text, Color fg)
    {
        if (r.Contains(_hoverPos))
        {
            using var hBg = new SolidBrush(DarkTheme.BgHover);
            g.FillRoundedRect(hBg, r, 4);
        }
        using var brush = new SolidBrush(fg);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, DarkTheme.FontNormal, brush, r, sf);
    }

    private void DrawFavPanel(Graphics g)
    {
        using var bg = new SolidBrush(DarkTheme.BgFavPanel);
        g.FillRectangle(bg, FavRect);
        using var border = new Pen(DarkTheme.BorderColor);
        g.DrawLine(border, FavRect.Right, FavRect.Top, FavRect.Right, FavRect.Bottom);

        var y = DarkTheme.TitleBarHeight + DarkTheme.S(10);
        int itemH = DarkTheme.S(26);
        int stepH = DarkTheme.S(30);
        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var fg = new SolidBrush(DarkTheme.FgText);
        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var sfEll = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

        g.DrawString(Loc.Get("Favorites_Header"), DarkTheme.FontSmall, dim, DarkTheme.S(10), y);
        y += DarkTheme.S(20);

        foreach (var fav in _favorites.Favorites)
        {
            var rect = new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH);
            using var favBg = new SolidBrush(rect.Contains(_hoverPos) ? DarkTheme.BgHover : DarkTheme.BgInput);
            g.FillRoundedRect(favBg, rect, 4);
            var textRect = new RectangleF(rect.X + DarkTheme.S(6), rect.Y, rect.Width - DarkTheme.S(12), rect.Height);
            g.DrawString("★ " + fav.DisplayName, DarkTheme.FontSmall, fg, textRect, sfEll);
            y += stepH;
        }

        if (_favorites.Favorites.Count == 0)
        {
            g.DrawString(Loc.Get("Favorites_Empty"), DarkTheme.FontSmall, dim, new RectangleF(DarkTheme.S(10), y + 2, FavRect.Width - DarkTheme.S(20), DarkTheme.S(40)));
            y += DarkTheme.S(46);
        }

        y += DarkTheme.S(6);
        using var sep = new Pen(DarkTheme.BorderLight);
        g.DrawLine(sep, DarkTheme.S(8), y, FavRect.Right - DarkTheme.S(8), y);
        y += DarkTheme.S(10);

        g.DrawString(Loc.Get("Devices_Header"), DarkTheme.FontSmall, dim, DarkTheme.S(10), y);
        y += DarkTheme.S(20);

        var allDevs = _devices.GetDevices();
        var selected = _master.Settings.OutputDevices;

        var defR = new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH);
        using var defBg = new SolidBrush(defR.Contains(_hoverPos) ? DarkTheme.BgHover : DarkTheme.BgInput);
        g.FillRoundedRect(defBg, defR, 4);
        g.DrawString(selected.Count == 0 ? "✓ " + Loc.Get("Devices_Default") : "☐ " + Loc.Get("Devices_Default"),
            DarkTheme.FontSmall, selected.Count == 0 ? accent : dim,
            new RectangleF(defR.X + DarkTheme.S(6), defR.Y, defR.Width - DarkTheme.S(12), defR.Height), sfEll);
        y += stepH;

        foreach (var d in allDevs)
        {
            var isOn = selected.Contains(d);
            var devR = new Rectangle(DarkTheme.S(8), y, FavRect.Width - DarkTheme.S(16), itemH);
            using var devBg = new SolidBrush(isOn ? DarkTheme.BgSelected : (devR.Contains(_hoverPos) ? DarkTheme.BgHover : DarkTheme.BgInput));
            g.FillRoundedRect(devBg, devR, 4);
            g.DrawString($"{(isOn ? "✓" : "☐")} {d}", DarkTheme.FontSmall, isOn ? accent : fg,
                new RectangleF(devR.X + DarkTheme.S(6), devR.Y, devR.Width - DarkTheme.S(12), devR.Height), sfEll);
            y += stepH;
        }
    }

    private Rectangle[] GetToolbarButtonRects()
    {
        var x = ToolbarRect.X + DarkTheme.S(6);
        int bh = ToolbarRect.Height - DarkTheme.S(8);
        int by = ToolbarRect.Y + DarkTheme.S(4);
        int gap = DarkTheme.S(4);
        int avail = ToolbarRect.Width - DarkTheme.S(48);
        int[] baseW = { 60, 56, 26, 26, 62, 68, 88 };
        int sumBase = baseW.Sum() + gap * (baseW.Length - 1);
        double ratio = sumBase > avail && avail > 120 ? (double)avail / sumBase : 1.0;
        var rects = new Rectangle[baseW.Length];
        for (int i = 0; i < baseW.Length; i++)
        {
            int w = Math.Max(DarkTheme.S(24), (int)Math.Round(DarkTheme.S(baseW[i]) * ratio));
            rects[i] = new Rectangle(x, by, w, bh);
            x += w + gap;
        }
        return rects;
    }

    private void DrawToolbar(Graphics g)
    {
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, ToolbarRect, DarkTheme.ButtonRadius);

        var rects = GetToolbarButtonRects();
        string[] labels =
        {
            Loc.Get("Toolbar_Add"),
            Loc.Get("Toolbar_Del"),
            "↑",
            "↓",
            Loc.Get("Toolbar_Clear"),
            Loc.Get("Toolbar_Project"),
            "⚙ " + Loc.Get("Toolbar_Settings")
        };

        for (int i = 0; i < rects.Length; i++)
            DrawTbBtn(g, rects[i], labels[i]);

        using var accent = new SolidBrush(DarkTheme.FgAccent);
        if (ToolbarRect.Right - DarkTheme.S(48) > rects[^1].Right + 4)
        {
            g.DrawString($"({_playlist.Count})", DarkTheme.FontSmall, accent, ToolbarRect.Right - DarkTheme.S(42), ToolbarRect.Y + DarkTheme.S(9));
        }
    }

    private void DrawTbBtn(Graphics g, Rectangle r, string text, bool highlight = false)
    {
        bool hover = r.Contains(_hoverPos);
        using var bg = new SolidBrush(hover ? DarkTheme.BgHover : (highlight ? DarkTheme.BgSelected : DarkTheme.BgInput));
        g.FillRoundedRect(bg, r, 4);
        using var pen = new Pen(hover ? DarkTheme.FgAccent : DarkTheme.BorderColor);
        g.DrawRoundedRect(pen, r, 4);
        using var brush = new SolidBrush(DarkTheme.FgText);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        g.DrawString(text, DarkTheme.FontSmall, brush, r, sf);
    }

    private void DrawPlaylist(Graphics g)
    {
        var rect = PlaylistRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, rect, DarkTheme.ButtonRadius);

        var cols = new[]
        {
            Loc.Get("Playlist_ColNum"),
            Loc.Get("Playlist_ColTrack"),
            Loc.Get("Playlist_ColVol"),
            "✂",
            Loc.Get("Playlist_ColLoop"),
            Loc.Get("Playlist_ColXfd"),
            Loc.Get("Playlist_ColFade"),
            Loc.Get("Playlist_ColFav"),
            "⤒"
        };
        var cw = GetPlaylistColumnWidths(rect.Width);
        var x = rect.X + DarkTheme.Padding;
        var hdrY = rect.Y + DarkTheme.S(4);
        int hdrH = DarkTheme.S(24);

        using var hdrBg = new SolidBrush(DarkTheme.BgHeader);
        using var hdrBrush = new SolidBrush(DarkTheme.FgDim);
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 0; i < cols.Length; i++)
        {
            var r = new Rectangle(x, hdrY, cw[i] - 2, hdrH);
            g.FillRoundedRect(hdrBg, r, 3);
            g.DrawString(cols[i], DarkTheme.FontSmall, hdrBrush, r, sfCenter);
            x += cw[i];
        }

        var rowClip = new Rectangle(rect.X, hdrY + hdrH + 4, rect.Width, Math.Max(10, rect.Height - hdrH - 10));
        g.SetClip(rowClip);
        var y = hdrY + hdrH + 4 - _scrollOffset;
        var totW = rect.Width - DarkTheme.Padding * 2;
        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var bright = new SolidBrush(DarkTheme.FgBright);
        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var orange = new SolidBrush(DarkTheme.FgOrange);
        using var vidBrush = new SolidBrush(Color.FromArgb(80, 205, 255));
        using var selBg = new SolidBrush(DarkTheme.BgSelected);
        using var playBg = new SolidBrush(DarkTheme.BgPlaying);

        for (int i = 0; i < _playlist.Tracks.Count; i++)
        {
            if (y + RowHeight < rowClip.Y || y > rowClip.Bottom) { y += RowHeight; continue; }
            var row = new Rectangle(rect.X + DarkTheme.Padding, y, totW, RowHeight - 2);

            var isPlay = i == _playingIndex;
            var isSel = i == _playlist.CurrentIndex;
            if (isPlay) g.FillRoundedRect(playBg, row, 4);
            else if (isSel)
            {
                g.FillRoundedRect(selBg, row, 4);
                using var selPen = new Pen(DarkTheme.FgAccent, 1f);
                g.DrawRoundedRect(selPen, row, 4);
            }

            var cx = rect.X + DarkTheme.Padding;
            var t = _playlist.Tracks[i];

            g.DrawString((i + 1).ToString(), DarkTheme.FontSmall, dim, new RectangleF(cx, y, cw[0], RowHeight), sfCenter);
            cx += cw[0];

            var nm = string.IsNullOrEmpty(t.DisplayName) ? Path.GetFileName(t.FilePath) : t.DisplayName;
            var resolved = _cache.ResolvePath(t.FilePath);
            var exists = File.Exists(resolved);
            var isCached = exists && _cache.IsInsideCache(resolved);

            var nameX = cx + 4;
            var availW = cw[1] - 8;

            if (!exists)
            {
                using var red = new SolidBrush(DarkTheme.FgRed);
                g.DrawString("⚠", DarkTheme.FontSmall, red, nameX, y + DarkTheme.S(8));
                nameX += DarkTheme.S(18);
                availW -= DarkTheme.S(18);
            }
            else if (isCached)
            {
                using var cacheBrush = new SolidBrush(Color.FromArgb(70, 185, 130));
                g.DrawString("✓", DarkTheme.FontSmall, cacheBrush, nameX, y + DarkTheme.S(8));
                nameX += DarkTheme.S(14);
                availW -= DarkTheme.S(14);
            }

            if (t.IsVideo)
            {
                var vidR = new Rectangle(nameX, y + DarkTheme.S(7), DarkTheme.S(34), DarkTheme.S(18));
                bool isAudioOnly = t.AudioOnly;
                using var vBg = new SolidBrush(isAudioOnly ? Color.FromArgb(20, 68, 52) : Color.FromArgb(25, 55, 95));
                using var vPen = new Pen(isAudioOnly ? Color.FromArgb(50, 190, 130) : Color.FromArgb(50, 120, 200));
                using var vFg = new SolidBrush(isAudioOnly ? Color.FromArgb(80, 230, 165) : Color.FromArgb(70, 190, 255));
                g.FillRoundedRect(vBg, vidR, 3);
                g.DrawRoundedRect(vPen, vidR, 3);
                g.DrawString(isAudioOnly ? "MP3" : "VID", DarkTheme.FontSmall, vFg, vidR, sfCenter);
                nameX += DarkTheme.S(38);
                availW -= DarkTheme.S(38);
            }

            using var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            var trackColor = isPlay ? accent : (t.PlayAsVideo ? vidBrush : bright);
            g.DrawString(nm, DarkTheme.FontNormal, trackColor, new RectangleF(nameX, y, Math.Max(20, availW), RowHeight), sf);
            cx += cw[1];

            // Volume cell (25-200%)
            int volPct = (int)Math.Round(t.Volume * 100);
            var volColor = volPct > 100 ? orange : (volPct < 100 ? dim : accent);
            g.DrawString($"{volPct}%", DarkTheme.FontSmall, volColor, new RectangleF(cx, y, cw[2], RowHeight), sfCenter);
            cx += cw[2];

            // Trim cell
            g.DrawString(t.HasTrim ? "✂" : "·", DarkTheme.FontSmall, t.HasTrim ? orange : dim, new RectangleF(cx, y, cw[3], RowHeight), sfCenter);
            cx += cw[3];

            // Loop
            g.DrawString(t.Loop ? "✓" : "☐", DarkTheme.FontSmall, t.Loop ? accent : dim, new RectangleF(cx, y, cw[4], RowHeight), sfCenter);
            cx += cw[4];

            // Crossfade
            g.DrawString(t.Crossfade ? "✓" : "☐", DarkTheme.FontSmall, t.Crossfade ? accent : dim, new RectangleF(cx, y, cw[5], RowHeight), sfCenter);
            cx += cw[5];

            // Fade sec
            g.DrawString(t.Crossfade ? t.FadeDuration.ToString("0.0") : "—", DarkTheme.FontSmall, dim, new RectangleF(cx, y, cw[6], RowHeight), sfCenter);
            cx += cw[6];

            // Favorite
            var fav = _favorites.IsFavorite(resolved);
            g.DrawString(fav ? "★" : "☆", DarkTheme.FontSmall, fav ? orange : dim, new RectangleF(cx, y, cw[7], RowHeight), sfCenter);
            cx += cw[7];

            // Move to top
            var topR = new Rectangle(cx + 2, y + DarkTheme.S(4), cw[8] - 4, RowHeight - DarkTheme.S(10));
            if (i > 0)
            {
                bool topHover = topR.Contains(_hoverPos);
                if (topHover)
                {
                    using var hBg = new SolidBrush(DarkTheme.BgHover);
                    g.FillRoundedRect(hBg, topR, 3);
                }
                g.DrawString("⤒", DarkTheme.FontSmall, topHover ? accent : bright, topR, sfCenter);
            }
            else
            {
                g.DrawString("·", DarkTheme.FontSmall, dim, topR, sfCenter);
            }

            y += RowHeight;
        }

        // Draw reorder insertion line
        if (_isReorderingPlaylist && _dragPlaylistTarget >= 0)
        {
            int lineY = hdrY + hdrH + 4 - _scrollOffset + _dragPlaylistTarget * RowHeight;
            using var linePen = new Pen(DarkTheme.FgAccent, 2f);
            g.DrawLine(linePen, rect.X + DarkTheme.Padding, lineY, rect.Right - DarkTheme.Padding, lineY);
        }

        g.ResetClip();

        if (_playlist.Count == 0)
            g.DrawString(Loc.Get("Playlist_Empty"), DarkTheme.FontNormal, dim, new RectangleF(rect.X + DarkTheme.S(16), rect.Y + rect.Height / 2 - DarkTheme.S(18), rect.Width - DarkTheme.S(32), DarkTheme.S(48)));
    }

    private Rectangle GetMainProgressRect()
    {
        var rect = NowPlayingRect;
        var pw = Math.Max(40, rect.Width - DarkTheme.S(165));
        return new Rectangle(rect.X + DarkTheme.S(12), rect.Y + DarkTheme.S(28), pw, DarkTheme.S(8));
    }

    private void DrawNowPlaying(Graphics g)
    {
        var rect = NowPlayingRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, rect, DarkTheme.ButtonRadius);

        var activeTrack = ActivePlayingTrack;
        if (activeTrack != null)
        {
            var t = activeTrack;
            var nm = string.IsNullOrEmpty(t.DisplayName) ? Path.GetFileName(t.FilePath) : t.DisplayName;

            bool isVid = t.PlayAsVideo && _stageDisplay.IsPriorityVideoActive;
            var icon = isVid
                ? (_stageDisplay.IsPriorityVideoPaused ? "⏸ 🎬" : "▶ 🎬")
                : (_audio.State == PlayerState.Playing ? "▶" :
                   _audio.State == PlayerState.Paused ? "⏸" : "■");

            using var accent = new SolidBrush(isVid ? Color.FromArgb(80, 210, 255) : DarkTheme.FgAccent);
            g.DrawString($"{icon} {nm}", DarkTheme.FontBold, accent, new RectangleF(rect.X + DarkTheme.S(12), rect.Y + DarkTheme.S(4), rect.Width - DarkTheme.S(24), DarkTheme.S(20)));

            var progR = GetMainProgressRect();
            using var progBg = new SolidBrush(DarkTheme.BgInput);
            g.FillRoundedRect(progBg, progR, 4);

            double curPos = isVid ? _stageDisplay.PriorityVideoPosition : _audio.CurrentPosition;
            double totDur = isVid ? _stageDisplay.PriorityVideoDuration : _audio.TotalDuration;

            // Visualize trim cut-off zones if trimmed
            if (totDur > 0 && t.HasTrim)
            {
                using var cutBrush = new SolidBrush(Color.FromArgb(65, 30, 30));
                int sx = progR.X + (int)(progR.Width * Math.Clamp(t.TrimStartSeconds / totDur, 0, 1));
                if (sx > progR.X)
                    g.FillRectangle(cutBrush, progR.X, progR.Y, sx - progR.X, progR.Height);
                if (t.TrimEndSeconds.HasValue)
                {
                    int ex = progR.X + (int)(progR.Width * Math.Clamp(t.TrimEndSeconds.Value / totDur, 0, 1));
                    if (ex < progR.Right)
                        g.FillRectangle(cutBrush, ex, progR.Y, progR.Right - ex, progR.Height);
                }
            }

            if (!isVid && _audio.State == PlayerState.Fading && _audio.CurrentFadeDuration > 0)
            {
                using var progFill = new SolidBrush(Color.Gold);
                var fill = (int)(progR.Width * _audio.CurrentFadeProgress);
                if (fill > 0)
                    g.FillRoundedRect(progFill, new Rectangle(progR.X, progR.Y, fill, progR.Height), 4);
            }
            else if (totDur > 0)
            {
                var ratio = Math.Clamp(curPos / totDur, 0, 1);
                var fill = (int)(progR.Width * ratio);
                if (fill > 0)
                {
                    using var progFill = new SolidBrush(isVid ? Color.FromArgb(40, 160, 220) : DarkTheme.FgAccentDim);
                    g.FillRoundedRect(progFill, new Rectangle(progR.X, progR.Y, fill, progR.Height), 4);
                }
                using var thumb = new SolidBrush(DarkTheme.FgBright);
                g.FillEllipse(thumb, progR.X + fill - 4, progR.Y - 2, 10, 12);
            }

            using var dim = new SolidBrush(DarkTheme.FgDim);
            string time = $"{FormatTime(curPos)} / {FormatTime(totDur)}";
            g.DrawString(time, DarkTheme.FontMono, dim, progR.Right + 8, rect.Y + DarkTheme.S(24));

            string prevName = (_playingIndex > 0 && _playingIndex - 1 < _playlist.Count)
                ? _playlist.Tracks[_playingIndex - 1].DisplayName : "—";
            int nextIdx = GetNextPlayIndex();
            string nextName = (nextIdx >= 0 && nextIdx < _playlist.Count)
                ? _playlist.Tracks[nextIdx].DisplayName
                : (_project.Current.AutoPlay && _playlist.Count > 1 ? _playlist.Tracks[0].DisplayName : "—");

            var halfW = (rect.Width - DarkTheme.S(24)) / 2;
            using var sfL = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
            using var sfR = new StringFormat { Alignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter };
            g.DrawString($"⏮ {Loc.Get("NowPlaying_Prev", prevName)}", DarkTheme.FontSmall, dim, new RectangleF(rect.X + DarkTheme.S(12), rect.Y + DarkTheme.S(46), halfW - 8, DarkTheme.S(18)), sfL);
            g.DrawString($"⏭ {Loc.Get("NowPlaying_Next", nextName)}", DarkTheme.FontSmall, dim, new RectangleF(rect.X + DarkTheme.S(12) + halfW, rect.Y + DarkTheme.S(46), halfW - 8, DarkTheme.S(18)), sfR);
        }
        else
        {
            using var dim = new SolidBrush(DarkTheme.FgDim);
            g.DrawString(Loc.Get("NowPlaying_Ready"), DarkTheme.FontNormal, dim, rect.X + DarkTheme.S(12), rect.Y + DarkTheme.S(12));
            string nextName = _playlist.Count > 0 ? _playlist.Tracks[0].DisplayName : "—";
            g.DrawString($"⏭ {Loc.Get("NowPlaying_Next", nextName)}", DarkTheme.FontSmall, dim, rect.X + DarkTheme.S(12), rect.Y + DarkTheme.S(42));
        }
    }

    private void DrawTransport(Graphics g)
    {
        var rect = TransportRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, rect, DarkTheme.ButtonRadius);

        var (rPrev, rPlay, rStop, rNext, mvolR, autoR) = GetTransportControlRects();

        DrawTpBtn(g, rPrev, "⏮");
        bool isPlaying = (_playingIndex >= 0 && _playingIndex < _playlist.Count && _playlist.Tracks[_playingIndex].IsVideo)
            ? _stageDisplay.IsPriorityVideoPlaying
            : (_audio.State == PlayerState.Playing);
        DrawTpBtn(g, rPlay, isPlaying ? "⏸" : "▶");
        DrawTpBtn(g, rStop, "⏹");
        DrawTpBtn(g, rNext, "⏭");

        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        var autoT = (_project.Current.AutoPlay ? "✓ " : "☐ ") + Loc.Get("Transport_Auto");
        g.DrawString(autoT, DarkTheme.FontSmall, _project.Current.AutoPlay ? accent : dim, autoR, sfCenter);

        using var vBg = new SolidBrush(DarkTheme.BgInput);
        g.FillRoundedRect(vBg, mvolR, 4);
        using var vFill = new SolidBrush(DarkTheme.FgAccent);
        g.FillRectangle(vFill, mvolR.X, mvolR.Y, (int)(mvolR.Width * _audio.MasterVolume), mvolR.Height);
        using var vPen = new Pen(DarkTheme.BorderColor);
        g.DrawRoundedRect(vPen, mvolR, 4);

        g.DrawString(Loc.Get("Transport_Volume"), DarkTheme.FontSmall, dim, mvolR.Left - DarkTheme.S(58), rect.Y + DarkTheme.S(13));

        var status = (_playingIndex >= 0 && _playingIndex < _playlist.Count && _playlist.Tracks[_playingIndex].IsVideo)
            ? $"{Loc.Get("Transport_Video")} ({_playingIndex + 1}/{_playlist.Count})"
            : _audio.State switch
            {
                PlayerState.Playing => $"{Loc.Get("Transport_Playing")} ({_playingIndex + 1}/{_playlist.Count})",
                PlayerState.Paused => Loc.Get("Transport_Paused"),
                PlayerState.Fading => Loc.Get("NowPlaying_Crossfade") + "...",
                _ => Loc.Get("Transport_Stopped")
            };

        int statusLeft = rNext.Right + DarkTheme.S(8);
        int statusRight = mvolR.Left - DarkTheme.S(52);
        int statusW = Math.Max(20, statusRight - statusLeft);
        if (statusW > 30)
        {
            using var sfStatus = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            g.DrawString(status, DarkTheme.FontSmall, dim, new RectangleF(statusLeft, rect.Y + DarkTheme.S(12), statusW, DarkTheme.S(20)), sfStatus);
        }
    }

    private void DrawTpBtn(Graphics g, Rectangle r, string text)
    {
        bool hover = r.Contains(_hoverPos);
        using var bg = new SolidBrush(hover ? DarkTheme.BgHover : DarkTheme.BgInput);
        g.FillRoundedRect(bg, r, 4);
        using var pen = new Pen(hover ? DarkTheme.FgAccent : DarkTheme.BorderColor);
        g.DrawRoundedRect(pen, r, 4);
        using var brush = new SolidBrush(DarkTheme.FgText);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, DarkTheme.FontNormal, brush, r, sf);
    }

    private void DrawBgMusic(Graphics g)
    {
        var rect = BgRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, rect, DarkTheme.ButtonRadius);

        var (editR, playR, nextR, prevR, volPlusR, volTextR, volMinusR, progR) = GetBgControlRects();

        DrawTpBtn(g, editR, Loc.Get("BgMusic_Edit"));
        DrawTpBtn(g, playR, _bgAudio.IsPlaying ? "⏸" : "▶");
        DrawTpBtn(g, nextR, "⏭");
        DrawTpBtn(g, prevR, "⏮");
        DrawTpBtn(g, volPlusR, "+");
        using var txtBrush = new SolidBrush(DarkTheme.FgText);
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString($"{(int)Math.Round(_bgAudio.Volume * 100)}%", DarkTheme.FontSmall, txtBrush, volTextR, sfCenter);
        DrawTpBtn(g, volMinusR, "−");

        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var dim = new SolidBrush(DarkTheme.FgDim);
        g.DrawString(Loc.Get("BgMusic_Header"), DarkTheme.FontBold, accent, new RectangleF(rect.X + DarkTheme.S(10), rect.Y + DarkTheme.S(6), Math.Max(40, volMinusR.Left - rect.X - DarkTheme.S(14)), DarkTheme.S(20)));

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
        g.DrawString(bgTime, DarkTheme.FontMono, dim, progR.Right + 8, rect.Y + DarkTheme.S(30));

        using var bright = new SolidBrush(DarkTheme.FgBright);
        var currentNm = !string.IsNullOrEmpty(_bgAudio.CurrentTrack) ? _bgAudio.CurrentTrack : Loc.Get("NowPlaying_Stopped");
        var thirdW = (rect.Width - DarkTheme.S(24)) / 3;
        using var sfL = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
        using var sfC = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
        using var sfR = new StringFormat { Alignment = StringAlignment.Far, Trimming = StringTrimming.EllipsisCharacter };

        g.DrawString($"♪ {currentNm}", DarkTheme.FontSmall, _bgAudio.IsPlaying ? accent : bright, new RectangleF(rect.X + DarkTheme.S(12), rect.Y + DarkTheme.S(54), thirdW, DarkTheme.S(18)), sfL);
        g.DrawString($"⏮ {Loc.Get("BgMusic_Prev", _bgAudio.PreviousTrackName)}", DarkTheme.FontSmall, dim, new RectangleF(rect.X + DarkTheme.S(12) + thirdW, rect.Y + DarkTheme.S(54), thirdW, DarkTheme.S(18)), sfC);
        g.DrawString($"⏭ {Loc.Get("BgMusic_Next", _bgAudio.NextTrackName)}", DarkTheme.FontSmall, dim, new RectangleF(rect.X + DarkTheme.S(12) + thirdW * 2, rect.Y + DarkTheme.S(54), thirdW - 6, DarkTheme.S(18)), sfR);
    }

    private void DrawSplitter(Graphics g)
    {
        var sr = SplitterRect;
        using var bg = new SolidBrush(_dragSplitter ? DarkTheme.BgSelected : DarkTheme.BgMain);
        g.FillRectangle(bg, sr);

        int midX = sr.X + sr.Width / 2;
        using var linePen = new Pen(_dragSplitter ? DarkTheme.FgAccent : DarkTheme.BorderColor);
        g.DrawLine(linePen, midX, sr.Y + 10, midX, sr.Bottom - 10);
    }

    private void DrawRightPanel(Graphics g)
    {
        var r = RightRect;
        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, r, DarkTheme.ButtonRadius);

        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

        // Row 1: Screen 2 Toggle + Blackout + Slide Preview
        var (btnScreenRect, btnBlackRect, btnPreviewRect) = GetRightTopButtonRects();
        var isScreenOn = _master.Settings.Stage.ScreenEnabled;
        using var screenBg = new SolidBrush(isScreenOn ? Color.FromArgb(35, 140, 75) : Color.FromArgb(48, 50, 58));
        g.FillRoundedRect(screenBg, btnScreenRect, 4);
        using var screenPen = new Pen(isScreenOn ? Color.FromArgb(60, 200, 110) : DarkTheme.BorderColor);
        g.DrawRoundedRect(screenPen, btnScreenRect, 4);
        using var screenTextBrush = new SolidBrush(isScreenOn ? Color.White : DarkTheme.FgDim);
        g.DrawString(isScreenOn ? Loc.Get("Stage_ScreenOn") : Loc.Get("Stage_ScreenOff"), DarkTheme.FontBold, screenTextBrush, btnScreenRect, sfCenter);

        var isBlack = _stageDisplay.IsBlackout;
        using var blackBg = new SolidBrush(isBlack ? Color.FromArgb(170, 45, 45) : Color.FromArgb(48, 50, 58));
        g.FillRoundedRect(blackBg, btnBlackRect, 4);
        using var blackPen = new Pen(isBlack ? Color.FromArgb(240, 80, 80) : DarkTheme.BorderColor);
        g.DrawRoundedRect(blackPen, btnBlackRect, 4);
        using var blackTextBrush = new SolidBrush(isBlack ? Color.White : DarkTheme.FgText);
        g.DrawString(isBlack ? Loc.Get("Stage_BlackoutOnAir") : Loc.Get("Stage_Blackout"), DarkTheme.FontSmall, blackTextBrush, btnBlackRect, sfCenter);

        using var prevBg = new SolidBrush(_slidePreviewExpanded ? Color.FromArgb(35, 95, 155) : DarkTheme.BgInput);
        g.FillRoundedRect(prevBg, btnPreviewRect, 4);
        using var prevPen = new Pen(_slidePreviewExpanded ? Color.FromArgb(70, 160, 245) : DarkTheme.BorderColor);
        g.DrawRoundedRect(prevPen, btnPreviewRect, 4);
        using var prevTextBrush = new SolidBrush(_slidePreviewExpanded ? Color.White : DarkTheme.FgAccent);
        g.DrawString(_slidePreviewExpanded ? Loc.Get("Stage_SlidePreviewHide") : Loc.Get("Stage_SlidePreview"), DarkTheme.FontSmall, prevTextBrush, btnPreviewRect, sfCenter);

        // Live Stage Mini-Preview (16:9)
        var miniPreviewR = GetRightMiniPreviewRect();
        DrawStageMiniPreview(g, miniPreviewR);

        // Row 2: Action buttons
        var (btnDefRect, btnAddR, btnClrR, btnPrevMedia, btnStopMedia, btnNextMedia) = GetRightActionButtonRects();
        var hasDefault = !string.IsNullOrEmpty(_master.Settings.Stage.DefaultSlidePath) && File.Exists(_cache.ResolvePath(_master.Settings.Stage.DefaultSlidePath));
        DrawTbBtn(g, btnDefRect, hasDefault ? Loc.Get("Stage_DefaultSlide") : Loc.Get("Stage_DefaultSlideEmpty"), hasDefault);
        DrawTbBtn(g, btnAddR, Loc.Get("Stage_AddMedia"));
        DrawTbBtn(g, btnClrR, Loc.Get("Stage_ClearMedia"));
        DrawTbBtn(g, btnPrevMedia, "⏮");

        using var stopBg = new SolidBrush(Color.FromArgb(60, 25, 25));
        g.FillRoundedRect(stopBg, btnStopMedia, 4);
        using var stopPen = new Pen(Color.FromArgb(200, 60, 60));
        g.DrawRoundedRect(stopPen, btnStopMedia, 4);
        using var stopFg = new SolidBrush(Color.FromArgb(255, 95, 95));
        g.DrawString("⏹", DarkTheme.FontSmall, stopFg, btnStopMedia, sfCenter);

        DrawTbBtn(g, btnNextMedia, "⏭");

        // Unified Media List
        var statY = r.Bottom - DarkTheme.S(28);
        var contentRect = GetRightListContentRect();
        var oldClip = g.Clip;
        g.SetClip(contentRect);
        DrawUnifiedMediaList(g, contentRect);
        g.Clip = oldClip;

        // Bottom Status Bar
        var statR = new Rectangle(r.X + DarkTheme.S(8), statY, r.Width - DarkTheme.S(16), DarkTheme.S(22));
        using var statBg = new SolidBrush(DarkTheme.BgInput);
        g.FillRoundedRect(statBg, statR, 3);
        DrawStageOnAirStatus(g, statR);
    }

    private void DrawStageMiniPreview(Graphics g, Rectangle rect)
    {
        using var blackBg = new SolidBrush(Color.Black);
        g.FillRoundedRect(blackBg, rect, 4);
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        if (_stageDisplay.IsBlackout)
        {
            using var red = new SolidBrush(Color.FromArgb(220, 70, 70));
            g.DrawString(Loc.Get("Stage_BlackoutOnAir"), DarkTheme.FontBold, red, rect, sfCenter);
        }
        else if (_stageDisplay.IsPriorityVideoActive)
        {
            using var cyan = new SolidBrush(Color.FromArgb(80, 210, 255));
            var name = ActivePlayingTrack?.DisplayName ?? "Видео";
            g.DrawString($"🎬 {name}", DarkTheme.FontSmall, cyan, rect, sfCenter);
        }
        else
        {
            var bmp = _stageDisplay.GetPreviewThumbnail(rect.Width, rect.Height);
            if (bmp != null)
            {
                g.DrawImage(bmp, rect);
            }
            else if (_isLoadingPresentation)
            {
                using var acc = new SolidBrush(DarkTheme.FgAccent);
                g.DrawString(Loc.Get("Stage_LoadingSlides"), DarkTheme.FontSmall, acc, rect, sfCenter);
            }
            else
            {
                using var dim = new SolidBrush(DarkTheme.FgDim);
                g.DrawString(Loc.Get("Stage_PreviewHeader"), DarkTheme.FontSmall, dim, rect, sfCenter);
            }
        }

        using var border = new Pen(_master.Settings.Stage.ScreenEnabled ? DarkTheme.FgAccent : DarkTheme.BorderColor, 1f);
        g.DrawRoundedRect(border, rect, 4);
    }

    private void DrawUnifiedMediaList(Graphics g, Rectangle rect)
    {
        var shared = _master.Settings.StageFavorites;
        var items = _master.Settings.Stage.MediaItems;
        if (items.Count == 0 && shared.Count == 0)
        {
            using var dim = new SolidBrush(DarkTheme.FgDim);
            g.DrawString(Loc.Get("Stage_DropMedia"), DarkTheme.FontNormal, dim, new RectangleF(rect.X + 8, rect.Y + 12, rect.Width - 16, 60));
            return;
        }

        int activeIdx = _master.Settings.Stage.ActiveMediaIndex;
        int y = rect.Y + 4 - _rightScrollOffset;

        using var dimBrush = new SolidBrush(DarkTheme.FgDim);
        using var brightBrush = new SolidBrush(DarkTheme.FgBright);
        using var greenBrush = new SolidBrush(Color.FromArgb(60, 215, 110));
        using var goldBrush = new SolidBrush(Color.Gold);
        using var heartBrush = new SolidBrush(Color.FromArgb(255, 110, 140));
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var sfEllipsis = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center };

        if (shared.Count > 0)
        {
            g.DrawString(Loc.Get("Stage_SharedFavHeader"), DarkTheme.FontSmall, heartBrush, new RectangleF(rect.X + 2, y, rect.Width - 4, DarkTheme.S(18)));
            y += DarkTheme.S(20);
            int sRowH = DarkTheme.S(32);
            var displayed = _stageDisplay.CurrentDisplayedImagePath;

            for (int i = 0; i < shared.Count; i++)
            {
                if (y + sRowH >= rect.Y && y <= rect.Bottom)
                {
                    var fav = shared[i];
                    var itemR = new Rectangle(rect.X, y, rect.Width, sRowH);
                    var resolvedFav = _cache.ResolvePath(fav.FilePath);
                    bool isShowing = !string.IsNullOrEmpty(displayed) && resolvedFav.Equals(displayed, StringComparison.OrdinalIgnoreCase) && !_stageDisplay.IsBlackout && _master.Settings.Stage.ScreenEnabled;

                    using var sBg = new SolidBrush(isShowing ? Color.FromArgb(28, 48, 38) : Color.FromArgb(42, 32, 38));
                    g.FillRoundedRect(sBg, itemR, 4);
                    using var sPen = new Pen(isShowing ? Color.FromArgb(60, 200, 110) : Color.FromArgb(120, 65, 80), isShowing ? 1.5f : 1f);
                    g.DrawRoundedRect(sPen, itemR, 4);

                    var badgeR = new Rectangle(itemR.X + 6, y + DarkTheme.S(6), DarkTheme.S(38), DarkTheme.S(20));
                    using (var bBg = new SolidBrush(Color.FromArgb(75, 30, 48))) g.FillRoundedRect(bBg, badgeR, 3);
                    g.DrawString("♥", DarkTheme.FontSmall, heartBrush, badgeR, sfCenter);

                    string fTitle = string.IsNullOrEmpty(fav.DisplayName) ? Path.GetFileName(fav.FilePath) : fav.DisplayName;
                    g.DrawString(fTitle, DarkTheme.FontSmall, isShowing ? greenBrush : brightBrush, new RectangleF(itemR.X + DarkTheme.S(50), y, Math.Max(40, itemR.Width - DarkTheme.S(80)), sRowH), sfEllipsis);
                    g.DrawString("♥", DarkTheme.FontNormal, heartBrush, itemR.Right - DarkTheme.S(22), y + DarkTheme.S(6));
                }
                y += sRowH + 4;
            }

            using var sepPen = new Pen(DarkTheme.BorderLight);
            g.DrawLine(sepPen, rect.X + 4, y + 2, rect.Right - 4, y + 2);
            y += DarkTheme.S(8);
        }

        int rowH = DarkTheme.S(38);
        if (items.Count == 0)
        {
            using var dim = new SolidBrush(DarkTheme.FgDim);
            g.DrawString(Loc.Get("Stage_DropMedia"), DarkTheme.FontSmall, dim, new RectangleF(rect.X + 8, y + 6, rect.Width - 16, 48));
            return;
        }

        for (int i = 0; i < items.Count; i++)
        {
            if (y + rowH < rect.Y || y > rect.Bottom) { y += rowH + 4; continue; }
            var item = items[i];
            var itemR = new Rectangle(rect.X, y, rect.Width, rowH);

            bool isOnAir = (i == activeIdx) && !_stageDisplay.IsBlackout && !_stageDisplay.IsPriorityVideoPlaying && _master.Settings.Stage.ScreenEnabled;
            using var rowBg = new SolidBrush(isOnAir ? Color.FromArgb(28, 48, 38) : (i == activeIdx ? DarkTheme.BgSelected : DarkTheme.BgInput));
            g.FillRoundedRect(rowBg, itemR, 4);
            using var borderPen = new Pen(isOnAir ? Color.FromArgb(60, 200, 110) : (i == activeIdx ? DarkTheme.FgAccent : DarkTheme.BorderColor), isOnAir || i == activeIdx ? 1.5f : 1f);
            g.DrawRoundedRect(borderPen, itemR, 4);

            int cx = itemR.X + 6;
            var badgeR = new Rectangle(cx, y + DarkTheme.S(8), DarkTheme.S(38), DarkTheme.S(22));
            Color badgeBgColor = item.Type switch
            {
                StageMediaType.Video => Color.FromArgb(25, 55, 95),
                StageMediaType.Image => Color.FromArgb(25, 75, 45),
                StageMediaType.Pdf => Color.FromArgb(85, 25, 35),
                _ => Color.FromArgb(85, 55, 20)
            };
            Color badgeTextColor = item.Type switch
            {
                StageMediaType.Video => Color.FromArgb(70, 190, 255),
                StageMediaType.Image => Color.FromArgb(70, 225, 130),
                StageMediaType.Pdf => Color.FromArgb(255, 90, 105),
                _ => Color.FromArgb(255, 160, 50)
            };
            using (var bBg = new SolidBrush(badgeBgColor)) g.FillRoundedRect(bBg, badgeR, 3);
            using (var bText = new SolidBrush(badgeTextColor)) g.DrawString(item.TypeBadge, DarkTheme.FontSmall, bText, badgeR, sfCenter);
            cx += DarkTheme.S(44);

            int rightSpace = DarkTheme.S(26);
            if (item.Type == StageMediaType.Video) rightSpace += DarkTheme.S(86);
            else if (item.Type == StageMediaType.Image) rightSpace += DarkTheme.S(50);

            int titleW = Math.Max(40, itemR.Right - cx - rightSpace);
            string title = string.IsNullOrEmpty(item.DisplayName) ? Path.GetFileName(item.FilePath) : item.DisplayName;
            if (item.Type is StageMediaType.Presentation or StageMediaType.Pdf && i == activeIdx && _presentation.SlideCount > 0)
                title += $" ({_presentation.CurrentSlideIndex + 1}/{_presentation.SlideCount})";

            g.DrawString(title, DarkTheme.FontNormal, isOnAir ? greenBrush : brightBrush, new RectangleF(cx, y, titleW, rowH), sfEllipsis);

            int rx = itemR.Right - DarkTheme.S(22);
            g.DrawString("✕", DarkTheme.FontSmall, dimBrush, rx + 2, y + DarkTheme.S(10));

            if (item.Type == StageMediaType.Video)
            {
                rx -= DarkTheme.S(82);
                var loopR = new Rectangle(rx, y + DarkTheme.S(9), DarkTheme.S(78), DarkTheme.S(20));
                using var loopBg = new SolidBrush(item.Loop ? Color.FromArgb(20, 60, 100) : DarkTheme.BgHeader);
                g.FillRoundedRect(loopBg, loopR, 3);
                using var loopPen = new Pen(item.Loop ? Color.FromArgb(50, 140, 220) : DarkTheme.BorderColor);
                g.DrawRoundedRect(loopPen, loopR, 3);
                using var loopBrush = new SolidBrush(item.Loop ? Color.FromArgb(70, 190, 255) : DarkTheme.FgDim);
                g.DrawString(item.Loop ? Loc.Get("Stage_LoopOn") : Loc.Get("Stage_LoopOff"), DarkTheme.FontSmall, loopBrush, loopR, sfCenter);
            }
            else if (item.Type == StageMediaType.Image)
            {
                rx -= DarkTheme.S(24);
                bool isDef = _cache.ResolvePath(item.FilePath).Equals(_cache.ResolvePath(_master.Settings.Stage.DefaultSlidePath), StringComparison.OrdinalIgnoreCase);
                g.DrawString(isDef ? "★" : "☆", DarkTheme.FontNormal, isDef ? goldBrush : dimBrush, rx + 2, y + DarkTheme.S(9));

                rx -= DarkTheme.S(24);
                bool isFavImg = IsStageFavorite(item.FilePath);
                g.DrawString(isFavImg ? "♥" : "♡", DarkTheme.FontNormal, isFavImg ? heartBrush : dimBrush, rx + 2, y + DarkTheme.S(9));
            }

            y += rowH + 4;
        }

        if (_isReorderingStage && _dragStageTarget >= 0)
        {
            int lineY = rect.Y + 4 - _rightScrollOffset + GetSharedStageSectionHeight() + _dragStageTarget * (rowH + 4);
            using var linePen = new Pen(DarkTheme.FgAccent, 2f);
            g.DrawLine(linePen, rect.X, lineY, rect.Right, lineY);
        }
    }

    private void DrawSlidePreviewPanel(Graphics g)
    {
        var r = SlidePreviewRect;
        if (r.IsEmpty) return;

        using var bg = new SolidBrush(DarkTheme.BgPanel);
        g.FillRoundedRect(bg, r, DarkTheme.ButtonRadius);

        var hdrY = r.Y + DarkTheme.S(8);
        using var accent = new SolidBrush(DarkTheme.FgAccent);
        using var dim = new SolidBrush(DarkTheme.FgDim);
        using var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        g.DrawString(Loc.Get("Stage_SlidePreviewTitle"), DarkTheme.FontBold, accent, r.X + DarkTheme.S(10), hdrY + 4);

        int rx = r.Right - DarkTheme.S(26);
        g.DrawString("✕", DarkTheme.FontNormal, dim, rx + 3, hdrY + 2);

        if (_presentation.SlideCount > 0)
        {
            rx -= DarkTheme.S(34);
            DrawTbBtn(g, new Rectangle(rx, hdrY + 2, DarkTheme.S(28), DarkTheme.S(24)), "⏭");

            rx -= DarkTheme.S(74);
            g.DrawString($"{_presentation.CurrentSlideIndex + 1}/{_presentation.SlideCount}", DarkTheme.FontSmall, accent, new Rectangle(rx, hdrY + 2, DarkTheme.S(70), DarkTheme.S(24)), sfCenter);

            rx -= DarkTheme.S(32);
            DrawTbBtn(g, new Rectangle(rx, hdrY + 2, DarkTheme.S(28), DarkTheme.S(24)), "⏮");
        }

        var contentR = new Rectangle(r.X + DarkTheme.S(8), hdrY + DarkTheme.S(34), r.Width - DarkTheme.S(16), Math.Max(40, r.Height - DarkTheme.S(48)));
        var oldClip = g.Clip;
        g.SetClip(contentR);

        if (_isLoadingPresentation)
        {
            g.DrawString(Loc.Get("Stage_LoadingSlides"), DarkTheme.FontNormal, accent, contentR, sfCenter);
        }
        else if (_presentation.SlideCount == 0)
        {
            g.DrawString(Loc.Get("Stage_SlidePreviewEmpty"), DarkTheme.FontNormal, dim, new RectangleF(contentR.X + 12, contentR.Y + 20, contentR.Width - 24, 50));
            DrawTbBtn(g, new Rectangle(contentR.X + 12, contentR.Y + 72, DarkTheme.S(170), DarkTheme.S(32)), Loc.Get("Stage_AddMedia"));
        }
        else
        {
            int cols = 2;
            int gap = DarkTheme.S(8);
            int cardW = Math.Max(DarkTheme.S(120), (contentR.Width - gap * (cols - 1)) / cols);
            int cardH = (int)(cardW * 9.0 / 16.0) + DarkTheme.S(24);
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

                    int thumbH = cardH - DarkTheme.S(22);
                    var thumb = _presentation.GetThumbnail(i, cardW - 4, thumbH);
                    if (thumb != null)
                        g.DrawImage(thumb, cx + 2, cy + 2, cardW - 4, thumbH);

                    var botR = new Rectangle(cx, cy + cardH - DarkTheme.S(20), cardW, DarkTheme.S(20));
                    using var botBg = new SolidBrush(isOnAir ? Color.FromArgb(25, 75, 45) : (isCurrent ? DarkTheme.BgSelected : DarkTheme.BgHeader));
                    g.FillRectangle(botBg, botR);

                    string slideTitle = Loc.Get("Stage_SlideLabel", i + 1) + (isOnAir ? " " + Loc.Get("Stage_SlideOnAirTag") : "");
                    g.DrawString(slideTitle, DarkTheme.FontSmall, isOnAir ? greenBrush : (isCurrent ? accent : dim), cx + 4, cy + cardH - DarkTheme.S(17));

                    using var borderPen = new Pen(isOnAir ? Color.FromArgb(60, 215, 110) : (isCurrent ? DarkTheme.FgAccent : DarkTheme.BorderColor), isOnAir || isCurrent ? 2 : 1);
                    g.DrawRoundedRect(borderPen, cardR, 4);
                }
            }
        }
        g.Clip = oldClip;
    }

    private void DrawStageOnAirStatus(Graphics g, Rectangle r)
    {
        if (_stageDisplay.IsPriorityVideoActive)
        {
            using var red = new SolidBrush(Color.FromArgb(240, 70, 70));
            var trackName = _playingIndex >= 0 && _playingIndex < _playlist.Count ? _playlist.Tracks[_playingIndex].DisplayName : "Видео";
            g.DrawString(Loc.Get("Stage_PriorityOnAir", trackName), DarkTheme.FontSmall, red, r.X + 6, r.Y + 3);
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
                var nm = string.IsNullOrEmpty(item.DisplayName) ? Path.GetFileName(item.FilePath) : item.DisplayName;
                if (item.Type is StageMediaType.Presentation or StageMediaType.Pdf)
                {
                    var cur = _presentation.SlideCount > 0 ? $"{Loc.Get("Stage_SlideLabel", _presentation.CurrentSlideIndex + 1)} / {_presentation.SlideCount}" : nm;
                    g.DrawString($"📑 {Loc.Get("Stage_OnAir")}: [{item.TypeBadge}] {cur}", DarkTheme.FontSmall, grn, r.X + 6, r.Y + 3);
                }
                else
                {
                    g.DrawString($"{Loc.Get("Stage_OnAir")}: [{item.TypeBadge}] {nm}", DarkTheme.FontSmall, grn, r.X + 6, r.Y + 3);
                }
            }
            else
            {
                var defPath = _cache.ResolvePath(_master.Settings.Stage.DefaultSlidePath);
                if (!string.IsNullOrEmpty(defPath) && File.Exists(defPath))
                {
                    using var blue = new SolidBrush(Color.FromArgb(100, 180, 255));
                    g.DrawString(Loc.Get("Stage_DefaultOnAir", Path.GetFileName(defPath)), DarkTheme.FontSmall, blue, r.X + 6, r.Y + 3);
                }
                else
                {
                    using var dim = new SolidBrush(DarkTheme.FgDim);
                    g.DrawString(Loc.Get("Stage_BlackScreenReady"), DarkTheme.FontSmall, dim, r.X + 6, r.Y + 3);
                }
            }
        }
    }
}
