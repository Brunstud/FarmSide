namespace FarmSide.Story.Runtime
{
    public static class StorySaveFile
    {
        public const string FileName = ProgressStore.FileName;
        public static string Path => ProgressService.Store.PathName;
        public static bool Exists => ProgressService.TryReadSummary().valid;

        public static string Read() => ProgressService.Store.TryRead(out var data) && data.story != null
            ? StorySave.ToJson(data.story) : null;

        public static bool Write(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            StorySaveData snapshot;
            try
            {
                using var document = System.Text.Json.JsonDocument.Parse(json);
                var root = document.RootElement;
                if (root.ValueKind != System.Text.Json.JsonValueKind.Object || !root.TryGetProperty("version", out var field) ||
                    !field.TryGetInt32(out int version) || version < 1 || version > StorySave.CurrentVersion) return false;
                snapshot = StorySave.FromJson(json);
            }
            catch (System.Text.Json.JsonException) { return false; }
            if (snapshot == null || snapshot.statsModelVersion != 0 &&
                snapshot.statsModelVersion != NpcStatsConfig.NpcStatsModelVersion) return false;
            ProgressStore.UpgradeLegacy(snapshot);
            return ProgressService.Store.Change(data => data.story = snapshot);
        }

        public static bool Delete() => Exists && ProgressService.Store.Change(data => data.story = null);
    }
}
