using System;
using Unity.Netcode;
using UnityEngine;

public abstract class Item : MonoBehaviour, ITooltipSource
{
    [SerializeField] private Sprite _icon;
    [SerializeField] private Sprite _worldIcon;
    [SerializeField, Min(0)] private int _itemId = 0;
    [SerializeField] private EItemRarity _rarity = EItemRarity.Common;
    [SerializeField, Min(0)] private int _price;
    [SerializeField, Min(0f)] private float _cooldown;
    [SerializeField, TextArea] private string _description;
    [SerializeField, TextArea] private string _statsDescription;

    private NetworkObject _ownerNetworkObject;
    protected NetworkObject OwnerNetworkObject => _ownerNetworkObject;
    protected ActorStats _ownerStats;
    protected bool _bonusApplied;
    private EffectHandler _ownerEffects;
    protected bool IsServer => _ownerNetworkObject != null && _ownerNetworkObject.IsSpawned && _ownerNetworkObject.NetworkManager.IsServer;
    public bool DestroyOnDrop { get; protected set; }
    protected bool IsOwnerStunned => _ownerEffects != null && _ownerEffects.IsStunned;
    protected bool IsOwnerSilenced => _ownerEffects != null && _ownerEffects.IsSilenced;
    public GameObject WorldItem {  get; private set; }
    public bool IsEquipped { get; private set; }
    public virtual string DisplayName => name;
    public virtual Sprite Icon => _icon;
    public Sprite WorldIcon => _worldIcon != null ? _worldIcon : Icon;
    public int ItemId => _itemId;
    public EItemRarity Rarity => _rarity;
    public int Price => _price;
    public ulong Uid { get; private set; }
    internal event Action<Item> Destroyed;
    public virtual float BaseCooldown => _cooldown;
    protected float GetReducedCooldown(float duration)
    {
        float reduction = _ownerStats != null ? _ownerStats.CooldownReduction.Value : 0f;
        return duration * (1f - Mathf.Clamp(reduction, 0f, 0.9f));
    }
    public virtual float GetRange(ActorStats owner) => 0f;
    public string Description => TooltipText.Format(this, _description);
    public string StatsDescription => TooltipText.Format(this, _statsDescription);
    public string TooltipTitle => DisplayName;
    public virtual string TooltipDescription => string.IsNullOrEmpty(StatsDescription) ? Description : Description + "\n\n" + StatsDescription;
    public float TooltipDelay => 0f;
    public float CooldownDuration { get; private set; }
    public double CooldownEndsAt { get; private set; }
    public float CooldownRemaining
    {
        get
        {
            if (_ownerNetworkObject == null || !_ownerNetworkObject.IsSpawned)
                return 0f;
            return Mathf.Max(0f, (float)(CooldownEndsAt - _ownerNetworkObject.NetworkManager.ServerTime.Time));
        }
    }

    public virtual bool SetRarity(EItemRarity rarity)
    {
        if (rarity < EItemRarity.Common || rarity > EItemRarity.Legendary)
            return false;
        _rarity = rarity;
        return true;
    }

    public bool TryUse()
    {
        if ((_ownerEffects != null && _ownerEffects.IsDowned) || IsOwnerStunned || !IsEquipped || _ownerNetworkObject == null || !_ownerNetworkObject.IsSpawned ||
            !_ownerNetworkObject.NetworkManager.IsServer || CooldownRemaining > 0f || !CanUse())
            return false;

        CooldownDuration = GetReducedCooldown(BaseCooldown);
        CooldownEndsAt = _ownerNetworkObject.NetworkManager.ServerTime.Time + CooldownDuration;
        Use();
        return true;
    }

    public void SetCooldown(float duration, double endsAt)
    {
        CooldownDuration = duration;
        CooldownEndsAt = endsAt;
    }
    protected virtual bool CanUse() => true;
    public abstract void Use();
    public virtual void Equip()
    {
        BindOwner(transform);
    }

    protected void BindOwner(Transform owner)
    {
        _ownerStats = owner.GetComponentInParent<ActorStats>();
        _ownerNetworkObject = owner.GetComponentInParent<NetworkObject>();
        _ownerEffects = owner.GetComponentInParent<EffectHandler>();
        IsEquipped = true;
        gameObject.SetActive(true);
    }

    public virtual void Drop()
    {
        IsEquipped = false;
    }
    public void SetWorldItem(GameObject worldItem)
    {
        WorldItem = worldItem;
    }
    protected void SetItemId(int id)
    {
        _itemId = id;
    }
    protected virtual void OnDestroy() => Destroyed?.Invoke(this);

    internal void SetUid(ulong uid)
    {
        Uid = uid;
    }
}
