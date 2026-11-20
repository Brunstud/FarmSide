using System;
using System.Collections;
using System.Collections.Generic;
using DeskSide.Avatar;
using DeskSide.Dialogue;
using DeskSide.Voice;
using KuriSubtitle;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Plays one pre-written NPC line the DeskSide way:
///   voice clip (3D, from her mouth) + lip sync (LipSyncDriver reads the same AudioSource)
///   + per-sentence expression / action tags + MiSide-style pop-in subtitles.
/// The text uses the DeskSide tag protocol, e.g. "[joy][wave]你醒啦！[think]……你还记得自己的名字吗？"
///   emotion tags: [neutral][joy][fun][sad][angry][surprised][shy][think]
///   action tags:  [wave][nod][shake][bow][clap][think_pose]  (sent to onAction; hook them to the Animator later)
/// Sentences are timed in proportion to their length over the clip duration (no clip = secondsPerChar each).
///
/// Usage: GetComponent&lt;NpcLinePlayer&gt;().Play(clip, "[joy]text", "farm_001");
/// Test: right-click the component header -> Play Test Line (in Play mode).
/// </summary>
public class NpcLinePlayer : MonoBehaviour
{
    [Header("Wiring (set by FarmSide/Tools/Build/NPC/Add Speech And Subtitles)")]
    public SpeechPlayer speech;
    public ExpressionController expressions;
    public SubtitlePlayer subtitles;
    [Tooltip("Second subtitle canvas. Sentences alternate between the two, so the previous sentence can fall " +
             "where it was while the next one appears at a new spot facing the player.")]
    public SubtitlePlayer subtitlesAlt;

    [Header("Timing")]
    [Tooltip("Speaker id for the subtitle colour (Style assets: speakerColors).")]
    public string speakerId = "kuri";
    [Tooltip("Seconds per character when a line has no audio clip.")]
    public float secondsPerChar = 0.12f;
    [Tooltip("Keep the last sentence on screen this long after the voice ends, then let the letters fall.")]
    public float holdAfterLine = 1.0f;

    [Serializable] public class ActionEvent : UnityEvent<string> { }
    [Tooltip("Called with each action tag (wave, nod, ...) when its sentence starts.")]
    public ActionEvent onAction = new ActionEvent();

    /// <summary>Raised with the line id when a line finishes (not when it is stopped).</summary>
    public event Action<string> LineFinished;

    [Header("Test")]
    public AudioClip testClip;
    [TextArea(2, 4)]
    public string testText = "[joy][wave]你醒啦！[fun]今天先跟我去浇花吧。[think]……你还记得自己的名字吗？";

    public bool IsPlaying => routine != null;

    readonly ResponseParser parser = new ResponseParser();
    Coroutine routine;
    string currentId;

    /// <summary>Play a line. clip may be null (subtitles and expressions only).</summary>
    public void Play(AudioClip clip, string taggedText, string lineId = null)
    {
        Stop();
        currentId = lineId;
        routine = StartCoroutine(Run(clip, taggedText ?? ""));
    }

    /// <summary>Cut the current line: voice stops, letters fall.</summary>
    public void Stop()
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        if (speech != null && speech.Source != null) speech.Source.Stop();
        if (subtitles != null) subtitles.FinishCurrent();
        if (subtitlesAlt != null) subtitlesAlt.FinishCurrent();
    }

    SubtitlePlayer lastRig;

    // Next sentence goes to the other canvas (if there is one), placed toward the player; the previous one falls in place.
    SubtitlePlayer NextRig()
    {
        SubtitlePlayer rig = subtitlesAlt != null && lastRig == subtitles ? subtitlesAlt : subtitles;
        if (lastRig != null && lastRig != rig) lastRig.FinishCurrent(true);
        var anchor = rig != null ? rig.GetComponentInParent<NpcSubtitleAnchor>() : null;
        if (anchor != null) anchor.Place();
        lastRig = rig;
        return rig;
    }

    [ContextMenu("Play Test Line")]
    void PlayTest() => Play(testClip, testText, "test");

    IEnumerator Run(AudioClip clip, string text)
    {
        parser.Reset();
        var segments = new List<ResponseSegment>(parser.Feed(text));
        segments.AddRange(parser.Flush());

        int total = 0;
        foreach (var s in segments) total += Mathf.Max(1, s.Text.Length);
        total = Mathf.Max(1, total);
        float length = clip != null ? clip.length : total * secondsPerChar;

        if (clip != null && speech != null)
        {
            speech.Source.clip = clip;
            speech.Source.Play();
        }

        float start = Time.time;
        int charsBefore = 0;
        foreach (var seg in segments)
        {
            int n = Mathf.Max(1, seg.Text.Length);
            float segStart = length * charsBefore / total;
            float segDuration = length * n / total;
            charsBefore += n;

            while (Time.time - start < segStart) yield return null;

            if (expressions != null) expressions.SetExpression(seg.Emotion);
            foreach (var action in seg.Actions) onAction.Invoke(action);
            if (subtitles != null && !string.IsNullOrWhiteSpace(seg.Text)) NextRig().Show(seg.Text, speakerId, segDuration);
        }

        while (Time.time - start < length) yield return null;
        yield return new WaitForSeconds(holdAfterLine);

        if (lastRig != null) lastRig.FinishCurrent();
        if (expressions != null) expressions.SetExpression("neutral");
        routine = null;
        LineFinished?.Invoke(currentId);
    }
}
