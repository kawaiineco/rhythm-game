using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum GameState { Title, Playing, Paused, Result }

// 결과 등급. Fail은 게이지 0 또는 정확도가 B 기준 미만(클리어 실패)이다.
public enum Grade { Fail, B, A, S }

public struct StageResult
{
    public bool cleared;
    public Grade grade;
    public string reason;    // 실패 이유 (성공이면 빈 문자열)
    public double accuracy;
    public float gauge;
}

// 게임 진행을 맡는 유한 상태 기계(FSM).
//
//   Title ──Enter──▶ Playing ──Esc/포커스 잃음──▶ Paused
//     ▲               │  ▲                         │
//     │               │  └────Esc/Enter────────────┤
//     │   곡 끝/게이지 0                        T (타이틀로)
//     │               ▼                            │
//     └──Esc──────── Result ◀─────────────────────┘ (Result → Playing: Enter 로 다시)
//
// 허용된 전이는 Allowed()에 모여 있고, 그 밖의 전이는 막고 경고를 찍는다.
public class GameFlow : MonoBehaviour
{
    [SerializeField] BeatClock clock;
    [SerializeField] BeatSequencer sequencer;
    [SerializeField] JudgementSystem judgement;
    [SerializeField] ScoreModel score;

    [Header("등급 기준: 정확도 (초안)")]
    [Tooltip("이 값 미만이면 클리어 실패")]
    [SerializeField, Range(0f, 1f)] float gradeB = 0.70f;
    [SerializeField, Range(0f, 1f)] float gradeA = 0.85f;
    [SerializeField, Range(0f, 1f)] float gradeS = 0.95f;

    [Header("옵션")]
    [Tooltip("창이 포커스를 잃으면 자동 일시정지. 에디터에서는 Inspector 등을 클릭해도 멈춘다")]
    [SerializeField] bool pauseOnFocusLoss = true;

    public GameState State { get; private set; } = GameState.Title;
    public StageResult Result { get; private set; }

    public event Action<GameState, GameState> OnStateChanged;   // (이전, 새)
    public event Action<StageResult> OnStageFinished;

    // 대사: 박자표의 say가 나오면 곡을 멈추고 스페이스를 기다린다. 상태(State)는 Playing 그대로이고 이 플래그로만 구분한다.
    // 대사 중에 Esc로 일시정지했다가 돌아와도 대사는 그대로 남고, 스페이스를 눌러야 곡이 다시 흐른다.
    public bool InDialogue { get; private set; }
    public string DialogueText { get; private set; } = "";
    public event Action<bool, string> OnDialogueChanged;   // (대사 중인지, 문구)

    bool finishing;   // FinishStage 중복 호출 방지

    // ---- 타이틀 메뉴 ----
    // 0 = 시작하기, 1 = 캘리브레이션 설정
    public static readonly string[] MenuItems = { "시작하기", "캘리브레이션 설정" };
    public int MenuIndex { get; private set; }
    public bool InCalibration { get; private set; }
    public event Action OnMenuChanged;   // 선택 항목이 바뀌었거나 보정 화면이 열리고 닫힐 때

    [Header("캘리브레이션 (같은 씬 안의 별도 오브젝트)")]
    [Tooltip("BeatClock(클릭 트랙) + CalibrationScreen이 들어 있는 오브젝트. 평소에는 꺼 둔다")]
    [SerializeField] GameObject calibrationRoot;
    [SerializeField] CalibrationScreen calibrationScreen;

    // ---------------------------------------------------------------
    // 시작과 연결
    // ---------------------------------------------------------------

    void OnEnable()
    {
        score.OnGaugeEmpty += HandleGaugeEmpty;
        sequencer.OnStageEnd += HandleStageEnd;
        sequencer.OnSectionStart += HandleSectionStart;
        sequencer.OnSay += HandleSay;
    }

    void OnDisable()
    {
        score.OnGaugeEmpty -= HandleGaugeEmpty;
        sequencer.OnStageEnd -= HandleStageEnd;
        sequencer.OnSectionStart -= HandleSectionStart;
        sequencer.OnSay -= HandleSay;
    }

