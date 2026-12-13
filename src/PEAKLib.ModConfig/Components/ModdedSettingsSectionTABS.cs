using PEAKLib.Core;
using Zorro.UI;

namespace PEAKLib.ModConfig.Components;

internal class ModdedSettingsSectionTABS : TABS<ModdedTABSButton>
{
    public ModSettingsMenu? SettingsMenu;

    public override void OnSelected(ModdedTABSButton button)
    {
        ThrowHelper.ThrowIfFieldNull(SettingsMenu);

        if (button != null)
            SettingsMenu.SetSection(button.category);
    }
}
