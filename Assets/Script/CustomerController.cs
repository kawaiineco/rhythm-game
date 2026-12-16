using UnityEngine;

public enum Mood { Neutral, Happy, Delighted, Disappointed, Angry }

// 손님. 만족 게이지와 판정에 따라 표정이 바뀌는 유한 상태 기계(FSM)이다.
//
// 상태: Neutral(평상) / Happy(만족) / Delighted(아주 만족) / Disappointed(실망) / Angry(화남)
//
// 전이
//   판정 이벤트가 오면 "반응 상태"로 바로 전이하고, 정해진 시간이 지나면 기준 상태로 돌아온다.
//     Perfect  : 연속 Perfect가 5회 이상이면 Delighted(0.7초), 아니면 Happy(0.35초)   + 먹는 동작
//     Good     : Happy(0.35초), 연속 Perfect 기록을 끊음                              + 먹는 동작
//     Miss     : Disappointed(0.9초)
//     AvoidFail: Angry(1.2초)  (와사비를 눌렀다)
//   기준 상태는 만족 게이지로 정한다: 70 이상 Happy, 30 이하 Disappointed, 그 사이 Neutral
//
// 이미지가 없으면 임시 도형으로 얼굴(눈, 눈썹, 입, 볼)을 만들어 표정을 바꾼다.
// moodSprites에 Mood 순서대로 5장을 넣으면 도형 대신 그 이미지를 갈아 끼운다.
public class CustomerController : MonoBehaviour
{
    [SerializeField] BeatClock clock;
    [SerializeField] BeatSequencer sequencer;
    [SerializeField] SushiBelt belt;
    [SerializeField] JudgementSystem judgement;
    [SerializeField] ScoreModel score;
    [SerializeField] GameFlow flow;

    [Header("등장 연출")]
    [Tooltip("등장할 때 오른쪽 화면 밖에서 이 거리만큼 떨어진 곳에서 미끄러져 들어온다")]
    [SerializeField] float slideDistance = 6f;
    [SerializeField] float slideSeconds = 0.6f;

    [Header("모양 (비워 두면 임시 도형)")]
    [Tooltip("Neutral, Happy, Delighted, Disappointed, Angry 순서로 5장. 피벗은 발 밑")]
    [SerializeField] Sprite[] moodSprites;
    [SerializeField] Vector2 size = new Vector2(1.6f, 2.2f);

    [Header("표정 기준")]
    [SerializeField] float happyGauge = 70f;
    [SerializeField] float worriedGauge = 30f;
    [SerializeField] int streakForDelight = 5;

    Mood mood = Mood.Neutral;
    Vector3 home;          // 손님이 앉는 자리 (씬에 놓은 위치)
    bool present = true;   // 손님이 있어야 하는가 (등장/퇴장 명령으로 바뀐다)
    float slide = 1f;      // 0: 화면 밖, 1: 자리에 앉음
    float reactionT;
    int perfectStreak;
    float bounceT = 1f;

    Transform visual;
    SpriteRenderer face;
    SpriteRenderer eyeL, eyeR, browL, browR, mouth, cheekL, cheekR, sparkle;
    float fd;   // 얼굴 지름

    static readonly Color Skin = new Color(1f, 0.86f, 0.72f);
    static readonly Color Dark = new Color(0.2f, 0.12f, 0.1f);

