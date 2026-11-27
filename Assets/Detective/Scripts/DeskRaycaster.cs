using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Наведение и клик по 3D-предметам текущего экрана. Висит на Main Camera.</summary>
public class DeskRaycaster : MonoBehaviour
{
    public Camera cam;
    public float maxDistance = 30f;

    DeskInteractable current;
    bool prevLeftButton;

    void Update()
    {
        var ui = UIManager.Instance;
        var screens = ScreenManager.Instance;
        bool left = Input.GetMouseButton(0);
        bool pressed = left && !prevLeftButton;
        prevLeftButton = left;

        DeskInteractable hit = null;
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (!ui.AnyPanelOpen && !overUi && !screens.IsTransitioning)
        {
            RaycastHit info;
            if (Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out info, maxDistance))
            {
                hit = info.collider.GetComponentInParent<DeskInteractable>();
                if (hit != null && hit.screen != screens.Current) hit = null;
            }
        }

        if (hit != current) SetCurrent(hit);

        if (pressed && current != null)
        {
            var target = current;
            SetCurrent(null);
            ui.OpenFor(target);
        }
    }

    void SetCurrent(DeskInteractable next)
    {
        if (current != null) current.SetHighlight(false);
        current = next;
        if (current != null) current.SetHighlight(true);
        CursorManager.SetHover(current != null);
        UIManager.Instance.SetHoverHint(
            current != null ? current.displayName : "",
            current != null ? current.GetHoverHint() : "");
    }
}
