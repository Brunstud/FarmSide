using UnityEngine;
using UnityEngine.SceneManagement;

internal static class FarmActionAudio
{
    internal enum Cue { Till, Plant, Water, Fertilize, Harvest, CollectLog, Mine, Repair, Equip, Unlock, Unbolt, Moo, Baa }

    static readonly AudioClip[] clips = new AudioClip[System.Enum.GetValues(typeof(Cue)).Length];

    internal static void Play(Cue cue, Component owner, Vector3 position)
    {
        int index = (int)cue;
        if (!clips[index]) clips[index] = Resources.Load<AudioClip>($"FarmActionAudio/{cue}");
        var clip = clips[index];
        if (!clip) return;

        // Keep the sound in place when the pickup disappears or the hand moves away.
        var emitter = new GameObject(clip.name);
        SceneManager.MoveGameObjectToScene(emitter, owner.gameObject.scene);
        emitter.transform.position = position;
        var source = emitter.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 0.7f;
        source.maxDistance = 9f;
        source.volume = 0.65f;
        source.Play();
        Object.Destroy(emitter, clip.length + 0.1f);
    }
}