    void Awake()
    {
        home = transform.position;
        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        visual.gameObject.AddComponent<BillboardSprite>();

        if (moodSprites != null && moodSprites.Length >= 5)
        {
            face = AddPart("Face", moodSprites[0], Vector2.zero, Vector2.one, Color.white, 1);
        }
        else
        {
            float bh = size.y * 0.58f;
            fd = size.x * 0.75f;
            float faceY = bh + fd * 0.42f;

            AddPart("Body", PlaceholderArt.RoundRect(), new Vector2(0f, bh * 0.5f), new Vector2(size.x, bh), new Color(0.95f, 0.55f, 0.6f), 1);
            face = AddPart("Face", PlaceholderArt.Circle(), new Vector2(0f, faceY), new Vector2(fd, fd), Skin, 2);

            eyeL = AddPart("EyeL", PlaceholderArt.Circle(), FacePos(-0.2f, 0.04f, faceY), Vector2.one * fd * 0.11f, Dark, 4);
            eyeR = AddPart("EyeR", PlaceholderArt.Circle(), FacePos(0.2f, 0.04f, faceY), Vector2.one * fd * 0.11f, Dark, 4);
            browL = AddPart("BrowL", PlaceholderArt.RoundRect(), FacePos(-0.2f, 0.2f, faceY), new Vector2(fd * 0.22f, fd * 0.04f), Dark, 4);
            browR = AddPart("BrowR", PlaceholderArt.RoundRect(), FacePos(0.2f, 0.2f, faceY), new Vector2(fd * 0.22f, fd * 0.04f), Dark, 4);
            mouth = AddPart("Mouth", PlaceholderArt.RoundRect(), FacePos(0f, -0.22f, faceY), new Vector2(fd * 0.3f, fd * 0.05f), Dark, 4);
            cheekL = AddPart("CheekL", PlaceholderArt.Circle(), FacePos(-0.32f, -0.08f, faceY), Vector2.one * fd * 0.16f, new Color(1f, 0.5f, 0.5f, 0.5f), 3);
            cheekR = AddPart("CheekR", PlaceholderArt.Circle(), FacePos(0.32f, -0.08f, faceY), Vector2.one * fd * 0.16f, new Color(1f, 0.5f, 0.5f, 0.5f), 3);
            sparkle = AddPart("Sparkle", PlaceholderArt.Ring(), new Vector2(0f, faceY + fd * 0.72f), Vector2.one * fd * 0.35f, new Color(1f, 0.85f, 0.2f), 4);
        }

        Apply(Mood.Neutral);
    }

    Vector2 FacePos(float x, float y, float faceY)
    {
        return new Vector2(x * fd, faceY + y * fd);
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
        judgement.OnJudged += HandleJudged;
        belt.OnServed += HandleServed;
        sequencer.OnGuest += HandleGuest;
        flow.OnStateChanged += HandleState;
    }

    void OnDisable()
    {
        judgement.OnJudged -= HandleJudged;
        belt.OnServed -= HandleServed;
        sequencer.OnGuest -= HandleGuest;
        flow.OnStateChanged -= HandleState;
    }

    // 박자표의 enter / exit
    void HandleGuest(bool enter)
    {
        present = enter;
        if (enter) ResetMood();
    }

    void ResetMood()
    {
        perfectStreak = 0;
        reactionT = 0f;
        bounceT = 1f;
        visual.localScale = Vector3.one;
        SetMood(Mood.Neutral);
    }

    // 타이틀: 손님이 앉아 있다. 새 판: 손님 없이 시작한다(튜토리얼). 결과: 손님이 나와서 평가한다.
    void HandleState(GameState prev, GameState next)
    {
        if (next == GameState.Title)
        {
            present = true;
            slide = 1f;
            ResetMood();
        }
        else if (next == GameState.Playing && prev != GameState.Paused)
        {
            present = false;
            slide = 0f;
            ResetMood();
        }
        else if (next == GameState.Result)
        {
            present = true;   // 안 나와 있었다면 미끄러져 들어온다
            ShowResultMood(flow.Result);
        }
    }

    // 결과 화면의 표정. 시간이 지나도 바뀌지 않는다(곡이 멈춰 있어 Update가 표정을 갱신하지 않는다).
    void ShowResultMood(StageResult r)
    {
        reactionT = 0f;
        switch (r.grade)
        {
            case Grade.S: SetMood(Mood.Delighted); break;
            case Grade.A: SetMood(Mood.Happy); break;
            case Grade.B: SetMood(Mood.Neutral); break;
            default: SetMood(r.gauge <= 0f ? Mood.Angry : Mood.Disappointed); break;
        }
    }

    void HandleJudged(JudgeResult r)
    {
        // Perfect/Good는 초밥이 손님에게 도착했을 때(HandleServed) 반응한다
        switch (r.judgement)
        {
            case Judgement.Miss:
                perfectStreak = 0;
                React(Mood.Disappointed, 0.9f);
                break;

            case Judgement.AvoidFail:
                perfectStreak = 0;
                React(Mood.Angry, 1.2f);
                break;
        }
    }

    // 잘 쥔 초밥이 입에 도착했다: 먹는 동작과 표정
    void HandleServed(Judgement j)
    {
        if (j == Judgement.Perfect)
        {
            perfectStreak++;
            if (perfectStreak >= streakForDelight) React(Mood.Delighted, 0.7f);
            else React(Mood.Happy, 0.35f);
        }
        else
        {
            perfectStreak = 0;
            React(Mood.Happy, 0.35f);
        }
        bounceT = 0f;
    }

    Mood Baseline()
    {
        float g = score.Gauge;
        if (g >= happyGauge) return Mood.Happy;
        if (g <= worriedGauge) return Mood.Disappointed;
        return Mood.Neutral;
    }