    void Start()
    {
        clock.Stop();   // AudioSource의 Play On Awake 등으로 이미 소리가 나고 있어도 타이틀에서는 조용히 시작한다
        if (calibrationRoot != null) calibrationRoot.SetActive(false);

        if (!sequencer.Load())
        {
            enabled = false;   // 오류 내용은 sequencer가 Console에 찍었다
            return;
        }

        var p = sequencer.Program;
        Debug.Log($"[SCRIPT] 마디 {p.totalBars}, 구간 {p.SectionCount}, 누름 {p.HitCount}, 회피 {p.AvoidCount}, 시범 {p.DemoCount}, 판정 합계 {p.JudgedCount}");

        if (Math.Abs(p.bpm - clock.Bpm) > 0.001)
            Debug.LogWarning($"[SCRIPT] 박자표 bpm({p.bpm})과 BeatClock bpm({clock.Bpm})이 다릅니다. 시간은 BeatClock 기준으로 계산됩니다.");
    }

    // ---------------------------------------------------------------
    // 상태 전이
    // ---------------------------------------------------------------

    static bool Allowed(GameState from, GameState to)
    {
        switch (from)
        {
            case GameState.Title:   return to == GameState.Playing;
            case GameState.Playing: return to == GameState.Paused || to == GameState.Result;
            case GameState.Paused:  return to == GameState.Playing || to == GameState.Title;
            case GameState.Result:  return to == GameState.Playing || to == GameState.Title;
        }
        return false;
    }

    void ChangeState(GameState next)
    {
        if (!Allowed(State, next))
        {
            Debug.LogWarning($"[FLOW] 허용되지 않는 전이: {State} -> {next}");
            return;
        }

        GameState prev = State;
        State = next;
        Enter(next, prev);
        OnStateChanged?.Invoke(prev, next);
    }

    void Enter(GameState state, GameState prev)
    {
        switch (state)
        {
            case GameState.Title:
                clock.Stop();    // Paused/Result에서 왔을 때 음악을 완전히 끈다 (Result에서는 곡 꼬리가 아직 흐르는 중일 수 있다)
                SetDialogue(false, "");
                MenuIndex = 0;
                OnMenuChanged?.Invoke();
                break;

            case GameState.Playing:
                if (prev == GameState.Paused)
                {
                    if (!InDialogue) clock.Resume();   // 대사 중이었다면 스페이스를 눌러야 다시 흐른다
                }
                else StartStage();
                break;

            case GameState.Paused:
                clock.Pause();
                break;

            case GameState.Result:
                SetDialogue(false, "");
                break;   // 결과 계산은 FinishStage에서 끝났다
        }
    }

    void StartStage()
    {
        finishing = false;
        SetDialogue(false, "");
        judgement.SetEvents(sequencer.BuildJudgeEvents());
        score.ResetScore();
        score.CountingEnabled = true;
        score.EmptyPenaltyEnabled = false;   // 첫 구간 시작 전에는 빈 입력을 벌하지 않는다. 구간이 시작되면 갱신
        sequencer.Begin();
        clock.Play();
    }

    // ---------------------------------------------------------------
    // 입력과 매 프레임
    // ---------------------------------------------------------------

