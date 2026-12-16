using System;
using System.Collections.Generic;

// 박자표 텍스트를 읽어 opcode 목록(StageProgram)으로 컴파일한다. 외부 스크립트 엔진은 쓰지 않는다.
//
// 문법 (BNF)
//   script   ::= stage { section }
//   stage    ::= "stage" { attr } NL
//   attr     ::= "bpm" "=" INT
//              | "meter" "=" INT "/" INT          (N/4만 지원)
//              | "lead" "=" INT
//   section  ::= "section" STRING "bars" "=" INT "-" INT [ "practice" ] NL { barline }
//                  practice = 연습 구간. 판정과 연출은 나오지만 게이지·정확도·콤보에는 넣지 않는다
//   barline  ::= "bar" INT [ "-" INT ] ":" { say | guest | kind | note } NL
//   say      ::= "say" STRING                      (그 줄 첫 마디가 시작될 때 대사 표시. 스페이스로 넘기고 그동안 곡이 멈춘다. "" 이면 대사 창만 지움)
//   guest    ::= "enter" | "exit"                  (그 줄 첫 마디가 시작될 때 손님 등장 / 퇴장)
//   kind     ::= "demo" | "demo_avoid" | "hit" | "avoid"   (다음 kind가 나오기 전까지 뒤의 음표에 적용)
//   note     ::= INT [ "&" | "t" ]                 (INT는 마디 안의 박 1~N)
//                  & = 그 박의 반박(8분음표), t = 그 박 안에 셋잇단음표 3개
//   # 부터 줄 끝까지는 주석
//
// 컴파일 규칙
//   - 마디 m, 박 n  ->  누적 박 = (m-1)*박자수 + (n-1)   (& 는 +0.5, t 는 +0, +1/3, +2/3)
//   - "bar 1-4 :" 처럼 범위로 쓰면 같은 패턴을 각 마디에 펼친다.
//   - 구간은 빈틈 없이 이어져야 하고, 마디는 한 번만 정의할 수 있다.
//   - say(대사)는 곡을 멈추므로 앞뒤 간격을 검사한다. 대사 직전 0.5박 안과 직후 lead박 안에는 누르는/피하는 음표를 둘 수 없다.
//     (직후에는 재료가 벨트에 올라올 시간이 필요하고, 직전에는 대사로 곡이 멈춰 입력 창이 어색해진다.)
//   - 결과는 (박, 종류) 순으로 정렬한다. 같은 박이면 Section이 먼저다.
public static class ScriptLoader
{
    public static StageProgram Parse(string source)
    {
        var tokens = Lex(source ?? "");
        return new Parser(tokens).ParseScript();
    }

    // ---------------------------------------------------------------
    // 1단계: 어휘 분석
    // ---------------------------------------------------------------

    enum T { Ident, Int, String, Colon, Equals, Dash, Slash, Amp, Newline, Eof }

    struct Token
    {
        public T type;
        public string text;
        public int value;   // Int일 때
        public int line;
    }

    static Token Tok(T type, string text, int line)
    {
        return new Token { type = type, text = text, line = line };
    }

