using NAudio.Wave;
using SoundMinimum.Models;

namespace SoundMinimum.Audio;

public class BackgroundAudioEngine : IDisposable
{
    private WaveOutEvent? _output;
    private AudioFileReader? _reader;
    private SoftLimiterSampleProvider? _gainProvider;
    private readonly Thread _monitorThread;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _lock = new();
    private List<BgTrackItem> _tracks = new();
    private int _currentIndex = -1;
    private string _playingTrackName = "";
    private bool _isPlaying;
    private bool _manuallyStopping;
    private float _volume = 0.5f;
    private int _deviceId = -1;
    private long _trackGeneration = 0;

    public BackgroundAudioEngine()
    {
        var token = _cts.Token;
        _monitorThread = new Thread(() => MonitorLoop(token))
        {
            IsBackground = true,
            Name = "BackgroundAudioMonitor"
        };
        _monitorThread.Start();
    }

    public void SetDeviceId(int deviceId)
    {
        lock (_lock)
        {
            _deviceId = deviceId;
            if (_output != null)
            {
                var wasPlaying = _isPlaying;
                _manuallyStopping = true;
                try
                {
                    _output.Stop();
                    _output.Dispose();
                    _output = null;
                    var output = EnsureOutputCreated();
                    if (_gainProvider != null)
                    {
                        output.Init(_gainProvider);
                        output.Volume = _volume;
                        if (wasPlaying)
                        {
                            output.Play();
                            _isPlaying = true;
                        }
                    }
                }
                finally
                {
                    _manuallyStopping = false;
                }
            }
        }
    }

