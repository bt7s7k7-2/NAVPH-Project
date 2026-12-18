using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// Accepts a dropped <c>DragDropItem</c> of the corresponding payload.
/// </summary>
public class DragDropDestination : MonoBehaviour, IDropHandler
{
    public string RequiredPayload;
    public UnityEvent OnItem;

    public void OnDrop(PointerEventData eventData)
    {
        var draggedObject = eventData.pointerDrag;
        Debug.Log($"Object dropped: {draggedObject.name ?? "<null>"}");

        if (draggedObject == null) return;

        if (!draggedObject.TryGetComponent<DragDropItem>(out var item))
        {
            Debug.Log("Object does not have a DragDropItem component");
            return;
        }

        if (item.Payload != RequiredPayload)
        {
            Debug.Log($"Object has incorrect payload: '{item.Payload}' != '{RequiredPayload}'");
            return;
        }

        Debug.Log("Object accepted");

        OnItem.Invoke();
        item.OnDropped.Invoke();
        item.OnEndDrag(eventData);
    }
}
