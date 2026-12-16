using System.Diagnostics;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using SoundMinimum.Models;

namespace SoundMinimum.Audio;

public class AudioEngine : IDisposable
{
    private class TrackSlot
    {
        public AudioFileReader Reader = null!;
        public SoftLimiterSampleProvider Gain = null!;
        public VolumeSampleProvider Fade = null!;
        public ISampleProvider MixerInput = null!;
        public string FilePath = "";
        public bool Loop;
        public double TrimStart;
        public double? TrimEnd;
        public double EffectiveEnd => TrimEnd.HasValue
            ? Math.Clamp(TrimEnd.Value, TrimStart + 0.05, Reader.TotalTime.TotalSeconds)
            : Reader.TotalTime.TotalSeconds;
    }

    private class SlaveOutput
    {
        public WaveOutEvent Output = null!;
        public AudioFileReader Reader = null!;
        public SoftLimiterSampleProvider Gain = null!;
    }

    private WaveOutEvent? _output;
    private MixingSampleProvider? _mixer;
    private TrackSlot? _slotA;
    private TrackSlot? _slotB;
    private Thread? _fadeThread;
    private Thread? _monitorThread;
    private CancellationTokenSource? _fadeCts;
    private CancellationTokenSource? _monitorCts;
    private readonly object _lock = new();
    private int _deviceId = -1;
    private double _masterVol = 1.0;
    private double _currentFadeDuration;
    private double _currentFadeProgress;
    private List<int> _slaveDeviceIds = new();
    private readonly List<SlaveOutput> _slaves = new();

    public PlayerState State { get; private set; } = PlayerState.Stopped;
    public double CurrentPosition => _slotA?.Reader.CurrentTime.TotalSeconds ?? 0;
    public double TotalDuration => _slotA?.Reader.TotalTime.TotalSeconds ?? 0;
    public double TrimStart => _slotA?.TrimStart ?? 0;
    public double EffectiveEnd => _slotA?.EffectiveEnd ?? TotalDuration;
    public string CurrentFile => _slotA?.FilePath ?? "";
    public double CurrentFadeDuration => _currentFadeDuration;
    public double CurrentFadeProgress => _currentFadeProgress;

    public double MasterVolume
    {
        get => _masterVol;
        set
        {
            _masterVol = Math.Clamp(value, 0, 1);
            lock (_lock)
            {
                if (_output != null) _output.Volume = (float)_masterVol;
                foreach (var s in _slaves)
                    s.Output.Volume = (float)_masterVol;
            }
        }
    }

    public event Action? OnTrackStarted;
    public event Action? OnTrackEnded;
    public event Action? OnAllStopped;
    public event Action<double>? OnPositionUpdated;
    public event Action<bool>? OnPauseChanged;

    public void SetDevices(List<string> deviceNames)
    {
        var ids = new List<int>();
        foreach (var name in deviceNames)
        {
            if (string.IsNullOrEmpty(name)) continue;
            for (int i = 0; i < WaveOut.DeviceCount; i++)
            {
                if (WaveOut.GetCapabilities(i).ProductName == name)
                {
                    ids.Add(i);
                    break;
                }
            }
        }

        lock (_lock)
        {
            _deviceId = ids.Count > 0 ? ids[0] : -1;
            _slaveDeviceIds = ids.Count > 1 ? ids.Skip(1).ToList() : new List<int>();

            var wasPlaying = State == PlayerState.Playing;
            var pos = CurrentPosition;
            var slot = _slotA;

            DestroySlaves();

            if (wasPlaying && slot != null && !string.IsNullOrEmpty(slot.FilePath))
            {
                var tempItem = new PlaylistItem
                {
                    FilePath = slot.FilePath,
                    Volume = slot.Gain.Gain,
                    Loop = slot.Loop,
                    Crossfade = false,
                    TrimStartSeconds = slot.TrimStart,
                    TrimEndSeconds = slot.TrimEnd
                };
                StopInternal();
                PlaySlotInternal(tempItem, pos);
            }
        }
    }

    public void Play(PlaylistItem item, bool halfFade = false)
    {
        lock (_lock)
        {
            var duration = halfFade ? item.FadeDuration / 2.0 : item.FadeDuration;
            if (item.Crossfade && duration > 0.05 &&
                (State == PlayerState.Playing || State == PlayerState.Fading) && _slotA != null && _mixer != null)
            {
                StartCrossfade(item, duration);
                return;
            }

            PlaySlotInternal(item, item.TrimStartSeconds);
        }
    }

