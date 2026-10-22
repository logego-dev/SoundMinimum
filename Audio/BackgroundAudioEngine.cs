using NAudio.Wave;
using SoundMinimum.Models;

namespace SoundMinimum.Audio;

public class BackgroundAudioEngine : IDisposable
{
    private WaveOutEvent? _output;
    private AudioFileReader? _reader;
    private Thread? _monitorThread;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _lock = new();
    private List<BgTrackItem> _tracks = new();
    private int _currentIndex = -1;
    private bool _isPlaying;
    private bool _manuallyStopping;
    private float _volume = 0.5f;
    private int _deviceId = -1;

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
                    _output.PlaybackStopped -= OnOutputPlaybackStopped;
                    _output.Dispose();
                    _output = null;
                    EnsureOutputCreated();
                    if (_reader != null)
                    {
                        _output!.Init(_reader);
                        if (wasPlaying)
                        {
                            _output.Play();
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
                if (_reader != null) _reader.Volume = _volume;
            }
        }
    }

    public string CurrentTrack => _reader != null && _currentIndex >= 0 && _currentIndex < _tracks.Count
        ? _tracks[_currentIndex].DisplayName : "";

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

    private void EnsureOutputCreated()
    {
        if (_output == null)
        {
            _output = new WaveOutEvent();
            if (_deviceId >= 0) _output.DeviceNumber = _deviceId;
            _output.PlaybackStopped += OnOutputPlaybackStopped;
        }
    }

    private void PlayCurrentInternal()
    {
        if (_currentIndex < 0 || _currentIndex >= _tracks.Count) return;
        var track = _tracks[_currentIndex];
        if (!File.Exists(track.FilePath)) return;

        _manuallyStopping = true;
        try
        {
            _output?.Stop();
            _reader?.Dispose();
            _reader = new AudioFileReader(track.FilePath) { Volume = _volume };
            EnsureOutputCreated();
            _output!.Init(_reader);
            _output.Play();
            _isPlaying = true;
        }
        catch
        {
            _isPlaying = false;
        }
        finally
        {
            _manuallyStopping = false;
        }

        OnStarted?.Invoke();
        OnTrackChanged?.Invoke();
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
            if (_output == null || _isPlaying) return;

            if (_reader != null)
            {
                _output.Play();
                _isPlaying = true;
                OnStarted?.Invoke();
            }
            else
            {
                _currentIndex++;
                if (_currentIndex >= _tracks.Count)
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
                _output?.Stop();
                _reader?.Dispose();
                _reader = null;
                _currentIndex = -1;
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
            if (_reader != null)
            {
                _reader.CurrentTime = TimeSpan.FromSeconds(
                    Math.Clamp(positionSeconds, 0, _reader.TotalTime.TotalSeconds));
            }
        }
    }

    public void Next()
    {
        lock (_lock)
        {
            if (_tracks.Count == 0) return;
            _currentIndex++;
            if (_currentIndex >= _tracks.Count)
                _currentIndex = 0;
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

    private void AdvanceNextInternal()
    {
        if (_tracks.Count == 0) return;
        _currentIndex++;
        if (_currentIndex >= _tracks.Count)
            _currentIndex = 0;
        PlayCurrentInternal();
    }

    private void OnOutputPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        lock (_lock)
        {
            if (!_isPlaying || _manuallyStopping) return;
            AdvanceNextInternal();
        }
    }

    private void MonitorLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            Thread.Sleep(200);
            lock (_lock)
            {
                if (!_isPlaying || _manuallyStopping || _reader == null || _output == null) continue;

                bool isEnded = false;
                if (_output.PlaybackState == PlaybackState.Stopped)
                {
                    isEnded = true;
                }
                else if (_reader.TotalTime > TimeSpan.Zero &&
                         _reader.CurrentTime >= _reader.TotalTime - TimeSpan.FromMilliseconds(300))
                {
                    isEnded = true;
                }
                else if (_reader.Length > 0 && _reader.Position >= _reader.Length - 4096)
                {
                    isEnded = true;
                }

                if (isEnded)
                {
                    AdvanceNextInternal();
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
            if (_output != null)
            {
                _output.PlaybackStopped -= OnOutputPlaybackStopped;
                _output.Stop();
                _output.Dispose();
                _output = null;
            }
            _reader?.Dispose();
            _reader = null;
        }
    }
}
