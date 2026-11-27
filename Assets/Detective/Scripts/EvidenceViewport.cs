using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Ввод в окне осмотра улики: drag ЛКМ - вращение, клик - хотспот, hover - подсветка и движение лупы/лампы.</summary>
public class EvidenceViewport : MonoBehaviour, IBeginDragHandler, IDragHandler, IPointerClickHandler, IPointerExitHandler
{
    public EvidencePanel panel;

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) panel.RotateModel(eventData.delta);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging) panel.ClickAt(eventData.position);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        panel.ClearHover();
    }

    void Update()
    {
        // Курсор над картинкой проверяем каждый кадр: окно часто открывается прямо под курсором,
        // и тогда событие PointerEnter не приходит, пока курсор не выйдет и не вернётся.
        Vector2 mouse = Input.mousePosition;
        bool over = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, mouse, null);
        // сначала инструмент проявляет/прячет метки под курсором, потом проверяем наведение на них
        panel.UpdateTool(mouse, over);
        if (over && !Input.GetMouseButton(0)) panel.HoverAt(mouse);
    }
}