    private TrackSlot CreateSlot(PlaylistItem item, double startPos, float fadeVol)
    {
        var reader = new AudioFileReader(item.FilePath) { Volume = 1.0f };
        var total = reader.TotalTime.TotalSeconds;
        var trimStart = Math.Clamp(item.TrimStartSeconds, 0, Math.Max(0, total - 0.1));
        var seekPos = Math.Clamp(startPos, trimStart, Math.Max(trimStart, total - 0.05));
        if (seekPos > 0)
            reader.CurrentTime = TimeSpan.FromSeconds(seekPos);

        var gain = new SoftLimiterSampleProvider(reader, (float)Math.Clamp(item.Volume, 0.25, 2.0));
        var fade = new VolumeSampleProvider(gain) { Volume = fadeVol };
        var mixerInput = ToMixFormat(fade);

        return new TrackSlot
        {
            Reader = reader,
            Gain = gain,
            Fade = fade,
            MixerInput = mixerInput,
            FilePath = item.FilePath,
            Loop = item.Loop,
            TrimStart = trimStart,
            TrimEnd = item.TrimEndSeconds
        };
    }

    private void PlaySlotInternal(PlaylistItem item, double startPosition)
    {
        StopInternal();
        if (!File.Exists(item.FilePath)) return;

        _slotA = CreateSlot(item, startPosition, 1.0f);
        InitMixerAndPlay();
        CreateSlaves(_slotA);
        StartMonitor();
        State = PlayerState.Playing;
        OnTrackStarted?.Invoke();
    }

    private void InitMixerAndPlay()
    {
        _output?.Stop();
        _output?.Dispose();

        _output = new WaveOutEvent { DesiredLatency = 100 };
        if (_deviceId >= 0 && _deviceId < WaveOut.DeviceCount)
            _output.DeviceNumber = _deviceId;

        _mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(44100, 2))
        {
            ReadFully = true
        };

        if (_slotA != null)
            _mixer.AddMixerInput(_slotA.MixerInput);
        if (_slotB != null)
            _mixer.AddMixerInput(_slotB.MixerInput);