    static List<Token> Lex(string s)
    {
        var list = new List<Token>();
        int line = 1;
        int i = 0;

        while (i < s.Length)
        {
            char c = s[i];

            if (c == '\n')
            {
                list.Add(Tok(T.Newline, "줄 끝", line));
                line++;
                i++;
            }
            else if (c == ' ' || c == '\t' || c == '\r' || c == '﻿')
            {
                i++;
            }
            else if (c == '#')
            {
                while (i < s.Length && s[i] != '\n') i++;
            }
            else if (c == '"')
            {
                int start = ++i;
                while (i < s.Length && s[i] != '"' && s[i] != '\n') i++;
                if (i >= s.Length || s[i] != '"')
                    throw new ScriptException(line, "문자열의 닫는 따옴표가 없습니다");
                list.Add(Tok(T.String, s.Substring(start, i - start), line));
                i++;
            }
            else if (c >= '0' && c <= '9')
            {
                int start = i;
                while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
                string num = s.Substring(start, i - start);
                if (!int.TryParse(num, out int v))
                    throw new ScriptException(line, $"숫자가 너무 큽니다: {num}");
                list.Add(new Token { type = T.Int, text = num, value = v, line = line });
            }
            else if (char.IsLetter(c) || c == '_')
            {
                int start = i;
                while (i < s.Length && (char.IsLetter(s[i]) || s[i] == '_')) i++;
                list.Add(Tok(T.Ident, s.Substring(start, i - start), line));
            }
            else
            {
                T type;
                switch (c)
                {
                    case ':': type = T.Colon; break;
                    case '=': type = T.Equals; break;
                    case '-': type = T.Dash; break;
                    case '/': type = T.Slash; break;
                    case '&': type = T.Amp; break;
                    default: throw new ScriptException(line, $"알 수 없는 문자 '{c}'");
                }
                list.Add(Tok(type, c.ToString(), line));
                i++;
            }
        }

        list.Add(Tok(T.Newline, "줄 끝", line));
        list.Add(Tok(T.Eof, "파일 끝", line));
        return list;
    }

    // ---------------------------------------------------------------
    // 2단계: 구문 분석(재귀 하강) + opcode 생성
    // ---------------------------------------------------------------

    sealed class Parser
    {
        readonly List<Token> t;
        int p;
        readonly StageProgram prog = new StageProgram();
        readonly HashSet<int> usedBars = new HashSet<int>();
        readonly List<KeyValuePair<double, int>> sayInfo = new List<KeyValuePair<double, int>>();   // (대사 박, 줄 번호)
        int prevLastBar;

        public Parser(List<Token> tokens)
        {
            t = tokens;
        }

        Token Peek => t[p];

        Token Next()
        {
            Token x = t[p];
            if (p < t.Count - 1) p++;
            return x;
        }

        static string Describe(Token x)
        {
            return (x.type == T.Newline || x.type == T.Eof) ? x.text : $"'{x.text}'";
        }

        Token Expect(T type, string what)
        {
            Token x = Peek;
            if (x.type != type)
                throw new ScriptException(x.line, $"{what}이(가) 필요합니다 (지금은 {Describe(x)})");
            return Next();
        }

        void ExpectKeyword(string kw)
        {
            Token x = Peek;
            if (x.type != T.Ident || x.text != kw)
                throw new ScriptException(x.line, $"'{kw}'이(가) 필요합니다 (지금은 {Describe(x)})");
            Next();
        }

        bool PeekKeyword(string kw)
        {
            return Peek.type == T.Ident && Peek.text == kw;
        }

        void SkipNewlines()
        {
            while (Peek.type == T.Newline) Next();
        }

        void EndOfLine()
        {
            if (Peek.type == T.Eof) return;
            Expect(T.Newline, "줄 끝");
        }

        // script ::= stage { section }
        public StageProgram ParseScript()
        {
            SkipNewlines();
            ParseStage();
            SkipNewlines();
            while (Peek.type != T.Eof)
            {
                ParseSection();
                SkipNewlines();
            }

            if (prog.SectionCount == 0)
                throw new ScriptException(Peek.line, "section이 하나도 없습니다");

            prog.totalBars = prevLastBar;
            prog.code.Add(new Instruction(Op.End, prog.totalBars * prog.beatsPerBar));

            prog.code.Sort((x, y) =>
            {
                int c = x.beat.CompareTo(y.beat);
                return c != 0 ? c : ((int)x.op).CompareTo((int)y.op);
            });

            // 대사 앞뒤 간격 검사
            foreach (var say in sayInfo)
            {
                foreach (var ins in prog.code)
                {
                    if (ins.op != Op.Hit && ins.op != Op.Avoid) continue;
                    if (ins.beat > say.Key - 0.5 && ins.beat < say.Key + prog.leadBeats)
                    {
                        int bar = (int)Math.Floor(ins.beat / prog.beatsPerBar) + 1;
                        throw new ScriptException(say.Value,
                            $"대사 주변에 누르는 음표가 너무 가깝습니다 (마디 {bar}). 대사 직후 {prog.leadBeats}박, 직전 0.5박 안에는 hit/avoid를 둘 수 없어요");
                    }
                }
            }

            // 집계. 정렬된 순서라 Section 다음에 그 구간의 음표가 온다.
            int cur = -1;
            foreach (var ins in prog.code)
            {
                switch (ins.op)
                {
                    case Op.Section:
                        cur = ins.index;
                        prog.sectionHasInput.Add(false);
                        break;
                    case Op.Demo:
                    case Op.DemoAvoid:
                        prog.DemoCount++;
                        break;
                    case Op.Hit:
                        prog.HitCount++;
                        if (cur >= 0) prog.sectionHasInput[cur] = true;
                        break;
                    case Op.Avoid:
                        prog.AvoidCount++;
                        if (cur >= 0) prog.sectionHasInput[cur] = true;
                        break;
                }
            }
            return prog;
        }

