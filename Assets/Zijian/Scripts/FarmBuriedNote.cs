using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// A single loose sheet, with a thicker grab collider to make picking it off the soil comfortable.
public sealed class FarmBuriedNote : MonoBehaviour
{
    FarmCare farm;
    XRGrabInteractable grab;

    internal static void Unearth(FarmCare farm, Collider soil, Material paper)
    {
        var note = new GameObject("Buried field note");
        note.SetActive(false);
        note.transform.SetParent(farm.transform, true);
        var bounds = soil.bounds;
        note.transform.position = new Vector3(bounds.center.x, bounds.max.y + .07f, bounds.center.z)
            - soil.transform.forward * .32f;
        note.transform.rotation = Quaternion.AngleAxis(-12f, Vector3.up) * farm.transform.rotation;

        var surface = new GameObject("Folded paper");
        surface.transform.SetParent(note.transform, false);
        surface.transform.localScale = new Vector3(.27f, .003f, .18f);
        surface.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        surface.AddComponent<MeshRenderer>().sharedMaterial = paper;

        var collider = note.AddComponent<BoxCollider>();
        collider.size = new Vector3(.27f, .018f, .18f);
        var body = note.AddComponent<Rigidbody>();
        body.mass = .035f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var clue = note.AddComponent<FarmBuriedNote>();
        clue.farm = farm;
        clue.grab = note.AddComponent<XRGrabInteractable>();
        clue.grab.useDynamicAttach = true;
        clue.grab.colliders.Add(collider);
        note.SetActive(true);
    }

    void Update()
    {
        // An unlock introduction may already be playing when the player first reaches for the note.
        if (grab.isHovered || grab.isSelected)
            farm.FirstUse("Pick up the note. Tilt to read.", transform.position);
    }
}
