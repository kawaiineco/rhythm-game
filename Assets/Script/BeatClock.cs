using System;
using UnityEngine;

public class BeatClock : MonoBehaviour
{
    [Header("오디오 및 기본 설정")]
    [SerializeField] AudioSource source;
    [SerializeField] double bpm = 120.0;
    [SerializeField] int beatsPerBar = 4;
    [SerializeField] double firstBeatOffset = 0.0;   // 곡 시작 ~ 첫 박 (초)
    [SerializeField] double calibration = 0.0;       // 오디오 지연 보정 (초)

    [Header("입력 시각 변환")]
    [Tooltip("dspTime 오프셋 추정값이 아래로 되돌아오는 속도. 시계 드리프트 추종용")]
    [SerializeField] double offsetDecay = 0.002;

    public const string PrefKey = "calibration_sec";   // 보정 화면이 저장하는 키
    public double Calibration { get => calibration; set => calibration = value; }
    public double Bpm => bpm;

    public event Action<int> OnBeat;          // 누적 박자 (0, 1, 2...)
    public event Action<int, int> OnBarBeat;  // (현재 마디, 마디 내 박자)
    public bool IsPlaying { get; private set; }

    double songStartDsp;
    double pauseStartDsp;
    double lastDspTime;
    double smoothSongTime;
    int lastBeat;

    double dspRealtimeOffset;

    public double SongTime => smoothSongTime;
    public double SongBeat => (SongTime - firstBeatOffset) * bpm / 60.0;

    void Awake()
    {
        dspRealtimeOffset = AudioSettings.dspTime - Time.realtimeSinceStartupAsDouble;
        calibration = PlayerPrefs.GetFloat(PrefKey, (float)calibration);
    }

    public void Play()
    {
        source.Stop();

        songStartDsp = AudioSettings.dspTime + 0.2;
        lastDspTime = AudioSettings.dspTime;
        smoothSongTime = -0.2 - calibration;

        source.PlayScheduled(songStartDsp);
        lastBeat = -1;
        IsPlaying = true;
    }

    public void Stop()
    {
        source.Stop();
        IsPlaying = false;
    }

    public void FinishKeepAudio()
    {
        IsPlaying = false;
    }

    public void Pause()
    {
        if (!IsPlaying) return;
        IsPlaying = false;
        pauseStartDsp = AudioSettings.dspTime;
        source.Pause();
    }

    public void Resume()
    {
        if (IsPlaying) return;
        double pausedDuration = AudioSettings.dspTime - pauseStartDsp;
        songStartDsp += pausedDuration;
        lastDspTime = AudioSettings.dspTime;
        source.UnPause();
        IsPlaying = true;
    }

    void Update()
    {
        UpdateDspRealtimeOffset();

        if (!IsPlaying) return;

        // 1. dspTime 계단 현상 방지 (프레임 보간)
        double currentDsp = AudioSettings.dspTime;
        double rawSongTime = currentDsp - songStartDsp - calibration;

        if (currentDsp != lastDspTime)
        {
            lastDspTime = currentDsp;
            if (Math.Abs(rawSongTime - smoothSongTime) > 0.015)
                smoothSongTime = rawSongTime;
            else
                smoothSongTime += (rawSongTime - smoothSongTime) * 0.5;
        }
        else
        {
            smoothSongTime += Time.unscaledDeltaTime;
        }

        // 첫 박자 도달 전 대기 및 곡 종료 체크
        if (SongTime < firstBeatOffset) return;
        if (source.clip != null && SongTime >= source.clip.length)
        {
            IsPlaying = false;
            return;
        }

        // 2. 박 이벤트 (프레임이 튀어도 건너뛴 박을 모두 발행)
        int current = (int)Math.Floor(SongBeat);
        while (lastBeat < current)
        {
            lastBeat++;
            OnBeat?.Invoke(lastBeat);

            var (bar, beatInBar) = GetBarAndBeat(lastBeat);
            OnBarBeat?.Invoke(bar, beatInBar);
        }
    }

    void UpdateDspRealtimeOffset()
    {
        double sample = AudioSettings.dspTime - Time.realtimeSinceStartupAsDouble;
        if (sample > dspRealtimeOffset)
            dspRealtimeOffset = sample;
        else
            dspRealtimeOffset += (sample - dspRealtimeOffset) * offsetDecay;
    }

    // 박(Beat) -> 시간(초)
    public double BeatToTime(double beat)
    {
        return firstBeatOffset + beat * 60.0 / bpm;
    }

    // 시간(초) -> 박(Beat)
    public double TimeToBeat(double time)
    {
        return (time - firstBeatOffset) * bpm / 60.0;
    }

    // 누적 박자 -> (마디, 마디 내 박자)
    public (int bar, int beatInBar) GetBarAndBeat(int totalBeat)
    {
        if (totalBeat < 0) return (0, 0);
        return (totalBeat / beatsPerBar, totalBeat % beatsPerBar);
    }

    // 3. 입력 시각 -> 곡 시간.
    public double InputTimeToSongTime(double inputRealtime)
    {
        double inputDsp = inputRealtime + dspRealtimeOffset;
        return inputDsp - songStartDsp - calibration;
    }

    // 판정용: 입력 시각과 목표 박자의 오차(ms). 음수(-): 빠름, 양수(+): 느림
    public double GetHitOffsetMs(double targetBeat, double inputRealtime)
    {
        double inputSongTime = InputTimeToSongTime(inputRealtime);
        return (inputSongTime - BeatToTime(targetBeat)) * 1000.0;
    }
}