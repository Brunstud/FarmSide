using System;
using System.Globalization;

namespace FarmSide.Story
{
    public enum StoryValueKind { None, Bool, Int, Float, String }

    /// <summary>
    /// A blackboard value: bool / int / float / string, or None (undefined).
    /// Numbers are stored as double internally; Int values are always whole numbers.
    /// </summary>
    public readonly struct StoryValue : IEquatable<StoryValue>
    {
        public static readonly StoryValue None = default;

        public readonly StoryValueKind Kind;
        readonly bool boolValue;
        readonly double number;
        readonly string text;

        StoryValue(StoryValueKind kind, bool b, double n, string s)
        {
            Kind = kind;
            boolValue = b;
            number = n;
            text = s;
        }

        public static StoryValue From(bool value) => new StoryValue(StoryValueKind.Bool, value, 0, null);
        public static StoryValue From(int value) => new StoryValue(StoryValueKind.Int, false, value, null);
        public static StoryValue From(float value) => new StoryValue(StoryValueKind.Float, false, value, null);
        public static StoryValue From(double value) => new StoryValue(StoryValueKind.Float, false, value, null);
        public static StoryValue From(string value) => new StoryValue(StoryValueKind.String, false, 0, value ?? "");

        public bool IsNone => Kind == StoryValueKind.None;
        public bool IsNumeric => Kind == StoryValueKind.Int || Kind == StoryValueKind.Float;

        /// <summary>Truthiness: false / 0 / "" / "false" / None are false.</summary>
        public bool AsBool
        {
            get
            {
                switch (Kind)
                {
                    case StoryValueKind.Bool: return boolValue;
                    case StoryValueKind.Int:
                    case StoryValueKind.Float: return number != 0;
                    case StoryValueKind.String: return !string.IsNullOrEmpty(text) && !string.Equals(text, "false", StringComparison.OrdinalIgnoreCase);
                    default: return false;
                }
            }
        }

        /// <summary>Numeric view: bool -> 1/0, numeric string -> its value, anything else -> 0.</summary>
        public double AsNumber
        {
            get
            {
                switch (Kind)
                {
                    case StoryValueKind.Bool: return boolValue ? 1 : 0;
                    case StoryValueKind.Int:
                    case StoryValueKind.Float: return number;
                    case StoryValueKind.String:
                        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0;
                    default: return 0;
                }
            }
        }

        public int AsInt => (int)Math.Round(AsNumber);
        public float AsFloat => (float)AsNumber;

        /// <summary>Plain text view (no quotes). None -> "".</summary>
        public string AsString
        {
            get
            {
                switch (Kind)
                {
                    case StoryValueKind.Bool: return boolValue ? "true" : "false";
                    case StoryValueKind.Int: return ((long)number).ToString(CultureInfo.InvariantCulture);
                    case StoryValueKind.Float: return number.ToString("0.######", CultureInfo.InvariantCulture);
                    case StoryValueKind.String: return text;
                    default: return "";
                }
            }
        }

        /// <summary>Value as it would be written in a script (strings quoted), for logs and the debug overlay.</summary>
        public string ToLiteral()
        {
            switch (Kind)
            {
                case StoryValueKind.String: return "\"" + text + "\"";
                case StoryValueKind.None: return "<none>";
                default: return AsString;
            }
        }

        /// <summary>Boxed value for saving: bool / int / float / string / null.</summary>
        public object ToObject()
        {
            switch (Kind)
            {
                case StoryValueKind.Bool: return boolValue;
                case StoryValueKind.Int: return (int)number;
                case StoryValueKind.Float: return (float)number;
                case StoryValueKind.String: return text;
                default: return null;
            }
        }

        /// <summary>Inverse of <see cref="ToObject"/>. Unknown types become strings; null becomes None.</summary>
        public static StoryValue FromObject(object o)
        {
            switch (o)
            {
                case null: return None;
                case StoryValue v: return v;
                case bool b: return From(b);
                case int i: return From(i);
                case long l: return From((int)l);
                case short s: return From((int)s);
                case byte by: return From((int)by);
                case float f: return From(f);
                case double d: return From(d);
                case decimal m: return From((double)m);
                case string str: return From(str);
                default: return From(Convert.ToString(o, CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// Parse a script literal: true / false / integer / decimal / "quoted string".
        /// Returns false for anything else (e.g. a bare word).
        /// </summary>
        public static bool TryParseLiteral(string token, out StoryValue value)
        {
            value = None;
            if (string.IsNullOrEmpty(token)) return false;
            if (token == "true") { value = From(true); return true; }
            if (token == "false") { value = From(false); return true; }
            if (token.Length >= 2 && token[0] == '"' && token[token.Length - 1] == '"')
            {
                value = From(token.Substring(1, token.Length - 2));
                return true;
            }
            if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
            {
                value = From(i);
                return true;
            }
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
            {
                value = From(d);
                return true;
            }
            return false;
        }

        public bool Equals(StoryValue other)
        {
            if (Kind != other.Kind) return false;
            switch (Kind)
            {
                case StoryValueKind.Bool: return boolValue == other.boolValue;
                case StoryValueKind.Int:
                case StoryValueKind.Float: return number.Equals(other.number);
                case StoryValueKind.String: return string.Equals(text, other.text, StringComparison.Ordinal);
                default: return true;
            }
        }

        public override bool Equals(object obj) => obj is StoryValue v && Equals(v);

        public override int GetHashCode()
        {
            switch (Kind)
            {
                case StoryValueKind.Bool: return boolValue ? 1 : 2;
                case StoryValueKind.Int:
                case StoryValueKind.Float: return number.GetHashCode();
                case StoryValueKind.String: return text.GetHashCode();
                default: return 0;
            }
        }

        public override string ToString() => ToLiteral();
    }
}
