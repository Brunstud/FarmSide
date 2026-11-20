using UnityEngine;

public sealed class FarmCare : MonoBehaviour
{
    [SerializeField] FarmSupplyShelf shelf;
    [SerializeField] FarmHarvestShelf harvestShelf;
    public int Day { get; private set; } = 1;
    struct Stock
    {
        public int carrotSeeds, tomatoSeeds, carrots, tomatoes, wood, stone, fertilizer;
    }

    Stock stock = new Stock { carrotSeeds = 3, tomatoSeeds = 3, fertilizer = 6 };
    public int CarrotSeeds => stock.carrotSeeds;
    public int TomatoSeeds => stock.tomatoSeeds;
    public int Carrots => stock.carrots;
    public int Tomatoes => stock.tomatoes;
    public int Seeds => CarrotSeeds + TomatoSeeds;
    public int Crops => Carrots + Tomatoes;
    public int Wood => stock.wood;
    public int Stone => stock.stone;
    public int Fertilizer => stock.fertilizer;
    FarmCareSite[] sites;

    public int Mastery { get; private set; }
    internal bool CanPlant => Mastery >= 1;
    internal bool CanWater => Mastery >= 2;
    internal bool CanRepair => Mastery >= 3;

    readonly System.Collections.Generic.HashSet<string> shownHints = new();
    Yunfan.HintPanel recoveryHint;
    float hideHintAt;

    internal void FirstUse(string message, Vector3 position)
    {
        if (recoveryHint && recoveryHint.Visible && Time.unscaledTime < hideHintAt) return;
        if (shownHints.Add(message)) ShowRecovery(message, position);
    }

    internal void Unlock(int stage, string message, Vector3 position)
    {
        if (Mastery + 1 != stage) return;
        Mastery = stage;
        ShowRecovery(message, position);
    }

    internal void ApproachBed(FarmShelfItem.Use use, Vector3 tip)
    {
        foreach (var site in sites)
            if (site.SuggestBedAction(use, tip)) return;
    }

    internal void ShowRecovery(string message, Vector3 position)
    {
        if (!recoveryHint)
        {
            // HintPanel animates its own scale. Size the whole outdoor bubble through its parent.
            var mount = new GameObject("Outdoor hint mount").transform;
            mount.SetParent(transform, false);
            mount.localScale = Vector3.one * 2f;
            recoveryHint = Yunfan.HintPanel.Create("Farm recovery hint");
            recoveryHint.transform.SetParent(mount, false);
        }
        position += Vector3.up * .24f;
        if (Camera.main) position = Vector3.MoveTowards(position, Camera.main.transform.position, .12f);
        recoveryHint.transform.position = position;
        recoveryHint.Show(message);
        hideHintAt = Time.unscaledTime + 3.5f;
    }

    void Update()
    {
        if (recoveryHint && recoveryHint.Visible && Time.unscaledTime >= hideHintAt)
            recoveryHint.Hide();
    }

    void Awake()
    {
        sites = GetComponentsInChildren<FarmCareSite>(true);
        foreach (var site in sites) site.Initialize(this);
        Refresh();
    }

    public void NextDay() => BeginDay(Day + 1);

    public void BeginDay(int day)
    {
        if (day <= Day) return;
        // Each wet bed can credit only the day that just ended, even across a story time skip.
        foreach (var site in sites) site.FinishDay();
        Day = day;
        Refresh();
    }

    internal bool UseSeed(bool tomato)
    {
        if (tomato && TomatoSeeds > 0) stock.tomatoSeeds--;
        else if (!tomato && CarrotSeeds > 0) stock.carrotSeeds--;
        else return false;
        return true;
    }
    internal bool UseFertilizer() { if (Fertilizer == 0) return false; stock.fertilizer--; return true; }
    internal bool UseRepairMaterials()
    {
        if (Wood < 1 || Stone < 1) return false;
        stock.wood--;
        stock.stone--;
        return true;
    }

    internal void CollectWood() => stock.wood++;
    internal void CollectStone() => stock.stone++;
    internal void CollectCrop(bool tomato, int yield)
    {
        harvestShelf.Harvest(tomato, yield);
        if (tomato)
        {
            stock.tomatoes += yield;
            stock.tomatoSeeds++;
        }
        else
        {
            stock.carrots += yield;
            stock.carrotSeeds++;
        }
    }

    internal FarmCareSite BedFor(Collider collider)
    {
        foreach (var site in sites)
            if (site.IsSoil(collider)) return site;
        return null;
    }

    internal void Refresh()
    {
        shelf.ShowStock(this);
        foreach (var site in sites) site.Refresh();
    }
}
