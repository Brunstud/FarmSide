using TMPro;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// Hand-painted messages left by previous characters (FinaleConfig.messages: text, signer, position, rotation, size).
    /// Ordinary paint: lit text, visible under white light only (the UV message system is F2). Slight tilt + italic for a
    /// hand-written feel. Built at Start from the config, so editing the config needs no scene rebuild.
    /// Design rule: every signer except FinaleConfig.returnedName must be one of the initial robots (they wear the
    /// same name on their wrist); Build Finale Scene warns otherwise.
    /// </summary>
    public class WallMessages : MonoBehaviour
    {
        public FinaleConfig config;
        [Tooltip("Finale_Root (room space).")]
        public Transform roomRoot;

        Transform content;

        void Start() => Rebuild();

        public void Rebuild()
        {
            if (config == null) return;
            if (content != null) Destroy(content.gameObject);
            content = new GameObject("Messages (runtime)").transform;
            content.SetParent(roomRoot != null ? roomRoot : transform, false);

            string format = string.IsNullOrEmpty(config.messageFormat) ? "{0} —{1}" : config.messageFormat;
            for (int i = 0; i < config.messages.Count; i++)
            {
                var m = config.messages[i];
                if (string.IsNullOrEmpty(m.text)) continue;
                string line = string.IsNullOrEmpty(m.signer) ? m.text : string.Format(format, m.text, m.signer);
                var t = FinaleText.Create(content, "Message_" + (string.IsNullOrEmpty(m.signer) ? i.ToString() : m.signer), config,
                    line, m.fontSize > 0f ? m.fontSize : 0.3f, config.paintColor, true, TextAlignmentOptions.MidlineLeft,
                    new Vector2(2f, 0.2f));
                t.fontStyle = FontStyles.Italic;
                t.transform.localPosition = m.position;
                t.transform.localRotation = Quaternion.Euler(m.euler);
            }
        }
    }
}
