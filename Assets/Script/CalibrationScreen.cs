using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 보정 화면(임시 IMGUI 버전). 클릭 소리를 듣고 스페이스를 박에 맞춰 누른다.
// 씬 구성: BeatClock(+AudioSource, 클릭 트랙) 하나와 이 스크립트 하나만 있는 별도 씬을 권장.
// 화면 깜빡임은 일부러 넣지 않았다. 화면 지연이 섞이면 소리 기준 보정이 흐려진다.
//
// 키: Space = 누르기, Enter = 다음/저장, R = 처음부터 다시, Esc = 취소(이전 값 유지)
public class CalibrationScreen : MonoBehaviour
{
    enum State { Intro, Measuring, Result, Verifying, Verified, Saved, Failed }

    [SerializeField] BeatClock clock;

    [Header("측정 횟수")]
    [SerializeField] int discardCount = 4;    // 앞의 연습 입력(버림)
    [SerializeField] int measureCount = 20;   // 버린 뒤 모을 입력
    [SerializeField] int verifyCount = 12;    // 검증 실행에서 모을 입력

    [Header("기준 (초)")]
    [SerializeField] double strayLimit = 0.18;    // 박에서 이보다 먼 입력은 무시
    [SerializeField] double spreadWarn = 0.050;   // 사분위 범위가 이보다 크면 다시 측정 권장
    [SerializeField] double verifyOk = 0.020;     // 검증 잔차가 이 안이면 통과
    [SerializeField] double saveLimit = 0.200;    // 저장 값 한계(±)

    // 타이틀 메뉴에서 열었다 닫을 수 있다. 닫을 때 한 번 호출된다.
    public event System.Action Closed;

    State state = State.Intro;
    int openedFrame = -1;
    InputAction tap;
    readonly List<double> offsets = new List<double>();
    int accepted;            // 유효 입력 수(버린 것 포함)
    int lastTapBeat = -1;
    double measuredMedian, measuredSpread, verifyMedian;
    double previousCalibration;
    string notice = "";

    GUIStyle style;
    int styleHeight;
    int bodySize, headSize;

    void OnEnable()
    {
        // 다시 열릴 때마다 처음 상태로 되돌린다
        state = State.Intro;
        offsets.Clear();
        accepted = 0;
        lastTapBeat = -1;
        notice = "";
        previousCalibration = PlayerPrefs.GetFloat(BeatClock.PrefKey, (float)clock.Calibration);
        clock.Calibration = previousCalibration;
        openedFrame = Time.frameCount;   // 열게 만든 Enter가 같은 프레임에 측정 시작으로 읽히지 않게 한다

        tap = new InputAction("tap", InputActionType.Button, "<Keyboard>/space");
        tap.performed += ctx => OnTap(ctx.time);
        tap.Enable();
    }

    void OnDisable()
    {
        if (clock != null) clock.Stop();   // 닫을 때 클릭 트랙이 남지 않게
        tap.Disable();
        tap.Dispose();
    }

    void Start()
    {
        previousCalibration = clock.Calibration;   // BeatClock.Awake가 저장값을 읽은 뒤
    }

    // ---- 진행 ----

    void StartRun(bool verify)
    {
        offsets.Clear();
        accepted = 0;
        lastTapBeat = -1;
        notice = "";
        clock.Calibration = verify ? measuredMedian : 0.0;   // 측정은 보정 0에서, 검증은 후보값으로
        clock.Play();
        state = verify ? State.Verifying : State.Measuring;
    }

    void OnTap(double inputRealtime)
    {
        if (state != State.Measuring && state != State.Verifying) return;
        if (!clock.IsPlaying) return;

        double t = clock.InputTimeToSongTime(inputRealtime);
        int beat = (int)System.Math.Round(clock.TimeToBeat(t));
        if (beat < 0) return;

        double off = t - clock.BeatToTime(beat);       // +: 늦음, -: 빠름
        if (System.Math.Abs(off) > strayLimit) { notice = "박에서 멀어서 무시했어요"; return; }
        if (beat == lastTapBeat) return;               // 같은 박에 두 번 누른 것
        lastTapBeat = beat;
        notice = "";

        accepted++;
        if (accepted <= discardCount) return;
        offsets.Add(off);

        int need = state == State.Measuring ? measureCount : verifyCount;
        if (offsets.Count >= need) Finish();
    }

    void Finish()
    {
        clock.Pause();
        if (state == State.Measuring)
        {
            measuredMedian = Median(offsets);
            measuredSpread = Iqr(offsets);
            state = State.Result;
        }
        else
        {
            verifyMedian = Median(offsets);
            state = State.Verified;
        }
    }

    void Save()
    {
        double v = System.Math.Max(-saveLimit, System.Math.Min(saveLimit, measuredMedian));
        PlayerPrefs.SetFloat(BeatClock.PrefKey, (float)v);
        PlayerPrefs.Save();
        clock.Calibration = v;
        previousCalibration = v;     // 저장 뒤 Esc를 눌러도 새 값이 유지되게
        state = State.Saved;
    }

    void Cancel()
    {
        clock.Pause();
        clock.Calibration = previousCalibration;
        state = State.Intro;
    }

    void Close()
    {
        clock.Stop();
        clock.Calibration = previousCalibration;
        Closed?.Invoke();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
        bool redo = kb.rKey.wasPressedThisFrame;

        if (Time.frameCount == openedFrame) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            // 처음 화면과 저장 직후에는 보정 화면을 닫고, 측정 중간이면 처음 화면으로 돌아간다
            if (state == State.Intro || state == State.Saved) Close();
            else Cancel();
            return;
        }

