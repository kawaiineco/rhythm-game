using UnityEngine;

// 효과음 재생기. 게임 이벤트를 듣고 있다가 알맞은 소리를 낸다.
// 소리 파일은 Inspector의 각 칸에 끌어다 놓으면 된다. 비워 둔 칸은 조용히 건너뛴다.
//
//   판정      : Perfect / Good / Miss / 와사비 실패 / 빈 입력
//   손님      : 초밥을 먹을 때, 등장할 때
//   대사      : 스페이스로 넘길 때
//   흐름      : 판 시작, 결과(등급별)
//   결과 화면 : 쪽 넘김, 등급 도장 (ResultScreen이 PlayPage / PlayStamp를 부른다)
//
// 같은 소리가 연달아 나도 끊기지 않도록 AudioSource를 여러 개 돌려 쓴다.
// 음높이를 조금씩 흔들어 반복되는 소리가 덜 지루하게 한다.
public class SfxPlayer : MonoBehaviour
{
    [System.Serializable]
    public class Sfx
    {
        [Tooltip("여러 개를 넣으면 무작위로 하나를 고른다. 비워 두면 소리 없음")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("재생할 때마다 음높이를 이 범위에서 무작위로 바꾼다. (1, 1)이면 그대로")]
        public Vector2 pitchRange = new Vector2(0.97f, 1.03f);
    }

    [Header("연결")]
    [SerializeField] JudgementSystem judgement;
    [SerializeField] SushiBelt belt;
    [SerializeField] BeatSequencer sequencer;
    [SerializeField] GameFlow flow;

    [Header("전체")]
    [Range(0f, 1f)] [SerializeField] float masterVolume = 0.8f;
    [Tooltip("동시에 낼 수 있는 효과음 수")]
    [SerializeField] int voices = 8;

    [Header("판정")]
    [SerializeField] Sfx perfect = new Sfx();
    [SerializeField] Sfx good = new Sfx();
    [SerializeField] Sfx miss = new Sfx();
    [SerializeField] Sfx wasabiFail = new Sfx();
    [Tooltip("어느 음표와도 맞지 않는 빈 입력. 비워 두면 조용히")]
    [SerializeField] Sfx whiff = new Sfx();

    [Header("손님")]
    [Tooltip("초밥이 손님 입에 도착했을 때 (Perfect/Good)")]
    [SerializeField] Sfx eat = new Sfx();
    [SerializeField] Sfx guestEnter = new Sfx();

    [Header("대사와 흐름")]
    [SerializeField] Sfx dialogueAdvance = new Sfx();
    [SerializeField] Sfx stageStart = new Sfx();

    [Header("결과")]
    [SerializeField] Sfx resultS = new Sfx();
    [SerializeField] Sfx resultA = new Sfx();
    [SerializeField] Sfx resultB = new Sfx();
    [SerializeField] Sfx resultFail = new Sfx();
    [SerializeField] Sfx resultPage = new Sfx();
    [SerializeField] Sfx resultStamp = new Sfx();

    AudioSource[] sources;
    int next;
    bool wasInDialogue;

    void Awake()
    {
        sources = new AudioSource[Mathf.Max(1, voices)];
        for (int i = 0; i < sources.Length; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;   // 2D
            sources[i] = s;
        }
    }

    void OnEnable()
    {
        judgement.OnJudged += HandleJudged;
        belt.OnServed += HandleServed;
        sequencer.OnGuest += HandleGuest;
        flow.OnDialogueChanged += HandleDialogue;
        flow.OnStateChanged += HandleState;
    }

    void OnDisable()
    {
        judgement.OnJudged -= HandleJudged;
        belt.OnServed -= HandleServed;
        sequencer.OnGuest -= HandleGuest;
        flow.OnDialogueChanged -= HandleDialogue;
        flow.OnStateChanged -= HandleState;
    }

    // ---- 이벤트 ----

    void HandleJudged(JudgeResult r)
    {
        switch (r.judgement)
        {
            case Judgement.Perfect:   Play(perfect); break;
            case Judgement.Good:      Play(good); break;
            case Judgement.Miss:      Play(miss); break;
            case Judgement.AvoidFail: Play(wasabiFail); break;
            case Judgement.Empty:     Play(whiff); break;
            // AvoidPass: 누르지 않은 결과라 소리 없음
        }
    }

    void HandleServed(Judgement j)
    {
        Play(eat);
    }

    void HandleGuest(bool enter)
    {
        if (enter) Play(guestEnter);
    }

    // 대사가 끝날 때(스페이스로 넘겼을 때)만 소리를 낸다. 판이 시작되거나 끝나서 대사 창이 지워질 때는 내지 않는다.
    void HandleDialogue(bool on, string text)
    {
        if (wasInDialogue && !on && flow.State == GameState.Playing) Play(dialogueAdvance);
        wasInDialogue = on;
    }

    void HandleState(GameState prev, GameState next)
    {
        if (next == GameState.Playing && prev != GameState.Paused)
        {
            Play(stageStart);
        }
        else if (next == GameState.Result)
        {
            switch (flow.Result.grade)
            {
                case Grade.S: Play(resultS); break;
                case Grade.A: Play(resultA); break;
                case Grade.B: Play(resultB); break;
                default:      Play(resultFail); break;
            }
        }
    }

    // ---- 결과 화면이 부르는 소리 ----

    public void PlayPage() { Play(resultPage); }
    public void PlayStamp() { Play(resultStamp); }

    // ---- 재생 ----

    void Play(Sfx s)
    {
        if (s == null || s.clips == null || s.clips.Length == 0) return;

        AudioClip clip = s.clips[Random.Range(0, s.clips.Length)];
        if (clip == null) return;

        AudioSource src = sources[next];
        next = (next + 1) % sources.Length;

        src.pitch = Random.Range(Mathf.Min(s.pitchRange.x, s.pitchRange.y), Mathf.Max(s.pitchRange.x, s.pitchRange.y));
        src.PlayOneShot(clip, s.volume * masterVolume);
    }
}
