using Unity.Netcode;

public sealed class BellkeeperSlamWave : NetworkBehaviour
{
    public void FinishWave()
    {
        if (IsSpawned && IsServer)
            NetworkObject.Despawn();
    }
}
