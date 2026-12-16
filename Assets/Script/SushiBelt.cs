using System;
using System.Collections.Generic;
using UnityEngine;

// 초밥 벨트. 박자표의 음표를 "예고(lead박 전)"에 맞춰 벨트 왼쪽 끝에 올리고, 오른쪽으로 흘려보낸다.
// 재료는 목표 박에 정확히 판정 지점에 도착한다.
//
//   [사부 자리]   ──▶ [플레이어 자리(판정 지점)] ──▶ [손님]       벨트는 왼쪽에서 오른쪽으로 흐른다
//
//   - 사부 시범(Demo): 플레이어 재료와 똑같이 예고 때 벨트에 올라와 사부 자리로 흘러온다.
//     사부 자리에 도착하는 박에 사부가 자동으로 눌러서 밥 덩이가 초밥이 되고, 그대로 오른쪽으로 흘러간다.
//     (와사비 시범은 사부가 누르지 않고 와사비가 그냥 흘러간다)
//     사부 자리와 판정 지점은 벨트 위에서 약 1박 거리라서, 시범 음표와 플레이어 음표가 정확히 1박 간격이면
//     두 재료가 같은 자리에 겹친다. 박자표에서 시범과 내 차례 사이는 충분히 띄운다.
//   - 플레이어(Hit): 재료가 판정 지점에 도착하는 박에 누른다. 잘 쥐면(Perfect/Good) 초밥이 되어 손님에게 날아가 먹힌다.
//   - 놓침(Miss): 위로 튀었다가 포물선으로 떨어진다.
//   - 와사비(Avoid): 누르지 않으면 그냥 지나가며 사라진다. 누르면 빨갛게 터진다.
//
// 위치는 누적 이동이 아니라 곡 시간으로 매번 계산한다.
//   t = (음표 목표 시간 - 지금 곡 시간) / (lead박의 시간)     1: 출발점, 0: 기준점, 음수: 지나감
//   위치 = 판정 지점 + (출발점 - 판정 지점) * t
// 그래서 프레임이 튀어도, 일시정지나 대사로 곡이 멈췄다 재개해도 박자와 어긋나지 않는다.
//
// 놓친(Miss) 재료는 곡 시간이 아니라 Ballistic(오일러 적분)으로 프레임마다 위치를 갱신한다.
public class SushiBelt : MonoBehaviour
{
    [SerializeField] BeatClock clock;
    [SerializeField] BeatSequencer sequencer;
    [SerializeField] JudgementSystem judgement;
    [SerializeField] GameFlow flow;

    [Header("경로 (월드 좌표)")]
    [Tooltip("재료가 올라오는 곳. 화면 왼쪽 밖")]
    [SerializeField] Vector3 entryPoint = new Vector3(-6.4f, -0.6f, -0.1f);
    [Tooltip("판정 지점. 플레이어 사부 앞")]
    [SerializeField] Vector3 hitPoint = new Vector3(-1.5f, -0.6f, -0.1f);
    [Tooltip("시범 사부(Master) 앞 벨트 위치. 시범 초밥이 나타나는 곳의 기준")]
    [SerializeField] Vector3 masterPoint = new Vector3(-4.0f, -0.6f, -0.1f);
    [Tooltip("손님 입 앞. 잘 쥔 초밥이 여기로 날아가 먹힌다")]
    [SerializeField] Vector3 servePoint = new Vector3(1.9f, 0.1f, -0.1f);
    [Tooltip("초밥이 손님에게 날아갈 때 그리는 포물선 높이")]
    [SerializeField] float serveHop = 0.6f;
    [Tooltip("기준점을 지난 뒤 몇 박 더 흘러가고 사라질지")]
    [SerializeField] float exitBeats = 1.5f;
    [Tooltip("화면이 소리보다 늦게 보이면 +값(초). 재료가 그만큼 일찍 도착한다")]
    [SerializeField] float visualOffset = 0f;

    [Header("미스 낙하 (오일러 적분)")]
    [Tooltip("위로 튀어 오르는 처음 속도 (유닛/초)")]
    [SerializeField] float missKick = 3.5f;
    [Tooltip("중력 가속도 (유닛/초²)")]
    [SerializeField] float missGravity = 14f;
    [Tooltip("벨트가 흐르던 속도를 얼마나 이어 갈지 (0~1)")]
    [SerializeField, Range(0f, 1f)] float missForwardKeep = 0.35f;
    [Tooltip("떨어지며 도는 속도 (도/초)")]
    [SerializeField] float missSpin = 240f;
    [Tooltip("이 높이 아래로 내려가면 사라진다")]
    [SerializeField] float missFloorY = -3.8f;

