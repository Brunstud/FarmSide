using UnityEngine;
using TMPro;

public sealed class FarmSupplyShelf : MonoBehaviour
{
    [SerializeField] GameObject[] carrotSeeds, tomatoSeeds, fertilizer, wood, stone;

    [SerializeField] TMP_Text dateWindow;

    public void ShowStock(FarmCare farm)
    {
        dateWindow.text = $"DAY {farm.Day}   <size=75%>Farm skills {farm.Mastery}/3</size>";
        Restock(carrotSeeds, farm.CarrotSeeds);
        Restock(tomatoSeeds, farm.TomatoSeeds);
        Restock(fertilizer, farm.Fertilizer);
        Fill(wood, farm.Wood);
        Fill(stone, farm.Stone);
    }

    // Any pickup can be taken first. Keep every other active item in place.
    static void Restock(GameObject[] items, int quantity)
    {
        int available = 0;
        foreach (var item in items)
            if (item.activeSelf) available++;
        foreach (var item in items)
        {
            if (available == quantity) break;
            if (available < quantity && !item.activeSelf)
            {
                item.SetActive(true);
                available++;
            }
            else if (available > quantity && item.activeSelf)
            {
                item.GetComponent<FarmShelfItem>().PutAway();
                available--;
            }
        }
    }

    static void Fill(GameObject[] stock, int quantity)
    {
        for (int i = 0; i < stock.Length; i++)
            stock[i].SetActive(i < quantity);
    }
}

