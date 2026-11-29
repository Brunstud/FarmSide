using System;
using System.Collections;
using System.Collections.Generic;
using DeskSide.Avatar;
using DeskSide.Dialogue;
using DeskSide.Voice;
using FarmSide.Story;
using FarmSide.Story.Runtime;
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
/// Sentences are timed in proportion to their length over the clip duration; no clip = DialoguePacing (text speed, pauses).
/// All pacing numbers live in DialoguePacing (NpcStatsConfig > Dialogue Pacing).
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

    [Header("Subtitles")]
    [Tooltip("Speaker id for the subtitle colour (Style assets: speakerColors).")]
    public string speakerId = "kuri";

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

    // Debug panel (F1): what is playing now.
    /// <summary>Id of the current line ("" when idle).</summary>
    public string CurrentLineId => routine != null ? currentId ?? "" : "";
    /// <summary>Voice clip length of the current line in seconds (0 = no clip).</summary>
    public float CurrentAudioSeconds { get; private set; }
    /// <summary>Subtitle typing speed of the current sentence in characters per second.</summary>
    public float CurrentCharsPerSecond { get; private set; }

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
        StoryBgmController.EndVoice(VoiceId);   // V1.0: the music comes back (after its short hold) whatever cut the line
        if (routine != null) { StopCoroutine(routine); routine = null; }
        if (speech != null && speech.Source != null) speech.Source.Stop();
        if (subtitles != null) subtitles.FinishCurrent();
        if (subtitlesAlt != null) subtitlesAlt.FinishCurrent();
    }

    // V1.0: this speaker's key in the music ducking (BeginVoice / EndVoice); a disabled / unloaded speaker never leaves the music ducked.
    int VoiceId => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
    void OnDisable() => StoryBgmController.EndVoice(VoiceId);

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
        var pace = DialoguePacing.Current;
        parser.Reset();
        var segments = new List<ResponseSegment>(parser.Feed(text));
        segments.AddRange(parser.Flush());

        int total = 0;
        foreach (var s in segments) total += Mathf.Max(1, s.Text.Length);
        total = Mathf.Max(1, total);

        // Per sentence: when it starts, and how long its letters take. Voiced: share of the clip by length, typing speed
        // follows chars / audio length (clamped). Text only: DialoguePacing speed and punctuation pauses.
        var starts = new float[segments.Count];
        var typing = new float[segments.Count];
        float length;
        if (clip != null)
        {
            length = clip.length;
            int before = 0;
            for (int i = 0; i < segments.Count; i++)
            {
                int n = Mathf.Max(1, segments[i].Text.Length);
                starts[i] = length * before / total;
                typing[i] = pace.SubtitleSeconds(n, length * n / total);
                before += n;
            }
        }
        else
        {
            float t = 0f;
            for (int i = 0; i < segments.Count; i++)
            {
                starts[i] = t;
                typing[i] = Mathf.Max(0.05f, pace.TextSeconds(segments[i].Text));
                t += typing[i] + pace.Gap;
            }
            length = Mathf.Max(0f, t - pace.Gap);
        }
        CurrentAudioSeconds = clip != null ? clip.length : 0f;

        AudioSource src = speech != null ? speech.Source : null;
        if (expressions != null) expressions.MouthWeightScale = pace.maxMouthOpen;   // LipSyncDriver (on her voice) does the rest
        if (clip != null && src != null)
        {
            src.Stop();                       // never stack the same / a previous line
            src.clip = clip;
            src.volume = pace.voiceVolume;
            src.Play();
            // V1.0: this speaker's voice is alive: the music (not the voice) sinks by StoryBgmController.duckDb until EndVoice
            StoryBgmController.BeginVoice(VoiceId, clip.length);
        }

        float start = Time.time;
        for (int i = 0; i < segments.Count; i++)
        {
            var seg = segments[i];
            while (Time.time - start < starts[i]) yield return null;

            if (expressions != null) expressions.SetExpression(seg.Emotion);
            foreach (var action in seg.Actions) onAction.Invoke(action);
            if (subtitles != null && !string.IsNullOrWhiteSpace(seg.Text))
            {
                CurrentCharsPerSecond = Mathf.Max(1, seg.Text.Length) / Mathf.Max(0.05f, typing[i]);
                NextRig().Show(seg.Text, speakerId, typing[i]);
            }
        }

        while (Time.time - start < length) yield return null;
        // Voiced: the line ends when the voice has finished (+ tail), not when the estimate says so.
        if (clip != null && src != null)
            while (src.isPlaying && Time.time - start < length + 0.5f) yield return null;
        yield return new WaitForSeconds(clip != null ? pace.AudioTail : pace.HoldFor(total));

        StoryBgmController.EndVoice(VoiceId);
        if (lastRig != null) lastRig.FinishCurrent();
        if (expressions != null) expressions.SetExpression("neutral");
        routine = null;
        LineFinished?.Invoke(currentId);
    }
}
