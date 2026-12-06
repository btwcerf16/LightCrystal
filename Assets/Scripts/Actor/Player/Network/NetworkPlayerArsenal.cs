using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(ActorArsenal))]
public sealed class NetworkPlayerArsenal : NetworkBehaviour
{
    private NetworkList<NetworkInventorySlot> _slots;
    private readonly NetworkVariable<int> _activeWeaponIndex = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private readonly NetworkVariable<float> _weaponCharge = new(-1f);
    private readonly NetworkVariable<NetworkWeaponVisualState> _weaponVisual = new();

    public float WeaponCharge => IsServer ? _arsenal.ActiveWeapon?.ChargeProgress ?? -1f : _weaponCharge.Value;

    private ActorArsenal _arsenal;
    private ActorHand _hand;
    private ItemFactory _itemFactory;

    private EffectHandler _effects;

    private void Awake()
    {
        _effects = GetComponent<EffectHandler>();
        _arsenal = GetComponent<ActorArsenal>();
        _hand = GetComponentInChildren<ActorHand>();
        _slots = new NetworkList<NetworkInventorySlot>(readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);
    }

    private void LateUpdate()
    {
        if (!IsSpawned)
            return;

        Weapon weapon = _arsenal.ActiveWeapon;
        if (IsServer)
        {
            _weaponCharge.Value = WeaponCharge;
            Vector3 visual = weapon != null ? weapon.GetNetworkVisual() : default;
            _weaponVisual.Value = visual == default ? default : new NetworkWeaponVisualState
            {
                WeaponUid = weapon.Uid,
                Visual = visual
            };
        }
        else if (weapon != null)
        {
            NetworkWeaponVisualState state = _weaponVisual.Value;
            weapon.ApplyNetworkVisual(state.WeaponUid == weapon.Uid ? state.Visual : default);
        }
    }

    public override void OnNetworkSpawn()
    {
        _itemFactory = NetworkManager.GetComponent<ItemFactory>();
        _slots.OnListChanged += OnSlotsChanged;
        _activeWeaponIndex.OnValueChanged += OnActiveWeaponChanged;

        if (IsServer || IsOwner)
        {
            _arsenal.SlotChangeRequested += OnSlotChangeRequested;
            _arsenal.WeaponSelectionRequested += OnWeaponSelectionRequested;
        }

        if (IsServer)
        {
            _slots.Clear();
            for (int i = 0; i < _arsenal.WeaponSize; i++)
            {
                _itemFactory.AssignUid(_arsenal.GetWeapon(i));
                _slots.Add(new NetworkInventorySlot { SlotIndex = i });
            }

            _arsenal.ContentsChanged += PublishContents;
            _arsenal.ActiveWeaponChanged += PublishActiveWeapon;
            PublishContents();
            PublishActiveWeapon(_arsenal.ActiveWeaponIndex, _arsenal.ActiveWeapon);
        }
        else
        {
            OnSlotsChanged(new NetworkListEvent<NetworkInventorySlot>());
            _arsenal.TrySelectWeapon(_activeWeaponIndex.Value);
        }
    }

    public override void OnNetworkDespawn()
    {
        _slots.OnListChanged -= OnSlotsChanged;
        _activeWeaponIndex.OnValueChanged -= OnActiveWeaponChanged;
        _arsenal.SlotChangeRequested -= OnSlotChangeRequested;
        _arsenal.WeaponSelectionRequested -= OnWeaponSelectionRequested;
        _arsenal.ContentsChanged -= PublishContents;
        _arsenal.ActiveWeaponChanged -= PublishActiveWeapon;
    }

    private void PublishContents()
    {
        for (int i = 0; i < _arsenal.WeaponSize; i++)
        {
            Weapon weapon = _arsenal.GetWeapon(i);
            NetworkInventorySlot slot = NetworkInventorySlot.FromItem(i, weapon);
            slot.IsUnavailable = weapon != null && !weapon.IsAvailable;
            if (!_slots[i].Equals(slot))
                _slots[i] = slot;
        }
    }

    private void OnSlotsChanged(NetworkListEvent<NetworkInventorySlot> change)
    {
        if (IsServer)
            return;

        if (change.Type == NetworkListEvent<NetworkInventorySlot>.EventType.Value
            && change.Value.Uid != 0 && change.Value.Uid == change.PreviousValue.Uid)
        {
            ApplySlot(change.Value);
            return;
        }

        for (int i = 0; i < _slots.Count; i++)
            ApplySlot(_slots[i]);
    }

    private void ApplySlot(NetworkInventorySlot slot)
    {
        if (!slot.IsConquered)
        {
            _arsenal.SetWeapon(slot.SlotIndex, 0UL);
            return;
        }

        if (slot.Uid == 0)
        {
            Debug.LogError("Received an arsenal weapon without a UID.", this);
            return;
        }

        Item item = _itemFactory.GetOrCreateItem(slot.ItemId, slot.Uid, _hand.HandTransform);
        if (item is Weapon receivedWeapon)
        {
            if (!_itemFactory.ApplyItemState(item, slot.Rarity, slot.Enchants))
                return;
            receivedWeapon.SetAvailable(!slot.IsUnavailable);
            item.SetCooldown(slot.CooldownDuration, slot.CooldownEndsAt);
            _arsenal.SetWeapon(slot.SlotIndex, slot.Uid);
        }
    }

    private void PublishActiveWeapon(int index, Weapon weapon)
    {
        _activeWeaponIndex.Value = index;
    }

    private void OnActiveWeaponChanged(int previousIndex, int newIndex)
    {
        if (!IsServer)
            _arsenal.TrySelectWeapon(newIndex);
    }

    private void OnSlotChangeRequested(int previousIndex, int newIndex)
    {
        if (_effects != null && _effects.IsStunned)
            return;
        if (IsServer)
            _arsenal.ChangeWeaponSlot(previousIndex, newIndex);
        else
            ChangeWeaponSlotsRpc(previousIndex, newIndex);
    }

    private void OnWeaponSelectionRequested(int index)
    {
        if (_effects != null && _effects.IsStunned)
            return;
        if (IsServer)
            _arsenal.TrySelectWeapon(index);
        else
            SelectWeaponRpc(index);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ChangeWeaponSlotsRpc(int previousIndex, int newIndex)
    {
        if (_effects != null && _effects.IsStunned)
            return;
        _arsenal.ChangeWeaponSlot(previousIndex, newIndex);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SelectWeaponRpc(int index)
    {
        if (_effects != null && _effects.IsStunned)
            return;
        _arsenal.TrySelectWeapon(index);
    }
}
