using System.Globalization;
using System.Text;
using UnityEngine;

namespace FarmSide.Menu
{
    // Pure helpers for the Revealed "candy sticker" title.
    public static class MenuTitleStyle
    {
        // Per-letter tilt (degrees) and lift (em), cycled. Kept small: +-2.5 degrees, +-3 % of the font size.
        static readonly float[] Tilt = { -2.5f, 2f, -1.5f, 3f, -2f, 2.5f, -3f, 1.5f };
        static readonly float[] Lift = { 0.03f, -0.02f, 0.025f, -0.03f, 0.02f, -0.025f, 0.03f, -0.02f };

        public const float MaxTilt = 3f, MaxLift = 0.03f;

        /// <summary>Wraps every non-space character in TMP rotate and voffset tags. Deterministic; the plain text is unchanged.</summary>
        public static string Candy(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return plain;
            var text = new StringBuilder(plain.Length * 32);
            int i = 0;
            foreach (char c in plain)
            {
                if (char.IsWhiteSpace(c) || c == '<')
                {
                    text.Append(c);
                    continue;
                }
                text.Append("<rotate=").Append(Tilt[i % Tilt.Length].ToString("0.0", CultureInfo.InvariantCulture)).Append('>')
                    .Append("<voffset=").Append(Lift[i % Lift.Length].ToString("0.000", CultureInfo.InvariantCulture)).Append("em>")
                    .Append(c).Append("</voffset></rotate>");
                i++;
            }
            return text.ToString();
        }
    }
}