    void React(Mood m, float seconds)
    {
        reactionT = seconds;
        SetMood(m);
    }

    void SetMood(Mood next)
    {
        if (next == mood) return;
        mood = next;
        Apply(next);
    }

    void Update()
    {
        // 등장/퇴장 미끄러짐은 곡이 멈춰 있어도(대사 중, 결과 화면) 실제 시간으로 움직인다
        slide = Mathf.MoveTowards(slide, present ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, slideSeconds));
        float ease = 1f - Mathf.Pow(1f - slide, 3f);
        transform.position = home + Vector3.right * (slideDistance * (1f - ease));
        visual.gameObject.SetActive(slide > 0.001f);
        belt.CustomerPresent = present && slide > 0.5f;

        if (!clock.IsPlaying) return;   // 일시정지 중에는 멈춘다
        float dt = Time.deltaTime;

        if (reactionT > 0f)
        {
            reactionT -= dt;
            if (reactionT <= 0f) SetMood(Baseline());
        }
        else
        {
            SetMood(Baseline());   // 게이지가 바뀌면 기준 상태도 따라 바뀐다
        }

        // 먹는 동작: 잠깐 늘었다가 줄어든다
        if (bounceT < 1f)
        {
            bounceT = Mathf.Min(1f, bounceT + dt / 0.2f);
            float p = 1f - bounceT;
            visual.localScale = new Vector3(1f + 0.1f * p, 1f - 0.18f * p, 1f);
        }
    }

    // 상태에 맞는 표정을 그린다
    void Apply(Mood m)
    {
        if (moodSprites != null && moodSprites.Length >= 5)
        {
            face.sprite = moodSprites[(int)m];
            return;
        }
        if (eyeL == null) return;

        Color skin = Skin;
        float browY = 0.2f, browAngleL = 0f, browAngleR = 0f;
        Sprite mouthSprite = PlaceholderArt.RoundRect();
        Vector2 mouthScale = new Vector2(0.3f, 0.05f);
        float mouthY = -0.22f;
        Color mouthColor = Dark;
        float cheekAlpha = 0f;
        bool showSparkle = false;

        switch (m)
        {
            case Mood.Happy:
                browY = 0.24f;
                mouthSprite = PlaceholderArt.Circle();
                mouthScale = new Vector2(0.3f, 0.17f);
                mouthY = -0.2f;
                mouthColor = new Color(0.75f, 0.2f, 0.2f);
                cheekAlpha = 0.5f;
                break;

            case Mood.Delighted:
                browY = 0.28f;
                mouthSprite = PlaceholderArt.Circle();
                mouthScale = new Vector2(0.4f, 0.26f);
                mouthY = -0.2f;
                mouthColor = new Color(0.75f, 0.2f, 0.2f);
                cheekAlpha = 0.85f;
                showSparkle = true;
                break;

            case Mood.Disappointed:
                skin = new Color(0.85f, 0.9f, 1f);
                browAngleL = 18f;      // 안쪽 끝이 올라간 눈썹
                browAngleR = -18f;
                mouthScale = new Vector2(0.2f, 0.04f);
                mouthY = -0.27f;
                break;

            case Mood.Angry:
                skin = new Color(1f, 0.62f, 0.55f);
                browY = 0.18f;
                browAngleL = -22f;     // 안쪽 끝이 내려간 눈썹
                browAngleR = 22f;
                mouthScale = new Vector2(0.34f, 0.05f);
                mouthY = -0.24f;
                break;
        }

        face.color = skin;

        browL.transform.localPosition = new Vector3(browL.transform.localPosition.x, FacePos(0f, browY, face.transform.localPosition.y).y, 0f);
        browR.transform.localPosition = new Vector3(browR.transform.localPosition.x, FacePos(0f, browY, face.transform.localPosition.y).y, 0f);
        browL.transform.localRotation = Quaternion.Euler(0f, 0f, browAngleL);
        browR.transform.localRotation = Quaternion.Euler(0f, 0f, browAngleR);

        mouth.sprite = mouthSprite;
        mouth.color = mouthColor;
        mouth.transform.localScale = new Vector3(mouthScale.x * fd, mouthScale.y * fd, 1f);
        mouth.transform.localPosition = new Vector3(0f, FacePos(0f, mouthY, face.transform.localPosition.y).y, 0f);

        Color cc = cheekL.color;
        cc.a = cheekAlpha;
        cheekL.color = cc;
        cheekR.color = cc;

        sparkle.gameObject.SetActive(showSparkle);
    }
}