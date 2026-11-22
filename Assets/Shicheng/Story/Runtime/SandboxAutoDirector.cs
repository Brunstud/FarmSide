#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using FarmSide.Menu;
using UnityEngine;

namespace FarmSide.Story.Runtime
{
    /// <summary>
    /// Direct Play (Open All Scenes, a test scene, no Main menu): NpcDirector is normally created only by the menu flow
    /// (MenuSceneFlow.StageFarmScene -> FarmNpcContent.Bind). When Play starts without that flow, this starter binds the same
    /// Director to the NPC in sandbox mode (ConfigureFarmSession(true): free session, no story autorun, routine Off, no clock
    /// control) so the Story Signal Panel works. It never runs when a MenuSceneFlow exists (the menu / its own sandbox boot
    /// owns the Director) and never creates a second Director. Editor / Development Build only.
    /// </summary>
    public sealed class SandboxAutoDirector : MonoBehaviour
    {
        const int WaitFrames = 3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("SandboxAutoDirector") { hideFlags = HideFlags.HideAndDontSave };
            var starter = go.AddComponent<SandboxAutoDirector>();
            starter.StartCoroutine(starter.Run());
        }

        IEnumerator Run()
        {
            // Let the menu flow (created on AfterSceneLoad) and the Editor's scene restore finish first.
            for (int i = 0; i < WaitFrames; i++) yield return null;
            if (FindFirstObjectByType<MenuSceneFlow>(FindObjectsInactive.Include) != null) { Destroy(gameObject); yield break; }
            if (FindFirstObjectByType<NpcDirector>(FindObjectsInactive.Include) != null) { Destroy(gameObject); yield break; }
            var motor = FindFirstObjectByType<NPCMotor>(FindObjectsInactive.Include);
            if (motor == null)
            {
                Debug.LogWarning("[Story] SandboxAutoDirector: no NPC (NPCMotor) in the open scenes, so no NpcDirector was created. " +
                                 "Open Shicheng_NPC (or use Open All Scenes) before Play, or start from the Main menu.");
                Destroy(gameObject);
                yield break;
            }
            try
            {
                var director = FarmNpcContent.Bind(motor, false);
                director.ConfigureFarmSession(true);
                Debug.Log("[Story] SandboxAutoDirector: no menu flow and no NpcDirector: bound one to '" + motor.name + "' in sandbox mode.", director);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Story] SandboxAutoDirector: could not create the NpcDirector: " + e.Message);
            }
            Destroy(gameObject);
        }
    }
}
#endif