        // stage ::= "stage" { attr } NL
        void ParseStage()
        {
            ExpectKeyword("stage");
            while (Peek.type == T.Ident) ParseAttr();
            EndOfLine();
        }

        void ParseAttr()
        {
            Token name = Next();
            Expect(T.Equals, "'='");
            switch (name.text)
            {
                case "bpm":
                    prog.bpm = Expect(T.Int, "bpm 숫자").value;
                    if (prog.bpm <= 0) throw new ScriptException(name.line, "bpm은 1 이상이어야 합니다");
                    break;
                case "meter":
                    prog.beatsPerBar = Expect(T.Int, "박자 수").value;
                    Expect(T.Slash, "'/'");
                    prog.beatUnit = Expect(T.Int, "박 단위").value;
                    if (prog.beatsPerBar < 1 || prog.beatUnit != 4)
                        throw new ScriptException(name.line, "meter는 N/4 형태만 지원합니다 (예: 4/4, 3/4)");
                    break;
                case "lead":
                    prog.leadBeats = Expect(T.Int, "lead 숫자").value;
                    break;
                default:
                    throw new ScriptException(name.line, $"알 수 없는 stage 속성 '{name.text}'");
            }
        }

        // section ::= "section" STRING "bars" "=" INT "-" INT NL { barline }
        void ParseSection()
        {
            ExpectKeyword("section");
            Token name = Expect(T.String, "구간 이름(\"...\")");
            ExpectKeyword("bars");
            Expect(T.Equals, "'='");
            Token a = Expect(T.Int, "시작 마디");
            Expect(T.Dash, "'-'");
            Token b = Expect(T.Int, "끝 마디");
            bool practice = false;
            if (PeekKeyword("practice"))
            {
                Next();
                practice = true;
            }
            EndOfLine();

            if (a.value < 1 || b.value < a.value)
                throw new ScriptException(a.line, $"마디 범위가 잘못되었습니다: {a.value}-{b.value}");
            if (a.value != prevLastBar + 1)
                throw new ScriptException(a.line, $"구간은 빈틈 없이 이어져야 합니다. {prevLastBar + 1}마디부터 시작해야 해요");
            prevLastBar = b.value;

            prog.code.Add(new Instruction(Op.Section, (a.value - 1) * prog.beatsPerBar, prog.SectionCount, name.text));
            prog.sectionPractice.Add(practice);
            prog.SectionCount++;

            SkipNewlines();
            while (PeekKeyword("bar"))
            {
                ParseBarLine(a.value, b.value);
                SkipNewlines();
            }
        }

