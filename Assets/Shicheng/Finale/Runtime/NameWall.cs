using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>The original names, the returning character, and all completed liquidations on one wall.</summary>
    public class NameWall : MonoBehaviour
    {
        public FinaleConfig config;
        public CopyRegistry registry;
        [Tooltip("Room layout space (Finale_Root/Generated).")]
        public Transform roomRoot;
        public AudioSource audioSource;
        internal FinaleAudio audioHub;

        public Vector3 NewestNamePosition { get; private set; }
        public int LastWordsWritten { get; private set; }

        public static bool SupportsCharacter(char character) => WallStrokes.Supports(character);

        readonly List<Mesh> meshes = new List<Mesh>();
        Transform content;
        WallStrokes activeName, activeStrike, activeTally, activeWords;
        Mesh nameMesh, strikeMesh, tallyMesh, wordsMesh;
        bool prepared;

        void Start() => Rebuild();
        void OnDestroy() => ClearContent();
        void OnDisable()
        {
            if (audioHub != null) audioHub.StopWallSound();
            if (audioSource != null) audioSource.Stop();
        }

        public void Rebuild(int animateDeath = 0)
        {
            if (config == null || registry == null) return;
            ClearContent();
            prepared = animateDeath > 0;
            LastWordsWritten = 0;
            content = new GameObject("Carvings (runtime)").transform;
            content.SetParent(roomRoot != null ? roomRoot : transform, false);
            content.SetLocalPositionAndRotation(
                new Vector3(config.nameWallSurfaceX + config.nameWallSurfaceOffset, 0f, config.nameColumnStartZ),
                Quaternion.Euler(0f, -90f, 0f));

            float margin = config.nameColumnStartZ - config.nameWallZMin;
            float wallWidth = Mathf.Max(config.nameWallZMax - config.nameColumnStartZ - margin, 0.1f);
            int columns = Mathf.Max(1, Mathf.CeilToInt(wallWidth / Mathf.Max(0.1f, config.nameColumnWidth)));
            float columnWidth = wallWidth / columns;
            int originalCount = registry.InitialNames.Count;
            int crossedCount = originalCount + registry.Deaths;
            int keptIndex = Mathf.Clamp(config.returnedNameIndex, 0, originalCount);
            var entries = new Entry[crossedCount + 1];

            int crossedIndex = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                if (i == keptIndex)
                {
                    entries[i].Name = FinaleConfig.ReturnedName;
                    continue;
                }

                int deathNumber = crossedIndex - originalCount + 1;
                entries[i].Crossed = true;
                entries[i].Animate = prepared && deathNumber == animateDeath;
                if (deathNumber <= 0)
                    entries[i].Name = registry.InitialNames[crossedIndex];
                else
                {
                    entries[i].Name = registry.DeathRecords[deathNumber - 1].Name;
                    if (deathNumber <= config.LastWordsCount)
                    {
                        entries[i].Words = string.Format(config.messageFormat, config.lastWords[deathNumber - 1], entries[i].Name);
                        if (!entries[i].Animate) LastWordsWritten++;
                    }
                }
                crossedIndex++;
            }

            float scale = 1f;
            while (!Layout(entries, columns, columnWidth, scale)) scale *= 0.85f;

            var fixedCarvings = new WallStrokes();
            var fixedWords = new WallStrokes();
            activeName = new WallStrokes();
            activeStrike = new WallStrokes();
            activeTally = new WallStrokes();
            activeWords = new WallStrokes();
            foreach (var entry in entries)
            {
                float overhang = Mathf.Min(config.nameStrikeOverhang, columnWidth * 0.1f);
                float letterHeight = Mathf.Min(config.nameLetterHeight * scale,
                    (columnWidth * 0.9f - overhang) / (WallStrokes.LetterAdvance * entry.Name.Length));
                (entry.Animate ? activeName : fixedCarvings).AddText(entry.Name, entry.Position,
                    letterHeight, config.nameStrokeWidth * scale);
                if (!entry.Crossed) continue;

                float width = entry.Name.Length * letterHeight * WallStrokes.LetterAdvance;
                Vector2 strikeCentre = entry.Position - Vector2.up * (letterHeight * 0.12f);
                (entry.Animate ? activeStrike : fixedCarvings).AddLine(
                    strikeCentre - Vector2.right * overhang * 0.5f,
                    strikeCentre + new Vector2(width + overhang * 0.5f, config.strikeThickness * scale),
                    config.strikeThickness * scale, -config.nameWallSurfaceOffset * 0.5f);
                NewestNamePosition = content.TransformPoint(entry.Position + Vector2.right * width * 0.5f);

                if (entry.Lines == null) continue;
                Vector2 paintOrigin = entry.Position - Vector2.up * (config.nameLineHeight * scale * 0.75f);
                foreach (string line in entry.Lines)
                {
                    (entry.Animate ? activeWords : fixedWords).AddText(line, paintOrigin,
                        config.lastWordsLetterHeight * scale, config.lastWordsStrokeWidth * scale);
                    paintOrigin.y -= config.lastWordsLineHeight * scale;
                }
            }

            AddTallies(fixedCarvings, crossedCount, wallWidth, prepared ? originalCount + animateDeath - 1 : -1);
            AddMesh(fixedCarvings, "Carved names and tallies");
            if (LastWordsWritten > 0) AddMesh(fixedWords, "Previous last words", pigment: config.paintColor);
            if (!prepared) return;
            nameMesh = AddMesh(activeName, "Carving name", true);
            strikeMesh = AddMesh(activeStrike, "Carving strike", true);
            tallyMesh = AddMesh(activeTally, "Carving tally", true);
            wordsMesh = animateDeath <= config.LastWordsCount
                ? AddMesh(activeWords, "Writing last words", true, config.paintColor) : null;
        }

        struct Entry
        {
            public string Name, Words;
            public string[] Lines;
            public Vector2 Position;
            public bool Crossed, Animate;
        }

        bool Layout(Entry[] entries, int columns, float columnWidth, float scale)
        {
            int column = 0;
            float rowHeight = Mathf.Max(config.nameLineHeight, config.nameLetterHeight) * scale;
            float paintHeight = config.lastWordsLineHeight * scale;
            float y = config.nameTopY;
            float bottom = Mathf.Min(config.nameBottomY, y - 0.1f);
            int charactersPerLine = Mathf.Max(1, Mathf.FloorToInt(columnWidth * 0.9f /
                (config.lastWordsLetterHeight * scale * WallStrokes.LetterAdvance)));
            for (int i = 0; i < entries.Length; i++)
            {
                ref Entry entry = ref entries[i];
                entry.Lines = entry.Words != null ? Wrap(entry.Words, charactersPerLine) : null;
                float space = rowHeight + (entry.Lines?.Length ?? 0) * paintHeight;
                if (y - space < bottom)
                {
                    if (y == config.nameTopY || ++column >= columns) return false;
                    y = config.nameTopY;
                    if (y - space < bottom) return false;
                }
                entry.Position = new Vector2(column * columnWidth, y);
                y -= space;
            }
            return true;
        }

        static string[] Wrap(string text, int width)
        {
            var lines = new List<string>();
            while (text.Length > width)
            {
                int end = text.LastIndexOf(' ', width);
                if (end <= 0) end = width;
                lines.Add(text.Substring(0, end));
                text = text.Substring(end).TrimStart();
            }
            lines.Add(text);
            return lines.ToArray();
        }

        void AddTallies(WallStrokes fixedCarvings, int count, float width, int animatedIndex)
        {
            int rowCount = Mathf.Max(1, 1 + Mathf.FloorToInt(
                (config.tallyY - config.nameTopY - config.nameLetterHeight - config.tallyHeight) / config.tallyRowSpacing));
            int groups = (count + 4) / 5;
            float groupAdvance = config.tallySpacing * 4f + config.tallyGroupGap;
            int groupsPerRow = Mathf.Max(1, Mathf.FloorToInt(width / groupAdvance));
            groupsPerRow = Mathf.Max(groupsPerRow, (groups + rowCount - 1) / rowCount);
            float scale = Mathf.Min(1f, width / (groupsPerRow * groupAdvance));
            float height = config.tallyHeight * scale;
            float spacing = config.tallySpacing * scale;
            for (int i = 0; i < count; i++)
            {
                int group = i / 5;
                int mark = i % 5;
                float x = (group % groupsPerRow) * groupAdvance * scale;
                float y = config.tallyY - (group / groupsPerRow) * config.tallyRowSpacing;
                Vector2 start, end;
                if (mark == 4)
                {
                    start = new Vector2(x - spacing * 0.18f, y - height * 0.36f);
                    end = new Vector2(x + spacing * 3.2f, y + height * 0.36f);
                }
                else
                {
                    x += mark * spacing;
                    start = new Vector2(x, y - height * 0.5f);
                    end = new Vector2(x + spacing * 0.12f, y + height * 0.5f);
                }
                (i == animatedIndex ? activeTally : fixedCarvings).AddLine(start, end, config.strikeThickness * scale,
                    mark == 4 ? -config.nameWallSurfaceOffset * 0.5f : 0f);
            }
        }

        public IEnumerator PlayLiquidation()
        {
            if (!prepared || config == null) yield break;
            prepared = false;
            float started = Time.unscaledTime;
            var sounds = audioHub != null ? audioHub.config : null;
            if (sounds != null && isActiveAndEnabled) audioHub.StartWallSound(sounds.wallScrape, NewestNamePosition);
            else PlayClip(config.scrapeClip);
            yield return Animate(activeName, nameMesh, config.nameCarveSeconds);
            yield return Animate(activeStrike, strikeMesh, config.strikeSeconds);
            yield return Animate(activeTally, tallyMesh, config.tallyCarveSeconds);
            if (this == null || config == null) yield break;
            if (sounds != null && audioHub != null) audioHub.StopWallSound();
            if (wordsMesh != null)
            {
                if (sounds != null && audioHub != null && isActiveAndEnabled)
                    audioHub.StartWallSound(sounds.wallWrite, NewestNamePosition);
                else PlayClip(config.writeClip);
                yield return Animate(activeWords, wordsMesh, config.lastWordsWriteSeconds);
                if (sounds != null && audioHub != null) audioHub.StopWallSound();
                LastWordsWritten++;
            }
            if (this == null || config == null) yield break;
            while (Time.unscaledTime - started < config.liquidationSeconds) yield return null;
        }

        void PlayClip(AudioClip clip)
        {
            if (!isActiveAndEnabled || audioSource == null || clip == null) return;
            audioSource.transform.position = NewestNamePosition;
            audioSource.PlayOneShot(clip);
        }

        static IEnumerator Animate(WallStrokes strokes, Mesh mesh, float seconds)
        {
            float started = Time.unscaledTime;
            while (Time.unscaledTime - started < seconds)
            {
                if (mesh == null) yield break;
                strokes.Draw(mesh, (Time.unscaledTime - started) / seconds);
                yield return null;
            }
            if (mesh != null) strokes.Draw(mesh, 1f);
        }

        Mesh AddMesh(WallStrokes strokes, string label, bool animated = false, Color? pigment = null)
        {
            var mesh = strokes.CreateMesh(content, label, config.carveMaterial, animated, pigment);
            meshes.Add(mesh);
            return mesh;
        }

        void ClearContent()
        {
            if (content != null)
            {
                content.gameObject.SetActive(false);
                Destroy(content.gameObject);
            }
            foreach (var mesh in meshes) Destroy(mesh);
            meshes.Clear();
        }
    }
}
