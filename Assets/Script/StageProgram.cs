using System;
using System.Collections.Generic;

// 박자표를 컴파일한 결과(opcode 목록)의 자료형.
// ScriptLoader가 만들고 BeatSequencer가 실행한다.

public enum Op
{
    // 정렬 순서이기도 하다. 같은 박이면 Section이 먼저, End가 마지막이다.
    Section = 0,    // 구간 시작 (index = 구간 번호, text = 이름)
    Say = 1,        // 안내 대사 (text). 스페이스를 눌러야 넘어가고 그동안 곡이 멈춘다. 빈 문자열이면 대사 창만 지운다
    Guest = 2,      // 손님 등장(index = 1) / 퇴장(index = 0)
    Demo = 3,       // 사부 시범 음표 (입력 없음)
    DemoAvoid = 4,  // 사부 시범용 와사비 (벨트에 와사비가 지나가고 사부는 누르지 않는다. 입력 없음)
    Hit = 5,        // 누르는 음표
    Avoid = 6,      // 누르지 않는 음표 (와사비)
    End = 7         // 스테이지 끝
}

public struct Instruction
{
    public Op op;
    public double beat;    // 누적 박 번호 (0부터, 8분음표는 +0.5)
    public int index;      // Section: 구간 번호 (0부터)
    public string text;    // Section: 구간 이름

    public Instruction(Op op, double beat, int index = 0, string text = null)
    {
        this.op = op;
        this.beat = beat;
        this.index = index;
        this.text = text;
    }

    public bool IsNote => op == Op.Demo || op == Op.DemoAvoid || op == Op.Hit || op == Op.Avoid;

    public override string ToString()
    {
        return op == Op.Section
            ? $"SECTION {index} \"{text}\" @{beat:0.###}"
            : $"{op.ToString().ToUpper()} @{beat:0.###}";
    }
}

public class StageProgram
{
    public double bpm = 120;
    public int beatsPerBar = 4;
    public int beatUnit = 4;
    public double leadBeats = 2;      // 음표를 몇 박 앞서 예고할지
    public int totalBars;

    public readonly List<Instruction> code = new List<Instruction>();
    public readonly List<bool> sectionHasInput = new List<bool>();   // 구간에 누르는/피하는 음표가 있는지
    public readonly List<bool> sectionPractice = new List<bool>();   // 연습 구간인지 (점수에 넣지 않는다)

    public int SectionCount, DemoCount, HitCount, AvoidCount;
    public int JudgedCount => HitCount + AvoidCount;   // 정확도 분모가 되는 판정 수
}

// 박자표 문법 오류. 줄 번호가 메시지에 들어간다.
public class ScriptException : Exception
{
    public int Line { get; }

    public ScriptException(int line, string message)
        : base($"{line}번째 줄: {message}")
    {
        Line = line;
    }
}