    void Update()
    {
        var kb = Keyboard.current;
        bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
        bool t = kb != null && kb.tKey.wasPressedThisFrame;

        switch (State)
        {
            case GameState.Title:
                if (clock.IsPlaying)
                {
                    // 임시 테스트 스크립트(JudgeTest, BeatTest 등)가 clock.Play()를 불렀다
                    Debug.LogWarning("[FLOW] 타이틀인데 곡이 재생 중이라 멈춥니다. Hierarchy에서 JudgeTest / BeatTest 같은 임시 스크립트를 끄세요.");
                    clock.Stop();
                }
                if (InDialogue) SetDialogue(false, "");   // 임시 스크립트가 곡을 틀어 대사가 새어 나와도 타이틀에서는 지운다
                if (InCalibration) break;   // 보정 화면이 입력을 가져간다
                if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) MoveMenu(-1);
                else if (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) MoveMenu(1);
                else if (enter)
                {
                    if (MenuIndex == 0) ChangeState(GameState.Playing);
                    else OpenCalibration();
                }
                break;

            case GameState.Playing:
                if (esc) ChangeState(GameState.Paused);
                else if (InDialogue)
                {
                    // 입력 시스템 콜백(InputHandler)이 이 프레임 Update보다 먼저 돌고, 곡이 멈춰 있어서 그 입력은 판정되지 않는다.
                    if (kb != null && kb.spaceKey.wasPressedThisFrame) EndDialogue();
                }
                else if (!clock.IsPlaying) FinishStage(true);   // BeatClock이 곡 끝에서 멈췄다
                break;

            case GameState.Paused:
                if (esc || enter) ChangeState(GameState.Playing);
                else if (t) ChangeState(GameState.Title);
                break;

            case GameState.Result:
                if (enter) ChangeState(GameState.Playing);
                else if (esc) ChangeState(GameState.Title);
                break;
        }
    }

    void MoveMenu(int dir)
    {
        MenuIndex = (MenuIndex + dir + MenuItems.Length) % MenuItems.Length;
        OnMenuChanged?.Invoke();
    }

    void OpenCalibration()
    {
        if (calibrationRoot == null || calibrationScreen == null)
        {
            Debug.LogWarning("[FLOW] GameFlow에 Calibration Root / Calibration Screen을 연결하세요.");
            return;
        }
        InCalibration = true;
        calibrationScreen.Closed += CloseCalibration;
        calibrationRoot.SetActive(true);
        OnMenuChanged?.Invoke();
    }

    void CloseCalibration()
    {
        calibrationScreen.Closed -= CloseCalibration;
        calibrationRoot.SetActive(false);
        InCalibration = false;
        // 보정 화면이 PlayerPrefs에 저장한 값을 게임 시계에 반영한다 (BeatClock은 Awake에서만 읽는다)
        clock.Calibration = PlayerPrefs.GetFloat(BeatClock.PrefKey, (float)clock.Calibration);
        OnMenuChanged?.Invoke();
    }

    void OnApplicationFocus(bool focus)
    {
        if (!focus && pauseOnFocusLoss && State == GameState.Playing)
            ChangeState(GameState.Paused);
    }

    // ---------------------------------------------------------------
    // 이벤트 처리
    // ---------------------------------------------------------------

    // 판정할 음표가 없는 구간(1단계 시범 등)에서는 빈 입력으로 게이지를 깎지 않는다.
    void HandleSectionStart(int index, string name)
    {
        var has = sequencer.Program.sectionHasInput;
        score.EmptyPenaltyEnabled = index >= 0 && index < has.Count && has[index];

        // 연습 구간(튜토리얼)은 점수에 넣지 않는다
        var practice = sequencer.Program.sectionPractice;
        score.CountingEnabled = !(index >= 0 && index < practice.Count && practice[index]);
    }

    // 비어 있지 않은 대사: 곡을 멈추고 스페이스를 기다린다. 빈 대사: 대사 창만 지운다.
    void HandleSay(string text)
    {
        if (State != GameState.Playing) return;

        if (string.IsNullOrEmpty(text))
        {
            SetDialogue(false, "");
            return;
        }
        clock.Pause();
        SetDialogue(true, text);
    }

    void EndDialogue()
    {
        SetDialogue(false, "");
        clock.Resume();
    }

    void SetDialogue(bool on, string text)
    {
        if (InDialogue == on && DialogueText == text) return;
        InDialogue = on;
        DialogueText = text;
        OnDialogueChanged?.Invoke(on, text);
    }

    void HandleStageEnd()
    {
        FinishStage(true);
    }

    void HandleGaugeEmpty()
    {
        FinishStage(false);   // 중간 패배: 남은 음표는 판정하지 않고 그 자리에서 끝낸다
    }

    // flush = true: 남은 음표를 Miss/AvoidPass로 확정한 뒤 결과를 낸다 (정상 종료)
    void FinishStage(bool flush)
    {
        if (State != GameState.Playing || finishing) return;
        finishing = true;

        if (flush)
        {
            judgement.Flush();
            clock.FinishKeepAudio();   // 정상 종료: 시계만 멈추고 음악은 끝까지 흘려보낸다 (End 박은 곡 길이보다 빠르다)
        }
        else clock.Stop();             // 게이지 0 패배: 음악도 바로 끈다

        double acc = score.Accuracy;
        float gauge = score.Gauge;
        bool dead = gauge <= 0f;
        bool low = acc < gradeB;
        bool cleared = !dead && !low;

        Grade grade = Grade.Fail;
        if (cleared)
            grade = acc >= gradeS ? Grade.S : (acc >= gradeA ? Grade.A : Grade.B);

        Result = new StageResult
        {
            cleared = cleared,
            grade = grade,
            reason = dead ? "게이지가 0이 되었어요" : (low ? "정확도가 모자라요" : ""),
            accuracy = acc,
            gauge = gauge
        };

        ChangeState(GameState.Result);
        OnStageFinished?.Invoke(Result);
    }
}