        _output.Init(_mixer);
        _output.Volume = (float)_masterVol;
        _output.Play();
    }

    private void CreateSlaves(TrackSlot slot)
    {
        DestroySlaves();
        if (string.IsNullOrEmpty(slot.FilePath) || !File.Exists(slot.FilePath)) return;

        var startPos = slot.Reader.CurrentTime.TotalSeconds;
        foreach (var devId in _slaveDeviceIds)
        {
            if (devId < 0 || devId >= WaveOut.DeviceCount) continue;
            try
            {
                var reader = new AudioFileReader(slot.FilePath) { Volume = 1.0f };
                if (startPos > 0)
                    reader.CurrentTime = TimeSpan.FromSeconds(Math.Clamp(startPos, 0, reader.TotalTime.TotalSeconds));

                var gain = new SoftLimiterSampleProvider(reader, slot.Gain.Gain);
                var outDev = new WaveOutEvent { DeviceNumber = devId, DesiredLatency = 100 };
                outDev.Init(ToMixFormat(gain));
                outDev.Volume = (float)_masterVol;
                outDev.Play();

                _slaves.Add(new SlaveOutput { Output = outDev, Reader = reader, Gain = gain });
            }
            catch { }
        }
    }

    private void DestroySlaves()
    {
        foreach (var s in _slaves)
        {
            try { s.Output.Stop(); } catch { }
            try { s.Output.Dispose(); } catch { }
            try { s.Reader.Dispose(); } catch { }
        }
        _slaves.Clear();
    }

    private void SyncSlaves()
    {
        if (_slotA == null || _slaves.Count == 0) return;
        var pos = _slotA.Reader.CurrentTime;
        foreach (var s in _slaves)
        {
            try
            {
                if (Math.Abs((s.Reader.CurrentTime - pos).TotalMilliseconds) > 80)
                    s.Reader.CurrentTime = pos;
            }
            catch { }
        }
    }

    private static ISampleProvider ToMixFormat(ISampleProvider p)
    {
        if (p.WaveFormat.Channels == 1)
            p = new MonoToStereoSampleProvider(p);
        if (p.WaveFormat.SampleRate != 44100)
            p = new WdlResamplingSampleProvider(p, 44100);
        return p;
    }

    private void StartCrossfade(PlaylistItem nextItem, double duration)
    {
        if (!File.Exists(nextItem.FilePath)) return;

        _fadeCts?.Cancel();
        _fadeCts = new CancellationTokenSource();
        var token = _fadeCts.Token;

        // Clean up any previous B slot if user skipped rapidly during a fade
        if (_slotB != null)
        {
            try { _mixer?.RemoveMixerInput(_slotB.MixerInput); } catch { }
            try { _slotB.Reader.Dispose(); } catch { }
            _slotB = null;
        }

        _slotB = CreateSlot(nextItem, nextItem.TrimStartSeconds, 0.0f);
        _mixer?.AddMixerInput(_slotB.MixerInput);

        _currentFadeDuration = duration;
        _currentFadeProgress = 0.0;
        State = PlayerState.Fading;

        _fadeThread = new Thread(() =>
        {
            var sw = Stopwatch.StartNew();
            var durationMs = duration * 1000.0;

            while (!token.IsCancellationRequested)
            {
                var progress = Math.Clamp(sw.Elapsed.TotalMilliseconds / durationMs, 0.0, 1.0);
                _currentFadeProgress = progress;

                // Equal-power crossfade curve
                var fadeOut = (float)Math.Cos(progress * Math.PI * 0.5);
                var fadeIn = (float)Math.Sin(progress * Math.PI * 0.5);

                lock (_lock)
                {
                    if (_slotA != null) _slotA.Fade.Volume = fadeOut;
                    if (_slotB != null) _slotB.Fade.Volume = fadeIn;
                }

                if (progress >= 1.0) break;
                Thread.Sleep(16);
            }

            if (token.IsCancellationRequested) return;

            lock (_lock)
            {
                if (_slotA != null)
                {
                    try { _mixer?.RemoveMixerInput(_slotA.MixerInput); } catch { }
                    try { _slotA.Reader.Dispose(); } catch { }
                }
                _slotA = _slotB;
                _slotB = null;
                if (_slotA != null)
                    _slotA.Fade.Volume = 1.0f;

                _currentFadeDuration = 0;
                _currentFadeProgress = 0.0;
                State = _slotA != null ? PlayerState.Playing : PlayerState.Stopped;

                if (_slotA != null)
                    CreateSlaves(_slotA);
            }

            OnTrackStarted?.Invoke();
        })
        { IsBackground = true, Name = "AudioCrossfade" };
        _fadeThread.Start();
    }

    public void Stop(int softFadeMs = 0)
    {
        if (softFadeMs > 0 && (State == PlayerState.Playing || State == PlayerState.Fading) && _slotA != null)
        {
            FadeOutAndExecute(softFadeMs, () =>
            {
                lock (_lock) { StopInternal(); }
                OnAllStopped?.Invoke();
            });
            return;
        }

        lock (_lock) { StopInternal(); }
        OnAllStopped?.Invoke();
    }

    public void Pause(int softFadeMs = 0)
    {
        bool? nowPaused = null;
        lock (_lock)
        {
            if (State == PlayerState.Playing || State == PlayerState.Fading)
            {
                if (softFadeMs > 0 && _slotA != null)
                {
                    FadeOutAndExecute(softFadeMs, () =>
                    {
                        lock (_lock)
                        {
                            if (State == PlayerState.Playing || State == PlayerState.Fading)
                            {
                                _output?.Pause();
                                foreach (var s in _slaves) s.Output.Pause();
                                if (_slotA != null) _slotA.Fade.Volume = 1.0f;
                                State = PlayerState.Paused;
                            }
                        }
                        OnPauseChanged?.Invoke(true);
                    });
                    return;
                }

                _output?.Pause();
                foreach (var s in _slaves) s.Output.Pause();
                State = PlayerState.Paused;
                nowPaused = true;
            }
            else if (State == PlayerState.Paused)
            {
                if (_slotA != null) _slotA.Fade.Volume = 1.0f;
                _output?.Play();
                foreach (var s in _slaves) s.Output.Play();
                State = PlayerState.Playing;
                nowPaused = false;
            }
        }

        if (nowPaused.HasValue)
            OnPauseChanged?.Invoke(nowPaused.Value);
    }

    private void FadeOutAndExecute(int fadeMs, Action onComplete)
    {
        _fadeCts?.Cancel();
        _fadeCts = new CancellationTokenSource();
        var token = _fadeCts.Token;

        new Thread(() =>
        {
            var sw = Stopwatch.StartNew();
            float startA = 1.0f;
            float startB = 0.0f;
            lock (_lock)
            {
                if (_slotA != null) startA = _slotA.Fade.Volume;
                if (_slotB != null) startB = _slotB.Fade.Volume;
            }

            while (!token.IsCancellationRequested)
            {
                double p = Math.Clamp(sw.Elapsed.TotalMilliseconds / fadeMs, 0.0, 1.0);
                lock (_lock)
                {
                    if (_slotA != null) _slotA.Fade.Volume = startA * (float)(1.0 - p);
                    if (_slotB != null) _slotB.Fade.Volume = startB * (float)(1.0 - p);
                }
                if (p >= 1.0) break;
                Thread.Sleep(15);
            }

            if (!token.IsCancellationRequested)
                onComplete();
        })
        { IsBackground = true }.Start();
    }

    private void StopInternal()
    {
        _fadeCts?.Cancel();
        _monitorCts?.Cancel();
        _fadeThread = null;
        _monitorThread = null;

        try { _output?.Stop(); } catch { }

        if (_mixer != null)
        {
            try
            {
                if (_slotA != null) _mixer.RemoveMixerInput(_slotA.MixerInput);
                if (_slotB != null) _mixer.RemoveMixerInput(_slotB.MixerInput);
            }
            catch { }
        }

        try { _slotA?.Reader.Dispose(); } catch { }
        try { _slotB?.Reader.Dispose(); } catch { }
        _slotA = null;
        _slotB = null;

        try { _output?.Dispose(); } catch { }
        _output = null;
        _mixer = null;

        DestroySlaves();
        State = PlayerState.Stopped;
        _currentFadeDuration = 0;
        _currentFadeProgress = 0.0;
    }

    public void SetVolume(double volume)
    {
        float g = (float)Math.Clamp(volume, 0.25, 2.0);
        lock (_lock)
        {
            if (_slotA != null) _slotA.Gain.Gain = g;
            foreach (var s in _slaves)
                s.Gain.Gain = g;
        }
    }

    public void SetLoop(bool loop)
    {
        lock (_lock)
        {
            if (_slotA != null) _slotA.Loop = loop;
        }
    }

    public void UpdateTrim(double trimStart, double? trimEnd)
    {
        lock (_lock)
        {
            if (_slotA == null) return;
            var total = _slotA.Reader.TotalTime.TotalSeconds;
            _slotA.TrimStart = Math.Clamp(trimStart, 0, Math.Max(0, total - 0.1));
            _slotA.TrimEnd = trimEnd;
        }
    }

    public void Seek(double positionSeconds)
    {
        lock (_lock)
        {
            if (_slotA == null) return;
            var target = Math.Clamp(positionSeconds, _slotA.TrimStart, Math.Max(_slotA.TrimStart, _slotA.EffectiveEnd - 0.05));
            _slotA.Reader.CurrentTime = TimeSpan.FromSeconds(target);
            SyncSlaves();
        }
    }

    private void StartMonitor()
    {
        _monitorCts?.Cancel();
        _monitorCts = new CancellationTokenSource();
        var token = _monitorCts.Token;

        _monitorThread = new Thread(() =>
        {
            while (!token.IsCancellationRequested)
            {
                Thread.Sleep(50);
                bool ended = false;
                double pos = 0;

                lock (_lock)
                {
                    if (_slotA == null || _slotA.Reader == null) continue;
                    pos = _slotA.Reader.CurrentTime.TotalSeconds;

                    if (State == PlayerState.Playing)
                    {
                        var endSec = _slotA.EffectiveEnd;
                        var nearTrimEnd = pos >= endSec - 0.08;
                        var nearBytesEnd = !_slotA.TrimEnd.HasValue && _slotA.Reader.Position >= _slotA.Reader.Length - 4096;

                        if (nearTrimEnd || nearBytesEnd)
                        {
                            if (_slotA.Loop)
                            {
                                _slotA.Reader.CurrentTime = TimeSpan.FromSeconds(_slotA.TrimStart);
                                SyncSlaves();
                            }
                            else
                            {
                                State = PlayerState.Stopped;
                                ended = true;
                            }
                        }
                    }
                }

                if (State == PlayerState.Playing)
                    OnPositionUpdated?.Invoke(pos);

                if (ended)
                {
                    OnTrackEnded?.Invoke();
                    return;
                }
            }
        })
        { IsBackground = true, Name = "AudioMonitor" };
        _monitorThread.Start();
    }

    public void Dispose()
    {
        lock (_lock)
        {
            StopInternal();
        }
    }
}
