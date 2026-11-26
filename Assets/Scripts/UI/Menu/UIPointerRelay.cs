using System;
using UnityEngine;
using UnityEngine.EventSystems;

// Hover and left-click callbacks for code-built UI. Not a Selectable, so the EventSystem never selects it and a keyboard Submit can't fire it a second time.
public class UIPointerRelay : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    public Action Entered;
    public Action Clicked;

    public void OnPointerEnter(PointerEventData eventData) => Entered?.Invoke();

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) Clicked?.Invoke();
    }
}