        // 곡이 끝났는데 입력이 모자란 경우
        if ((state == State.Measuring || state == State.Verifying) && !clock.IsPlaying)
        {
            state = State.Failed;
            return;
        }

        switch (state)
        {
            case State.Intro:
            case State.Failed:
            case State.Saved:
                if (enter || redo) StartRun(false);
                break;
            case State.Result:
                if (enter) StartRun(true);        // 후보값으로 검증
                else if (redo) StartRun(false);
                break;
            case State.Verified:
                if (enter) Save();
                else if (redo) StartRun(false);
                break;
        }
    }

    // ---- 통계 ----

    static double Median(List<double> v)
    {
        var s = new List<double>(v);
        s.Sort();
        int n = s.Count;
        return n % 2 == 1 ? s[n / 2] : (s[n / 2 - 1] + s[n / 2]) * 0.5;
    }

    static double Iqr(List<double> v)
    {
        var s = new List<double>(v);
        s.Sort();
        int n = s.Count;
        return s[(n * 3) / 4] - s[n / 4];
    }

    static string Ms(double sec)
    {
        return (sec * 1000.0).ToString("+0.0;-0.0;0.0") + " ms";
    }

    // ---- 화면 ----

    void OnGUI()
    {
        if (style == null || styleHeight != Screen.height)
        {
            styleHeight = Screen.height;
            // 게임 UI와 같은 글꼴(UiKit.DefaultFont). Galmuri는 11의 배수 크기에서 또렷하다
            bodySize = Mathf.Max(22, Mathf.RoundToInt(Screen.height / 24f / 11f) * 11);
            headSize = Mathf.RoundToInt(bodySize * 1.5f / 11f) * 11;
            style = new GUIStyle(GUI.skin.label)
            {
                font = UiKit.DefaultFont,
                fontSize = bodySize,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                richText = true
            };
            style.normal.textColor = Color.white;
        }

        // 뒤의 게임 화면이 비치지 않게 단색으로 덮는다
        var prevColor = GUI.color;
        GUI.color = new Color(0.17f, 0.11f, 0.10f, 1f);   // 타이틀과 같은 단색
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = prevColor;

        var r = new Rect(Screen.width * 0.1f, Screen.height * 0.1f, Screen.width * 0.8f, Screen.height * 0.8f);
        GUI.Label(r, Decorate(BuildText()), style);
    }

    // 첫 줄은 제목(크고 노란색), "Enter:"가 들어간 안내 줄은 옅은 색으로 꾸민다. 타이틀 화면과 같은 분위기
    string Decorate(string text)
    {
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i == 0) lines[i] = "<size=" + headSize + "><color=#FFE673>" + lines[i] + "</color></size>";
            else if (lines[i].Contains("Enter:")) lines[i] = "<color=#FFD9A0>" + lines[i] + "</color>";
        }
        return string.Join("\n", lines);
    }

    string BuildText()
    {
        switch (state)
        {
            case State.Intro:
                return "보정\n\n클릭 소리를 듣고, 소리에 맞춰 스페이스를 누르세요.\n"
                     + "처음 " + discardCount + "번은 연습이라 점수에 안 들어갑니다.\n"
                     + "실제로 플레이할 때와 같은 이어폰/스피커를 쓰세요.\n\n"
                     + "Enter: 시작     Esc: 돌아가기     (현재 저장값 " + Ms(previousCalibration) + ")";

            case State.Measuring:
                return "측정 중… 소리에 맞춰 누르세요\n\n"
                     + Mathf.Min(offsets.Count, measureCount) + " / " + measureCount
                     + (accepted <= discardCount ? "   (연습 중)" : "")
                     + (notice != "" ? "\n\n" + notice : "");

            case State.Result:
                {
                    string s = "측정 결과\n\n중앙값 " + Ms(measuredMedian)
                             + (measuredMedian > 0 ? "  (소리보다 늦게 누르는 편)" : measuredMedian < 0 ? "  (소리보다 빨리 누르는 편)" : "")
                             + "\n흩어짐 " + (measuredSpread * 1000.0).ToString("0") + " ms\n\n";
                    if (measuredSpread > spreadWarn) s += "입력이 들쭉날쭉해요. R로 다시 재는 걸 권장합니다.\n";
                    if (System.Math.Abs(measuredMedian) > saveLimit * 0.75) s += "값이 너무 커요. 박을 놓친 건 아닌지 확인하고 R로 다시 재세요.\n";
                    return s + "\nEnter: 이 값으로 검증     R: 다시";
                }

            case State.Verifying:
                return "검증 중… 같은 방식으로 누르세요\n\n"
                     + Mathf.Min(offsets.Count, verifyCount) + " / " + verifyCount
                     + (accepted <= discardCount ? "   (연습 중)" : "")
                     + (notice != "" ? "\n\n" + notice : "");

            case State.Verified:
                {
                    bool ok = System.Math.Abs(verifyMedian) <= verifyOk;
                    return "검증 결과\n\n남은 오차 " + Ms(verifyMedian) + (ok ? "   통과" : "   기준 초과")
                         + "\n적용할 값 " + Ms(measuredMedian) + "\n\n"
                         + (ok ? "" : "오차가 큽니다. R로 다시 재는 걸 권장합니다.\n")
                         + "\nEnter: 저장     R: 처음부터 다시     Esc: 취소";
                }

            case State.Saved:
                return "저장했습니다: " + Ms(clock.Calibration) + "\n\nEnter: 한 번 더 측정     Esc: 닫기";

            default:
                return "입력이 모자라서 끝났어요.\n\nEnter: 다시 시작";
        }
    }
}