using System;
using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using FarmSide.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace FarmSide.Story.Runtime
{
    public sealed class DemoBedPanel : MonoBehaviour
    {
        static readonly Vector3 Offset = new Vector3(0,-0.12f,0.7f);
        List<StoryStage> choices;
        NpcDirector director;
        VrEyeTransition eye;
        Transform panel;
        Material surface;
        int selection,page;
        bool choosingStage, expanded, paused, fading, skipToday;
        string destination;
        string notice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => SleepController.DaytimeRest = TryOpen;

        static bool TryOpen(SleepController sleep, float hour, Func<VrEyeTransition> transition, bool fromDebug)
        {
            var options = Resources.Load<DemoOptions>("DemoOptions");
            var d = sleep.director;
            if (!d || d.Core?.Timeline == null) return false;
            if (sleep.TryGetComponent<DemoBedPanel>(out var existing) && (existing.paused || existing.fading)) return true;
            bool finaleActive = false;
            foreach (var f in FindObjectsByType<FinaleController>(FindObjectsSortMode.None))
                if (f.State == FinaleController.FinaleState.Running || f.State == FinaleController.FinaleState.Resetting)
                {
                    finaleActive = true;
                    break;
                }
            int day = d.Board.GetInt("day",1);
            var targets = d.Core.Timeline.DemoAfter(day,hour,d.Core.Story.IsActive ? d.Core.Story.Task.Id : null,d.Core.Completed);
            if (!DemoStages.CanShowBedPanel(options && options.bedSkip, fromDebug, day, hour, sleep.IsSleeping,
                    d.SessionReady, d.GameplayPaused, d.Phase == StatPhase.Story, d.SleepBlocked,
                    d.Core.Chase.IsActive, finaleActive, d.Board, targets.Count > 0)) return false;
            var ui = existing ? existing : sleep.gameObject.AddComponent<DemoBedPanel>();
            ui.director = d;
            ui.eye = transition();
            ui.choices = targets;
            ui.selection = ui.page = 0;
            ui.choosingStage = ui.expanded = ui.skipToday = false;
            ui.destination = null;
            ui.notice = null;
            ui.paused = true;
            d.SetPausedForUi(true);
            ui.Draw();
            return true;
        }

        void Update() { if (panel) VrPanelPlacement.Follow(panel,Offset,false); }
        void OnDisable() => Close();
        void OnDestroy() { if (surface) Destroy(surface); }

        void ClearPanel()
        {
            if (panel) { panel.gameObject.SetActive(false); Destroy(panel.gameObject); panel = null; }
        }

        void Close()
        {
            ClearPanel();
            if (paused && director) director.SetPausedForUi(false);
            paused = false;
        }

        void Confirm()
        {
            if (fading) return;
            fading = true;
            if (eye && eye.TryPlay(Jump,_ => { fading = false; Close(); })) { ClearPanel(); return; }
            fading = false;
            notice = "Transition unavailable";
            Draw();
        }

        IEnumerator Jump()
        {
            Close();
            if (skipToday) director.Core.SkipToNextMorning();
            else director.Core.EnterStage(destination);
            yield break;
        }

        void Draw()
        {
            ClearPanel();
            panel = new GameObject("Rest a while?").transform;
            panel.SetParent(transform,false);
            if (!surface) surface = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { color=new Color(0.18f,0.13f,0.10f) };
            Row(notice ?? "Rest a while?",0.14f,null);
            if (!choosingStage)
            {
                Row("Rest a while",0.065f,() => { choosingStage=true; Draw(); });
                int nextDay = director.Board.GetInt("day",1)+1;
                Row($"Skip today  → Day {nextDay}, 08:30",0.0f,() =>
                {
                    skipToday = true;
                    destination = null;
                    Confirm();
                });
                Row("Cancel",-0.07f,Close);
                VrPanelPlacement.Follow(panel,Offset,true);
                return;
            }
            Row("▾  " + Caption(choices[selection]),0.08f,() => { expanded=!expanded; Draw(); });
            if (expanded)
            {
                const int count=4;
                for (int i=0;i<count && page*count+i<choices.Count;i++)
                {
                    int index=page*count+i;
                    Row(Caption(choices[index]),0.02f-i*0.055f,() => { selection=index; expanded=false; Draw(); });
                }
                if (choices.Count>count) Row("More  ›",-0.21f,() => { page=(page+1)%((choices.Count+count-1)/count); Draw(); });
            }
            else { Row("Confirm",0.01f,() => { skipToday=false; destination=choices[selection].Id; Confirm(); }); Row("Cancel",-0.05f,Close); }
            VrPanelPlacement.Follow(panel,Offset,true);
        }

        static string Caption(StoryStage s) => $"D{s.Day} {StoryClock.Format(s.Hour)}   {s.Label}";

        void Row(string title,float y,Action press)
        {
            const float width=0.55f, height=0.05f;
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(panel,false);
            go.transform.localPosition=new Vector3(0,y,0);
            go.transform.localScale=new Vector3(width,height,0.009f);
            go.GetComponent<MeshRenderer>().sharedMaterial=surface;
            var col=go.GetComponent<BoxCollider>();
            col.isTrigger=true;
            if (press!=null)
            {
                var xr=go.AddComponent<XRSimpleInteractable>();
                var poke=go.AddComponent<XRPokeFilter>();
                poke.pokeInteractable=xr;
                poke.pokeCollider=col;
                poke.pokeConfiguration=new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection=PokeAxis.Z });
                xr.selectEntered.AddListener(_ => press());
            }
            var label=new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(go.transform,false);
            label.transform.localScale=new Vector3(1/width,1/height,1);
            label.transform.localPosition=Vector3.back*0.55f;
            label.rectTransform.sizeDelta=new Vector2(width,height);
            label.alignment=TextAlignmentOptions.Center;
            label.fontSize=0.15f;
            label.text=title;
        }
    }
}
