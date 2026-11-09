using UnityEngine;

public class AreaTrigger : MonoBehaviour
{
    public string areaId;
    public bool once;
    void OnTriggerEnter(Collider c)
    {
        if (!c.CompareTag("Player")) return;
        GameEvents.Raise("enter:" + areaId);
        if (once) enabled = false;
    }
    void OnTriggerExit(Collider c)
    { if (enabled && c.CompareTag("Player")) GameEvents.Raise("exit:" + areaId); }
}
