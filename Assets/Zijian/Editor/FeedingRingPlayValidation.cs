using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public static class FeedingRingPlayValidation
{
    const string Pending = "FarmSide.ValidateFeedingRing";

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Zijian/Scenes/Zijian_Outdoor.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
                EditorApplication.delayCall += Verify;
        };
    }

    static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    static void Verify()
    {
        SessionState.EraseBool(Pending);
        try
        {
            var cow = Array.Find(UnityEngine.Object.FindObjectsByType<FarmFeedingWalk>(), a => a.name == "Cow");
            var ring = UnityEngine.Object.FindAnyObjectByType<FarmFeedingRing>();
            IXRSelectInteractor hand = new GameObject("Feeding validation hand").AddComponent<XRRayInteractor>();
            var goal = ring.transform.Find("Feeding Spot").position;
            var start = cow.transform.position;
            var body = cow.GetComponent<BoxCollider>();
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.transform.localScale = new Vector3(.45f,1,.45f);
            blocker.SetActive(false);

            void Ring()
            {
                ring.interactionManager.SelectEnter(hand, ring);
                Require(ring.isSelected && ring.GetComponent<AudioSource>().clip, "XR feeding ring selection or sound missing");
                ring.interactionManager.SelectExit(hand, ring);
            }
            void Step()
            {
                Physics.SyncTransforms();
                cow.SendMessage("Advance", .1f);
                Physics.SyncTransforms();
                var hits = Physics.OverlapBox(cow.transform.TransformPoint(body.center), body.size * .49f,
                    cow.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                foreach (var hit in hits)
                    Require(hit.transform.IsChildOf(cow.transform), "Cow collided with " + hit.name);
            }
            void Arrive()
            {
                for (int i=0; i<1000 && Vector3.Distance(cow.transform.position, goal)>.03f; i++) Step();
                Require(Vector3.Distance(cow.transform.position,goal)<=.03f, "Cow failed to reach feeding spot");
            }

            var signals = new System.Collections.Generic.List<string>();
            GameEvents.OnEvent += signals.Add;
            var herd = UnityEngine.Object.FindObjectsByType<FarmFeedingWalk>();
            Require(herd.Length == 4, "Expected two cows and two sheep");
            Require(UnityEngine.Object.FindObjectsByType<FarmFeedingRing>().Length == 1, "Expected one feeding bell");
            int Replies(string cue) => UnityEngine.Object.FindObjectsByType<AudioSource>()
                .Count(a => a.spatialBlend == 1f && a.clip && a.clip.name == cue);
            int moos = Replies("Moo"), baas = Replies("Baa");
            var starts = herd.Select(a => a.transform.position).ToArray();
            Ring();
            Require(signals.Count==0,"Ringing alone must not credit feeding");
            Require(herd.All(a => a.CalledToGate), "Bell should raise every flag");
            Require(Replies("Moo") == moos + 2 && Replies("Baa") == baas + 2, "Expected both cows and both sheep to answer");
            for (int tick = 0; tick < 25; tick++)
                foreach (var animal in herd)
                {
                    animal.SendMessage("Advance", .1f);
                    Physics.SyncTransforms();
                }
            for (int i = 0; i < herd.Length; i++)
                Require(Vector3.Distance(herd[i].transform.position, starts[i]) > .1f,
                    herd[i].name + " did not start approaching within 2.5 seconds");
            for (int i=0; i<1800 && herd.Any(a => a.CalledToGate); i++)
                foreach (var animal in herd)
                {
                    animal.SendMessage("Advance", .1f);
                    Physics.SyncTransforms();
                }
            Require(herd.All(a => !a.CalledToGate), "Herd call did not finish: " +
                string.Join(", ", herd.Where(a => a.CalledToGate).Select(a => a.name + " at " + a.transform.localPosition)));
            Require(signals.Count(s=>s=="fed:cow")==2 && signals.Count(s=>s=="fed:sheep")==2, "Expected one feeding completion per animal");
            GameEvents.OnEvent -= signals.Add;
            Debug.Log("HERD_FLAGS_PASS: one bell called both cows and both sheep; every animal reached its gate spot and cleared its flag.");
            // Isolate the original cow for the repeatable moving-obstacle trial below.
            foreach (var other in herd.Where(a => a != cow)) other.gameObject.SetActive(false);
            cow.transform.position = start;
            Physics.SyncTransforms();

            var collider = ring.GetComponent<Collider>();
            Physics.SyncTransforms();
            Require(Physics.Raycast(collider.bounds.center - ring.transform.forward * .45f, ring.transform.forward,
                out var rayHit, .6f) && rayHit.collider == collider, "Ring inaccessible from road; first hit " + rayHit.collider);
            Ring();
            Arrive();
            // Start the detour trial in the wide eastern pasture. The narrow
            // passage beside the shelter can be closed completely by a crate.
            for (int i = 0; i < 70 && cow.CalledToGate; i++) Step();
            Require(!cow.CalledToGate, "First feeding wait did not finish");
            start = cow.transform.parent.TransformPoint(new Vector3(23f, 0f, 64f));
            cow.transform.position = start;
            Ring();
            for (int i=0; i<100 && Vector3.Distance(start,cow.transform.position)<.45f; i++) Step();
            Require(Vector3.Distance(start,cow.transform.position)>=.45f, "Cow did not start approaching");
            blocker.transform.position = start + cow.transform.parent.TransformDirection(new Vector3(-3f,.5f,.35f));
            blocker.SetActive(true);
            Arrive();
            var arrival = cow.transform.position;
            for (int i=0; i<40; i++) Step();
            Require(Vector3.Distance(cow.transform.position,arrival)<.01f, "Cow did not wait for feeding");
            for (int i=0; i<150 && Vector3.Distance(cow.transform.position,arrival)<.25f; i++) Step();
            Require(Vector3.Distance(cow.transform.position,arrival)>=.25f, "Wandering did not resume");

            cow.transform.position=start;
            blocker.transform.position=goal + Vector3.up*.5f;
            Ring();
            for (int i=0; i<30; i++) Step();
            Require(Vector3.Distance(cow.transform.position,start)<.01f,"Cow moved into a blocked feeding route");
            blocker.SetActive(false);
            Arrive();
            Debug.Log("FEEDING_RING_PASS: XR selection, mid-route blocker, arrival, feeding wait, resumed wandering and cleared destination.");
            EditorApplication.Exit(0);
        }
        catch(Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }
}
