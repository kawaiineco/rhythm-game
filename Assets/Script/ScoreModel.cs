using System;
using UnityEngine;

public class ScoreModel : MonoBehaviour
{
    [SerializeField] JudgementSystem judgement;

    [Header("게이지 (초안 수치)")]
    [SerializeField] float startGauge = 50f;
    [SerializeField] float maxGauge = 100f;
    [SerializeField] float perfectGain = 2f;
    [SerializeField] float goodGain = 1f;
    [SerializeField] float missLoss = -6f;
    [SerializeField] float emptyLoss = -1f;

    [Header("정확도 가중치")]
    [SerializeField] double goodWeight = 0.6;

    public event Action<float> OnGaugeChanged;
    public event Action OnGaugeEmpty;

    public float Gauge { get; private set; }
    public int Judged { get; private set; }          // 정확도 분모 (빈 입력 제외)
    public double WeightSum { get; private set; }
    public double Accuracy => Judged == 0 ? 0 : WeightSum / Judged;

    public bool EmptyPenaltyEnabled { get; set; } = true;

    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public event Action<int> OnComboChanged;

    public int AvoidPassCount { get; private set; }
    public int AvoidFailCount { get; private set; }

    readonly int[] counts = new int[Enum.GetValues(typeof(Judgement)).Length];   // 판정 종류별 횟수
    public int GetCount(Judgement j) { return counts[(int)j]; }

    public bool CountingEnabled { get; set; } = true;

    bool emptyFired;

    void OnEnable()
    {
        ResetScore();
        judgement.OnJudged += HandleJudged;
    }

    void OnDisable()
    {
        judgement.OnJudged -= HandleJudged;
    }

    public void ResetScore()
    {
        Gauge = startGauge;
        Judged = 0;
        WeightSum = 0;
        emptyFired = false;
        Array.Clear(counts, 0, counts.Length);
        AvoidPassCount = 0;
        AvoidFailCount = 0;
        Combo = 0;
        MaxCombo = 0;
        OnComboChanged?.Invoke(0);
        OnGaugeChanged?.Invoke(Gauge);
    }

    void HandleJudged(JudgeResult r)
    {
        if (!CountingEnabled) return;

        Judgement j = r.judgement;
        if (j == Judgement.AvoidPass) { AvoidPassCount++; j = Judgement.Perfect; }
        else if (j == Judgement.AvoidFail) { AvoidFailCount++; j = Judgement.Miss; }

        counts[(int)j]++;
        float delta = 0f;
        double weight = 0;
        bool counted = true;

        switch (j)
        {
            case Judgement.Perfect: delta = perfectGain; weight = 1.0; break;
            case Judgement.Good: delta = goodGain; weight = goodWeight; break;
            case Judgement.Miss: delta = missLoss; weight = 0; break;
            case Judgement.Empty: delta = EmptyPenaltyEnabled ? emptyLoss : 0f; counted = false; break;
        }

        if (counted)
        {
            Judged++;
            WeightSum += weight;
        }

        switch (j)
        {
            case Judgement.Perfect:
            case Judgement.Good:
                Combo++;
                if (Combo > MaxCombo) MaxCombo = Combo;
                OnComboChanged?.Invoke(Combo);
                break;
            case Judgement.Miss:
                if (Combo != 0)
                {
                    Combo = 0;
                    OnComboChanged?.Invoke(0);
                }
                break;
        }

        Gauge = Mathf.Clamp(Gauge + delta, 0f, maxGauge);
        OnGaugeChanged?.Invoke(Gauge);

        if (Gauge <= 0f && !emptyFired)
        {
            emptyFired = true;
            OnGaugeEmpty?.Invoke();
        }
    }
}