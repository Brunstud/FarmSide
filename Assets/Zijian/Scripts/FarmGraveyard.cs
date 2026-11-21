using System;
using System.Collections.Generic;
using FarmSide.Shared;
using TMPro;
using UnityEngine;

public sealed class FarmGraveyard : MonoBehaviour, IGraveyard
{
    [SerializeField] TMP_Text mainNameplate;
    [SerializeField] TMP_Text[] smallNameplates;
    [SerializeField] GameObject smallGravePrefab;
    [SerializeField] TMP_Text memorial;
    [SerializeField] Collider meadowGround;
    [SerializeField] Vector2[] plotCenters;

    readonly List<GameObject> spawned = new();
    readonly Queue<string> memorialNames = new();
    Pose[] slots;
    public int Capacity => 20;

    void OnEnable() => Graveyard.Register(this);
    void OnDisable() => Graveyard.Unregister(this);

    public void SetFixedNames(string mainName, IReadOnlyList<string> smallNames)
    {
        if (smallNames == null || smallNames.Count != smallNameplates.Length)
            throw new ArgumentException("Expected three predecessor names.", nameof(smallNames));
        mainNameplate.text = mainName;
        for (int i = 0; i < smallNames.Count; i++) smallNameplates[i].text = smallNames[i];
    }

    public void Reset(int seed)
    {
        foreach (var grave in spawned)
        {
            grave.SetActive(false);
            Destroy(grave);
        }
        spawned.Clear();
        memorialNames.Clear();
        memorial.text = string.Empty;
        memorial.transform.parent.gameObject.SetActive(false);

        // Authored cells exclude paths, fixed graves, the memorial and the visiting area.
        var cells = (Vector2[])plotCenters.Clone();
        var random = new System.Random(seed);
        slots = new Pose[Capacity];
        float Offset(float range) => (float)(random.NextDouble() * 2 - 1) * range;
        for (int i = 0; i < slots.Length; i++)
        {
            int next = random.Next(i, cells.Length);
            (cells[i], cells[next]) = (cells[next], cells[i]);
            var center = cells[i];
            var point = transform.TransformPoint(new Vector3(center.x + Offset(.065f), 0, center.y + Offset(.085f)));
            if (!meadowGround.Raycast(new Ray(point + Vector3.up * 3, Vector3.down), out var hit, 6))
                throw new InvalidOperationException("Cemetery plot is outside its meadow ground.");
            slots[i] = new Pose(hit.point, transform.rotation * Quaternion.Euler(0, Offset(8), 0));
        }
    }

    public bool AddGrave(string name)
    {
        if (slots == null) throw new InvalidOperationException("Reset the cemetery before adding graves.");
        if (spawned.Count < Capacity)
        {
            var slot = slots[spawned.Count];
            var grave = Instantiate(smallGravePrefab, slot.position, slot.rotation, transform);
            grave.GetComponentInChildren<TMP_Text>().text = name;
            spawned.Add(grave);
            return true;
        }
        if (memorialNames.Count == 12) memorialNames.Dequeue();
        memorialNames.Enqueue(name);
        memorial.text = string.Join("\n", memorialNames);
        memorial.transform.parent.gameObject.SetActive(true);
        return false;
    }
}

