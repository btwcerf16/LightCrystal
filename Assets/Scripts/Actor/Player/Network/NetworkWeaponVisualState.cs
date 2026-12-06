using System;
using Unity.Netcode;
using UnityEngine;

internal struct NetworkWeaponVisualState : INetworkSerializable, IEquatable<NetworkWeaponVisualState>
{
    public ulong WeaponUid;
    public Vector3 Visual;

    public bool Equals(NetworkWeaponVisualState other) =>
        WeaponUid == other.WeaponUid && Visual.Equals(other.Visual);

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref WeaponUid);
        serializer.SerializeValue(ref Visual);
    }
}
