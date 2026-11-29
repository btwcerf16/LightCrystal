using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(ItemUidGenerator))]
public sealed class ItemFactory : MonoBehaviour
{
    [SerializeField] private ItemDatabase _itemDatabase;

    [SerializeField] private EnchantDatabase _enchantDatabase;
    public EnchantDatabase EnchantDatabase => _enchantDatabase;

    private NetworkManager _networkManager;
    private ItemUidGenerator _uidGenerator;
    private readonly Dictionary<ulong, Item> _itemsByUid = new();

    public Item GetPrefab(int itemId) => _itemDatabase.GetPrefab(itemId);

    public bool ApplyItemState(Item item, EItemRarity rarity, EnchantState state)
    {
        if (!item.TryGetComponent(out WeaponEnchants enchants))
            return state.Equals(default(EnchantState)) && item.SetRarity(rarity);
        List<EnchantData> definitions = new();
        bool empty = false;
        for (int i = 0; i < 3; i++)
        {
            int id = state.GetId(i);
            if (id == 0)
            {
                empty = true;
                continue;
            }
            EnchantData data = _enchantDatabase != null ? _enchantDatabase.GetEnchant(id) : null;
            if (empty || data == null)
            {
                Debug.LogError($"Unknown or misplaced enchant ID {id}.", this);
                return false;
            }
            definitions.Add(data);
        }
        return enchants.SetEnchants(definitions, rarity);
    }

    private void Awake()
    {
        _networkManager = GetComponent<NetworkManager>();
        _uidGenerator = GetComponent<ItemUidGenerator>();
    }

    public Item CreateItem(int itemId, Transform parent)
    {
        if (!_networkManager.IsServer)
            return null;

        if (_itemDatabase == null)
        {
            Debug.LogError("Item database is not assigned.", this);
            return null;
        }

        Item prefab = _itemDatabase.GetPrefab(itemId);
        if (prefab == null)
        {
            Debug.LogError($"Item with ID {itemId} was not found in the database.", this);
            return null;
        }

        Item item = Instantiate(prefab, parent, false);
        RegisterItem(item, _uidGenerator.GenerateUid());
        return item;
    }

    public void AssignUid(Item item)
    {
        if (_networkManager.IsServer && item != null && item.Uid == 0)
            RegisterItem(item, _uidGenerator.GenerateUid());
    }

    public Item GetOrCreateItem(int itemId, ulong uid, Transform parent)
    {
        if (uid == 0)
            return null;

        if (!_itemsByUid.TryGetValue(uid, out Item item) || item == null)
        {
            foreach (Item candidate in parent.GetComponentsInChildren<Item>(true))
            {
                if (candidate.Uid == 0 && candidate.ItemId == itemId)
                {
                    item = candidate;
                    break;
                }
            }
        }

        if (item == null)
        {
            Item prefab = _itemDatabase.GetPrefab(itemId);
            if (prefab == null)
                return null;
            item = Instantiate(prefab, parent, false);
            item.gameObject.SetActive(false);
        }
        else if (item.transform.parent != parent)
        {
            if (item.IsEquipped)
                item.Drop();
            item.gameObject.SetActive(false);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = Vector3.zero;
        }

        if (item.Uid == 0)
            RegisterItem(item, uid);
        return item;
    }

    private void RegisterItem(Item item, ulong uid)
    {
        item.SetUid(uid);
        _itemsByUid[uid] = item;
        item.Destroyed += OnItemDestroyed;
    }

    private void OnItemDestroyed(Item item)
    {
        if (_itemsByUid.TryGetValue(item.Uid, out Item registered) && ReferenceEquals(item, registered))
            _itemsByUid.Remove(item.Uid);
    }
}