    [Header("모양 (비워 두면 임시 도형)")]
    [SerializeField] Sprite riceSprite;
    [SerializeField] Sprite wasabiSprite;
    [SerializeField] Sprite beltSprite;
    [Tooltip("잘 쥔 초밥(완성). 비우면 밥 덩이 그림에 색만 입힌다")]
    [SerializeField] Sprite sushiSprite;
    [Tooltip("벨트 타일을 박자에 맞춰 오른쪽으로 흘린다 (Belt Sprite를 쓸 때)")]
    [SerializeField] bool beltScroll = true;
    [Tooltip("임시 도형일 때만 쓴다. 그림을 쓰면 크기는 Pixels Per Unit으로 정한다")]
    [SerializeField] Vector2 itemSize = new Vector2(0.9f, 0.55f);
    [SerializeField] float popDuration = 0.12f;

    public Vector3 HitPoint => hitPoint;
    public Vector3 ServePoint => servePoint;

    // 손님이 있는지. CustomerController가 알려 준다. 없으면 초밥은 손님 앞에서 조용히 사라진다.
    public bool CustomerPresent { get; set; } = true;

    // 잘 쥔 초밥이 손님에게 도착했을 때 (Perfect 또는 Good). 손님이 없으면 발생하지 않는다.
    public event Action<Judgement> OnServed;

    enum ItemState { Flying, Popping, Serving, Falling, Carried }

    static readonly Color RiceColor = new Color(1f, 0.93f, 0.8f);
    static readonly Color SushiColor = new Color(1f, 0.66f, 0.55f);
    static readonly Color WasabiColor = new Color(0.35f, 0.8f, 0.3f);

    class Item
    {
        public GameObject go;
        public SpriteRenderer sr;
        public BillboardSprite billboard;
        public double beat;
        public double time;
        public EventKind kind;
        public ItemState state;
        public Judgement result;      // Serving일 때: 어떤 판정으로 쥐었는가
        public float popT;
        public Color baseColor;
        public Vector3 baseScale;
        public Ballistic body;        // Falling일 때만 쓴다
        public bool isWasabi;         // Carried(사부 시범)일 때: 와사비인가
        public bool pressed;          // Carried일 때: 사부가 이미 눌렀는가
    }

    readonly List<Item> active = new List<Item>();
    readonly Stack<Item> pool = new Stack<Item>();
    readonly Dictionary<double, Item> byBeat = new Dictionary<double, Item>();   // 음표 박 -> 재료 (판정 대상만)

    // 밥과 와사비 그림이 둘 다 있으면 "그림 모드": 색을 입히지 않고(흰색) 그림 크기 그대로 쓴다.
    bool hasArt;
    Transform beltTf;
    float beltBaseX, beltTileW;

    Color Tint(Color placeholder) { return hasArt ? Color.white : placeholder; }

    Vector3 BaseScale(bool square)
    {
        if (hasArt) return Vector3.one;
        return square ? new Vector3(itemSize.y, itemSize.y, 1f) : new Vector3(itemSize.x, itemSize.y, 1f);
    }

    void Awake()
    {
        hasArt = riceSprite != null && wasabiSprite != null;
        if (riceSprite == null) riceSprite = PlaceholderArt.RoundRect();
        if (wasabiSprite == null) wasabiSprite = PlaceholderArt.Circle();
        BuildBelt();
    }

    void OnEnable()
    {
        sequencer.OnPreview += HandlePreview;
        judgement.OnJudged += HandleJudged;
        flow.OnStateChanged += HandleState;
    }

    void OnDisable()
    {
        sequencer.OnPreview -= HandlePreview;
        judgement.OnJudged -= HandleJudged;
        flow.OnStateChanged -= HandleState;
    }