        // barline ::= "bar" INT [ "-" INT ] ":" { kind | note } NL
        void ParseBarLine(int secFirst, int secLast)
        {
            Token head = Next();   // "bar"
            int a = Expect(T.Int, "마디 번호").value;
            int b = a;
            if (Peek.type == T.Dash)
            {
                Next();
                b = Expect(T.Int, "끝 마디 번호").value;
            }
            Expect(T.Colon, "':'");

            if (b < a || a < secFirst || b > secLast)
                throw new ScriptException(head.line, $"마디 {a}-{b}가 구간 범위({secFirst}-{secLast})를 벗어났습니다");
            for (int bar = a; bar <= b; bar++)
            {
                if (!usedBars.Add(bar))
                    throw new ScriptException(head.line, $"마디 {bar}가 이미 정의되어 있습니다");
            }

            var pattern = new List<KeyValuePair<Op, double>>();
            Op kind = Op.Hit;
            bool hasKind = false;
            bool hasSay = false;
            string sayText = "";
            bool hasGuest = false;
            bool guestEnter = false;

            while (Peek.type != T.Newline && Peek.type != T.Eof)
            {
                Token x = Next();

                if (x.type == T.Ident)
                {
                    switch (x.text)
                    {
                        case "say":
                            sayText = Expect(T.String, "대사(\"...\")").text;
                            hasSay = true;
                            continue;
                        case "enter":
                            hasGuest = true;
                            guestEnter = true;
                            continue;
                        case "exit":
                            hasGuest = true;
                            guestEnter = false;
                            continue;
                        case "demo": kind = Op.Demo; break;
                        case "demo_avoid": kind = Op.DemoAvoid; break;
                        case "hit": kind = Op.Hit; break;
                        case "avoid": kind = Op.Avoid; break;
                        default:
                            throw new ScriptException(x.line, $"알 수 없는 키워드 '{x.text}' (say / enter / exit / demo / demo_avoid / hit / avoid 중 하나여야 합니다)");
                    }
                    hasKind = true;
                }
                else if (x.type == T.Int)
                {
                    if (!hasKind)
                        throw new ScriptException(x.line, "음표 앞에 demo / demo_avoid / hit / avoid 중 하나를 먼저 써야 합니다");
                    if (x.value < 1 || x.value > prog.beatsPerBar)
                        throw new ScriptException(x.line, $"박 번호는 1~{prog.beatsPerBar}이어야 합니다: {x.value}");

                    double pos = x.value - 1;
                    if (Peek.type == T.Amp)
                    {
                        Next();
                        AddNote(pattern, kind, pos + 0.5, x.line);
                    }
                    else if (PeekKeyword("t"))
                    {
                        Next();
                        AddNote(pattern, kind, pos, x.line);
                        AddNote(pattern, kind, pos + 1.0 / 3.0, x.line);
                        AddNote(pattern, kind, pos + 2.0 / 3.0, x.line);
                    }
                    else
                    {
                        AddNote(pattern, kind, pos, x.line);
                    }
                }
                else
                {
                    throw new ScriptException(x.line, $"예상하지 못한 {Describe(x)}");
                }
            }
            EndOfLine();

            if (pattern.Count == 0 && !hasSay && !hasGuest)
                throw new ScriptException(head.line, "음표도 say도 enter/exit도 없는 줄입니다");

            // 대사와 손님 등장/퇴장은 범위의 첫 마디가 시작될 때 한 번만 실행된다.
            if (hasSay)
            {
                prog.code.Add(new Instruction(Op.Say, (a - 1) * prog.beatsPerBar, 0, sayText));
                if (sayText.Length > 0) sayInfo.Add(new KeyValuePair<double, int>((a - 1) * prog.beatsPerBar, head.line));
            }
            if (hasGuest)
                prog.code.Add(new Instruction(Op.Guest, (a - 1) * prog.beatsPerBar, guestEnter ? 1 : 0));

            // 범위(a-b)의 각 마디에 같은 패턴을 펼친다.
            for (int bar = a; bar <= b; bar++)
            {
                foreach (var kv in pattern)
                    prog.code.Add(new Instruction(kv.Key, (bar - 1) * prog.beatsPerBar + kv.Value));
            }
        }

        static void AddNote(List<KeyValuePair<Op, double>> pattern, Op kind, double pos, int line)
        {
            foreach (var kv in pattern)
            {
                if (Math.Abs(kv.Value - pos) < 1e-6)
                    throw new ScriptException(line, "같은 박에 음표가 두 번 있습니다");
            }
            pattern.Add(new KeyValuePair<Op, double>(kind, pos));
        }
    }
}