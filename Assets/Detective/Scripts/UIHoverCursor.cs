using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Меняет курсор, пока указатель над UI-элементом, и щёлкает при нажатии.</summary>
public class UIHoverCursor : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    bool inside;

    public void OnPointerEnter(PointerEventData eventData)
    {
        inside = true;
        CursorManager.SetHover(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        inside = false;
        CursorManager.SetHover(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) SoundManager.Play(Sfx.Click);
    }

    void OnDisable()
    {
        if (inside)
        {
            inside = false;
            CursorManager.SetHover(false);
        }
    }
}
