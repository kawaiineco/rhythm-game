using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// 플레이테스트 기록기. 한 판이 끝날 때마다 CSV 한 줄을 덧붙인다.
// 판정 수치(윈도우, 등급 컷, 게이지 증감)를 감이 아니라 실제 기록으로 정하려는 용도다.
//
// 기록 위치: Application.persistentDataPath/playtest_log.csv   (Inspector 우클릭 → "로그 폴더 열기")
// 오프셋(ms)은 입력 - 목표. 음수: 빠름, 양수: 느림. 보정값을 이미 적용한 뒤의 값이다.
// 중간에 그만둔 판은 기록하지 않는다 (끝까지 간 판만).
public class PlaytestLog : MonoBehaviour
{
    [SerializeField] BeatClock clock;
    [SerializeField] JudgementSystem judgement;
    [SerializeField] ScoreModel score;
    [SerializeField] GameFlow flow;
    [SerializeField] BeatSequencer sequencer;

    [Tooltip("지금 플레이하는 사람 이름이나 번호. 테스터가 바뀔 때마다 바꾼다")]
    [SerializeField] string player = "me";

    const string FileName = "playtest_log.csv";

    readonly List<double> offsets = new List<double>();
    readonly Dictionary<int, int> troubleBySection = new Dictionary<int, int>();   // 구간 번호 → Miss + AvoidFail 수
    float minGauge;
    int plays;

    string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);

    void OnEnable()
    {
        judgement.OnJudged += HandleJudged;
        score.OnGaugeChanged += HandleGauge;
        flow.OnStateChanged += HandleState;
        flow.OnStageFinished += HandleFinished;
    }

    void OnDisable()
    {
        judgement.OnJudged -= HandleJudged;
        score.OnGaugeChanged -= HandleGauge;
        flow.OnStateChanged -= HandleState;
        flow.OnStageFinished -= HandleFinished;
    }

    void Start()
    {
        Debug.Log("[PlaytestLog] 기록 파일: " + Path);
    }

    void HandleState(GameState prev, GameState next)
    {
        // 새 판이 시작될 때 모은 값을 비운다 (일시정지에서 돌아올 때는 유지)
        if (next == GameState.Playing && prev != GameState.Paused)
        {
            offsets.Clear();
            troubleBySection.Clear();
            minGauge = score.Gauge;
        }
    }

    void HandleGauge(float g)
    {
        if (g < minGauge) minGauge = g;
    }

    void HandleJudged(JudgeResult r)
    {
        if (flow.State != GameState.Playing) return;

        if (r.judgement == Judgement.Perfect || r.judgement == Judgement.Good)
            offsets.Add(r.offsetMs);

        if ((r.judgement == Judgement.Miss || r.judgement == Judgement.AvoidFail) && r.ev != null)
        {
            int s = SectionAt(r.ev.beat);
            int n;
            troubleBySection.TryGetValue(s, out n);
            troubleBySection[s] = n + 1;
        }
    }

    // beat가 속한 구간 번호
    int SectionAt(double beat)
    {
        int found = 0;
        var p = sequencer.Program;
        if (p == null) return 0;
        foreach (var ins in p.code)
        {
            if (ins.op != Op.Section) continue;
            if (ins.beat <= beat) found = ins.index;
            else break;
        }
        return found;
    }

    void HandleFinished(StageResult r)
    {
        var ci = CultureInfo.InvariantCulture;

        double mean = 0, sd = 0;
        if (offsets.Count > 0)
        {
            foreach (double o in offsets) mean += o;
            mean /= offsets.Count;
            foreach (double o in offsets) sd += (o - mean) * (o - mean);
            sd = Math.Sqrt(sd / offsets.Count);
        }

        // 구간별 실수: "이름:수|이름:수" 형태
        var trouble = new StringBuilder();
        var p = sequencer.Program;
        if (p != null)
        {
            foreach (var ins in p.code)
            {
                if (ins.op != Op.Section) continue;
                int n;
                troubleBySection.TryGetValue(ins.index, out n);
                if (trouble.Length > 0) trouble.Append('|');
                trouble.Append(ins.text).Append(':').Append(n);
            }
        }

        bool newFile = !File.Exists(Path);
        var sb = new StringBuilder();
        if (newFile)
            sb.AppendLine("time,player,grade,cleared,accuracy,gauge,minGauge,perfect,good,miss,avoidPass,avoidFail,empty,maxCombo,offsetMeanMs,offsetSdMs,calibrationMs,trouble");

        sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", ci)).Append(',');
        sb.Append(Quote(player)).Append(',');
        sb.Append(r.grade).Append(',');
        sb.Append(r.cleared ? 1 : 0).Append(',');
        sb.Append((r.accuracy * 100.0).ToString("0.0", ci)).Append(',');
        sb.Append(r.gauge.ToString("0", ci)).Append(',');
        sb.Append(minGauge.ToString("0", ci)).Append(',');
        sb.Append(score.GetCount(Judgement.Perfect)).Append(',');
        sb.Append(score.GetCount(Judgement.Good)).Append(',');
        sb.Append(score.GetCount(Judgement.Miss)).Append(',');
        sb.Append(score.GetCount(Judgement.AvoidPass)).Append(',');
        sb.Append(score.GetCount(Judgement.AvoidFail)).Append(',');
        sb.Append(score.GetCount(Judgement.Empty)).Append(',');
        sb.Append(score.MaxCombo).Append(',');
        sb.Append(mean.ToString("0.0", ci)).Append(',');
        sb.Append(sd.ToString("0.0", ci)).Append(',');
        sb.Append((clock.Calibration * 1000.0).ToString("0.0", ci)).Append(',');
        sb.Append(Quote(trouble.ToString()));
        sb.AppendLine();

        try
        {
            File.AppendAllText(Path, sb.ToString(), new UTF8Encoding(newFile));   // 새 파일이면 BOM을 붙여 엑셀에서 한글이 안 깨진다
            plays++;
            Debug.Log("[PlaytestLog] " + plays + "판 기록함 (" + r.grade + ", " + (r.accuracy * 100.0).ToString("0.0", ci) + "%)");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[PlaytestLog] 기록 실패: " + e.Message);
        }
    }

    static string Quote(string s)
    {
        return "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
    }

    [ContextMenu("로그 폴더 열기")]
    void OpenFolder()
    {
        Application.OpenURL("file://" + Application.persistentDataPath);
    }
}
