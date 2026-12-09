using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ButtonListNavigation : MonoBehaviour
{
    private InputAction _continueAction;
    private Selectable _firstElement;

    void Awake()
    {
        _continueAction = InputSystem.actions.FindAction("Submit", throwIfNotFound: true);
    }

    void Update()
    {
        if (_firstElement == null)
        {
            _firstElement = GetComponentsInChildren<Selectable>().FirstOrDefault(v => v.enabled && v.gameObject.activeInHierarchy);
        }

        if (EventSystem.current is not { } eventSystem) return;

        if (eventSystem.currentSelectedGameObject == null)
        {
            _firstElement.Select();
        }

        if (_continueAction.WasPerformedThisFrame() && eventSystem.currentSelectedGameObject is { } selected)
        {
            ExecuteEvents.Execute(selected, new BaseEventData(eventSystem), ExecuteEvents.submitHandler);
        }
    }
}
