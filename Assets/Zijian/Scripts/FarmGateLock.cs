using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class FarmGateLock : MonoBehaviour
{
    public enum GateRule { FrontKey, OutsideOnly, OutsideLatch }
    [SerializeField] GateRule rule;
    [SerializeField] GameObject barrier;
    [SerializeField] Rigidbody requiredKey;
    [SerializeField] FarmGateMotion motion;
    readonly HashSet<Collider> trackedPlayers=new HashSet<Collider>();
    [SerializeField, Min(4f)] float sideCloseDistance = 8f;
    readonly List<Collider> sideGatePlayers = new List<Collider>();
    public bool IsOpen { get; private set; }
    public bool HasExited { get; private set; }
    public GateRule Rule=>rule;
    public GameObject Barrier=>barrier;
    public Rigidbody RequiredKey=>requiredKey;
    public FarmGateMotion Motion=>motion;
    public void ConfigureMotion(FarmGateMotion value){motion=value;}
    public void Configure(GateRule gateRule,GameObject panel,Rigidbody key=null)
    { rule=gateRule;barrier=panel;requiredKey=key; }
    void Awake()
    {
        HasExited=false;
        if(barrier==null) { Debug.LogError("Gate requires its barrier.",this);enabled=false;return; }
        SetOpen(false);
    }
    public bool TryUseKey(Rigidbody key)
    {
        if(rule!=GateRule.FrontKey || key==null || key!=requiredKey)return false;
        if (IsOpen) return true;
        FarmActionAudio.Play(FarmActionAudio.Cue.Unlock, this, key.worldCenterOfMass);
        SetOpen(true);
        GameEvents.Raise("gate_open:front");
        return true;
    }
    public bool TryReleaseLatch(Vector3 playerEyePosition)
    {
        if(rule!=GateRule.OutsideLatch || trackedPlayers.Count==0 || transform.InverseTransformPoint(playerEyePosition).z>=-.15f)return false;
        sideGatePlayers.AddRange(trackedPlayers);
        SetOpen(true);return true;
    }
    void OnTriggerEnter(Collider other)
    {
        if(!other.CompareTag("Player"))return;
        float side=transform.InverseTransformPoint(other.bounds.center).z; // Positive Z faces the farm.
        if(rule==GateRule.FrontKey && side>0)trackedPlayers.Add(other);
        if(rule==GateRule.OutsideOnly && side<0)
        { trackedPlayers.Add(other);SetOpen(true); }
        if(rule==GateRule.OutsideLatch)
        {
            if(side<0)trackedPlayers.Add(other);
            if(IsOpen && !sideGatePlayers.Contains(other))sideGatePlayers.Add(other);
        }
    }
    void OnTriggerExit(Collider other)
    {
        if(!trackedPlayers.Remove(other))return;
        float side=transform.InverseTransformPoint(other.bounds.center).z;
        if(rule==GateRule.FrontKey && IsOpen && side<0)
        { HasExited=true;trackedPlayers.Clear(); }
        else if(rule==GateRule.OutsideOnly && trackedPlayers.Count==0)SetOpen(false);
    }
    void FixedUpdate()
    {
        if(rule!=GateRule.OutsideLatch || !IsOpen)return;
        for(int i=sideGatePlayers.Count-1;i>=0;i--)
        {
            var player=sideGatePlayers[i];
            if(player!=null && player.enabled && player.gameObject.activeInHierarchy)
            {
                var offset=player.bounds.center-transform.position;
                offset.y=0;
                if(offset.sqrMagnitude<sideCloseDistance*sideCloseDistance)continue;
            }
            sideGatePlayers.RemoveAt(i);
        }
        if(sideGatePlayers.Count==0)SetOpen(false);
    }
    void SetOpen(bool open)
    { IsOpen=open;if(motion!=null)motion.SetOpen(open);else barrier.SetActive(!open); }
    void OnDisable() { trackedPlayers.Clear(); sideGatePlayers.Clear(); }
}
