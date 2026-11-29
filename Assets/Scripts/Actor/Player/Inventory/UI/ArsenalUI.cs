using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

[RequireComponent(typeof(ActorArsenal))]
public sealed class ArsenalUI : NetworkBehaviour
{
    [SerializeField, Min(32f)] private float _slotSize = 64f;
    [SerializeField, Min(1)] private int _maxColumns = 1;
    private GameObject _canvasObject;
    private NetworkPlayerArsenal _networkArsenal;
    private Camera _camera;
    private RectTransform _chargeMeter;
    private readonly RectTransform[] _chargeFills = new RectTransform[4];
    private Font _font;
    private PlayerSlotBindings _slotBindings;
    private readonly List<Text> _bindingLabels = new List<Text>();

    private int Columns => Mathf.Min(GetComponent<ActorArsenal>().WeaponSize, Mathf.Max(1, _maxColumns));
    public float Width => Columns * _slotSize + 16f;
    public float Height => Columns > 0 ? Mathf.CeilToInt((float)GetComponent<ActorArsenal>().WeaponSize / Columns) * _slotSize + 32f : 0f;

    public override void OnNetworkSpawn() => Show();
    public override void OnGainedOwnership() => Show();
    public override void OnLostOwnership() => Hide();
    public override void OnNetworkDespawn() => Hide();
    private void OnEnable() => Show();
    private void OnDisable() => Hide();

    private void Show()
    {
        if (!isActiveAndEnabled || !IsSpawned || !IsClient || !IsOwner || _canvasObject != null)
            return;
        ActorArsenal arsenal = GetComponent<ActorArsenal>();
        int count = arsenal.WeaponSize;
        if (count <= 0)
            return;

        _font = HudStyle.PixelFont;
        _slotBindings = GetComponent<PlayerSlotBindings>();
        int columns = Columns;
        int rows = Mathf.CeilToInt((float)count / columns);
        float width = columns * _slotSize;
        float height = rows * _slotSize;

        RectTransform panel = GetComponent<PlayerHUD>().ArsenalPanel;
        _canvasObject = panel.gameObject;
        Paint(panel, HudStyle.Surface);
        Label(panel, "Арсенал", new Vector2(8f, -12f), width, 12);

        RectTransform grid = Rect("WeaponSlots", panel, Vector2.zero, Vector2.zero, new Vector2(8f, 8f), new Vector2(width, height));
        GridLayoutGroup layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = Vector2.one * _slotSize;
        layout.spacing = Vector2.zero;
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = columns;
        layout.childAlignment = TextAnchor.UpperCenter;
        for (int i = 0; i < count; i++)
        {
            RectTransform slot = Rect("WeaponSlot_" + i, grid, Vector2.zero, Vector2.zero, Vector2.zero, layout.cellSize);
            Paint(slot, HudStyle.Slot);
            int index = i;
            slot.gameObject.AddComponent<ItemSlotUI>().Bind(() => arsenal.GetWeapon(index), arsenal, index,
                arsenal.RequestChangeWeaponSlot, arsenal.RequestDropWeapon, arsenal.RequestSelectWeapon);
            _bindingLabels.Add(HudStyle.Binding(slot, _slotBindings.GetBindingLabel(true, i)));
        }
        _slotBindings.BindingsChanged += RefreshBindings;
        _networkArsenal = GetComponent<NetworkPlayerArsenal>();
        CreateChargeMeter((RectTransform)panel.GetComponentInParent<Canvas>().transform);
    }

    private void CreateChargeMeter(RectTransform canvas)
    {
        const float squareSize = 12f;
        const float gap = 4f;
        float width = _chargeFills.Length * (squareSize + gap) - gap;
        _chargeMeter = Rect("WeaponCharge", canvas, canvas.pivot, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(width, squareSize));
        for (int i = 0; i < _chargeFills.Length; i++)
        {
            RectTransform square = Rect("Square", _chargeMeter, Vector2.zero, Vector2.zero,
                new Vector2(i * (squareSize + gap), 0f), Vector2.one * squareSize);
            Image background = square.gameObject.AddComponent<Image>();
            background.color = new Color32(27, 28, 28, 205);
            background.raycastTarget = false;
            Outline outline = square.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(232, 224, 205, 255);
            outline.effectDistance = new Vector2(1f, -1f);

            RectTransform fill = Rect("Fill", square, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Image image = fill.gameObject.AddComponent<Image>();
            image.color = new Color32(255, 204, 111, 255);
            image.raycastTarget = false;
            _chargeFills[i] = fill;
        }
        _chargeMeter.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (_chargeMeter == null)
            return;

        float progress = _networkArsenal.WeaponCharge;
        if (progress < 0f || !_canvasObject.activeInHierarchy)
        {
            _chargeMeter.gameObject.SetActive(false);
            return;
        }

        if (_camera == null)
            _camera = Camera.main;
        if (_camera == null)
        {
            _chargeMeter.gameObject.SetActive(false);
            return;
        }

        Vector3 screenPoint = _camera.WorldToScreenPoint(transform.position + Vector3.up * 0.8f);
        _chargeMeter.gameObject.SetActive(screenPoint.z > 0f);
        if (screenPoint.z <= 0f)
            return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            (RectTransform)_chargeMeter.parent, screenPoint, null, out Vector2 position);
        _chargeMeter.anchoredPosition = position;
        for (int i = 0; i < _chargeFills.Length; i++)
            _chargeFills[i].anchorMax = new Vector2(Mathf.Clamp01(progress * _chargeFills.Length - i), 1f);
    }

    private void RefreshBindings()
    {
        for (int i = 0; i < _bindingLabels.Count; i++)
            HudStyle.SetBinding(_bindingLabels[i], _slotBindings.GetBindingLabel(true, i));
    }

    private void Hide()
    {
        if (_slotBindings != null)
            _slotBindings.BindingsChanged -= RefreshBindings;
        _bindingLabels.Clear();
        if (_chargeMeter != null)
        {
            _chargeMeter.gameObject.SetActive(false);
            Destroy(_chargeMeter.gameObject);
            _chargeMeter = null;
        }
        if (_canvasObject == null)
            return;
        _canvasObject.SetActive(false);
        Destroy(_canvasObject);
        _canvasObject = null;
    }

    private RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private void Paint(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = true;
    }

    private Text Label(Transform parent, string value, Vector2 position, float width, int size)
    {
        RectTransform rect = Rect("Label", parent, new Vector2(0f, 1f), new Vector2(0f, 0.5f), position, new Vector2(width, 18f));
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = _font;
        text.text = value;
        text.fontSize = size;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 10;
        text.resizeTextMaxSize = size;
        text.color = HudStyle.Muted;
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        return text;
    }
}
