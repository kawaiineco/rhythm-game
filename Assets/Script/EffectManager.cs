using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class EffectManager : MonoBehaviour
{
    [SerializeField] BeatClock clock;
    [SerializeField] JudgementSystem judgement;
    [SerializeField] GameFlow flow;
    [SerializeField] SushiBelt belt;
    [SerializeField] StageCamera stageCamera;

    [Header("셰이더")]
    [Tooltip("SushiBeat/AdditiveSprite 셰이더를 끌어다 놓는다. 비워 두면 이름으로 찾지만, 빌드에서는 빠질 수 있다.")]
    [SerializeField] Shader additiveShader;
    [Tooltip("끄면 일반 알파 혼합. 배경이 밝을 때 쓴다.")]
    [SerializeField] bool additive = true;
    [SerializeField, Range(0f, 4f)] float intensity = 1.6f;

    [Header("옵션")]
    [SerializeField] bool beatPulse = true;
    [SerializeField] bool shake = true;
    [SerializeField] int poolSize = 128;

    class Fx
    {
        public Transform t;
        public SpriteRenderer sr;
        public Ballistic body;
        public Color color;
        public float age, life;
        public float scale0, scale1;
        public float spin;
        public bool moves;
        public bool active;
    }

    readonly List<Fx> pool = new List<Fx>();
    Material material;
    Sprite circle, ring;
    Image flash;
    float flashAlpha;
    Color flashColor;

    static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
    static readonly Color Green = new Color(0.45f, 1f, 0.55f);
    static readonly Color White = new Color(1f, 1f, 1f);
    static readonly Color Red = new Color(1f, 0.25f, 0.2f);
    static readonly Color Dust = new Color(0.7f, 0.7f, 0.78f);

    void Awake()
    {
        circle = PlaceholderArt.Circle();
        ring = PlaceholderArt.Ring();

        Shader sh = additiveShader != null ? additiveShader : Shader.Find("SushiBeat/AdditiveSprite");
        if (sh == null)
        {
            Debug.LogWarning("[EffectManager] AdditiveSprite 셰이더를 찾지 못했습니다. 기본 스프라이트 셰이더로 대신합니다.");
            sh = Shader.Find("Sprites/Default");
        }
        material = new Material(sh);
        if (material.HasProperty("_Intensity")) material.SetFloat("_Intensity", intensity);
        if (material.HasProperty("_DstBlend"))
            material.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One
                                                    : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

        for (int i = 0; i < poolSize; i++)
        {
            var go = new GameObject("Fx " + i);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = material;
            sr.sortingOrder = 20;
            go.SetActive(false);
            pool.Add(new Fx { t = go.transform, sr = sr });
        }

        // 빨간 번쩍임 (화면 전체)
        Canvas canvas = UiKit.CreateCanvas("Flash Canvas", 5);
        canvas.transform.SetParent(transform, false);
        var rt = UiKit.Fill(canvas.transform, "Flash");
        flash = UiKit.Panel(rt, new Color(1f, 0f, 0f, 0f));
        flash.raycastTarget = false;
    }

    void OnEnable()
    {
        judgement.OnJudged += HandleJudged;
        clock.OnBarBeat += HandleBeat;
        belt.OnServed += HandleServed;
        flow.OnStateChanged += HandleState;
    }

    void OnDisable()
    {
        judgement.OnJudged -= HandleJudged;
        clock.OnBarBeat -= HandleBeat;
        belt.OnServed -= HandleServed;
        flow.OnStateChanged -= HandleState;
    }

    // ---- 이벤트 ----

    void HandleJudged(JudgeResult r)
    {
        Vector3 p = belt.HitPoint;
        switch (r.judgement)
        {
            case Judgement.Perfect:
                SpawnRing(p, Gold, 0.4f, 2.4f, 0.38f);
                SpawnRing(p, White, 0.2f, 1.3f, 0.25f);
                Burst(p, Gold, 12, 2.5f, 6f, 0.5f, 0.22f);
                break;
            case Judgement.Good:
                SpawnRing(p, Green, 0.35f, 1.6f, 0.3f);
                Burst(p, Green, 5, 2f, 4.5f, 0.4f, 0.18f);
                break;
            case Judgement.Miss:
                Burst(p, Dust, 5, 1.2f, 3f, 0.5f, 0.2f, 0.5f);
                break;
            case Judgement.AvoidPass:   // 와사비를 잘 피했다 = Perfect. 누르지 않았으니 Perfect보다 작게 반짝인다
                SpawnRing(p, Gold, 0.3f, 1.8f, 0.3f);
                Burst(p, Gold, 6, 2f, 4.5f, 0.45f, 0.18f);
                break;
            case Judgement.AvoidFail:
                Burst(p, Red, 18, 3f, 7f, 0.6f, 0.26f);
                SpawnRing(p, Red, 0.4f, 2.8f, 0.4f);
                Flash(Red, 0.45f);
                if (shake) stageCamera.Shake(0.28f, 0.35f);
                break;
        }
    }

    void HandleServed(Judgement j)
    {
        Vector3 p = belt.ServePoint;
        if (j == Judgement.Perfect)
        {
            SpawnRing(p, Gold, 0.3f, 1.4f, 0.3f);
            Burst(p, Gold, 8, 1.8f, 4f, 0.45f, 0.18f);
        }
        else
        {
            Burst(p, Green, 4, 1.5f, 3.5f, 0.4f, 0.15f);
        }
    }

    void HandleBeat(int bar, int beatInBar)
    {
        if (!beatPulse) return;
        stageCamera.Punch(beatInBar == 0 ? 0.7f : 0.25f);
    }

    void HandleState(GameState prev, GameState next)
    {
        if (next == GameState.Title || (next == GameState.Playing && prev != GameState.Paused))
            ClearAll();

        if (next == GameState.Result)
        {
            Grade g = flow.Result.grade;
            if (g == Grade.S) Confetti(70);
            else if (g == Grade.A) Confetti(35);
        }
    }

    // ---- 생성 ----

    Fx Take()
    {
        for (int i = 0; i < pool.Count; i++)
            if (!pool[i].active) return pool[i];
        return null;   // 가득 찼으면 이번 이펙트는 건너뛴다
    }

    void Begin(Fx f, Sprite sprite, Color color, float life, float s0, float s1, Vector3 pos)
    {
        f.active = true;
        f.age = 0f;
        f.life = life;
        f.color = color;
        f.scale0 = s0;
        f.scale1 = s1;
        f.spin = 0f;
        f.moves = false;
        f.sr.sprite = sprite;
        f.sr.color = color;
        f.t.position = pos;
        f.t.rotation = Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity;
        f.t.localScale = Vector3.one * s0;
        f.t.gameObject.SetActive(true);
    }

    void SpawnRing(Vector3 pos, Color color, float s0, float s1, float life)
    {
        Fx f = Take();
        if (f == null) return;
        Begin(f, ring, color, life, s0, s1, pos);
    }

    void Burst(Vector3 pos, Color color, int count, float minSpeed, float maxSpeed, float life, float size, float gravityScale = 1f)
    {
        for (int i = 0; i < count; i++)
        {
            Fx f = Take();
            if (f == null) return;
            Begin(f, circle, color, life * Random.Range(0.7f, 1.2f), size * Random.Range(0.7f, 1.2f), 0.02f, pos);

            float angle = Random.Range(10f, 170f) * Mathf.Deg2Rad;
            float speed = Random.Range(minSpeed, maxSpeed);
            f.moves = true;
            f.body = new Ballistic
            {
                position = pos,
                velocity = new Vector3(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed, 0f),
                gravity = 7f * gravityScale,
                drag = 1.6f
            };
        }
    }

    void Confetti(int count)
    {
        Color[] palette = { Gold, Green, Red, new Color(0.4f, 0.7f, 1f), new Color(1f, 0.5f, 0.8f) };
        for (int i = 0; i < count; i++)
        {
            Fx f = Take();
            if (f == null) return;
            Vector3 pos = new Vector3(Random.Range(-5f, 5f), Random.Range(3.2f, 4.2f), 0f);
            Begin(f, circle, palette[Random.Range(0, palette.Length)], Random.Range(1.8f, 2.8f), Random.Range(0.12f, 0.24f), 0.1f, pos);
            f.moves = true;
            f.body = new Ballistic
            {
                position = pos,
                velocity = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(-3f, -0.5f), 0f),
                gravity = 1.5f,
                drag = 0.4f
            };
        }
    }

    void Flash(Color color, float alpha)
    {
        flashColor = color;
        flashAlpha = alpha;
    }

    void ClearAll()
    {
        foreach (var f in pool)
        {
            f.active = false;
            f.t.gameObject.SetActive(false);
        }
        flashAlpha = 0f;
        flash.color = new Color(1f, 0f, 0f, 0f);
    }

    // ---- 매 프레임 ----

    void Update()
    {
        float dt = flow.State == GameState.Paused ? 0f : Time.unscaledDeltaTime;

        for (int i = 0; i < pool.Count; i++)
        {
            Fx f = pool[i];
            if (!f.active) continue;

            f.age += dt;
            float k = f.age / f.life;
            if (k >= 1f)
            {
                f.active = false;
                f.t.gameObject.SetActive(false);
                continue;
            }

            if (f.moves)
            {
                f.body.Step(dt);
                f.t.position = f.body.position;
            }

            float ease = 1f - (1f - k) * (1f - k);
            f.t.localScale = Vector3.one * Mathf.Lerp(f.scale0, f.scale1, ease);

            Color c = f.color;
            c.a = 1f - k * k;
            f.sr.color = c;
        }

        if (flashAlpha > 0f)
        {
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * 1.8f);
            Color fc = flashColor;
            fc.a = flashAlpha;
            flash.color = fc;
        }
    }
}