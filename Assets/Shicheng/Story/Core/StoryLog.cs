using System;

namespace FarmSide.Story
{
    public enum StoryLogLevel { Info, Warning, Error }

    /// <summary>
    /// Logging hub of the story system. Core code never calls UnityEngine.Debug directly, so EditMode
    /// tests can capture the output (replace <see cref="Sink"/>) and so the Runtime can redirect it.
    /// </summary>
    public static class StoryLog
    {
        /// <summary>Where messages go. Defaults to the Unity console.</summary>
        public static Action<StoryLogLevel, string> Sink = DefaultSink;

        /// <summary>When false, Info messages (per-step trace) are dropped. Warnings and errors always pass.</summary>
        public static bool Verbose = true;

        public static void Info(string message)
        {
            if (Verbose) Sink?.Invoke(StoryLogLevel.Info, message);
        }

        public static void Warn(string message) => Sink?.Invoke(StoryLogLevel.Warning, message);

        public static void Error(string message) => Sink?.Invoke(StoryLogLevel.Error, message);

        public static void DefaultSink(StoryLogLevel level, string message)
        {
            switch (level)
            {
                case StoryLogLevel.Warning: UnityEngine.Debug.LogWarning(message); break;
                case StoryLogLevel.Error: UnityEngine.Debug.LogError(message); break;
                default: UnityEngine.Debug.Log(message); break;
            }
        }
    }
}
