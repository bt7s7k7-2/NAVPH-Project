using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DialogueStateDebugger : MonoBehaviour
{
    public GameObject BooleanFlagTemplate;
    public GameObject EnumFlagTemplate;
    public GameObject TeleportTemplate;

    private readonly List<Action> _updateCallbacks = new();
    private readonly List<GameObject> _teleportElements = new();

    public void Toggle()
    {
        gameObject.SetActive(!gameObject.activeSelf);
    }

    void Start()
    {
        BooleanFlagTemplate.SetActive(false);
        EnumFlagTemplate.SetActive(false);
        TeleportTemplate.SetActive(false);

        var container = BooleanFlagTemplate.transform.parent;

        var state = DialogueState.GetInstance();
        foreach (var flag in state.GetAllFlags())
        {
            var input = Instantiate(BooleanFlagTemplate);
            input.transform.Find("Label").GetComponent<TextMeshProUGUI>().text = flag.Name[2..];
            var checkbox = input.transform.Find("Toggle").GetComponent<Toggle>();
            input.transform.SetParent(container, false);

            _updateCallbacks.Add(() => checkbox.SetIsOnWithoutNotify(flag.Value));
            checkbox.onValueChanged.AddListener(value =>
            {
                if (value != flag.Value) flag.Value = value;
            });

            input.SetActive(true);
        }

        void addEnumTemplate<T>(string name, Func<T> getter, Action<T> setter) where T : struct, Enum
        {
            var input = Instantiate(EnumFlagTemplate);
            input.transform.Find("Label").GetComponent<TextMeshProUGUI>().text = name;
            var dropdown = input.transform.Find("Dropdown").GetComponent<TMP_Dropdown>();
            input.transform.SetParent(container, false);

            var options = new List<string>();
            foreach (var option in typeof(T).GetEnumValues())
            {
                options.Add(option.ToString());
            }
            dropdown.AddOptions(options);

            _updateCallbacks.Add(() => dropdown.SetValueWithoutNotify((int)(object)getter()));
            dropdown.onValueChanged.AddListener(value_1 =>
            {
                var value = (T)(object)value_1;
                if (!value.Equals(getter())) setter(value);
            });

            input.SetActive(true);
        }

        addEnumTemplate("snitched_jar", () => state.Machine.s_snitched_jar, v => state.Machine.s_snitched_jar = v);
        addEnumTemplate("snitched_pin", () => state.Machine.s_snitched_pin, v => state.Machine.s_snitched_pin = v);
        addEnumTemplate("player_voice", () => state.Machine.s_player_voice, v => state.Machine.s_player_voice = v);
    }

    void OnEnable()
    {
        UpdateTeleportButtons();
    }

    private void UpdateTeleportButtons()
    {
        foreach (var button in _teleportElements) Destroy(button);
        _teleportElements.Clear();

        var teleports = FindObjectsByType<SceneTransition>();
        foreach (var teleport in teleports)
        {
            var element = Instantiate(TeleportTemplate);
            _teleportElements.Add(element);

            element.transform.SetParent(TeleportTemplate.transform.parent, true);
            element.transform.Find("Label").GetComponent<TextMeshProUGUI>().text = teleport.gameObject.name;

            element.transform.GetComponentInChildren<Button>().onClick.AddListener(() =>
            {
                if (teleport == null) return;
                teleport.HandleArrival();
            });

        }
    }

    void Update()
    {
        foreach (var callback in _updateCallbacks) callback();
    }
}

