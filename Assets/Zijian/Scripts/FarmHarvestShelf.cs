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
        public XRGrabInteractable item;
    }

    readonly List<Delivery> deliveries = new List<Delivery>();
    readonly Queue<XRGrabInteractable> returns = new();
    int pending;
    float nextSpaceCheck;
    FarmHarvestBag bag;

    void Awake()
    {
        bag = GetComponentInChildren<FarmHarvestBag>();
        if (bag) bag.Initialize(this);
    }

    public void Harvest(bool isTomato, int count)
    {
        if (bag && bag.isSelected)
        {
            count = bag.PackHarvest(isTomato, count);
            if (count == 0) return;
        }
        for (int i = 0; i < count; i++) deliveries.Add(new Delivery { tomato = isTomato });
        pending += count;
        PlacePending();
    }

    internal GameObject UnpackVegetable(bool isTomato, Vector3 position, Quaternion rotation)
    {
        var item = Instantiate(isTomato ? tomato : carrot, position, rotation, transform);
        deliveries.Add(new Delivery { tomato = isTomato, delivered = true, item = item.GetComponent<XRGrabInteractable>() });
        return item;
    }

    internal void RecoverItems(float belowY)
    {
        if (bag && bag.transform.position.y < belowY) bag.ReturnToStand();
        foreach (var delivery in deliveries)
        {
            var item = delivery.item;
            if (!item || !item.isActiveAndEnabled || item.isSelected || item.transform.position.y >= belowY) continue;
            item.gameObject.SetActive(false);
            returns.Enqueue(item);
        }
        if (returns.Count > 0) PlacePending();
    }

    void LateUpdate()
    {
        if ((pending == 0 && returns.Count == 0) || Time.unscaledTime < nextSpaceCheck) return;
        nextSpaceCheck = Time.unscaledTime + .12f;
        PlacePending();
    }

    void PlacePending()
    {
        foreach (var slot in slots)
        {
            while (returns.Count > 0 && !returns.Peek()) returns.Dequeue();
            if (returns.Count == 0 && pending == 0) break;
            if (Occupied(slot.position)) continue;
            if (returns.Count > 0)
            {
                var itemToReturn = returns.Dequeue();
                FarmCare.ReturnBody(itemToReturn.GetComponent<Rigidbody>(), slot.position, slot.rotation);
                itemToReturn.gameObject.SetActive(true);
                continue;
            }
            var entry = deliveries.Find(d => !d.delivered);
            var batch = new GameObject("Harvested " + (entry.tomato ? "tomato" : "carrot")).transform;
            batch.SetParent(transform, false);
            batch.SetPositionAndRotation(slot.position, slot.rotation);
            var item = Instantiate(entry.tomato ? tomato : carrot, batch, false);
            entry.item = item.GetComponent<XRGrabInteractable>();
            entry.delivered = true;
            pending--;
        }
    }

    bool Occupied(Vector3 position)
    {
        foreach (var entry in deliveries)
            if (entry.item && entry.item.isActiveAndEnabled && (entry.item.transform.position - position).sqrMagnitude < .17f * .17f)
                return true;
        return false;
    }
}