    // 벨트 바탕과 자리 표시
    void BuildBelt()
    {
        float left = entryPoint.x - 2f;
        float right = servePoint.x + 6f;

        var belt = new GameObject("Belt");
        belt.transform.SetParent(transform, false);
        belt.transform.position = new Vector3((left + right) * 0.5f, entryPoint.y - 0.5f, entryPoint.z + 0.1f);
        var bsr = belt.AddComponent<SpriteRenderer>();
        if (beltSprite != null)
        {
            // 도트 벨트: 타일 한 칸을 가로로 이어 붙인다. (스프라이트 Mesh Type = Full Rect여야 한다)
            bsr.sprite = beltSprite;
            bsr.drawMode = SpriteDrawMode.Tiled;
            bsr.size = new Vector2(right - left, beltSprite.bounds.size.y);
            bsr.color = Color.white;
            beltTf = belt.transform;
            beltBaseX = belt.transform.position.x;
            beltTileW = beltSprite.bounds.size.x;
        }
        else
        {
            belt.transform.localScale = new Vector3(right - left, 0.45f, 1f);
            bsr.sprite = PlaceholderArt.RoundRect();
            bsr.color = new Color(0.35f, 0.35f, 0.42f);
        }
        bsr.sortingOrder = 0;

        AddRing("HitRing", hitPoint, 0.95f, new Color(1f, 1f, 1f, 0.9f));
        AddRing("MasterRing", masterPoint, 0.75f, new Color(1f, 1f, 1f, 0.35f));
    }

    void AddRing(string ringName, Vector3 pos, float scale, Color color)
    {
        var ring = new GameObject(ringName);
        ring.transform.SetParent(transform, false);
        ring.transform.position = pos;
        ring.transform.localScale = new Vector3(scale, scale, 1f);
        var rsr = ring.AddComponent<SpriteRenderer>();
        rsr.sprite = PlaceholderArt.Ring();
        rsr.color = color;
        rsr.sortingOrder = 4;
    }

    // ---- 재료 만들기 / 되돌리기 ----

    Item CreateItem()
    {
        var go = new GameObject("Item");
        go.transform.SetParent(transform, false);
        var bb = go.AddComponent<BillboardSprite>();   // 기본 Cylindrical
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 5;
        return new Item { go = go, sr = sr, billboard = bb };
    }

    void Spawn(Instruction ins)
    {
        Item it = pool.Count > 0 ? pool.Pop() : CreateItem();
        bool avoid = ins.op == Op.Avoid;

        it.beat = ins.beat;
        it.time = clock.BeatToTime(ins.beat);
        it.kind = avoid ? EventKind.Avoid : EventKind.Hit;
        it.state = ItemState.Flying;
        it.popT = 0f;
        it.sr.sprite = avoid ? wasabiSprite : riceSprite;
        it.baseColor = Tint(avoid ? WasabiColor : RiceColor);
        it.sr.color = it.baseColor;
        it.baseScale = BaseScale(avoid);
        it.go.transform.localScale = it.baseScale;
        it.go.transform.position = entryPoint;
        it.billboard.enabled = true;
        it.go.SetActive(true);

        active.Add(it);
        byBeat[it.beat] = it;
    }

    // 사부 시범: 플레이어 재료와 똑같이 예고 때 벨트에 올라와 사부 자리로 흘러온다.
    // 사부 자리에 도착하는 박에 사부가 자동으로 눌러서 밥 덩이가 초밥이 된다. (와사비는 누르지 않고 지나간다)
    void SpawnDemo(Instruction ins)
    {
        Item it = pool.Count > 0 ? pool.Pop() : CreateItem();
        bool wasabi = ins.op == Op.DemoAvoid;

        it.beat = ins.beat;
        it.time = clock.BeatToTime(ins.beat);
        it.state = ItemState.Carried;
        it.popT = 0f;
        it.isWasabi = wasabi;
        it.pressed = false;
        it.sr.sprite = wasabi ? wasabiSprite : riceSprite;          // 아직 밥 덩이
        it.baseColor = Tint(wasabi ? WasabiColor : RiceColor);
        it.sr.color = it.baseColor;
        it.baseScale = BaseScale(wasabi);
        it.go.transform.localScale = it.baseScale;
        it.go.transform.position = masterPoint + (entryPoint - hitPoint);   // 출발점: 화면 왼쪽 밖
        it.billboard.enabled = true;
        it.go.SetActive(true);

        active.Add(it);   // byBeat에는 넣지 않는다 (판정 대상이 아니다)
    }

    void Release(int index)
    {
        Item it = active[index];
        active.RemoveAt(index);
        if (byBeat.TryGetValue(it.beat, out Item cur) && cur == it) byBeat.Remove(it.beat);
        it.go.SetActive(false);
        pool.Push(it);
    }

    void ClearAll()
    {
        for (int i = active.Count - 1; i >= 0; i--) Release(i);
        byBeat.Clear();
    }

