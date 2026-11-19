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
    Stock morning;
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

    void Awake()
    {
        sites = GetComponentsInChildren<FarmCareSite>(true);
        foreach (var site in sites) site.Initialize(this);
        SaveMorning();
        Refresh();
    }

    void SaveMorning()
    {
        morning = stock;
        foreach (var site in sites) site.SaveMorning();
    }

    public void NextDay() => BeginDay(Day + 1);

    public void BeginDay(int day)
    {
        if (day <= Day) return;
        // Each wet bed can credit only the day that just ended, even across a story time skip.
        foreach (var site in sites) site.FinishDay();
        Day = day;
        SaveMorning();
        Refresh();
    }

    public void RetryDay()
    {
        stock = morning;
        harvestShelf.Restore(Crops);
        foreach (var site in sites) site.RestoreMorning();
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
