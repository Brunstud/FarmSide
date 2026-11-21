using DeskSide.Avatar;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Default facial expression from the NPC state, applied only while no line is playing (NpcLinePlayer drives the face
    /// during lines and resets it to neutral afterwards). P1 (KuriStateSystem 3.9): the derived mood alone decides —
    /// mood &gt; joyAbove -&gt; joy, mood &lt; sadBelow -&gt; sad, else neutral. (The P2 cold face and the mask-crack glitch were
    /// removed with suspicion decay and mask_crack; control-tier faces are P2.)
    /// </summary>
    public sealed class NpcFaceDriver
    {
        readonly ExpressionController expressions;
        readonly NpcStatsSettings settings;
        string applied;

        /// <summary>What is on the face now ("joy", "sad", "neutral", or "line" while speaking).</summary>
        public string Current { get; private set; } = "-";

        public NpcFaceDriver(ExpressionController expressions, NpcStatsSettings settings)
        {
            this.expressions = expressions;
            this.settings = settings;
        }

        public void Tick(NpcStateModel state, bool speaking, float now)
        {
            if (expressions == null) return;
            if (speaking)
            {
                applied = null;   // re-apply after the line (NpcLinePlayer ends on neutral)
                Current = "line";
                return;
            }

            string tag = state.MoodExpression;
            if (applied == tag) return;
            expressions.SetExpression(tag, 1f, 0.6f);
            applied = tag;
            Current = tag;
        }
    }
}
