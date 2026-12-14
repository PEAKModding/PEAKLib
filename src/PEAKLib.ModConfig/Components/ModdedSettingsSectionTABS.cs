using PEAKLib.Core;
using UnityEngine;
using UnityEngine.UI;
using Zorro.UI;

namespace PEAKLib.ModConfig.Components;

internal class ModdedSettingsSectionTABS : TABS<ModdedTABSButton>
{
    public ModSettingsMenu? SettingsMenu;

    internal void ScrollIntoView(ModdedTABSButton button)
    {
        var scroll = GetComponent<ScrollRect>();
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        scroll.StopMovement();

        var tab = (RectTransform)button.transform;
        float left = tab.anchoredPosition.x - tab.rect.width * tab.pivot.x;
        float right = left + tab.rect.width;
        float width = ((RectTransform)scroll.transform).rect.width;
        float offset = Mathf.Clamp(-scroll.content.anchoredPosition.x, right - width, left);
        float range = Mathf.Max(0, scroll.content.rect.width - width);
        scroll.content.anchoredPosition = new(-Mathf.Clamp(offset, 0, range), 0);
    }

    public override void OnSelected(ModdedTABSButton button)
    {
        ThrowHelper.ThrowIfFieldNull(SettingsMenu);

        if (button != null)
            SettingsMenu.SetSection(button.category);
    }
}
