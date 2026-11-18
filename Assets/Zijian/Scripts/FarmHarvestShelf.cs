using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Each entry represents one harvested vegetable, including ones carried away or cooked.
// The countertop slots only limit how many can be laid out at once.
public sealed class FarmHarvestShelf : MonoBehaviour
{
    [SerializeField] GameObject carrot, tomato;
    [SerializeField] Transform[] slots;

    sealed class Delivery
    {
        public bool tomato, delivered;
        public Transform batch;
        public XRGrabInteractable item;
    }

    readonly List<Delivery> deliveries = new List<Delivery>();
    int pending;
    float nextSpaceCheck;

    public void Harvest(bool isTomato, int count)
    {
        for (int i = 0; i < count; i++) deliveries.Add(new Delivery { tomato = isTomato });
        pending += count;
        PlacePending();
    }

    // Harvesting only appends entries. A retry revokes deliveries made after sunrise.
    public void Restore(int morningCount)
    {
        while (deliveries.Count > morningCount)
        {
            var last = deliveries[deliveries.Count - 1];
            if (!last.delivered) pending--;
            if (last.item)
            {
                if (last.item.isSelected) last.item.interactionManager.SelectExit(last.item.firstInteractorSelecting, last.item);
                last.item.gameObject.SetActive(false);
                Destroy(last.item.gameObject);
            }
            if (last.batch) { last.batch.gameObject.SetActive(false); Destroy(last.batch.gameObject); }
            deliveries.RemoveAt(deliveries.Count - 1);
        }
        PlacePending();
    }

    void LateUpdate()
    {
        if (pending == 0 || Time.unscaledTime < nextSpaceCheck) return;
        nextSpaceCheck = Time.unscaledTime + .12f;
        PlacePending();
    }

    void PlacePending()
    {
        if (pending == 0) return;
        foreach (var slot in slots)
        {
            if (Occupied(slot.position)) continue;
            var entry = deliveries.Find(d => !d.delivered);
            // Keep chopped pieces with the whole vegetable's delivery for same-day rollback.
            var batch = new GameObject("Harvested " + (entry.tomato ? "tomato" : "carrot")).transform;
            batch.SetParent(transform, false);
            batch.SetPositionAndRotation(slot.position, slot.rotation);
            var item = Instantiate(entry.tomato ? tomato : carrot, batch, false);
            entry.item = item.GetComponent<XRGrabInteractable>();
            entry.batch = batch;
            entry.delivered = true;
            if (--pending == 0) break;
        }
    }

    bool Occupied(Vector3 position)
    {
        foreach (var entry in deliveries)
            if (entry.item && (entry.item.transform.position - position).sqrMagnitude < .17f * .17f)
                return true;
        return false;
    }
}
