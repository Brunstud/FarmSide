using System.Collections.Generic;
using UnityEngine;

// The project's Player-tagged HeadTrigger drives this gate. Positive local Z is inside the farm.
[RequireComponent(typeof(BoxCollider))]
public sealed class FrontExitLatch : MonoBehaviour
{
    [SerializeField] GameObject closedBarrier;
    readonly HashSet<Collider> leavingPlayers = new HashSet<Collider>();
    public bool IsClosed { get; private set; }

    public void Configure(GameObject barrier) { closedBarrier=barrier; }
    void Awake()
    {
        IsClosed=false;
        if(closedBarrier!=null) closedBarrier.SetActive(false);
        else { Debug.LogError("Front exit latch needs a barrier reference.",this); enabled=false; }
    }
    void OnTriggerEnter(Collider other)
    {
        if(!IsClosed && other.CompareTag("Player") && transform.InverseTransformPoint(other.bounds.center).z>0)
            leavingPlayers.Add(other);
    }
    void OnTriggerExit(Collider other)
    {
        if(!leavingPlayers.Remove(other) || IsClosed) return;
        // Close only after the tracked head has cleared the outside end of the trigger.
        // Retreating back into the farm leaves the gate open.
        if(transform.InverseTransformPoint(other.bounds.center).z>=0) return;
        IsClosed=true;
        closedBarrier.SetActive(true);
        leavingPlayers.Clear();
    }
    void OnDisable() { leavingPlayers.Clear(); }
}
