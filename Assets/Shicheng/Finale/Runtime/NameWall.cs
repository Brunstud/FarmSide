using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Finale
{
    /// <summary>
    /// The name wall on the left wall inside the entrance (also the in-scene "level transition" record). Hand-carved:
    /// dark, lit text (only visible under the flashlight), no explanation anywhere.
    ///   - A column of names: every previous character (CopyRegistry.PreviousNames), each crossed out by a thin line.
    ///   - One name that is NOT crossed out: FinaleConfig.returnedName ("Sora", inserted at returnedNameIndex) - the
    ///     one who went back. There is no robot with that name.
    ///   - A row of tally marks (groups of five), one per crossed-out name.
    /// After a death the newest name appears at the end and is crossed out in strikeSeconds (scrape sound).
    /// Layout (Finale_Root space, on the wall surface x = nameWallSurfaceX, facing +X): columns from nameColumnStartZ
    /// toward +Z, lines from nameTopY down to nameBottomY; tallies at tallyStartZ / tallyY.
    /// </summary>
    public class NameWall : MonoBehaviour
    {
        public FinaleConfig config;
        public CopyRegistry registry;
        [Tooltip("Finale_Root (room space).")]
        public Transform roomRoot;
        [Tooltip("Placeholder scrape when a name is crossed out (clip: FinaleConfig.scrapeClip).")]
        public AudioSource audioSource;

        /// <summary>World position of the newest name (respawn: the player wakes facing it).</summary>
        public Vector3 NewestNamePosition { get; private set; }
        public int CrossedCount { get; private set; }

        Transform content;
        static Mesh quadMesh;

        void Start() => Rebuild(false);

        /// <summary>Redraw the wall from the registry; animateNewest = cross out the last name with the animation.</summary>
        public void Rebuild(bool animateNewest)
        {
            if (config == null || registry == null) return;
            StopAllCoroutines();
            if (content != null) Destroy(content.gameObject);
            content = new GameObject("Carvings (runtime)").transform;
            content.SetParent(Room, false);

            var names = new List<string>(registry.PreviousNames);
            int newestIndex = names.Count - 1;
            string kept = config.returnedName;
            int keptIndex = -1;
            if (!string.IsNullOrEmpty(kept))
            {
                keptIndex = Mathf.Clamp(config.returnedNameIndex, 0, names.Count);
                names.Insert(keptIndex, kept);
                if (keptIndex <= newestIndex) newestIndex++;
            }

            int rows = Mathf.Max(1, Mathf.FloorToInt((config.nameTopY - config.nameBottomY) / config.nameLineHeight) + 1);
            float x = config.nameWallSurfaceX + 0.002f;
            Quaternion facing = Quaternion.Euler(0f, -90f, 0f);   // readable from +X, reading toward +Z
            CrossedCount = 0;

            for (int i = 0; i < names.Count; i++)
            {
                int col = i / rows, row = i % rows;
                float z = config.nameColumnStartZ + col * config.nameColumnWidth;
                float y = config.nameTopY - row * config.nameLineHeight;
                var t = FinaleText.Create(content, "Name_" + names[i], config, names[i], config.nameFontSize, config.carveColor,
                    true, TextAlignmentOptions.MidlineLeft, new Vector2(config.nameColumnWidth, config.nameLineHeight));
                t.transform.localPosition = new Vector3(x, y, z);
                t.transform.localRotation = facing * Quaternion.Euler(0f, 0f, Jitter(i, 1.2f));
                if (i == newestIndex) NewestNamePosition = t.transform.position;

                if (i == keptIndex) continue;   // the one name that is not crossed out
                CrossedCount++;
                float width = FinaleText.LineWidth(t);
                var strike = Line(content, "Strike_" + names[i], width + 0.02f, config.strikeThickness);
                strike.localPosition = new Vector3(x + 0.001f, y + Jitter(i + 31, 0.004f), z - 0.01f);
                strike.localRotation = facing * Quaternion.Euler(0f, 0f, Jitter(i + 7, 3f));
                if (animateNewest && i == newestIndex) StartCoroutine(StrikeRoutine(strike, width + 0.02f));
                else SetLineLength(strike, width + 0.02f, 1f);
            }

            BuildTallies(x, facing, animateNewest);
            if (names.Count == 0) NewestNamePosition = Room.TransformPoint(new Vector3(x, config.nameTopY, config.nameColumnStartZ));
        }

        void BuildTallies(float x, Quaternion facing, bool animateNewest)
        {
            float z = config.tallyStartZ;
            for (int i = 0; i < CrossedCount; i++)
            {
                int inGroup = i % 5;
                if (i > 0 && inGroup == 0) z += config.tallyGroupGap;
                Transform mark;
                if (inGroup < 4)
                {
                    mark = Line(content, "Tally_" + i, config.tallyHeight, config.strikeThickness * 0.8f);
                    mark.localPosition = new Vector3(x + 0.001f, config.tallyY - config.tallyHeight * 0.5f, z);
                    mark.localRotation = facing * Quaternion.Euler(0f, 0f, 90f + Jitter(i, 4f));
                    z += config.tallySpacing;
                    SetLineLength(mark, config.tallyHeight, 1f);
                }
                else
                {
                    // the fifth mark: a diagonal through the four before it
                    float span = config.tallySpacing * 4f;
                    float length = Mathf.Sqrt(span * span + config.tallyHeight * config.tallyHeight);
                    mark = Line(content, "Tally_" + i, length, config.strikeThickness * 0.8f);
                    float startZ = z - span - config.tallySpacing * 0.3f;
                    mark.localPosition = new Vector3(x + 0.0015f, config.tallyY - config.tallyHeight * 0.5f, startZ);
                    mark.localRotation = facing * Quaternion.Euler(0f, 0f, Mathf.Atan2(config.tallyHeight, span) * Mathf.Rad2Deg);
                    SetLineLength(mark, length, 1f);
                }
                if (animateNewest && i == CrossedCount - 1) mark.gameObject.SetActive(false);
                if (animateNewest && i == CrossedCount - 1) StartCoroutine(ShowLater(mark.gameObject, config.strikeSeconds));
            }
        }

        IEnumerator ShowLater(GameObject go, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (go != null) go.SetActive(true);
        }

        IEnumerator StrikeRoutine(Transform strike, float length)
        {
            SetLineLength(strike, length, 0f);
            yield return new WaitForSeconds(0.3f);   // the fade-in has started; let the eye find it
            if (audioSource != null && config.scrapeClip != null)
            {
                audioSource.transform.position = strike.position;
                audioSource.PlayOneShot(config.scrapeClip);
            }
            float seconds = Mathf.Max(0.05f, config.strikeSeconds);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetLineLength(strike, length, t / seconds);
                yield return null;
            }
            SetLineLength(strike, length, 1f);
        }

        float Jitter(int seed, float amplitude)
        {
            float n = Mathf.Sin(seed * 12.9898f + 78.233f) * 43758.5453f;
            return (n - Mathf.Floor(n) - 0.5f) * 2f * amplitude;
        }

        Transform Room => roomRoot != null ? roomRoot : transform;

        /// <summary>A thin carved line: a pivot at its start, the quad child stretched along the pivot's +X.</summary>
        Transform Line(Transform parent, string objectName, float length, float thickness)
        {
            var pivot = new GameObject(objectName).transform;
            pivot.SetParent(parent, false);
            var q = new GameObject("Quad");
            q.transform.SetParent(pivot, false);
            q.transform.localScale = new Vector3(length, thickness, 1f);
            q.transform.localPosition = new Vector3(length * 0.5f, 0f, 0f);
            q.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            var r = q.AddComponent<MeshRenderer>();
            r.sharedMaterial = config.carveMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (config.carveMaterial == null) Debug.LogWarning("[Finale] FinaleConfig.carveMaterial is empty (run Build Finale Scene).", this);
            return pivot;
        }

        static void SetLineLength(Transform pivot, float length, float k)
        {
            if (pivot == null || pivot.childCount == 0) return;
            var q = pivot.GetChild(0);
            float l = Mathf.Max(0.0001f, length * Mathf.Clamp01(k));
            q.localScale = new Vector3(l, q.localScale.y, 1f);
            q.localPosition = new Vector3(l * 0.5f, 0f, 0f);
            q.gameObject.SetActive(k > 0f);
        }

        static Mesh QuadMesh()
        {
            if (quadMesh != null) return quadMesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return quadMesh;
        }
    }
}
