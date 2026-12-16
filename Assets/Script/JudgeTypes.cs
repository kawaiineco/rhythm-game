using System;

public enum EventKind { Demo, Hit, Avoid }

public enum Judgement
{
    Perfect,
    Good,
    Miss,
    AvoidPass,
    AvoidFail,
    Empty
}

[Serializable]
public class BeatEvent
{
    public double beat;
    public double time;
    public EventKind kind;
    public bool judged;

    public BeatEvent(double beat, double time, EventKind kind)
    {
        this.beat = beat;
        this.time = time;
        this.kind = kind;
    }
}

public struct JudgeResult
{
    public BeatEvent ev;
    public Judgement judgement;
    public double offsetMs;

    public JudgeResult(BeatEvent ev, Judgement judgement, double offsetMs)
    {
        this.ev = ev;
        this.judgement = judgement;
        this.offsetMs = offsetMs;
    }
}