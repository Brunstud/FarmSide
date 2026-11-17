using UnityEngine;

namespace Yunfan
{
    // Two poke buttons: power and next station. One station is static with a distress signal in it.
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

        void Awake()
        {
            power.Pressed += () => { on = !on; Apply(); };
            tune.Pressed += Next;
            Apply();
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
            TaskTracker.Report(taskGroup, taskId);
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
