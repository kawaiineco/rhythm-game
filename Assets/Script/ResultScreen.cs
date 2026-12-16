using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ResultScreen : MonoBehaviour
{
    [SerializeField] GameFlow flow;
    [SerializeField] ScoreModel score;
    [Tooltip("쪽을 넘길 때, 등급 도장이 찍힐 때 소리를 낸다. 비워 두면 조용히")]
    [SerializeField] SfxPlayer sfx;

    [Tooltip("결과가 뜨자마자 막 누르던 스페이스로 대사가 넘어가지 않게 하는 시간(초)")]
    [SerializeField] float inputLock = 0.7f;

    static readonly string[] CustomerS = { "와… 입에서 살살 녹아요! 이런 초밥은 처음이에요!", "완벽해요! 매일 오고 싶을 정도예요!" };
    static readonly string[] MasterS = { "완벽하구나! 이 가게는 이제 자네에게 맡겨도 되겠어.", "허허, 내가 더 가르칠 게 없구나." };
    static readonly string[] CustomerA = { "맛있어요! 다음에 또 올게요~", "음~ 정말 맛있네요!" };
    static readonly string[] MasterA = { "훌륭하다. 조금만 더 다듬으면 S도 가능하겠어.", "좋은 손이야. 박자만 조금 더 정확하면 되겠구나." };
    static readonly string[] CustomerB = { "음… 먹을 만하네요.", "나쁘진 않은데… 조금 아쉬워요." };
    static readonly string[] MasterB = { "합격은 합격이다. 박자를 더 가슴으로 느껴 보거라.", "아직 멀었지만 가능성은 보인다." };
    static readonly string[] CustomerFailLow = { "음… 좀 별로예요…", "초밥이 자꾸 흐트러져요…" };
    static readonly string[] MasterFailLow = { "박자를 잘 듣고 다시 해 보자. 연습하면 늘 거다.", "서두르지 말고, 소리에 손을 맡기거라." };
    static readonly string[] CustomerFailDead = { "으… 이건 못 먹겠어요! 저 갈래요!", "와사비가 너무 매워요! 화났어요!" };
    static readonly string[] MasterFailDead = { "쯧쯧, 손님을 화나게 하면 쓰나. 다시 해 보자.", "박자를 듣고, 와사비는 조심하거라." };

    GameObject dialogPanel, dim;
    Text speakerText, lineText, hintText, titleText, gradeText, statText, countText1, countText2, reasonText;
    Image speakerBg;
    RectTransform gradeRect;
    CanvasGroup details;

    int page = -1;
    float pageT;
    string customerLine, masterLine;
    Color gradeColor = Color.white;

    static readonly Color Ink = new Color(0.28f, 0.17f, 0.12f);
    static readonly Color CustomerTag = new Color(1f, 0.5f, 0.6f, 0.95f);
    static readonly Color MasterTag = new Color(1f, 0.6f, 0.25f, 0.95f);

    void Awake()
    {
        Canvas canvas = UiKit.CreateCanvas("Result Canvas", 20);
        canvas.transform.SetParent(transform, false);
        Transform root = canvas.transform;

        var dlg = UiKit.Fixed(root, "Dialog", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(1500f, 190f));
        UiKit.Panel(dlg, new Color(0f, 0f, 0f, 0.65f));
        dialogPanel = dlg.gameObject;
        lineText = UiKit.Label(UiKit.Fill(dlg, "Line"), "", 44, TextAnchor.MiddleCenter, Color.white);
        lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
        lineText.rectTransform.offsetMin = new Vector2(40f, 46f);
        lineText.rectTransform.offsetMax = new Vector2(-40f, -28f);
        var tag = UiKit.Fixed(dlg, "Speaker", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(160f, 54f));
        speakerBg = UiKit.Panel(tag, CustomerTag);
        speakerText = UiKit.Label(UiKit.Fill(tag, "Name"), "손님", 36, TextAnchor.MiddleCenter, Color.white);
        var hintRt = UiKit.Fixed(dlg, "Hint", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 14f), new Vector2(240f, 40f));
        hintText = UiKit.Label(hintRt, "Space ▶", 30, TextAnchor.LowerRight, new Color(1f, 0.9f, 0.5f));

        var dimRt = UiKit.Fill(root, "Dim");
        UiKit.Panel(dimRt, new Color(0f, 0f, 0f, 0.6f));
        dim = dimRt.gameObject;

        var card = UiKit.Fixed(dimRt, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 760f));
        UiKit.Panel(card, new Color(1f, 0.97f, 0.92f, 0.98f));

        titleText = UiKit.Label(UiKit.Fixed(card, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(900f, 90f)),
            "", 64, TextAnchor.MiddleCenter, Ink, false);

        gradeRect = UiKit.Fixed(card, "Grade", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(600f, 320f));
        gradeText = UiKit.Label(gradeRect, "", 280, TextAnchor.MiddleCenter, Color.white);

        var detailsRt = UiKit.Fill(card, "Details");
        details = detailsRt.gameObject.AddComponent<CanvasGroup>();
        details.interactable = false;
        details.blocksRaycasts = false;

        statText = Line(detailsRt, -80f, 48);
        countText1 = Line(detailsRt, -150f, 40);
        countText2 = Line(detailsRt, -205f, 40);
        reasonText = Line(detailsRt, -265f, 40);
        var footer = Line(detailsRt, -325f, 36);
        footer.text = "Enter  다시        Esc  타이틀";

        dialogPanel.SetActive(false);
        dim.SetActive(false);
    }

    static Text Line(RectTransform parent, float y, int size)
    {
        var rt = UiKit.Fixed(parent, "Line", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(920f, size * 1.4f));
        return UiKit.Label(rt, "", size, TextAnchor.MiddleCenter, Ink, false);
    }

    void OnEnable()
    {
        flow.OnStateChanged += HandleState;
    }

    void OnDisable()
    {
        flow.OnStateChanged -= HandleState;
    }

    void HandleState(GameState prev, GameState next)
    {
        if (next != GameState.Result)
        {
            dialogPanel.SetActive(false);
            dim.SetActive(false);
            page = -1;
            return;
        }

        StageResult r = flow.Result;
        PrepareCard(r);
        PickLines(r);
        ShowPage(0);
    }

    // ---- 평가 대사 ----

    static string Pick(string[] lines)
    {
        return lines[Random.Range(0, lines.Length)];
    }

    void PickLines(StageResult r)
    {
        switch (r.grade)
        {
            case Grade.S: customerLine = Pick(CustomerS); masterLine = Pick(MasterS); break;
            case Grade.A: customerLine = Pick(CustomerA); masterLine = Pick(MasterA); break;
            case Grade.B: customerLine = Pick(CustomerB); masterLine = Pick(MasterB); break;
            default:
                bool dead = r.gauge <= 0f;
                customerLine = Pick(dead ? CustomerFailDead : CustomerFailLow);
                masterLine = Pick(dead ? MasterFailDead : MasterFailLow);
                break;
        }
    }

    void ShowPage(int p)
    {
        page = p;
        pageT = 0f;

        if (sfx != null)
        {
            if (p >= 2) sfx.PlayStamp();
            else if (p > 0) sfx.PlayPage();
        }

        bool card = p >= 2;
        dialogPanel.SetActive(!card);
        dim.SetActive(card);
        if (card) return;

        bool customer = p == 0;
        speakerText.text = customer ? "손님" : "사부";
        speakerBg.color = customer ? CustomerTag : MasterTag;
        lineText.text = customer ? customerLine : masterLine;
    }

    void PrepareCard(StageResult r)
    {
        titleText.text = r.cleared ? "클리어!" : "다시 해볼까요?";

        switch (r.grade)
        {
            case Grade.S: gradeText.text = "S"; gradeColor = new Color(1f, 0.8f, 0.15f); break;
            case Grade.A: gradeText.text = "A"; gradeColor = new Color(1f, 0.5f, 0.6f); break;
            case Grade.B: gradeText.text = "B"; gradeColor = new Color(0.45f, 0.75f, 1f); break;
            default: gradeText.text = "다시"; gradeColor = new Color(0.6f, 0.6f, 0.68f); break;
        }
        gradeText.fontSize = r.grade == Grade.Fail ? 170 : 280;

        statText.text = "정확도 " + (r.accuracy * 100.0).ToString("0.0") + "%     만족도 " + r.gauge.ToString("0");
        countText1.text = "Perfect " + score.GetCount(Judgement.Perfect)
                        + "     Good " + score.GetCount(Judgement.Good)
                        + "     Miss " + score.GetCount(Judgement.Miss);
        countText2.text = "최대 콤보 " + score.MaxCombo;
        reasonText.text = r.reason;
        reasonText.color = new Color(0.8f, 0.2f, 0.2f);
    }

    void Update()
    {
        if (page < 0) return;

        pageT += Time.unscaledDeltaTime;

        var kb = Keyboard.current;
        if (page < 2 && pageT >= inputLock && kb != null && kb.spaceKey.wasPressedThisFrame)
            ShowPage(page + 1);

        if (page < 2)
        {
            float k = Mathf.Clamp01(pageT / 0.2f);
            ((RectTransform)dialogPanel.transform).anchoredPosition = new Vector2(0f, 90f - 20f * (1f - k));
            lineText.color = new Color(1f, 1f, 1f, k);
            bool ready = pageT >= inputLock;
            hintText.color = new Color(1f, 0.9f, 0.5f, ready ? 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f) : 0f);
        }
        else
        {
            AnimateCard();
        }
    }

    void AnimateCard()
    {
        float k = Mathf.Clamp01(pageT / 0.35f);
        float ease = 1f - Mathf.Pow(1f - k, 3f);
        gradeRect.localScale = Vector3.one * Mathf.Lerp(3f, 1f, ease);
        Color c = gradeColor;
        c.a = k;
        gradeText.color = c;

        details.alpha = Mathf.Clamp01((pageT - 0.3f) / 0.3f);
    }
}