    // 쥔 재료를 초밥 모양으로 바꾼다 (임시: 색을 바꾸고 조금 키운다)
    void MakeSushi(Item it)
    {
        if (sushiSprite != null) it.sr.sprite = sushiSprite;   // 밥 덩이 → 생선이 올라간 초밥으로 바뀐다
        it.baseColor = Tint(SushiColor);
        it.sr.color = it.baseColor;
        it.go.transform.localScale = it.baseScale * 1.2f;
    }

    // ---- 이벤트 ----

    // 플레이어 재료는 예고 때 벨트에 올린다
    void HandlePreview(Instruction ins)
    {
        if (ins.op == Op.Hit || ins.op == Op.Avoid) Spawn(ins);
        else if (ins.op == Op.Demo || ins.op == Op.DemoAvoid) SpawnDemo(ins);   // 사부 시범 재료도 같은 방식으로 온다
    }

    void HandleJudged(JudgeResult r)
    {
        if (r.ev == null) return;   // 빈 입력
        if (!byBeat.TryGetValue(r.ev.beat, out Item it)) return;

        switch (r.judgement)
        {
            case Judgement.Perfect:
            case Judgement.Good:
                MakeSushi(it);          // 잘 쥐었다: 초밥이 되어 손님에게 간다
                it.result = r.judgement;
                it.state = ItemState.Serving;
                break;

            case Judgement.AvoidFail:
                it.baseColor = new Color(1f, 0.3f, 0.3f);   // 와사비를 눌렀다: 빨갛게 터진다
                it.sr.color = it.baseColor;
                it.state = ItemState.Popping;
                it.popT = 0f;
                break;

            case Judgement.Miss:
                StartFalling(it);   // 놓친 재료: 튀어 올랐다가 떨어진다
                break;

            // AvoidPass: 와사비가 그대로 지나간다
        }
    }

    void StartFalling(Item it)
    {
        double leadSec = sequencer.Program.leadBeats * 60.0 / clock.Bpm;
        Vector3 beltVelocity = (hitPoint - entryPoint) / (float)leadSec;   // 벨트가 흐르는 속도

        it.state = ItemState.Falling;
        it.body.position = it.go.transform.position;
        it.body.velocity = new Vector3(beltVelocity.x * missForwardKeep, missKick, 0f);
        it.body.gravity = missGravity;
        it.body.drag = 0f;

        it.sr.color = new Color(0.5f, 0.5f, 0.5f);
        it.billboard.enabled = false;   // 회전을 직접 줄 것이라 빌보드를 끈다 (마지막 방향은 그대로 남는다)
    }

    // 새 판이 시작되거나 끝나거나 타이틀로 돌아갈 때 남은 재료를 치운다. 일시정지에서 계속할 때는 그대로 둔다.
    void HandleState(GameState prev, GameState next)
    {
        if (next == GameState.Title || next == GameState.Result || (next == GameState.Playing && prev != GameState.Paused))
            ClearAll();
    }

    // ---- 매 프레임 ----

