using System;
using Unity.Netcode;

public struct NetworkInventorySlot : INetworkSerializable, IEquatable<NetworkInventorySlot>
{
    public bool IsConquered;
    public bool IsUnavailable;
    public int SlotIndex;
    public int ItemId;
    public ulong Uid;
    public EItemRarity Rarity;
    public EnchantState Enchants;
    public float CooldownDuration;
    public double CooldownEndsAt;

    public static NetworkInventorySlot FromItem(int index, Item item)
    {
        if (item == null)
            return new NetworkInventorySlot { SlotIndex = index, Rarity = EItemRarity.Common };

        return new NetworkInventorySlot
        {
            SlotIndex = index,
            IsConquered = true,
            ItemId = item.ItemId,
            Uid = item.Uid,
            Rarity = item.Rarity,
            Enchants = item.TryGetComponent(out WeaponEnchants enchants) ? enchants.GetEnchantState() : default,
            CooldownDuration = item.CooldownDuration,
            CooldownEndsAt = item.CooldownEndsAt
        };
    }

    public bool Equals(NetworkInventorySlot other)
    {
        return other.IsConquered == this.IsConquered && other.SlotIndex == this.SlotIndex && other.ItemId == this.ItemId && other.Uid == this.Uid
            && other.IsUnavailable == IsUnavailable && other.Rarity == Rarity && other.Enchants.Equals(Enchants)
            && other.CooldownDuration == this.CooldownDuration && other.CooldownEndsAt == this.CooldownEndsAt;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {   
        serializer.SerializeValue(ref IsConquered);
        serializer.SerializeValue(ref IsUnavailable);
        serializer.SerializeValue(ref SlotIndex);
        serializer.SerializeValue(ref ItemId);
        serializer.SerializeValue(ref Uid);
        serializer.SerializeValue(ref Rarity);
        serializer.SerializeValue(ref Enchants);
        serializer.SerializeValue(ref CooldownDuration);
        serializer.SerializeValue(ref CooldownEndsAt);
    }
}

