using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Shop : MonoBehaviour
{
    [SerializeField] private ItemDatabase _itemDatabase;
    [SerializeField] private Transform[] _itemsPosition = new Transform[6];
    [SerializeField] private int[] _lowRarityWeights = { 65, 25, 7, 2, 1 };
    [SerializeField] private int[] _averageRarityWeights = { 40, 35, 17, 6, 2 };
    [SerializeField] private int[] _highRarityWeights = { 15, 30, 30, 18, 7 };
    [SerializeField] private int[] _secretRarityWeights = { 0, 0, 0, 70, 30 };

    public Item[] Items { get; private set; } = new Item[0];
    public List<WorldItem> _worldItems = new();
    [SerializeField] private GameObject _worldItemPrefab; 

    public EShopCategory Category { get; private set; }

    public void Initialize(float capacityOfShop, int? completedWaves = null)
    {
        if (capacityOfShop <= 40)
            Initialize(EShopCategory.Low, completedWaves);
        else if (capacityOfShop <= 80)
            Initialize(EShopCategory.Average, completedWaves);
        else
            Initialize(EShopCategory.High, completedWaves);
    }

    public void Initialize(EShopCategory category, int? completedWaves = null)
    {
        Category = category;
        CreateShop(completedWaves);
    }

    public void Initialize(Item[] stock)
    {
        int count = Mathf.Min(stock.Length, _itemsPosition.Length);
        Items = new Item[count];
        for (int i = 0; i < count; i++)
        {
            Items[i] = stock[i];
            CreateWorldItem(i);
        }
    }

    public void CreateShop(int? completedWaves = null)
    {
        Items = new Item[0];
        if (_itemDatabase == null)
        {
            Debug.LogError("Shop item database is not assigned.", this);
            return;
        }

        int[] rarityWeights = Category switch
        {
            EShopCategory.Low => _lowRarityWeights,
            EShopCategory.Average => _averageRarityWeights,
            EShopCategory.High => _highRarityWeights,
            EShopCategory.Secret => _secretRarityWeights,
            _ => null
        };
        if (rarityWeights != null)
            CreateCategory(rarityWeights, completedWaves);
    }

    public Transform GetItemPosition(int index)
    {
        if (index < 0 || index >= _itemsPosition.Length)
            return null;
        return _itemsPosition[index];
    }

    private void CreateCategory(int[] rarityWeights, int? completedWaves)
    {
        var (topRarity, chanceCap) = completedWaves switch
        {
            null => (rarityWeights.Length, 0f),
            < 5 => ((int)EItemRarity.Epic, 0.10f),
            < 10 => ((int)EItemRarity.Mythical, 0.10f),
            _ => ((int)EItemRarity.Legendary, 0.06f)
        };
        int lowerRarityCount = Mathf.Min(topRarity, rarityWeights.Length);
        var itemsByRarity = new List<Item>[Mathf.Min(topRarity + 1, rarityWeights.Length)];
        float topRarityChance = 0f;
        int totalWeight = 0;
        for (int i = 0; i < itemsByRarity.Length; i++)
        {
            var rarity = (EItemRarity)i;
            itemsByRarity[i] = _itemDatabase.GetItemsByRarity(rarity, rarity);
            if (itemsByRarity[i].Count == 0)
                continue;
            if (i < lowerRarityCount)
                totalWeight += Mathf.Max(0, rarityWeights[i]);
            else if (_highRarityWeights[i] > 0)
                topRarityChance = chanceCap * Mathf.Clamp01((float)rarityWeights[i] / _highRarityWeights[i]);
        }

        if (totalWeight == 0)
        {
            Debug.LogWarning($"No available items with a positive weight for {Category} shop.", this);
            return;
        }

        Items = new Item[Mathf.Min(3, _itemsPosition.Length)];
        for (int i = 0; i < Items.Length; i++)
        {
            if (topRarityChance > 0f && Random.value < topRarityChance)
            {
                List<Item> topItems = itemsByRarity[topRarity];
                Items[i] = topItems[Random.Range(0, topItems.Count)];
                CreateWorldItem(i);
                continue;
            }

            int roll = Random.Range(0, totalWeight);
            for (int rarity = 0; rarity < lowerRarityCount; rarity++)
            {
                var items = itemsByRarity[rarity];
                if (items.Count == 0)
                    continue;

                int weight = Mathf.Max(0, rarityWeights[rarity]);
                if (roll < weight)
                {
                    Items[i] = items[Random.Range(0, items.Count)];
                    break;
                }
                roll -= weight;
            }
            CreateWorldItem(i);
        }
    }

    private void CreateWorldItem(int index)
    {
        WorldItem worldItem = Instantiate(_worldItemPrefab, _itemsPosition[index].position, Quaternion.identity).GetComponent<WorldItem>();
        worldItem.SetItem(Items[index].gameObject, true);
        _worldItems.Add(worldItem);
    }
    public List<WorldItem> GetItems()
    {
        return _worldItems;
    }


}