    void Update()
    {
        if (sequencer.Program == null || !clock.IsPlaying) return;

        double songTime = clock.SongTime + visualOffset;
        double leadBeats = sequencer.Program.leadBeats;
        double leadSec = leadBeats * 60.0 / clock.Bpm;
        float dt = Time.deltaTime;
        Vector3 route = entryPoint - hitPoint;   // 판정 지점에서 출발점까지의 변위

        // 도트 벨트는 곡 시간에 맞춰 흘린다. 타일 한 칸 주기로 되감기 때문에 이음매가 보이지 않는다.
        if (beltTf != null && beltScroll && beltTileW > 0f && leadSec > 0.0)
        {
            float speed = (hitPoint.x - entryPoint.x) / (float)leadSec;   // 벨트가 흐르는 속도(유닛/초)
            Vector3 bp = beltTf.position;
            bp.x = beltBaseX + Mathf.Repeat(speed * (float)songTime, beltTileW);
            beltTf.position = bp;
        }

        for (int i = active.Count - 1; i >= 0; i--)
        {
            Item it = active[i];

            if (it.state == ItemState.Carried)
            {
                // 사부 시범 재료: 플레이어 재료와 같은 속도로 흘러와 사부 자리(t=0)에 도착하는 박에 눌린다.
                //   t: 1 출발점, 0 사부 자리, 음수 지나감
                double td = (it.time - songTime) / leadSec;
                Vector3 dp = masterPoint + route * (float)td;
                it.go.transform.position = dp;

                if (td <= 0.0 && !it.pressed && !it.isWasabi)
                {
                    it.pressed = true;   // 누르는 박: 밥 덩이가 초밥으로 바뀐다 (사부 동작은 ChefController가 같은 박에 한다)
                    MakeSushi(it);
                }
                if (it.pressed)
                {
                    float age = Mathf.Max(0f, (float)(songTime - it.time));
                    it.go.transform.localScale = it.baseScale * Mathf.Lerp(1.5f, 1.2f, Mathf.Clamp01(age / 0.12f));   // 톡 튀었다 가라앉는다
                }

                Color cc = it.baseColor;
                cc.a = Mathf.Clamp01((servePoint.x - dp.x) / 1.2f);   // 손님 자리 앞에서 사라진다
                it.sr.color = cc;
                if (dp.x >= servePoint.x) Release(i);
                continue;
            }

            if (it.state == ItemState.Popping)
            {
                it.popT += dt;
                float k = Mathf.Clamp01(it.popT / popDuration);
                it.go.transform.localScale = it.baseScale * (1f + 0.6f * k);
                Color c = it.baseColor;
                c.a = 1f - k;
                it.sr.color = c;
                if (k >= 1f) Release(i);
                continue;   // 터지는 동안은 그 자리에 둔다
            }

            if (it.state == ItemState.Falling)
            {
                it.body.Step(dt);
                it.go.transform.position = it.body.position;
                it.go.transform.Rotate(0f, 0f, missSpin * dt, Space.Self);
                if (it.body.position.y < missFloorY) Release(i);
                continue;
            }

            double t = (it.time - songTime) / leadSec;
            Vector3 pos = hitPoint + route * (float)t;

            if (it.state == ItemState.Serving)
            {
                // 판정 지점에서 손님 입까지: x는 벨트 속도 그대로, y는 손님 높이로 올라가며 포물선으로 튄다
                float span = servePoint.x - hitPoint.x;
                float p = span > 0.01f ? Mathf.Clamp01((pos.x - hitPoint.x) / span) : 1f;
                if (p >= 1f)
                {
                    if (CustomerPresent) OnServed?.Invoke(it.result);
                    Release(i);
                    continue;
                }
                float smooth = p * p * (3f - 2f * p);
                pos.y = Mathf.Lerp(hitPoint.y, servePoint.y, smooth) + serveHop * Mathf.Sin(Mathf.PI * p);
                pos.z = Mathf.Lerp(hitPoint.z, servePoint.z, p);
                it.go.transform.localScale = it.baseScale * (1.2f * (1f - 0.25f * p * p));
                it.go.transform.position = pos;
                continue;
            }

            it.go.transform.position = pos;

            // 판정 지점을 지난 재료(와사비)는 흘러가며 사라진다
            if (t < 0.0)
            {
                double pastBeats = -t * leadBeats;
                float fade = Mathf.Clamp01((float)((pastBeats - (exitBeats - 0.6)) / 0.6));
                Color c = it.baseColor;
                c.a = 1f - fade;
                it.sr.color = c;
                if (pastBeats > exitBeats) Release(i);
            }
        }
    }

    // 씬 뷰에서 SushiBelt를 선택하면 네 자리가 표시된다 (노랑: 출발, 하늘: 사부, 흰색: 판정, 분홍: 손님)
    void OnDrawGizmosSelected()
    {
        DrawPoint(entryPoint, new Color(1f, 0.9f, 0.2f));
        DrawPoint(masterPoint, new Color(0.4f, 0.8f, 1f));
        DrawPoint(hitPoint, Color.white);
        DrawPoint(servePoint, new Color(1f, 0.5f, 0.7f));
        Gizmos.color = new Color(1f, 1f, 1f, 0.4f);
        Gizmos.DrawLine(entryPoint, hitPoint);
        Gizmos.DrawLine(hitPoint, servePoint);
    }

    static void DrawPoint(Vector3 p, Color c)
    {
        Gizmos.color = c;
        Gizmos.DrawWireSphere(p, 0.25f);
    }

    // 우클릭 메뉴(Inspector의 ⋮)에서 실행한다. 오일러 적분이 정확한 값과 얼마나 다른지 Console에 찍는다.
    [ContextMenu("낙하 적분 오차 확인")]
    void CheckIntegrator()
    {
        Debug.Log(Ballistic.Report(missKick, missGravity, 1f / 60f, 1f));
        Debug.Log(Ballistic.Report(missKick, missGravity, 1f / 30f, 1f));
        Debug.Log(Ballistic.Report(missKick, missGravity, 1f / 144f, 1f));
    }
}