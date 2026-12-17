using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Build-menu card: carries its BuildingType index and wires its own
/// click at runtime, so the SceneBuilder does not need persistent
/// int-argument UnityEvents in the saved scene. Adds a small press
/// squash for tactile feedback; locked cards (interactable = false,
/// set by HUDController) do not react.
/// </summary>
[RequireComponent(typeof(Button))]
public class BuildingButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public int TypeIndex;

    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _button.onClick.AddListener(OnClick);
    }

    private void OnClick()
    {
        HUDController hud = FindAnyObjectByType<HUDController>();
        if (hud != null) hud.OnSelectBuilding(TypeIndex);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_button != null && _button.interactable)
            transform.localScale = Vector3.one * 0.94f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        transform.localScale = Vector3.one;
    }

    private void OnDisable()
    {
        transform.localScale = Vector3.one;
    }
}
