using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Zorro.UI;

namespace PEAKLib.ModConfig.Components;

internal class ModdedTABSButton : TAB_Button, ISelectHandler
{
    public string category = "";
    public GameObject? SelectedGraphic;
    internal TextMeshProUGUI? MatchCount;

    public void OnSelect(BaseEventData eventData)
    {
        // Keyboard and gamepad focus can move outside the masked lists before submission.
        if (eventData is PointerEventData)
            return;

        if (GetComponentInParent<ModdedSettingsSectionTABS>() is { } sections)
            sections.ScrollIntoView(this);
        else
            GetComponentInParent<ModdedSettingsTABS>()?.ScrollIntoView(this);
    }

    private void Update()
    {
        text.color = Color.Lerp(
            text.color,
            Selected ? Color.black : Color.white,
            Time.unscaledDeltaTime * 7f
        );

        if (MatchCount != null)
            MatchCount.color = text.color;
        SelectedGraphic?.gameObject.SetActive(Selected);
    }
}