    public bool IsPlaying => _isPlaying;

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = (float)Math.Clamp(value, 0, 1);
            lock (_lock)
            {
                if (_output != null) _output.Volume = _volume;
            }
        }
    }

    public string CurrentTrack => !string.IsNullOrEmpty(_playingTrackName)
        ? _playingTrackName
        : (_reader != null && _currentIndex >= 0 && _currentIndex < _tracks.Count
            ? _tracks[_currentIndex].DisplayName : "");

    public int CurrentIndex => _currentIndex;
    public double CurrentPosition => _reader?.CurrentTime.TotalSeconds ?? 0;
    public double TotalDuration => _reader?.TotalTime.TotalSeconds ?? 0;
    public IReadOnlyList<BgTrackItem> Tracks => _tracks;

    public string PreviousTrackName
    {
        get
        {
            if (_tracks.Count == 0) return "—";
            if (_tracks.Count == 1) return _tracks[0].DisplayName;
            var idx = _currentIndex <= 0 ? _tracks.Count - 1 : _currentIndex - 1;
            return (idx >= 0 && idx < _tracks.Count) ? _tracks[idx].DisplayName : "—";
        }
    }

    public string NextTrackName
    {
        get
        {
            if (_tracks.Count == 0) return "—";
            if (_tracks.Count == 1) return _tracks[0].DisplayName;
            var idx = _currentIndex < 0 ? 0 : (_currentIndex + 1) % _tracks.Count;
            return (idx >= 0 && idx < _tracks.Count) ? _tracks[idx].DisplayName : "—";
        }
    }

    public event Action? OnStarted;
    public event Action? OnStopped;
    public event Action? OnTrackChanged;

    public void SetTracks(List<BgTrackItem> tracks)
    {
        lock (_lock)
        {
            _tracks = tracks;
            if (_currentIndex >= _tracks.Count)
                _currentIndex = _tracks.Count - 1;
        }
        OnTrackChanged?.Invoke();
    }

    public void Play()
    {
        lock (_lock)
        {
            if (_tracks.Count == 0) return;
            if (_currentIndex < 0 || _currentIndex >= _tracks.Count) _currentIndex = 0;
            PlayCurrentInternal();
        }
    }

    private WaveOutEvent EnsureOutputCreated()
    {
        if (_output == null)
        {
            _output = new WaveOutEvent { DesiredLatency = 120 };
            if (_deviceId >= 0 && _deviceId < WaveOut.DeviceCount)
                _output.DeviceNumber = _deviceId;
        }
        return _output;
    }

    private void PlayCurrentInternal()
    {
        if (_tracks.Count == 0) return;
        for (int attempt = 0; attempt < _tracks.Count; attempt++)
        {
            int idx = (_currentIndex + attempt) % _tracks.Count;
            var track = _tracks[idx];
            if (!File.Exists(track.FilePath)) continue;
            _currentIndex = idx;

            _manuallyStopping = true;
            try
            {
                _trackGeneration++;
                _output?.Stop();
                _output?.Dispose();
                _output = null;
                _reader?.Dispose();

                _reader = new AudioFileReader(track.FilePath) { Volume = 1.0f };
                var total = _reader.TotalTime.TotalSeconds;
                var start = Math.Clamp(track.TrimStartSeconds, 0, Math.Max(0, total - 0.1));
                if (start > 0)
                    _reader.CurrentTime = TimeSpan.FromSeconds(start);

                _gainProvider = new SoftLimiterSampleProvider(_reader, (float)Math.Clamp(track.Volume, 0.25, 2.0));
                var output = EnsureOutputCreated();
                output.Init(_gainProvider);
                output.Volume = _volume;
                output.Play();
                _isPlaying = true;
                _playingTrackName = track.DisplayName;
            }
            catch
            {
                _isPlaying = false;
                _playingTrackName = "";
            }
            finally
            {
                _manuallyStopping = false;
            }

            OnStarted?.Invoke();
            OnTrackChanged?.Invoke();
            return;
        }
    }

    public void Pause()
    {
        lock (_lock)
        {
            if (_output != null && _isPlaying)
            {
                _manuallyStopping = true;
                try
                {
                    _output.Pause();
                    _isPlaying = false;
                }
                finally
                {
                    _manuallyStopping = false;
                }
            }
        }
    }

    public void Resume()
    {
        lock (_lock)
        {
            if (_tracks.Count == 0 || _isPlaying) return;

            if (_reader != null && _output != null)
            {
                _output.Play();
                _isPlaying = true;
                OnStarted?.Invoke();
            }
            else
            {
                if (_currentIndex < 0 || _currentIndex >= _tracks.Count)
                    _currentIndex = 0;
                PlayCurrentInternal();
            }
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _manuallyStopping = true;
            try
            {
                _trackGeneration++;
                _output?.Stop();
                _output?.Dispose();
                _output = null;
                _reader?.Dispose();
                _reader = null;
                _gainProvider = null;
                _currentIndex = -1;
                _playingTrackName = "";
                _isPlaying = false;
            }
            finally
            {
                _manuallyStopping = false;
            }
        }
        OnStopped?.Invoke();
        OnTrackChanged?.Invoke();
    }

    public void Seek(double positionSeconds)
    {
        lock (_lock)
        {
            if (_reader != null && _currentIndex >= 0 && _currentIndex < _tracks.Count)
            {
                var track = _tracks[_currentIndex];
                var total = _reader.TotalTime.TotalSeconds;
                var min = Math.Clamp(track.TrimStartSeconds, 0, total);
                var max = track.TrimEndSeconds.HasValue ? Math.Clamp(track.TrimEndSeconds.Value, min, total) : total;
                _reader.CurrentTime = TimeSpan.FromSeconds(Math.Clamp(positionSeconds, min, max));
            }
        }
    }

    public void Next()
    {
        lock (_lock)
        {
            if (_tracks.Count == 0) return;
            _currentIndex = (_currentIndex + 1) % _tracks.Count;
            PlayCurrentInternal();
        }
    }

    public void Previous()
    {
        lock (_lock)
        {
            if (_tracks.Count == 0) return;
            _currentIndex--;
            if (_currentIndex < 0)
                _currentIndex = _tracks.Count - 1;
            PlayCurrentInternal();
        }
    }

    private void MonitorLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            Thread.Sleep(150);
            lock (_lock)
            {
                if (!_isPlaying || _manuallyStopping || _reader == null || _output == null) continue;
                if (_currentIndex < 0 || _currentIndex >= _tracks.Count) continue;

                var track = _tracks[_currentIndex];
                var total = _reader.TotalTime.TotalSeconds;
                var effectiveEnd = track.TrimEndSeconds.HasValue
                    ? Math.Clamp(track.TrimEndSeconds.Value, track.TrimStartSeconds + 0.05, total)
                    : total;

                bool isEnded = _output.PlaybackState == PlaybackState.Stopped
                    || (_reader.TotalTime > TimeSpan.Zero && _reader.CurrentTime.TotalSeconds >= effectiveEnd - 0.15)
                    || (!track.TrimEndSeconds.HasValue && _reader.Length > 0 && _reader.Position >= _reader.Length - 4096);

                if (isEnded)
                {
                    _currentIndex = (_currentIndex + 1) % _tracks.Count;
                    PlayCurrentInternal();
                }
            }
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        lock (_lock)
        {
            _manuallyStopping = true;
            try { _output?.Stop(); } catch { }
            try { _output?.Dispose(); } catch { }
            _output = null;
            try { _reader?.Dispose(); } catch { }
            _reader = null;
            _gainProvider = null;
        }
    }
}
