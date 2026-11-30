using UnityEngine;
using UnityEngine.EventSystems;

public sealed class InspectionDragSurface : MonoBehaviour, IBeginDragHandler, IDragHandler
{
    public ObjectInspection Inspection { get; set; }

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            Inspection.Rotate(eventData.delta);
    }
}
