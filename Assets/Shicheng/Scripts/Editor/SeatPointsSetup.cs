using System;
using System.Collections.Generic;
using System.Linq;
using FarmSide.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// N2: creates the empty SeatPoint skeletons in Shicheng_NPC (root "SeatPoints") and adds NpcSeatController to the scene's NPC.
/// Fills in only what is missing (idempotent, one Undo step); nothing that exists is moved or changed. Seats are created at the
/// origin and ignored at run time until they are placed by hand.
/// </summary>
static class SeatPointsSetup
{
    const string Command = "FarmSide/Tools/Build/NPC/Create Seat Points";

    static readonly (string Name, SeatPoint.Kind Kind, string StoryPoint, float ApproachAhead)[] Seats =
    {
        ("Seat_Lunch_Kuri", SeatPoint.Kind.Chair, "dining_table", 0.3f),
        ("Seat_Sofa", SeatPoint.Kind.Sofa, "fireplace", 0.3f),
        ("Seat_Stargaze", SeatPoint.Kind.LieDown, "stargazing_kuri", 0f),
    };

    [MenuItem(Command, true)]
    static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(Command, false, 1023)]
    static void Create()
    {
        var previousActive = SceneManager.GetActiveScene();
        int undoGroup = -1;
        try
        {
            var scene = SceneManager.GetSceneByPath(MenuFarmSpawn.NpcScenePath);
            if (!scene.isLoaded) scene = EditorSceneManager.OpenScene(MenuFarmSpawn.NpcScenePath, OpenSceneMode.Additive);
            if (!SceneManager.SetActiveScene(scene)) throw new InvalidOperationException("Could not activate Shicheng_NPC.");
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create Seat Points");

            var done = new List<string>();
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform root = null;
            foreach (var (name, kind, storyPoint, ahead) in Seats)
            {
                var found = all.Where(t => t.name == name).ToArray();
                if (found.Length > 1) throw new InvalidOperationException($"'{name}' matches {found.Length} scene objects; keep one.");
                var item = found.Length == 1 ? found[0] : null;
                if (item == null)
                {
                    root ??= scene.GetRootGameObjects().Select(r => r.transform).FirstOrDefault(t => t.name == "SeatPoints") ?? NewObject("SeatPoints", null);
                    item = NewObject(name, root);
                    done.Add(name);
                }
                var seat = item.GetComponent<SeatPoint>();
                if (seat == null)
                {
                    seat = Undo.AddComponent<SeatPoint>(item.gameObject);
                    seat.kind = kind;
                    seat.storyPointIds = new[] { storyPoint };
                    if (kind != SeatPoint.Kind.Chair)
                    {
                        seat.furnitureName = seat.playerChairName = "";
                        seat.pullPlayerChair = false;
                    }
                    if (found.Length == 1) done.Add(name + " (component)");
                }
                if (seat.approachPoint == null)
                {
                    Undo.RecordObject(seat, "Wire Seat Point");
                    seat.approachPoint = Child(item, "approach", new Vector3(0f, 0f, ahead));
                    done.Add(name + "/approach");
                }
                if (seat.seatPoint == null)
                {
                    Undo.RecordObject(seat, "Wire Seat Point");
                    seat.seatPoint = Child(item, "seat", Vector3.zero);
                    done.Add(name + "/seat");
                }
                EditorUtility.SetDirty(seat);
            }

            foreach (var motor in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<NPCMotor>(true)))
            {
                if (motor.GetComponent<NpcSeatController>() != null) continue;
                Undo.AddComponent<NpcSeatController>(motor.gameObject);
                done.Add(motor.name + " + NpcSeatController");
            }

            if (done.Count > 0) EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
            undoGroup = -1;
            Debug.Log(done.Count > 0
                ? $"[Seat Points] Created: {string.Join(", ", done)}. Place the seats by hand (blue axis = facing / feet; green = approach, cyan = hips), then save Shicheng_NPC."
                : "[Seat Points] Everything already exists; nothing changed.");
        }
        catch (Exception error)
        {
            if (undoGroup >= 0) Undo.RevertAllDownToGroup(undoGroup);
            Debug.LogWarning($"[Seat Points] Create Seat Points stopped: {error.Message}");
        }
        finally
        {
            if (previousActive.isLoaded && previousActive != SceneManager.GetActiveScene()) SceneManager.SetActiveScene(previousActive);
        }
    }

    static Transform Child(Transform parent, string name, Vector3 localPosition)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing;
        var t = NewObject(name, parent);
        t.localPosition = localPosition;
        return t;
    }

    static Transform NewObject(string name, Transform parent)
    {
        var item = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(item, "Create Seat Point");
        item.transform.SetParent(parent, false);
        return item.transform;
    }
}
