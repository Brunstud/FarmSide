using System;
using FarmSide.Finale;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// B2 / R2-P1: the player's current name for the wrist band (Finale WristTag) and anything else that shows it.
    /// Resolution order (<see cref="PlayerNameChain"/>): <see cref="Provider"/> (SunshineRegistry, set by
    /// IdentityBindings) -&gt; CopyRegistry.CurrentName (Finale) -&gt; blackboard player.name -&gt; "Sunshine".
    /// </summary>
    public static class PlayerIdentity
    {
        public const string BoardKey = PlayerNameChain.BoardKey;
        public const string DefaultName = PlayerNameChain.DefaultName;

        /// <summary>Set by the identity system that owns the name (SunshineRegistry). Return null / empty to fall through.</summary>
        public static Func<string> Provider;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Provider = null;

        public static string Current => PlayerNameChain.Resolve(Provider, CopyRegistryName, BoardName);

        static string CopyRegistryName()
        {
            var registry = UnityEngine.Object.FindAnyObjectByType<CopyRegistry>();
            return registry != null ? registry.CurrentName : null;
        }

        static string BoardName()
        {
            var director = UnityEngine.Object.FindAnyObjectByType<NpcDirector>();
            return director != null && director.Board != null ? director.Board.GetString(BoardKey) : null;
        }
    }
}
