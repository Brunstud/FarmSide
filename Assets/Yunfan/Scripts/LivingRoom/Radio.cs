using UnityEngine;

namespace Yunfan
{
    // Two poke buttons: power and next station. It comes on at the station with the distress signal;
    // the story can move it on with radio:switch.
    public class Radio : MonoBehaviour
    {
        public PressButton power;
        public PressButton tune;
        public AudioSource speaker;
        public AudioClip[] stations;
        public int eerieStation = 2;
        public string eerieEvent = "anomaly:radio_sos";
        public Renderer dial;
        public string taskGroup;
        public string taskId;

        bool on, heardEerie;
        int station;

        void OnEnable() { GameEvents.OnEvent += OnGameEvent; }
        void OnDisable() { GameEvents.OnEvent -= OnGameEvent; }

        void OnGameEvent(string id)
        {
            if (id != "radio:switch") return;
            if (!on) SetPower(true);
            Next();
        }

        void Awake()
        {
            station = eerieStation;
            power.Pressed += () => SetPower(!on);
            tune.Pressed += Next;
            Apply();
        }

        void SetPower(bool value)
        {
            on = value;
            Apply();
            if (!on) return;
            GameEvents.Raise("radio_on");
            TaskTracker.Report(taskGroup, taskId);
            Heard();
        }

        void Next()
        {
            if (!on)
            {
                HintPanel.Toast("The radio is off. Push the other button first.", transform.position);
                return;
            }
            station = (station + 1) % stations.Length;
            Apply();
            Heard();
        }

        void Heard()
        {
            if (station != eerieStation || heardEerie) return;
            heardEerie = true;
            GameEvents.Raise(eerieEvent);
        }

        void Apply()
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_EmissionColor", on ? new Color(2f, 1.2f, 0.3f) : Color.black);
            dial.SetPropertyBlock(block);
            if (!on)
            {
                speaker.Stop();
                return;
            }
            speaker.clip = stations[station];
            speaker.loop = true;
            speaker.Play();
        }
    }
}
