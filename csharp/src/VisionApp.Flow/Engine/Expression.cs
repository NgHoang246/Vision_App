using System;
using System.Collections.Generic;
using System.Globalization;

namespace VisionApp.Flow.Engine
{
    /// <summary>
    /// Bộ tính biểu thức số an toàn cho node Biểu thức và liên kết 🔗 "Biểu thức" (không dùng eval / không chạy code tùy ý).
    /// Hỗ trợ: số, + - * / % ^, ngoặc, so sánh (&lt; &lt;= &gt; &gt;= == !=) trả 1/0, biến (a, b, Var.Ten),
    /// hàm abs, min, max, sqrt, round, floor, ceil, clamp(x, lo, hi).
    /// </summary>
    public static class Expression
    {
        public static double Evaluate(string expr, Func<string, double?> variable)
        {
            var p = new Parser(expr ?? "", variable);
            var v = p.ParseComparison();
            p.SkipWs();
            if (!p.End) throw new FormatException($"Ký tự thừa ở vị trí {p.Pos + 1}: '{expr.Substring(p.Pos)}'");
            return v;
        }

        private sealed class Parser
        {
            private readonly string _s;
            private readonly Func<string, double?> _var;
            public int Pos;

            public Parser(string s, Func<string, double?> v) { _s = s; _var = v; }
            public bool End => Pos >= _s.Length;
            private char Cur => End ? '\0' : _s[Pos];
            public void SkipWs() { while (!End && char.IsWhiteSpace(Cur)) Pos++; }

            private bool Eat(string tok)
            {
                SkipWs();
                if (string.CompareOrdinal(_s, Pos, tok, 0, tok.Length) != 0) return false;
                Pos += tok.Length;
                return true;
            }

            public double ParseComparison()
            {
                var l = ParseSum();
                while (true)
                {
                    if (Eat("<=")) l = l <= ParseSum() ? 1 : 0;
                    else if (Eat(">=")) l = l >= ParseSum() ? 1 : 0;
                    else if (Eat("==")) l = Math.Abs(l - ParseSum()) < 1e-9 ? 1 : 0;
                    else if (Eat("!=")) l = Math.Abs(l - ParseSum()) >= 1e-9 ? 1 : 0;
                    else if (Eat("<")) l = l < ParseSum() ? 1 : 0;
                    else if (Eat(">")) l = l > ParseSum() ? 1 : 0;
                    else return l;
                }
            }

            private double ParseSum()
            {
                var l = ParseProduct();
                while (true)
                {
                    if (Eat("+")) l += ParseProduct();
                    else if (Eat("-")) l -= ParseProduct();
                    else return l;
                }
            }

            private double ParseProduct()
            {
                var l = ParsePower();
                while (true)
                {
                    if (Eat("*")) l *= ParsePower();
                    else if (Eat("/")) { var r = ParsePower(); if (r == 0) throw new DivideByZeroException("Chia cho 0"); l /= r; }
                    else if (Eat("%")) l %= ParsePower();
                    else return l;
                }
            }

            private double ParsePower()
            {
                var b = ParseUnary();
                return Eat("^") ? Math.Pow(b, ParsePower()) : b;
            }

            private double ParseUnary()
            {
                if (Eat("-")) return -ParseUnary();
                if (Eat("+")) return ParseUnary();
                return ParseAtom();
            }

            private double ParseAtom()
            {
                SkipWs();
                if (Eat("("))
                {
                    var v = ParseComparison();
                    if (!Eat(")")) throw new FormatException("Thiếu dấu ')'");
                    return v;
                }
                if (char.IsDigit(Cur) || Cur == '.')
                {
                    var start = Pos;
                    while (!End && (char.IsDigit(Cur) || Cur == '.' || Cur == 'e' || Cur == 'E' ||
                                    ((Cur == '-' || Cur == '+') && Pos > start && (_s[Pos - 1] == 'e' || _s[Pos - 1] == 'E')))) Pos++;
                    if (!double.TryParse(_s.Substring(start, Pos - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                        throw new FormatException($"Số không hợp lệ: {_s.Substring(start, Pos - start)}");
                    return d;
                }
                if (char.IsLetter(Cur) || Cur == '_')
                {
                    var start = Pos;
                    while (!End && (char.IsLetterOrDigit(Cur) || Cur == '_' || Cur == '.')) Pos++;
                    var name = _s.Substring(start, Pos - start);
                    if (Eat("(")) return CallFunction(name.ToLowerInvariant());
                    var v = _var(name);
                    if (!v.HasValue) throw new FormatException($"Không biết biến '{name}'");
                    return v.Value;
                }
                throw new FormatException(End ? "Biểu thức bị cụt" : $"Ký tự không hợp lệ '{Cur}' ở vị trí {Pos + 1}");
            }

            private double CallFunction(string name)
            {
                var args = new List<double>();
                if (!Eat(")"))
                {
                    do args.Add(ParseComparison()); while (Eat(","));
                    if (!Eat(")")) throw new FormatException($"Thiếu ')' sau tham số của {name}");
                }
                void Need(int n) { if (args.Count != n) throw new FormatException($"{name} cần {n} tham số"); }
                switch (name)
                {
                    case "abs": Need(1); return Math.Abs(args[0]);
                    case "sqrt": Need(1); return Math.Sqrt(args[0]);
                    case "round": return args.Count == 2 ? Math.Round(args[0], (int)args[1]) : Math.Round(args[0]);
                    case "floor": Need(1); return Math.Floor(args[0]);
                    case "ceil": Need(1); return Math.Ceiling(args[0]);
                    case "min": if (args.Count < 1) throw new FormatException("min cần ít nhất 1 tham số"); return Min(args);
                    case "max": if (args.Count < 1) throw new FormatException("max cần ít nhất 1 tham số"); return Max(args);
                    case "clamp": Need(3); return Math.Max(args[1], Math.Min(args[2], args[0]));
                    default: throw new FormatException($"Không có hàm '{name}'");
                }
            }

            private static double Min(List<double> a) { var m = a[0]; foreach (var x in a) m = Math.Min(m, x); return m; }
            private static double Max(List<double> a) { var m = a[0]; foreach (var x in a) m = Math.Max(m, x); return m; }
        }
    }
}
