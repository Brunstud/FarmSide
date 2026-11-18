using DeskSide.Avatar;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Default facial expression from the NPC state (P2), applied only while no line is playing
    /// (NpcLinePlayer drives the face during lines and resets it to neutral afterwards):
    ///   suspicion >= coldAbove -> "cold" (angry at low weight); else mood > joyAbove -> joy, mood &lt; sadBelow -> sad, else neutral.
    /// mask_crack > glitchAbove: every glitchIntervalMin-Max seconds the face flashes angry or blank for glitchDuration
    /// (never during a line).
    /// </summary>
    public sealed class NpcFaceDriver
    {
        public string coldTag = "angry";
        public float coldWeight = 0.35f;

        readonly ExpressionController expressions;
        readonly NpcStatsSettings settings;
        string applied;
        float glitchEnd = -1f, nextGlitch = -1f;

        /// <summary>What is on the face now ("joy", "cold", "glitch", ... or "line" while speaking).</summary>
        public string Current { get; private set; } = "-";
        public int GlitchCount { get; private set; }

        public NpcFaceDriver(ExpressionController expressions, NpcStatsSettings settings)
        {
            this.expressions = expressions;
            this.settings = settings;
        }

        public void Tick(NpcStateModel state, bool speaking, float now)
        {
            if (expressions == null) return;
            var s = settings;

            // Mask crack glitch.
            if (state.Get(NpcStat.MaskCrack) > s.glitchAbove)
            {
                if (nextGlitch < 0f) nextGlitch = now + Random.Range(s.glitchIntervalMin, s.glitchIntervalMax);
                if (glitchEnd < 0f && !speaking && now >= nextGlitch)
                {
                    glitchEnd = now + s.glitchDuration;
                    nextGlitch = now + Random.Range(s.glitchIntervalMin, s.glitchIntervalMax);
                    if (Random.value < 0.5f) expressions.SetExpression("angry", 1f, 0f);
                    else expressions.SetExpression("neutral", 0f, 0f);   // weight 0 = blank face
                    applied = null;
                    Current = "glitch";
                    GlitchCount++;
                    StoryLog.Info("[Story] mask crack: face glitch");
                }
            }
            else
            {
                nextGlitch = -1f;
            }

            if (glitchEnd >= 0f)
            {
                if (now < glitchEnd && !speaking) return;
                glitchEnd = -1f;
                applied = null;
            }

            if (speaking)
            {
                applied = null;   // re-apply after the line (NpcLinePlayer ends on neutral)
                Current = "line";
                return;
            }

            bool cold = state.IsCold;
            string tag = cold ? coldTag : state.MoodExpression;
            float weight = cold ? coldWeight : 1f;
            string key = tag + weight;
            if (applied == key) return;
            expressions.SetExpression(tag, weight, 0.6f);
            applied = key;
            Current = cold ? "cold" : tag;
        }
    }
}
