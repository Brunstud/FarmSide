using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class GateKeySocket : MonoBehaviour
{
    [SerializeField] FarmGateLock gate;
    public void Configure(FarmGateLock target) { gate=target; }
    void OnTriggerEnter(Collider other) { if(gate!=null)gate.TryUseKey(other.attachedRigidbody); }
}
