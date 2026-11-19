using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine;

public sealed class FarmCareSite : MonoBehaviour
{
    public enum Kind { Bed = 0, Wood = 1, Rock = 2, Shelter = 3 }
    [SerializeField] Kind kind;
    [SerializeField] GameObject modelPrefab;
    [SerializeField] GameObject tomatoPlant;
    [SerializeField] Transform modelAnchor;

    [SerializeField] Renderer soil;
    [SerializeField] Renderer furrows;
    [SerializeField] GameObject compostFlecks;
    [SerializeField] XRSimpleInteractable[] logs;
    [SerializeField, Range(1, 31)] int logCount = 20;
    [SerializeField] Vector3[] logSpots;
    readonly System.Collections.Generic.List<Vector3> vacantLogSpots = new();
    FarmCropFoliage foliage;
    Collider soilSurface;
    MaterialPropertyBlock soilAppearance;
    Color dryColor;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    struct State
    {
        public int wateredNights, remaining, integrity, collectedLogs;
        public bool tilled, planted, tomato, watered, fertilized, mature, wilted;
    }

    FarmCare farm;
    State state, morning;
    GameObject model, currentPrefab;
    XRSimpleInteractable harvestTarget;
    internal void Initialize(FarmCare owner)
    {
        farm = owner;
        if (kind == Kind.Bed)
        {
            soilSurface = soil.GetComponent<Collider>();
            soilAppearance = new MaterialPropertyBlock();
            dryColor = soil.sharedMaterial.GetColor(BaseColor);
        }
        if (kind == Kind.Wood)
        {
            int authored = logs.Length;
            System.Array.Resize(ref logs, logCount);
            for (int i = authored; i < logs.Length; i++)
            {
                logs[i] = Instantiate(logs[i % authored], transform);
                logs[i].name = $"Fallen timber {i + 1}";
            }
            vacantLogSpots.AddRange(logSpots);
            for (int i = 0; i < logs.Length; i++)
            {
                PlaceLog(i);
                int index = i;
                logs[i].selectEntered.AddListener(_ => HarvestLog(index));
            }
        }
        state.remaining = 3;
        state.integrity = 40;
    }

    internal void FinishDay()
    {
        if (kind == Kind.Wood && state.collectedLogs != 0)
        {
            // Pick one missing log for this morning. Uncollected logs stay where they fell.
            int first = Random.Range(0, logs.Length);
            for (int n = 0; n < logs.Length; n++)
            {
                int i = (first + n) % logs.Length;
                if ((state.collectedLogs & (1 << i)) == 0) continue;
                var previousSpot = logs[i].transform.localPosition;
                PlaceLog(i);
                vacantLogSpots.Add(previousSpot);
                state.collectedLogs &= ~(1 << i);
                break;
            }
        }
        if (kind != Kind.Bed) return;
        if (state.planted && !state.mature)
        {
            state.wilted = !state.watered && !state.fertilized;
            if (state.watered) state.wateredNights++;
            state.mature = state.fertilized || state.wateredNights >= 2;
        }
        state.watered = false;
    }

    internal void SaveMorning() { morning = state; }
    internal void RestoreMorning() { state = morning; }

    void PlaceLog(int index)
    {
        int slot = Random.Range(0, vacantLogSpots.Count);
        var log = logs[index].transform;
        log.localPosition = vacantLogSpots[slot];
        log.localRotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
        vacantLogSpots.RemoveAt(slot);
    }

    void HarvestLog(int index)
    {
        int bit = 1 << index;
        if ((state.collectedLogs & bit) != 0) return;
        state.collectedLogs |= bit;
        farm.CollectWood();
        farm.Refresh();
    }

    public void Work()
    {
        switch (kind)
        {
            case Kind.Bed:
                if (!state.mature) return;
                farm.CollectCrop(state.tomato, 2);
                state = default;
                break;
            case Kind.Rock:
                if (state.remaining <= 0) return;
                state.remaining--;
                farm.CollectStone();
                break;
            case Kind.Shelter:
                if (state.integrity == 100) return;
                if (farm.UseRepairMaterials()) state.integrity += 20;
                break;
        }
        farm.Refresh();
    }

    internal bool IsSoil(Collider other) => soilSurface && soilSurface == other;

    internal bool TryApply(FarmShelfItem.Use use)
    {
        if (kind != Kind.Bed) return false;
        switch (use)
        {
            case FarmShelfItem.Use.Hoe:
                if (state.tilled) return false;
                state.tilled = true;
                break;
            case FarmShelfItem.Use.WateringCan:
                if (!state.tilled || state.watered || state.mature) return false;
                state.watered = true;
                state.wilted = false;
                break;
            case FarmShelfItem.Use.CarrotSeeds:
            case FarmShelfItem.Use.TomatoSeeds:
                bool tomato = use == FarmShelfItem.Use.TomatoSeeds;
                if (state.planted || !state.tilled || !farm.UseSeed(tomato)) return false;
                state.planted = true;
                state.tomato = tomato;
                break;
            case FarmShelfItem.Use.Fertilizer:
                if (state.fertilized || state.mature || !farm.UseFertilizer()) return false;
                state.fertilized = true;
                break;
            default:
                return false;
        }
        return true;
    }

    internal void Refresh()
    {
        bool showModel = false;
        switch (kind)
        {
            case Kind.Bed:
                compostFlecks.SetActive(state.fertilized);
                showModel = state.planted;
                // Keep wetness local to this bed. The six soils share a material asset.
                var color = dryColor * (state.watered ? .32f : state.tilled ? 1.3f : 1f);
                color.a = dryColor.a;
                soil.GetPropertyBlock(soilAppearance);
                soilAppearance.SetColor(BaseColor, color);
                soil.SetPropertyBlock(soilAppearance);
                furrows.enabled = state.tilled;
                furrows.SetPropertyBlock(soilAppearance);
                break;
            case Kind.Wood:
                for (int i = 0; i < logs.Length; i++)
                    logs[i].gameObject.SetActive((state.collectedLogs & (1 << i)) == 0);
                return;
            case Kind.Rock:
                showModel = state.remaining > 0;
                break;
            case Kind.Shelter:
                showModel = state.integrity == 100;
                break;
        }
        var prefab = kind == Kind.Bed && state.tomato ? tomatoPlant : modelPrefab;
        if (model && (!showModel || currentPrefab != prefab))
        {
            model.SetActive(false);
            Destroy(model);
            model = null;
        }
        if (showModel && !model)
        {
            model = Instantiate(prefab, modelAnchor, false);
            currentPrefab = prefab;
            if (kind == Kind.Bed)
            {
                foliage = model.GetComponent<FarmCropFoliage>();
                harvestTarget = model.GetComponent<XRSimpleInteractable>();
                harvestTarget.selectEntered.AddListener(_ => Work());
            }
            if (kind == Kind.Rock)
                model.GetComponent<XRSimpleInteractable>().selectEntered.AddListener(_ => Work());
        }
        if (model && kind == Kind.Rock)
            model.transform.localScale = Vector3.one * (.55f + .15f * state.remaining);
        if (model && kind == Kind.Bed)
        {
            foliage.ShowWilt(state.wilted);
            harvestTarget.enabled = state.mature;
            foreach (var target in harvestTarget.colliders) target.enabled = state.mature;
            float height = state.mature ? 1f : state.wateredNights > 0 ? .62f : .32f;
            model.transform.localScale = new Vector3(1f, height, 1f);
        }
    }
}
