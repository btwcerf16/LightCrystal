using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkEffectHandler))]
public sealed class BodyguardShieldVisuals : NetworkBehaviour
{
    [SerializeField] private BodyguardLivingShieldConfig _livingShield;
    [SerializeField] private BodyguardRaiseShieldsData _raiseShields;
    [SerializeField] private Material _rangeMaterial;

    private NetworkEffectHandler _effects;
    private Sprite _blankSprite;
    private SpriteRenderer _livingShieldRing;
    private SpriteRenderer _raiseShieldsRing;

    public override void OnNetworkSpawn()
    {
        if (!IsClient)
            return;

        _effects = GetComponent<NetworkEffectHandler>();
        _effects.EffectsChanged += RefreshRings;
        RefreshRings();
    }

    public override void OnNetworkDespawn()
    {
        if (_effects != null)
            _effects.EffectsChanged -= RefreshRings;

        SetRing(ref _livingShieldRing, "Living Shield Radius", 0f);
        SetRing(ref _raiseShieldsRing, "Raise Shields Radius", 0f);
    }

    public override void OnDestroy()
    {
        if (_blankSprite != null)
            Destroy(_blankSprite);
        base.OnDestroy();
    }

    private void RefreshRings()
    {
        float livingShieldRadius = 0f;
        float raiseShieldsRadius = 0f;
        for (int i = 0; i < _effects.Count; i++)
        {
            EffectData effect = _effects.GetData(_effects.GetEffect(i).EffectIndex);
            if (effect == _livingShield.ActiveEffect)
                livingShieldRadius = _livingShield.Radius;
            if (effect == _raiseShields)
                raiseShieldsRadius = _raiseShields.Radius;
        }

        SetRing(ref _livingShieldRing, "Living Shield Radius", livingShieldRadius);
        SetRing(ref _raiseShieldsRing, "Raise Shields Radius", raiseShieldsRadius);
    }

    private void SetRing(ref SpriteRenderer ring, string objectName, float radius)
    {
        if (radius <= 0f)
        {
            if (ring != null)
                ring.enabled = false;
            return;
        }

        if (ring == null)
        {
            if (_blankSprite == null)
            {
                Texture2D texture = Texture2D.whiteTexture;
                _blankSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), texture.width, 0, SpriteMeshType.FullRect);
            }

            var ringObject = new GameObject(objectName);
            ringObject.transform.SetParent(transform, false);
            ring = ringObject.AddComponent<SpriteRenderer>();
            ring.sprite = _blankSprite;
            ring.sharedMaterial = _rangeMaterial;
            ring.sortingOrder = -1;
        }

        ring.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        ring.enabled = true;
    }
}
