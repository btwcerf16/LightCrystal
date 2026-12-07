using UnityEngine;

public sealed class PlayerBodyAnimation : MonoBehaviour
{
    private const float ReferenceWalkSpeed = 5f;

    [SerializeField] private Transform _modelRoot;
    private Animator _animator;
    private ActorVisuals _visuals;
    private ActorStats _stats;
    [SerializeField] private SpellRangePreview _reviveZone;
    [SerializeField] private DownedEffectData _downedEffect;
    private Vector3 _previousPosition;
    private EffectHandler _effects;
    private NetworkActorVitals _vitals;
    private float _movingUntil;

    private void Awake()
    {
        _visuals = GetComponent<ActorVisuals>();
        _stats = GetComponent<ActorStats>();
        _effects = GetComponent<EffectHandler>();
        _vitals = GetComponent<NetworkActorVitals>();
        _previousPosition = transform.position;
    }

    public void SetModel(Animator modelPrefab)
    {
        if (_animator != null)
        {
            _animator.gameObject.SetActive(false);
            Destroy(_animator.gameObject);
        }

        _modelRoot.localScale = modelPrefab.transform.localScale;
        _animator = Instantiate(modelPrefab, _modelRoot);
        _animator.transform.localScale = Vector3.one;
        _visuals.SetRenderers(_animator.GetComponentsInChildren<SpriteRenderer>(true));
    }

    private void OnEnable()
    {
        _previousPosition = transform.position;
        _movingUntil = 0f;
    }

    private void LateUpdate()
    {
        Vector3 offset = transform.position - _previousPosition;
        _previousPosition = transform.position;
        bool downed = _effects != null && _effects.IsDowned;
        if (downed)
            _reviveZone.Show(_downedEffect.ReviveRadius);
        else
            _reviveZone.Hide();
        if (_animator == null)
            return;

        _animator.SetBool("IsDowned", downed);
        _animator.SetFloat("ReviveProgress", downed ? _vitals.ReviveProgress : 0f, 0.1f, Time.deltaTime);
        bool stunned = _effects != null && _effects.IsStunned;
        if (!stunned && offset.sqrMagnitude > 0.000001f)
            _movingUntil = Time.time + 0.12f;
        _animator.SetBool("IsMoving", !stunned && Time.time < _movingUntil);
        _animator.SetFloat("WalkSpeed", _stats.MoveSpeed.Value / ReferenceWalkSpeed);
    }
}
