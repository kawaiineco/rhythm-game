using UnityEngine;

public enum ChefRole
{
    Master,   // 사부: 박자표의 시범(Demo) 음표에 맞춰 움직인다
    Player    // 플레이어: 누를 때마다(판정 결과가 나올 때) 반응한다
}

enum ChefState { Idle, Pressing }

// 요리사 캐릭터. 같은 클래스를 사부와 플레이어 둘이 쓴다.
// 상태는 Idle(박마다 살짝 출렁임)과 Pressing(초밥을 쥐는 동작, 눌렸다 펴지는 찌그러짐) 둘이다.
// 이미지가 없으면 임시 도형(몸통, 머리, 눈, 사부는 모자)을 코드로 만든다.
public class ChefController : MonoBehaviour
{
    [SerializeField] ChefRole role = ChefRole.Master;
    [SerializeField] BeatClock clock;
    [SerializeField] BeatSequencer sequencer;     // Master가 쓴다
    [SerializeField] JudgementSystem judgement;   // Player가 쓴다

    [Header("모양 (비워 두면 임시 도형)")]
    [SerializeField] Sprite bodySprite;           // 지정하면 이 한 장만 쓴다 (피벗은 발 밑)
    [SerializeField] Vector2 size = new Vector2(1.3f, 2.0f);
    [Tooltip("알파가 0이면 역할에 따라 자동(사부 흰색, 플레이어 파란색)")]
    [SerializeField] Color coatColor = new Color(0f, 0f, 0f, 0f);

    [Header("상반신만 보이기 (Body Sprite를 쓸 때)")]
    [Tooltip("스프라이트 아래쪽을 이 비율만큼 잘라낸다. 0 = 전신, 0.25 = 허리 아래를 자름")]
    [SerializeField, Range(0f, 0.7f)] float cropBottom = 0f;
    [Tooltip("자른 뒤 확대 배율. 1 = 원래 크기")]
    [SerializeField] float bustScale = 1f;
    [Tooltip("그리는 순서. 벨트(0)보다 작게(-1) 두면 벨트 띠가 잘린 아랫단을 가려 준다")]
    [SerializeField] int bodySortingOrder = 1;

    [Header("동작")]
    [SerializeField] float pressDuration = 0.18f;

    ChefState state = ChefState.Idle;
    float pressT;
    float bob;                 // 박마다 1이 되고 0으로 줄어든다
    Transform visual;          // 발 밑이 기준점. 여기에 스케일을 걸어 찌그러뜨린다
    SpriteRenderer body;
    Color baseColor;
    Color flash;
    float flashT = 1f;

    static readonly Color Skin = new Color(1f, 0.86f, 0.72f);
    static readonly Color Dark = new Color(0.15f, 0.12f, 0.12f);
    static readonly Color Gold = new Color(1f, 0.85f, 0.2f);
    static readonly Color Green = new Color(0.4f, 0.85f, 0.4f);
    static readonly Color Red = new Color(1f, 0.3f, 0.3f);
    static readonly Color Gray = new Color(0.7f, 0.7f, 0.7f);

    void Awake()
    {
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        visual.gameObject.AddComponent<BillboardSprite>();   // 기본 Cylindrical

        Color coat = coatColor.a > 0f
            ? coatColor
            : (role == ChefRole.Master ? new Color(0.97f, 0.97f, 0.97f) : new Color(0.35f, 0.55f, 0.95f));

        if (bodySprite != null)
        {
            Sprite shown = cropBottom > 0f ? CropBottom(bodySprite, cropBottom) : bodySprite;
            body = AddPart("Body", shown, Vector2.zero, Vector2.one * bustScale, Color.white, bodySortingOrder);
        }
        else
        {
            float bh = size.y * 0.62f;            // 몸통 높이
            float hd = size.x * 0.65f;            // 머리 지름
            float headY = bh + hd * 0.42f;

            body = AddPart("Body", PlaceholderArt.RoundRect(), new Vector2(0f, bh * 0.5f), new Vector2(size.x, bh), coat, 1);
            AddPart("Head", PlaceholderArt.Circle(), new Vector2(0f, headY), new Vector2(hd, hd), Skin, 2);
            AddPart("EyeL", PlaceholderArt.Circle(), new Vector2(-hd * 0.18f, headY + hd * 0.05f), new Vector2(hd * 0.1f, hd * 0.1f), Dark, 3);
            AddPart("EyeR", PlaceholderArt.Circle(), new Vector2(hd * 0.18f, headY + hd * 0.05f), new Vector2(hd * 0.1f, hd * 0.1f), Dark, 3);

            if (role == ChefRole.Master)
            {
                float hatH = hd * 0.55f;
                AddPart("Hat", PlaceholderArt.RoundRect(), new Vector2(0f, headY + hd * 0.5f + hatH * 0.4f), new Vector2(hd * 0.8f, hatH), Color.white, 3);
            }
        }
        baseColor = body.color;
    }

