namespace FarmSide.Story
{
    public enum StorySeverity { Error, Warning }

    /// <summary>A parse / validation problem, printed as "file:line message".</summary>
    public sealed class StoryError
    {
        public readonly string File;
        public readonly int Line;
        public readonly string Message;
        public readonly StorySeverity Severity;

        public StoryError(string file, int line, string message, StorySeverity severity = StorySeverity.Error)
        {
            File = file;
            Line = line;
            Message = message;
            Severity = severity;
        }

        public bool IsError => Severity == StorySeverity.Error;

        public override string ToString() => $"{File}:{Line} {Message}";
    }
}
