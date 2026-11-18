using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FarmSide.Story
{
    /// <summary>
    /// A boolean expression over the blackboard, used by "when" and "if".
    ///
    /// Grammar (lowest to highest precedence):
    ///   expr    := and ( "or" and )*            ("||" also accepted)
    ///   and     := unary ( "and" unary )*        ("&amp;&amp;" also accepted)
    ///   unary   := ( "!" | "not" ) unary | primary
    ///   primary := "(" expr ")" | operand ( op operand )?
    ///   op      := == | != | &gt;= | &lt;= | &gt; | &lt;
    ///   operand := key | true | false | number | "string"
    /// So "!a == 1" means "!(a == 1)" and "a or b and c" means "a or (b and c)".
    ///
    /// Undefined keys: a bare key is false; in a comparison an undefined key takes the default of the
    /// other side's type (0, false or ""). Strings compare ordinally; a string on either side makes the
    /// comparison a string comparison. Otherwise both sides compare as numbers (true = 1).
    /// </summary>
    public sealed class Condition
    {
        public string Source { get; }
        readonly Node root;
        readonly List<string> keys;

        /// <summary>Keys read by this condition (for validation).</summary>
        public IReadOnlyList<string> Keys => keys;

        Condition(string source, Node root, List<string> keys)
        {
            Source = source;
            this.root = root;
            this.keys = keys;
        }

        public static bool TryParse(string text, out Condition condition, out string error)
        {
            condition = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text)) { error = "empty condition"; return false; }
            try
            {
                var tokens = Tokenize(text);
                var keys = new List<string>();
                var parser = new Parser(tokens, keys);
                var node = parser.ParseExpression();
                if (parser.Peek.Type != TokenType.End)
                    throw new FormatException($"unexpected '{parser.Peek.Text}'");
                condition = new Condition(text.Trim(), node, keys);
                return true;
            }
            catch (FormatException e)
            {
                error = $"bad condition '{text.Trim()}': {e.Message}";
                return false;
            }
        }

        /// <summary>Parse or throw FormatException (handy in tests).</summary>
        public static Condition Parse(string text)
        {
            if (!TryParse(text, out var c, out var error)) throw new FormatException(error);
            return c;
        }

        public bool Evaluate(Blackboard board) => root.Test(board);

        public override string ToString() => Source;

        // ------------------------------------------------------------------ evaluation

        abstract class Node
        {
            public abstract StoryValue Value(Blackboard b);
            public virtual bool Test(Blackboard b) => Value(b).AsBool;
        }

        sealed class KeyNode : Node
        {
            public readonly string Key;
            public KeyNode(string key) { Key = key; }
            public override StoryValue Value(Blackboard b) => b != null ? b.Get(Key) : StoryValue.None;
        }

        sealed class LiteralNode : Node
        {
            readonly StoryValue value;
            public LiteralNode(StoryValue v) { value = v; }
            public override StoryValue Value(Blackboard b) => value;
        }

        sealed class NotNode : Node
        {
            readonly Node inner;
            public NotNode(Node n) { inner = n; }
            public override StoryValue Value(Blackboard b) => StoryValue.From(Test(b));
            public override bool Test(Blackboard b) => !inner.Test(b);
        }

        sealed class AndNode : Node
        {
            readonly Node left, right;
            public AndNode(Node l, Node r) { left = l; right = r; }
            public override StoryValue Value(Blackboard b) => StoryValue.From(Test(b));
            public override bool Test(Blackboard b) => left.Test(b) && right.Test(b);
        }

        sealed class OrNode : Node
        {
            readonly Node left, right;
            public OrNode(Node l, Node r) { left = l; right = r; }
            public override StoryValue Value(Blackboard b) => StoryValue.From(Test(b));
            public override bool Test(Blackboard b) => left.Test(b) || right.Test(b);
        }

        sealed class CompareNode : Node
        {
            readonly string op;
            readonly Node left, right;
            public CompareNode(string op, Node l, Node r) { this.op = op; left = l; right = r; }
            public override StoryValue Value(Blackboard b) => StoryValue.From(Test(b));
            public override bool Test(Blackboard b) => Compare(left.Value(b), right.Value(b), op);
        }

        /// <summary>Comparison rules shared with tests; see the class summary.</summary>
        public static bool Compare(StoryValue a, StoryValue b, string op)
        {
            if (a.IsNone) a = DefaultFor(b.Kind);
            if (b.IsNone) b = DefaultFor(a.Kind);

            int c;
            if (a.Kind == StoryValueKind.String || b.Kind == StoryValueKind.String)
            {
                c = string.CompareOrdinal(a.AsString, b.AsString);
            }
            else if (a.Kind == StoryValueKind.Bool && b.Kind == StoryValueKind.Bool)
            {
                c = a.AsBool == b.AsBool ? 0 : (a.AsBool ? 1 : -1);
            }
            else
            {
                double x = a.AsNumber, y = b.AsNumber;
                c = Math.Abs(x - y) < 1e-9 ? 0 : (x < y ? -1 : 1);
            }

            switch (op)
            {
                case "==": return c == 0;
                case "!=": return c != 0;
                case ">=": return c >= 0;
                case "<=": return c <= 0;
                case ">": return c > 0;
                case "<": return c < 0;
                default: throw new InvalidOperationException("unknown operator " + op);
            }
        }

        static StoryValue DefaultFor(StoryValueKind kind)
        {
            switch (kind)
            {
                case StoryValueKind.Bool: return StoryValue.From(false);
                case StoryValueKind.String: return StoryValue.From("");
                case StoryValueKind.Float: return StoryValue.From(0.0);
                default: return StoryValue.From(0);
            }
        }

        // ------------------------------------------------------------------ tokenizer

        enum TokenType { Key, Literal, Op, Not, And, Or, LParen, RParen, End }

        readonly struct Token
        {
            public readonly TokenType Type;
            public readonly string Text;
            public readonly StoryValue Value;
            public Token(TokenType t, string text, StoryValue v = default) { Type = t; Text = text; Value = v; }
        }

        static List<Token> Tokenize(string s)
        {
            var list = new List<Token>();
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '(') { list.Add(new Token(TokenType.LParen, "(")); i++; continue; }
                if (c == ')') { list.Add(new Token(TokenType.RParen, ")")); i++; continue; }

                string two = i + 1 < s.Length ? s.Substring(i, 2) : null;
                if (two == "==" || two == "!=" || two == ">=" || two == "<=")
                {
                    list.Add(new Token(TokenType.Op, two));
                    i += 2;
                    continue;
                }
                if (two == "&&") { list.Add(new Token(TokenType.And, two)); i += 2; continue; }
                if (two == "||") { list.Add(new Token(TokenType.Or, two)); i += 2; continue; }
                if (c == '>' || c == '<') { list.Add(new Token(TokenType.Op, c.ToString())); i++; continue; }
                if (c == '!') { list.Add(new Token(TokenType.Not, "!")); i++; continue; }
                if (c == '=') throw new FormatException("use '==' for comparison");

                if (c == '"')
                {
                    var sb = new StringBuilder();
                    i++;
                    bool closed = false;
                    while (i < s.Length)
                    {
                        if (s[i] == '\\' && i + 1 < s.Length) { sb.Append(s[i + 1]); i += 2; continue; }
                        if (s[i] == '"') { closed = true; i++; break; }
                        sb.Append(s[i++]);
                    }
                    if (!closed) throw new FormatException("unterminated string");
                    list.Add(new Token(TokenType.Literal, "\"" + sb + "\"", StoryValue.From(sb.ToString())));
                    continue;
                }

                if (char.IsDigit(c) || ((c == '-' || c == '.') && i + 1 < s.Length && (char.IsDigit(s[i + 1]) || s[i + 1] == '.')))
                {
                    int start = i++;
                    while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                    string num = s.Substring(start, i - start);
                    if (!double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                        throw new FormatException($"bad number '{num}'");
                    var v = num.IndexOf('.') >= 0 ? StoryValue.From(d) : StoryValue.From((int)d);
                    list.Add(new Token(TokenType.Literal, num, v));
                    continue;
                }

                if (char.IsLetter(c) || c == '_')
                {
                    int start = i++;
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == '.')) i++;
                    string word = s.Substring(start, i - start);
                    switch (word)
                    {
                        case "and": list.Add(new Token(TokenType.And, word)); break;
                        case "or": list.Add(new Token(TokenType.Or, word)); break;
                        case "not": list.Add(new Token(TokenType.Not, word)); break;
                        case "true": list.Add(new Token(TokenType.Literal, word, StoryValue.From(true))); break;
                        case "false": list.Add(new Token(TokenType.Literal, word, StoryValue.From(false))); break;
                        default: list.Add(new Token(TokenType.Key, word)); break;
                    }
                    continue;
                }

                throw new FormatException($"unexpected character '{c}'");
            }
            list.Add(new Token(TokenType.End, "<end>"));
            return list;
        }

        // ------------------------------------------------------------------ parser

        sealed class Parser
        {
            readonly List<Token> tokens;
            readonly List<string> keys;
            int pos;

            public Parser(List<Token> tokens, List<string> keys)
            {
                this.tokens = tokens;
                this.keys = keys;
            }

            public Token Peek => tokens[pos];
            Token Next() => tokens[pos++];

            public Node ParseExpression()
            {
                var left = ParseAnd();
                while (Peek.Type == TokenType.Or)
                {
                    Next();
                    left = new OrNode(left, ParseAnd());
                }
                return left;
            }

            Node ParseAnd()
            {
                var left = ParseUnary();
                while (Peek.Type == TokenType.And)
                {
                    Next();
                    left = new AndNode(left, ParseUnary());
                }
                return left;
            }

            Node ParseUnary()
            {
                if (Peek.Type == TokenType.Not)
                {
                    Next();
                    return new NotNode(ParseUnary());
                }
                return ParsePrimary();
            }

            Node ParsePrimary()
            {
                if (Peek.Type == TokenType.LParen)
                {
                    Next();
                    var inner = ParseExpression();
                    if (Peek.Type != TokenType.RParen) throw new FormatException("missing ')'");
                    Next();
                    return inner;
                }

                var left = ParseOperand();
                if (Peek.Type == TokenType.Op)
                {
                    string op = Next().Text;
                    var right = ParseOperand();
                    return new CompareNode(op, left, right);
                }
                return left;
            }

            Node ParseOperand()
            {
                var t = Next();
                switch (t.Type)
                {
                    case TokenType.Key:
                        if (!keys.Contains(t.Text)) keys.Add(t.Text);
                        return new KeyNode(t.Text);
                    case TokenType.Literal:
                        return new LiteralNode(t.Value);
                    case TokenType.End:
                        throw new FormatException("unexpected end of condition");
                    default:
                        throw new FormatException($"unexpected '{t.Text}'");
                }
            }
        }
    }
}
