using System;
using Unity.Netcode;
using UnityEngine;

public class NetworkPlayerInventory: NetworkBehaviour
{
    private NetworkList<NetworkInventorySlot> _slots ;
    private Inventory _inventory;
    private ItemFactory _itemFactory;


    private EffectHandler _effects;

    private void Awake()
    {
        _effects = GetComponent<EffectHandler>();
        _slots = new NetworkList<NetworkInventorySlot>(readPerm:NetworkVariableReadPermission.Everyone,
            writePerm:NetworkVariableWritePermission.Server);
        _inventory = GetComponent<Inventory>();
    }
    public override void OnNetworkSpawn()
    {
        _itemFactory = NetworkManager.GetComponent<ItemFactory>();
        _slots.OnListChanged += OnSlotsChanged;

        if (IsOwner || IsServer)
        {
            _inventory.SlotChangeRequested += OnSlotChangeRequested;
            _inventory.ItemUseRequested += OnItemUseRequested;
        }

        if (_inventory == null) return;

        if (!IsServer)
        {
            OnSlotsChanged(new NetworkListEvent<NetworkInventorySlot>());
            return;
        }

        _slots.Clear();
        for (int i = 0; i < _inventory.Size; i++)
        {
            _itemFactory.AssignUid(_inventory.GetItem(i));
            _slots.Add(new NetworkInventorySlot { SlotIndex = i, IsConquered = false});
        }
        
        _inventory.ContentsChanged += PublishContents;
        PublishContents();

    }
    public override void OnNetworkDespawn()
    {
        _slots.OnListChanged -= OnSlotsChanged;
        _inventory.SlotChangeRequested -= OnSlotChangeRequested;
        _inventory.ItemUseRequested -= OnItemUseRequested;

        if (!IsServer || _inventory == null) return;
        
        _inventory.ContentsChanged -= PublishContents;
    }

    public void SetSize(int size)
    {
        if (!IsSpawned || !IsServer || NetworkManager.ShutdownInProgress || size < 1 || size == _inventory.Size)
            return;

        if (size < _inventory.Size)
        {
            ActorHand hand = GetComponentInChildren<ActorHand>();
            for (int i = _inventory.Size - 1; i >= size; i--)
            {
                Item item = _inventory.GetItem(i);
                if (item == null)
                    continue;

                if (hand == null || !hand.DropItem(item, transform.position))
                {
                    Debug.LogError($"Could not drop item from inventory slot {i} before resizing.", this);
                    return;
                }

                _inventory.DropItem(i);
                item.gameObject.SetActive(false);
            }
        }

        _inventory.SetSize(size);
    }

    private void OnSlotsChanged(NetworkListEvent<NetworkInventorySlot> change)
    {
        if (IsServer || _inventory == null || _slots.Count == 0)
            return;

        if (change.Type == NetworkListEvent<NetworkInventorySlot>.EventType.Value
            && change.Value.Uid != 0 && change.Value.Uid == change.PreviousValue.Uid)
        {
            ApplySlot(change.Value);
            return;
        }

        for (int i = _slots.Count; i < _inventory.Size; i++)
            _inventory.SetItem(i, 0);

        _inventory.SetSize(_slots.Count);
        for (int i = 0; i < _slots.Count; i++)
            ApplySlot(_slots[i]);
    }

    private void ApplySlot(NetworkInventorySlot slot)
    {
        if (!slot.IsConquered)
        {
            _inventory.SetItem(slot.SlotIndex, 0);
            return;
        }

        if (slot.Uid == 0)
        {
            Debug.LogError("Received an inventory item without a UID.", this);
            return;
        }

        Item item = _itemFactory.GetOrCreateItem(slot.ItemId, slot.Uid, transform);
        if (item != null)
        {
            if (!_itemFactory.ApplyItemState(item, slot.Rarity, slot.Enchants))
                return;
            item.SetCooldown(slot.CooldownDuration, slot.CooldownEndsAt);
            _inventory.SetItem(slot.SlotIndex, slot.Uid);
        }
    }

    private void PublishContents()
    {
        while (_slots.Count > _inventory.Size)
            _slots.RemoveAt(_slots.Count - 1);
        while (_slots.Count < _inventory.Size)
            _slots.Add(new NetworkInventorySlot { SlotIndex = _slots.Count });
        for (int i = 0; i < _inventory.Size; i++)
        {
            NetworkInventorySlot slot = NetworkInventorySlot.FromItem(i, _inventory.GetItem(i));
            if (!_slots[i].Equals(slot))
                _slots[i] = slot;
        }
    }

    private void OnSlotChangeRequested(int previousIndex, int newIndex)
    {
        if (_effects != null && _effects.IsStunned)
            return;
        if (IsServer)
            _inventory.ChangeItemSlot(previousIndex, newIndex);
        else
            ChangeInventorySlotsRpc(previousIndex, newIndex);
    }

    private void OnItemUseRequested(int index)
    {
        if (_effects != null && _effects.IsStunned)
            return;
        if (IsServer)
            _inventory.UseItem(index);
        else
            UseItemRpc(index);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void UseItemRpc(int index)
    {
        if (_effects != null && _effects.IsStunned)
            return;
        _inventory.UseItem(index);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void ChangeInventorySlotsRpc(int previousIndex, int newIndex)
    {
        if (_effects != null && _effects.IsStunned)
            return;
        _inventory.ChangeItemSlot(previousIndex, newIndex);
    }
}
