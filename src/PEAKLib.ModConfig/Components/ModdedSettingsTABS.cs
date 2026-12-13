using PEAKLib.Core;
using PEAKLib.UI;
using PEAKLib.UI.Elements;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zorro.UI;

namespace PEAKLib.ModConfig.Components;

internal class ModdedSettingsTABS : TABS<ModdedTABSButton>
{
    public ModSettingsMenu? SettingsMenu;

    private PeakScrollableContent list = null!;
    private ScrollRect scroll = null!;

    private void Awake()
    {
        list = GetComponent<PeakScrollableContent>();
        scroll = GetComponent<ScrollRect>();
        list.Content.GetComponent<VerticalLayoutGroup>().spacing = 4f;
    }

    internal void SyncMods()
    {
        // ModSectionNames appends newly registered mods, including late registrations.
        while (buttons.Count < ModSectionNames.SectionNames.Count)
        {
            var name = ModSectionNames.SectionNames[buttons.Count].ModName;
            var row = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button))
                .ParentTo(list.Content);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 44f);
            var background = row.GetComponent<Image>();
            background.color = new Color(0.179f, 0.125f, 0.09f, 0.73f);
            row.GetComponent<Button>().targetGraphic = background;

            var button = row.AddComponent<ModdedTABSButton>();
            button.category = name;
            button.SelectedGraphic = new GameObject("Selected", typeof(RectTransform), typeof(Image))
                .ParentTo(row.transform)
                .ExpandToParent();
            button.SelectedGraphic.SetActive(false);
            button.text = MenuAPI
                .CreateText(name)
                .ParentTo(row.transform)
                .ExpandToParent()
                .SetOffsetMin(new(12, 0))
                .SetOffsetMax(new(-12, 0))
                .TextMesh;
            button.text.alignment = TextAlignmentOptions.MidlineLeft;
            button.text.enableAutoSizing = true;
            button.text.fontSizeMin = 16;
            button.text.fontSizeMax = 24;
            button.text.textWrappingMode = TextWrappingModes.NoWrap;
            button.text.overflowMode = TextOverflowModes.Ellipsis;
            buttons.Add(button);
        }
    }

    internal void ScrollToSelection()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(list.Content);
        scroll.StopMovement();
        var row = (RectTransform)selectedButton.transform;
        float top = -row.anchoredPosition.y - row.rect.height * (1 - row.pivot.y);
        float bottom = top + row.rect.height;
        float height = list.RectTransform.rect.height;
        float offset = Mathf.Clamp(list.Content.anchoredPosition.y, bottom - height, top);
        float range = Mathf.Max(0, list.Content.rect.height - height);
        list.Content.anchoredPosition = new(0, Mathf.Clamp(offset, 0, range));
    }

    public override void OnSelected(ModdedTABSButton button)
    {
        ThrowHelper.ThrowIfFieldNull(SettingsMenu);
        if (button != null)
            SettingsMenu.SetMod(button.category);
    }
}
