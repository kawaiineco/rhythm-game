using System;
using System.Collections.Generic;
using UnityEngine;

// StageProgram(opcode 목록)을 곡 진행에 맞춰 실행하는 쪽.
// 시간 기준은 BeatClock.SongBeat이다. 시각 연출용이라 프레임 단위로 충분하고, 판정은 쓰지 않는다.
//
// 이벤트
//   OnSectionStart : 구간이 시작될 때
//   OnSay          : 대사가 나올 때 (빈 문자열이면 대사 창을 지우라는 뜻)
//                    비어 있지 않은 대사가 나오면 이번 프레임의 실행을 멈춘다. 곡이 멈춘 동안 같은 박의 다음 opcode가
//                    먼저 실행되지 않게 하기 위해서다. 곡이 다시 시작되면 남은 opcode를 이어서 실행한다.
//   OnGuest        : 손님 등장(true) / 퇴장(false)
//   OnPreview      : 음표 leadBeats박 전. 벨트에 재료를 올리는 등 "예고"용
//   OnCue          : 음표의 박에 도달했을 때. 사부 동작(Demo)이나 목표 시점 표시용
//   OnStageEnd     : 마지막 마디가 끝났을 때
public class BeatSequencer : MonoBehaviour
{
    [SerializeField] BeatClock clock;
    [SerializeField] TextAsset scriptAsset;

    public event Action<int, string> OnSectionStart;
    public event Action<string> OnSay;
    public event Action<bool> OnGuest;
    public event Action<Instruction> OnPreview;
    public event Action<Instruction> OnCue;
    public event Action OnStageEnd;

    public StageProgram Program { get; private set; }
    public int SectionIndex { get; private set; } = -1;
    public string SectionName { get; private set; } = "";

    int previewPc;   // 예고를 다음에 발행할 opcode 위치
    int firePc;      // 실행을 다음에 발행할 opcode 위치
    bool ended;

    // 박자표를 읽는다. 문법 오류는 줄 번호와 함께 Console에 찍고 false를 돌려준다.
    public bool Load()
    {
        if (scriptAsset == null)
        {
            Debug.LogError("[SCRIPT] 박자표 파일(TextAsset)이 연결되지 않았습니다");
            return false;
        }

        try
        {
            Program = ScriptLoader.Parse(scriptAsset.text);
            return true;
        }
        catch (ScriptException e)
        {
            Program = null;
            Debug.LogError($"[SCRIPT] {scriptAsset.name}: {e.Message}");
            return false;
        }
    }

    // 스테이지를 처음부터 실행할 준비를 한다. clock.Play() 전에 부른다.
    public void Begin()
    {
        previewPc = 0;
        firePc = 0;
        ended = false;
        SectionIndex = -1;
        SectionName = "";
    }

    // 판정 대상(Hit, Avoid)만 골라 JudgementSystem에 넘길 이벤트로 만든다.
    // 목표 시간은 BeatClock이 계산한다. (Demo는 판정하지 않는다)
    public List<BeatEvent> BuildJudgeEvents()
    {
        var list = new List<BeatEvent>();
        foreach (var ins in Program.code)
        {
            if (ins.op == Op.Hit)
                list.Add(new BeatEvent(ins.beat, clock.BeatToTime(ins.beat), EventKind.Hit));
            else if (ins.op == Op.Avoid)
                list.Add(new BeatEvent(ins.beat, clock.BeatToTime(ins.beat), EventKind.Avoid));
        }
        return list;
    }

    void Update()
    {
        if (Program == null || ended || !clock.IsPlaying) return;

        double beat = clock.SongBeat;
        var code = Program.code;

        // 예고: 음표 박 - lead 에 도달하면 발행
        while (previewPc < code.Count && code[previewPc].beat - Program.leadBeats <= beat)
        {
            Instruction ins = code[previewPc];

            // 대사가 아직 나오지 않았다면 그 뒤의 음표는 올리지 않는다. 대사보다 재료가 먼저 보이면 안 된다.
            // (대사 뒤 lead박 안에 누르는 음표가 없도록 ScriptLoader가 검사해 둔다)
            if (ins.op == Op.Say && !string.IsNullOrEmpty(ins.text) && firePc <= previewPc) break;

            previewPc++;
            if (ins.IsNote) OnPreview?.Invoke(ins);
        }

        // 실행: 프레임이 튀어도 지나간 opcode를 순서대로 모두 실행
        bool stop = false;
        while (!stop && firePc < code.Count && code[firePc].beat <= beat)
        {
            Instruction ins = code[firePc++];
            switch (ins.op)
            {
                case Op.Section:
                    SectionIndex = ins.index;
                    SectionName = ins.text;
                    OnSectionStart?.Invoke(ins.index, ins.text);
                    break;
                case Op.Say:
                    OnSay?.Invoke(ins.text);
                    if (!string.IsNullOrEmpty(ins.text)) stop = true;   // 대사 동안 곡이 멈춘다. 남은 opcode는 재개 후에 실행
                    break;
                case Op.Guest:
                    OnGuest?.Invoke(ins.index == 1);
                    break;
                case Op.Demo:
                case Op.DemoAvoid:
                case Op.Hit:
                case Op.Avoid:
                    OnCue?.Invoke(ins);
                    break;
                case Op.End:
                    ended = true;
                    OnStageEnd?.Invoke();
                    break;
            }
        }
    }
}