    // 스프라이트의 아래쪽을 fraction 비율만큼 잘라낸 새 스프라이트를 만든다. (같은 텍스처를 그대로 쓴다)
    // 정수 픽셀 단위로 자르고, 피벗은 잘린 면의 아래 가운데로 둔다.
    static Sprite CropBottom(Sprite src, float fraction)
    {
        Rect r = src.rect;
        float cut = Mathf.Round(r.height * fraction);
        var rect = new Rect(r.x, r.y + cut, r.width, r.height - cut);
        return Sprite.Create(src.texture, rect, new Vector2(0.5f, 0f), src.pixelsPerUnit);
    }

    SpriteRenderer AddPart(string partName, Sprite sprite, Vector2 pos, Vector2 scale, Color color, int order)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(visual, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    void OnEnable()
    {
        clock.OnBeat += HandleBeat;
        if (role == ChefRole.Master && sequencer != null) sequencer.OnCue += HandleCue;
        if (role == ChefRole.Player && judgement != null) judgement.OnJudged += HandleJudged;
    }

    void OnDisable()
    {
        clock.OnBeat -= HandleBeat;
        if (sequencer != null) sequencer.OnCue -= HandleCue;
        if (judgement != null) judgement.OnJudged -= HandleJudged;
    }

    void HandleBeat(int beat)
    {
        bob = 1f;
    }

    // 사부: 시범 음표가 오면 쥐는 동작
    void HandleCue(Instruction ins)
    {
        if (ins.op == Op.Demo) Press(new Color(0f, 0f, 0f, 0f));
    }

    // 플레이어: 누른 결과가 나올 때만 반응한다 (Miss와 AvoidPass는 누르지 않은 결과라 제외)
    void HandleJudged(JudgeResult r)
    {
        switch (r.judgement)
        {
            case Judgement.Perfect:   Press(Gold); break;
            case Judgement.Good:      Press(Green); break;
            case Judgement.AvoidFail: Press(Red); break;
            case Judgement.Empty:     Press(Gray); break;
        }
    }

    void Press(Color flashColor)
    {
        state = ChefState.Pressing;
        pressT = 0f;
        if (flashColor.a > 0f)
        {
            flash = flashColor;
            flashT = 0f;
        }
    }

    void Update()
    {
        if (!clock.IsPlaying) return;   // 일시정지 중에는 동작도 멈춘다
        float dt = Time.deltaTime;

        float sx, sy;
        if (state == ChefState.Pressing)
        {
            pressT += dt;
            float p = 1f - Mathf.Clamp01(pressT / pressDuration);   // 1에서 0으로
            sx = 1f + 0.15f * p;
            sy = 1f - 0.30f * p;
            if (pressT >= pressDuration) state = ChefState.Idle;
        }
        else
        {
            bob = Mathf.MoveTowards(bob, 0f, dt * 5f);
            sx = 1f - 0.03f * bob;
            sy = 1f + 0.05f * bob;
        }
        visual.localScale = new Vector3(sx, sy, 1f);

        if (flashT < 1f)
        {
            flashT = Mathf.Min(1f, flashT + dt / 0.25f);
            body.color = Color.Lerp(flash, baseColor, flashT);
        }
    }
}