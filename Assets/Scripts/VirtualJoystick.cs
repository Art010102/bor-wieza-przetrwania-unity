using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Touch joystick, bottom-left of the HUD (Genshin-style): translucent
/// circular base with a rim ring, glossy knob that brightens and grows
/// slightly while dragged and glides back to centre on release.
/// Value semantics unchanged; WASD/arrows also feed movement in
/// PlayerController.
/// </summary>
public class VirtualJoystick : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform Knob;
    public Image BaseImage;
    public Image KnobImage;
    public float Radius = 95f;
    public Vector2 Value { get; private set; }

    private RectTransform _rect;
    private bool _dragging;
    private Color _baseIdle;
    private Color _knobIdle;

    private void Awake()
    {
        _rect = GetComponent<RectTransform>();
        if (BaseImage == null) BaseImage = GetComponent<Image>();
        if (KnobImage == null && Knob != null) KnobImage = Knob.GetComponent<Image>();
        if (BaseImage != null) _baseIdle = BaseImage.color;
        if (KnobImage != null) _knobIdle = KnobImage.color;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _dragging = true;
        SetVisuals(true);
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_rect == null) _rect = GetComponent<RectTransform>();
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, eventData.position, eventData.pressEventCamera, out local))
            return;
        // RectTransform local origin is the pivot; the base pivot is its
        // centre for the joystick, so local is already centre-relative.
        Vector2 clamped = Vector2.ClampMagnitude(local, Radius);
        Value = clamped / Radius;
        if (Knob != null) Knob.anchoredPosition = clamped;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _dragging = false;
        Value = Vector2.zero;
        SetVisuals(false);
    }

    private void Update()
    {
        // Glide the knob home after release (visual only; Value is
        // already zero so movement stops immediately).
        if (_dragging || Knob == null) return;
        if (Knob.anchoredPosition.sqrMagnitude > 0.01f)
            Knob.anchoredPosition = Vector2.Lerp(Knob.anchoredPosition, Vector2.zero,
                1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        else
            Knob.anchoredPosition = Vector2.zero;
    }

    private void SetVisuals(bool active)
    {
        if (BaseImage != null)
        {
            Color c = _baseIdle;
            c.a = active ? Mathf.Min(1f, _baseIdle.a + 0.22f) : _baseIdle.a;
            BaseImage.color = c;
        }
        if (KnobImage != null)
        {
            Color c = _knobIdle;
            c.a = active ? 0.95f : _knobIdle.a;
            KnobImage.color = c;
        }
        if (Knob != null)
            Knob.localScale = active ? Vector3.one * 1.08f : Vector3.one;
    }
}
