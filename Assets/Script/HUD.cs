using System;
using UnityEngine;
using UnityEngine.UI;

public class HUD : MonoBehaviour
{
    [SerializeField] BeatClock clock;
    [SerializeField] BeatSequencer sequencer;
    [SerializeField] JudgementSystem judgement;
    [SerializeField] ScoreModel score;
    [SerializeField] GameFlow flow;

    [Header("판정 글자 위치")]
    [Tooltip("글자가 뜰 위치의 기준. 보통 PlayerChef")]
    [SerializeField] Transform popupAnchor;
    [SerializeField] Vector3 popupWorldOffset = new Vector3(0f, 2.4f, 0f);

    RectTransform canvasRect;

    RectTransform gaugeFill;
    Image gaugeFillImage;
    Text gaugeLabel;

    RectTransform progressFill;

    Text comboLabel;
    float comboPulse;

    RectTransform popupRect;
    Text popup;
    float popupT = 99f;
    Vector2 popupStart;

    GameObject titlePanel, pausePanel;
    UnityEngine.UI.Text[] menuLabels;

    GameObject sayPanel;
    Text sayText, sayHint;
    float sayT = 99f;

    static readonly Color Gold = new Color(1f, 0.85f, 0.2f);
    static readonly Color Green = new Color(0.45f, 0.95f, 0.5f);
    static readonly Color Gray = new Color(0.75f, 0.75f, 0.8f);
    static readonly Color Red = new Color(1f, 0.35f, 0.35f);

    void Awake()
    {
        Canvas canvas = UiKit.CreateCanvas("HUD Canvas", 10);
        canvas.transform.SetParent(transform, false);
        canvasRect = (RectTransform)canvas.transform;
        Transform root = canvas.transform;

        // 곡 진행 막대 
        var progBg = UiKit.Rect(root, "ProgressBg", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 10f));
        UiKit.Panel(progBg, new Color(0f, 0f, 0f, 0.35f));
        progressFill = UiKit.Fill(progBg, "ProgressFill");
        UiKit.Panel(progressFill, new Color(1f, 0.75f, 0.3f));

        // 만족 게이지 
        var gaugeBg = UiKit.Fixed(root, "GaugeBg", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(620f, 44f));
        UiKit.Panel(gaugeBg, new Color(0f, 0f, 0f, 0.55f));
        var inner = UiKit.Fill(gaugeBg, "Inner", 5f);
        gaugeFill = UiKit.Fill(inner, "Fill");
        gaugeFillImage = UiKit.Panel(gaugeFill, Green);
        var gaugeLabelRt = UiKit.Fill(gaugeBg, "Label");
        gaugeLabel = UiKit.Label(gaugeLabelRt, "만족도", 30, TextAnchor.MiddleCenter, Color.white);

