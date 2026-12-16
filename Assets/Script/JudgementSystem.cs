using System;
using System.Collections.Generic;
using UnityEngine;

public class JudgementSystem : MonoBehaviour
{
    [SerializeField] BeatClock clock;

    [Header("판정 창 (초)")]
    [SerializeField] double perfectWindow = 0.050;
    [SerializeField] double goodWindow = 0.110;
    [Tooltip("창이 끝난 뒤 Miss를 확정하기까지 기다리는 여유")]
    [SerializeField] double missGrace = 0.050;

    public event Action<JudgeResult> OnJudged;

    readonly List<BeatEvent> events = new List<BeatEvent>();
    int firstPending;   // events[0 .. firstPending)는 모두 판정이 끝난 이벤트

    // 판정할 이벤트 목록을 넣는다. Demo(사부 시범)는 판정 대상이 아니라 걸러낸다.
    public void SetEvents(IEnumerable<BeatEvent> list)
    {
        events.Clear();
        foreach (var e in list)
        {
            if (e.kind == EventKind.Demo) continue;
            e.judged = false;
            events.Add(e);
        }
        events.Sort((a, b) => a.time.CompareTo(b.time));
        firstPending = 0;
    }

    // 입력 한 번을 가장 가까운 미판정 이벤트 하나에만 쓴다.
    public void OnInput(double inputSongTime)
    {
        BeatEvent best = null;
        double bestAbs = double.MaxValue;

        for (int i = firstPending; i < events.Count; i++)
        {
            var e = events[i];
            double diff = inputSongTime - e.time;
            if (diff < -goodWindow) break;      // 시간순 정렬이라 이후는 모두 더 먼 미래
            if (e.judged) continue;

            double abs = Math.Abs(diff);
            if (abs < bestAbs)
            {
                best = e;
                bestAbs = abs;
            }
        }

        if (best == null || bestAbs > goodWindow)
        {
            Emit(new JudgeResult(null, Judgement.Empty, 0));
            return;
        }

        best.judged = true;
        double offsetMs = (inputSongTime - best.time) * 1000.0;

        Judgement j;
        if (best.kind == EventKind.Avoid)
            j = Judgement.AvoidFail;
        else
            j = bestAbs <= perfectWindow ? Judgement.Perfect : Judgement.Good;

        Emit(new JudgeResult(best, j, offsetMs));
        AdvanceFirstPending();
    }

    // 창이 지난 이벤트를 Miss / AvoidPass로 확정한다.
    // 입력 이벤트는 Update보다 먼저 처리되므로, 이 시점에는 이번 프레임까지의 입력이 이미 반영되어 있다.
    void Update()
    {
        if (!clock.IsPlaying) return;
        FinalizeExpired(clock.SongTime);
    }

    // 스테이지가 끝날 때 남은 이벤트를 모두 확정한다 (곡이 먼저 끝난 경우 등).
    public void Flush()
    {
        FinalizeExpired(double.MaxValue);
    }

    void FinalizeExpired(double songTime)
    {
        for (int i = firstPending; i < events.Count; i++)
        {
            var e = events[i];
            if (songTime != double.MaxValue && e.time + goodWindow + missGrace > songTime) break;
            if (e.judged) continue;

            e.judged = true;
            var j = e.kind == EventKind.Avoid ? Judgement.AvoidPass : Judgement.Miss;
            Emit(new JudgeResult(e, j, 0));
        }
        AdvanceFirstPending();
    }

    void AdvanceFirstPending()
    {
        while (firstPending < events.Count && events[firstPending].judged)
            firstPending++;
    }

    void Emit(JudgeResult r) => OnJudged?.Invoke(r);
}
