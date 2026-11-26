using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine;

public sealed class FarmCareSite : MonoBehaviour
{
    public enum Kind { Bed = 0, Wood = 1, Rock = 2, Shelter = 3 }
    [SerializeField] Kind kind;
    [SerializeField] string plotId;
    [SerializeField] GameObject modelPrefab;
    [SerializeField] GameObject tomatoPlant;
    [SerializeField] Transform modelAnchor;
    [SerializeField] Transform shelterRoof;
    [SerializeField] Material buriedNotePaper;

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
    State state;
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
                logs[i].hoverEntered.AddListener(_ =>
                    farm.FirstUse("Select the log to collect wood.", logs[index].transform.position));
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
            // Leave uncollected timber in place and guarantee five available logs after depletion.
            int available = System.Array.FindAll(logs, log => log.gameObject.activeSelf).Length;
            int toReturn = Mathf.Max(1, 5 - available);
            int first = Random.Range(0, logs.Length);
            for (int n = 0; n < logs.Length; n++)
            {
                int i = (first + n) % logs.Length;
                if ((state.collectedLogs & (1 << i)) == 0) continue;
                var previousSpot = logs[i].transform.localPosition;
                PlaceLog(i);
                vacantLogSpots.Add(previousSpot);
                state.collectedLogs &= ~(1 << i);
                if (--toReturn == 0) break;
            }
        }
        if (kind == Kind.Rock && state.remaining == 0) state.remaining = 3;
        if (kind != Kind.Bed) return;
        if (state.planted && !state.mature)
        {
            state.wilted = !state.watered && !state.fertilized;
            if (state.watered) state.wateredNights++;
            state.mature = state.fertilized || state.wateredNights >= 2;
        }
        state.watered = false;
    }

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
        GameEvents.Raise("collected:wood");
        PlayHarvestBurst(logs[index].GetComponent<MeshRenderer>());
        FarmActionAudio.Play(FarmActionAudio.Cue.CollectLog, this, logs[index].transform.position);
        farm.Refresh();
    }

    void PlayHarvestBurst(MeshRenderer surface)
    {
        bool wood = kind == Kind.Wood;
        var emitter = new GameObject(wood ? "Wood chips" : "Stone chips");
        emitter.transform.SetParent(transform, true);
        var bounds = surface.bounds;
        emitter.transform.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        emitter.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

        var particles = emitter.AddComponent<ParticleSystem>();
        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = .1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.28f, .45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.65f, 1.25f);
        main.gravityModifier = .65f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(.012f, .023f);
        main.startSizeY = wood ? .014f : .025f;
        main.startSizeZ = wood ? .065f : .032f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
        main.stopAction = ParticleSystemStopAction.Destroy;

        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 52f;
        shape.radius = .06f;
        var emission = particles.emission;
        emission.rateOverTime = 0f;
        var chips = particles.GetComponent<ParticleSystemRenderer>();
        chips.renderMode = ParticleSystemRenderMode.Mesh;
        chips.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        chips.sharedMaterial = surface.sharedMaterial;
        chips.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        particles.Play();
        particles.Emit(10);
    }

    public void HoverSupport(HoverEnterEventArgs args)
    {
        if (farm.CanRepair && state.integrity < 100)
            farm.FirstUse("Select post. Use 1 log + 1 stone.", args.interactableObject.transform.position);
    }

    public void RepairFromSupport(SelectEnterEventArgs args)
    {
        Repair(args.interactableObject.transform.position);
    }

    void Repair(Vector3 position)
    {
        if (kind != Kind.Shelter) return;
        if (!farm.CanRepair)
        {
            farm.ShowRecovery("Harvest a crop to unlock repair.", position);
            return;
        }
        if (state.integrity == 100)
        {
            farm.ShowRecovery("Fully repaired. Keep your supplies.", position);
            return;
        }
        if (!farm.UseRepairMaterials())
        {
            string missing = farm.Wood == 0 && farm.Stone == 0 ? "Bring one log and one stone."
                : farm.Wood == 0 ? "Collect one log." : "Mine one stone.";
            farm.ShowRecovery(missing, position);
            return;
        }
        state.integrity += 20;
        FarmActionAudio.Play(FarmActionAudio.Cue.Repair, this, position);
        farm.Refresh();
        if (state.integrity == 100)
        {
            PlayRoofSparkles(position);
            farm.ShowRecovery("Shelter complete. All three sections repaired!", position);
        }
    }

    void PlayRoofSparkles(Vector3 support)
    {
        var emitter = new GameObject("Roof completion sparkles");
        emitter.transform.SetParent(transform, false);
        emitter.transform.position = support + transform.up * .85f;
        emitter.transform.rotation = Quaternion.LookRotation(transform.up, transform.forward);
        var particles = emitter.AddComponent<ParticleSystem>();
        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = .1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.55f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, 1f);
        main.startSize = new ParticleSystem.MinMaxCurve(.07f, .15f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-.45f, .45f);
        main.stopAction = ParticleSystemStopAction.Destroy;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 42f;
        shape.radius = .38f;
        var emission = particles.emission;
        emission.rateOverTime = 0;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
        particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = Resources.Load<Material>("ShelterSparkle");
        particles.Play();
        particles.Emit(24);
    }

    public void Work()
    {
        switch (kind)
        {
            case Kind.Bed:
                if (!state.mature)
                {
                    if (state.planted)
                    {
                        string hint = state.fertilized ? "Fertilized. Pick tomorrow."
                            : !state.watered ? "Still growing. Water today."
                            : state.wateredNights > 0 ? "Watered. Pick tomorrow." : "Watered. Water again tomorrow.";
                        farm.ShowRecovery(hint, modelAnchor.position);
                    }
                    return;
                }
                farm.CollectCrop(state.tomato, modelAnchor.position);
                farm.Unlock(3, "Repair unlocked. Restore all three roof sections.", modelAnchor.position);
                FarmActionAudio.Play(FarmActionAudio.Cue.Harvest, this, modelAnchor.position);
                state = default;
                GameEvents.Raise("task_done:harvest");
                break;
            case Kind.Rock:
                if (state.remaining <= 0) return;
                state.remaining--;
                farm.CollectStone();
                GameEvents.Raise("mined:stone");
                PlayHarvestBurst(model.GetComponentInChildren<MeshRenderer>());
                FarmActionAudio.Play(FarmActionAudio.Cue.Mine, this, modelAnchor.position);
                break;
            case Kind.Shelter:
                Repair(modelAnchor.position);
                return;
        }
        farm.Refresh();
    }

    internal bool IsSoil(Collider other) => soilSurface && soilSurface == other;

    internal bool SuggestBedAction(FarmShelfItem.Use use, Vector3 tip)
    {
        if (!soilSurface) return false;
        var soilPoint = soilSurface.ClosestPoint(tip);
        if ((tip - soilPoint).sqrMagnitude > .5f * .5f) return false;
        switch (use)
        {
            case FarmShelfItem.Use.Hoe when !state.tilled:
                farm.FirstUse("Touch soil with the hoe blade.", soilPoint);
                return true;
            case FarmShelfItem.Use.CarrotSeeds:
            case FarmShelfItem.Use.TomatoSeeds:
                if (!farm.CanPlant || !state.tilled || state.planted) return false;
                farm.FirstUse("Touch the packet to the furrows.", soilPoint);
                return true;
            case FarmShelfItem.Use.WateringCan when farm.CanWater && state.tilled && !state.watered && !state.mature:
                farm.FirstUse("Touch the spout to the soil.", soilPoint);
                return true;
        }
        return false;
    }

    internal bool TryApply(FarmShelfItem.Use use, Vector3 toolPosition)
    {
        if (kind != Kind.Bed) return false;
        bool Reject(string hint)
        {
            farm.ShowRecovery(hint, soilSurface.ClosestPoint(toolPosition));
            return false;
        }
        FarmActionAudio.Cue cue;
        switch (use)
        {
            case FarmShelfItem.Use.Hoe:
                if (state.tilled) return false;
                state.tilled = true;
                if (buriedNotePaper)
                {
                    FarmBuriedNote.Unearth(farm, soilSurface, buriedNotePaper);
                    buriedNotePaper = null;
                }
                farm.Unlock(1, "Planting unlocked. Grab a seed packet.", toolPosition);
                GameEvents.Raise($"tilled:{plotId}");
                cue = FarmActionAudio.Cue.Till;
                break;
            case FarmShelfItem.Use.WateringCan:
                if (!state.tilled) return Reject("Hoe the soil before watering.");
                if (!farm.CanWater) return Reject("Plant a seed to unlock watering.");
                if (state.mature) return Reject("Ripe. Pick by hand.");
                if (state.watered) return Reject("Already wet. Try a dry bed.");
                state.watered = true;
                state.wilted = false;
                GameEvents.Raise($"watered:{plotId}");
                cue = FarmActionAudio.Cue.Water;
                break;
            case FarmShelfItem.Use.CarrotSeeds:
            case FarmShelfItem.Use.TomatoSeeds:
                bool tomato = use == FarmShelfItem.Use.TomatoSeeds;
                if (state.planted) return Reject("Occupied. Plant in empty furrows.");
                if (!farm.CanPlant || !state.tilled) return Reject("Hoe this bed before planting.");
                if (!farm.UseSeed(tomato)) return false;
                state.planted = true;
                state.tomato = tomato;
                farm.Unlock(2, "Watering unlocked. Grab the can.", toolPosition);
                GameEvents.Raise($"sowed:{plotId}:{(tomato ? "tomato" : "carrot")}");
                cue = FarmActionAudio.Cue.Plant;
                break;
            case FarmShelfItem.Use.Fertilizer:
                if (state.mature) return Reject("Ripe. Pick by hand.");
                if (state.fertilized) return Reject("Already fertilized. Try another bed.");
                if (!farm.UseFertilizer()) return false;
                state.fertilized = true;
                GameEvents.Raise($"fertilized:{plotId}");
                cue = FarmActionAudio.Cue.Fertilize;
                break;
            default:
                return false;
        }
        FarmActionAudio.Play(cue, this, soilSurface.ClosestPoint(toolPosition));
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
                showModel = state.integrity > 40;
                if (shelterRoof)
                {
                    // The pivot is at the back eave. Both slopes and their colliders extend together.
                    shelterRoof.gameObject.SetActive(showModel);
                    if (showModel)
                        shelterRoof.localScale = new Vector3(1f, 1f, Mathf.InverseLerp(40, 100, state.integrity));
                }
                return;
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
                harvestTarget.hoverEntered.AddListener(args =>
                {
                    if (state.mature && args.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor hand && !hand.hasSelection)
                        farm.FirstUse("Pick the ripe crop by hand.", modelAnchor.position);
                });
                harvestTarget.selectEntered.AddListener(_ => Work());
            }
            if (kind == Kind.Rock)
            {
                var outcrop = model.GetComponent<XRSimpleInteractable>();
                outcrop.hoverEntered.AddListener(_ => farm.FirstUse("Select the rock to mine stone.", modelAnchor.position));
                outcrop.selectEntered.AddListener(_ => Work());
            }
        }
        if (model && kind == Kind.Rock)
            model.transform.localScale = Vector3.one * (.55f + .15f * state.remaining);
        if (model && kind == Kind.Bed)
        {
            foliage.ShowWilt(state.wilted);
            // Selecting a young plant explains its next care step. Work grants produce only at maturity.
            harvestTarget.enabled = true;
            foreach (var target in harvestTarget.colliders) target.enabled = true;
            float height = state.mature ? 1f : state.wateredNights > 0 ? .62f : .32f;
            model.transform.localScale = new Vector3(1f, height, 1f);
        }
    }
}