        var comboRt = UiKit.Fixed(root, "Combo", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-50f, -50f), new Vector2(500f, 100f));
        comboLabel = UiKit.Label(comboRt, "", 64, TextAnchor.UpperRight, Gold);

        popupRect = UiKit.Fixed(root, "Popup", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 140f));
        popup = UiKit.Label(popupRect, "", 96, TextAnchor.MiddleCenter, Color.white);

        var sayRt = UiKit.Fixed(root, "SayPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(1500f, 190f));
        UiKit.Panel(sayRt, new Color(0f, 0f, 0f, 0.6f));
        sayPanel = sayRt.gameObject;
        sayText = UiKit.Label(UiKit.Fill(sayRt, "Text"), "", 44, TextAnchor.MiddleCenter, Color.white);
        sayText.horizontalOverflow = HorizontalWrapMode.Wrap;
        sayText.rectTransform.offsetMin = new Vector2(40f, 46f);
        sayText.rectTransform.offsetMax = new Vector2(-40f, -28f);
        var tagRt = UiKit.Fixed(sayRt, "Speaker", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(160f, 50f));
        UiKit.Panel(tagRt, new Color(1f, 0.6f, 0.25f, 0.95f));
        UiKit.Label(UiKit.Fill(tagRt, "Name"), "사부", 34, TextAnchor.MiddleCenter, Color.white);
        var hintRt = UiKit.Fixed(sayRt, "Hint", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 14f), new Vector2(240f, 40f));
        sayHint = UiKit.Label(hintRt, "Space ▶", 30, TextAnchor.LowerRight, new Color(1f, 0.9f, 0.5f));
        sayPanel.SetActive(false);

        titlePanel = Overlay(root, "Title", new Color(0.17f, 0.11f, 0.10f, 1f));   // 단색 배경 (불투명). 뒤의 배경 그림, 사부, 손님이 비치지 않는다
        AddLine(titlePanel, "SUSHI BEAT", 143, 150f);
        menuLabels = new UnityEngine.UI.Text[GameFlow.MenuItems.Length];
        for (int i = 0; i < menuLabels.Length; i++)
        {
            var mrt = UiKit.Fixed(titlePanel.transform, "Menu" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                  new Vector2(0f, -40f - i * 90f), new Vector2(1200f, 88f));
            menuLabels[i] = UiKit.Label(mrt, "", 55, TextAnchor.MiddleCenter, Color.white);
        }
        AddLine(titlePanel, "↑ ↓ 선택     Enter 확인", 33, -260f);

        pausePanel = Overlay(root, "Pause", new Color(0f, 0f, 0f, 0.55f));
        AddLine(pausePanel, "일시정지", 110, 60f);
        AddLine(pausePanel, "Esc  계속        T  타이틀", 48, -70f);
    }

    static GameObject Overlay(Transform root, string name, Color dim)
    {
        var rt = UiKit.Fill(root, name);
        UiKit.Panel(rt, dim);
        return rt.gameObject;
    }

    static void AddLine(GameObject overlay, string text, int size, float y)
    {
        var rt = UiKit.Fixed(overlay.transform, "Line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(1600f, size * 1.4f));
        UiKit.Label(rt, text, size, TextAnchor.MiddleCenter, Color.white);
    }

    void OnEnable()
    {
        judgement.OnJudged += HandleJudged;
        score.OnGaugeChanged += HandleGauge;
        score.OnComboChanged += HandleCombo;
        flow.OnDialogueChanged += HandleDialogue;
        flow.OnStateChanged += HandleState;
        flow.OnMenuChanged += RefreshOverlays;
    }

    void OnDisable()
    {
        judgement.OnJudged -= HandleJudged;
        score.OnGaugeChanged -= HandleGauge;
        score.OnComboChanged -= HandleCombo;
        flow.OnDialogueChanged -= HandleDialogue;
        flow.OnStateChanged -= HandleState;
        flow.OnMenuChanged -= RefreshOverlays;
    }

    void Start()
    {
        HandleGauge(score.Gauge);
        HandleCombo(0);
        RefreshOverlays();
    }

    // ---- 이벤트 ----

    void HandleGauge(float g)
    {
        float t = Mathf.Clamp01(g / 100f);
        gaugeFill.anchorMax = new Vector2(t, 1f);
        gaugeFillImage.color = Color.Lerp(new Color(0.9f, 0.3f, 0.3f), new Color(0.4f, 0.85f, 0.45f), t);
        gaugeLabel.text = "만족도 " + g.ToString("0");
    }

    void HandleCombo(int c)
    {
        comboLabel.text = c >= 3 ? c + " COMBO" : "";
        if (c >= 3) comboPulse = 1f;
    }

    void HandleDialogue(bool on, string text)
    {
        sayText.text = text;
        sayPanel.SetActive(on && flow.State != GameState.Title);
        if (on) sayT = 0f;
    }

    void HandleState(GameState prev, GameState next)
    {
        RefreshOverlays();
        if (next == GameState.Playing && prev != GameState.Paused)
        {
            popupT = 99f;
        }
    }

    void RefreshOverlays()
    {
        titlePanel.SetActive(flow.State == GameState.Title && !flow.InCalibration);
        for (int i = 0; i < menuLabels.Length; i++)
        {
            bool sel = i == flow.MenuIndex;
            menuLabels[i].text = (sel ? "▶  " : "    ") + GameFlow.MenuItems[i];
            menuLabels[i].color = sel ? new Color(1f, 0.9f, 0.45f) : new Color(1f, 1f, 1f, 0.6f);
        }
        pausePanel.SetActive(flow.State == GameState.Paused);
    }

    void HandleJudged(JudgeResult r)
    {
        string text;
        Color col;
        switch (r.judgement)
        {
            case Judgement.Perfect: text = "PERFECT!"; col = Gold; break;
            case Judgement.Good: text = "GOOD"; col = Green; break;
            case Judgement.Miss: text = "MISS"; col = Gray; break;
            case Judgement.AvoidFail: text = "MISS"; col = Gray; break;
            case Judgement.AvoidPass: text = "PERFECT!"; col = Gold; break;
            default: return;
        }

        popup.text = text;
        popup.color = col;
        popupT = 0f;
        PlacePopup();
    }

    void PlacePopup()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 world = (popupAnchor != null ? popupAnchor.position : Vector3.zero) + popupWorldOffset;
        Vector3 screen = cam.WorldToScreenPoint(world);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out popupStart);
        popupRect.anchoredPosition = popupStart;
    }


    void Update()
    {
        float dt = flow.State == GameState.Playing ? Time.unscaledDeltaTime : 0f;

        // 곡 진행 막대
        float f = 0f;
        var p = sequencer.Program;
        if (p != null && flow.State != GameState.Title)
        {
            double total = p.totalBars * p.beatsPerBar;
            f = (float)Math.Max(0.0, Math.Min(1.0, clock.SongBeat / total));
        }
        progressFill.anchorMax = new Vector2(f, 1f);

        sayT += Time.unscaledDeltaTime;
        float sk = Mathf.Clamp01(sayT / 0.2f);
        var sayRt2 = (RectTransform)sayPanel.transform;
        sayRt2.anchoredPosition = new Vector2(0f, 90f - 20f * (1f - sk));
        sayText.color = new Color(1f, 1f, 1f, sk);
        sayHint.color = new Color(1f, 0.9f, 0.5f, sk * (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f)));

        popupT += dt;
        float k = Mathf.Clamp01(popupT / 0.45f);
        float pop = 1f - Mathf.Pow(1f - Mathf.Clamp01(popupT / 0.12f), 2f);
        popupRect.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, pop);
        popupRect.anchoredPosition = popupStart + new Vector2(0f, 50f * k);
        Color c = popup.color;
        c.a = k >= 1f ? 0f : 1f - k * k;
        popup.color = c;

        comboPulse = Mathf.MoveTowards(comboPulse, 0f, dt * 4f);
        comboLabel.rectTransform.localScale = Vector3.one * (1f + 0.25f * comboPulse);
    }
}