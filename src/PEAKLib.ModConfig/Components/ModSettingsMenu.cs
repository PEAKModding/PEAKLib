using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PEAKLib.ModConfig.SettingOptions;
using PEAKLib.ModConfig.SettingOptions.SettingUI;
using PEAKLib.UI;
using PEAKLib.UI.Elements;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Zorro.Settings;

namespace PEAKLib.ModConfig.Components;

internal class ModSettingsMenu : MonoBehaviour
{
    internal static ModSettingsMenu Instance { get; private set; } = null!;

    public ModdedSettingsTABS ModTabs { get; set; } = null!;
    public ModdedSettingsSectionTABS SectionTabs { get; set; } = null!;

    internal ScrollRect SettingsScroll = null!;
    internal TMP_InputField SearchInput = null!;
    internal GameObject ClearSearch = null!;
    internal PeakText SectionLabel = null!;
    private RectTransform Content => SettingsScroll.content;

    private List<IBepInExProperty>? settings;

    private readonly List<SettingsUICell> m_spawnedCells = [];

    private Coroutine? m_fadeInCoroutine;

    private readonly List<Setting> groupedSettings = [];
    private Coroutine? pendingSearch;
    private bool noResults;
    private (string Mod, string? Section, float ModsY, float SettingsY)? beforeSearch;
    private SettingsSearch search = new("");
    private string? selectedSection;
    private string selectedMod = "";
    public PeakHorizontalTabs SectionTabController { get; set; } = null!;

    internal PeakChildPage MainPage = null!;
    internal PeakDropdown FilterDropdown { get; set; } = null!;

    public int FilterValue = 31; // all options (bits) selected to be shown

    private void Awake()
    {
        ModConfigPlugin.Log.LogDebug("ModdedSettingsMenu Awake");
        Instance = this;
    }

    private void OnEnable()
    {
        // The component is initially added before the page builder wires up its controls.
        if (ModTabs == null)
            return;

        ModConfigPlugin.ProcessModEntries();
        ModTabs.SyncMods();
        ShowSettings();
    }

    public void SetSearch(string query)
    {
        ClearSearch.SetActive(query.Length > 0);
        search = new SettingsSearch(query);
        CancelPendingSearch();
        if (search.IsEmpty)
        {
            ShowSettings(queryChanged: true);
            return;
        }

        beforeSearch ??= (
            selectedMod,
            selectedSection,
            ModTabs.ScrollPosition,
            SettingsScroll.verticalNormalizedPosition
        );
        pendingSearch = StartCoroutine(ApplySearch());
    }

    private IEnumerator ApplySearch()
    {
        yield return new WaitForSecondsRealtime(0.15f);
        pendingSearch = null;
        ShowSettings(queryChanged: true);
    }

    private void CancelPendingSearch()
    {
        if (pendingSearch == null)
            return;

        StopCoroutine(pendingSearch);
        pendingSearch = null;
    }

    private void OnDisable()
    {
        CancelPendingSearch();
        StopTrackingEdits();
        if (SearchInput == null)
            return;

        SearchInput.SetTextWithoutNotify("");
        ClearSearch.SetActive(false);
        search = new SettingsSearch("");
    }

    public void SetFilter(int value)
    {
        FilterValue = value;
        ShowSettings();
    }

    public void SetMod(string mod)
    {
        if (selectedMod == mod)
            return;

        selectedMod = mod;
        selectedSection = null;
        ShowSettings();
    }

    public void SetSection(string section)
    {
        if (selectedSection == section)
            return;

        selectedSection = section;
        ShowSettings();
    }

    private void OnResultEdited(Setting setting)
    {
        if (setting is IBepInExProperty item)
            selectedSection = item.ConfigBase.Definition.Section;
    }

    private void StopTrackingEdits()
    {
        foreach (var setting in groupedSettings)
            setting.UnregisterListener(OnResultEdited);
        groupedSettings.Clear();
    }

    private void ShowSettings(bool queryChanged = false)
    {
        if (!isActiveAndEnabled)
            return;

        CancelPendingSearch();
        // Clearing a query keeps the current mod, including one selected automatically.
        // Only an empty result list has no current selection to keep.
        var restore = search.IsEmpty && noResults ? beforeSearch : null;
        if (search.IsEmpty)
            beforeSearch = null;
        if (restore is { } saved)
        {
            selectedMod = saved.Mod;
            selectedSection = saved.Section;
        }

        bool settingsReloaded = RefreshSettings();

        if (settings == null)
            return;

        var matches = settings
            .Where(setting =>
                setting is not IConditionalSetting conditional || conditional.ShouldShow()
            )
            .Where(MatchesFilter)
            .Where(search.Matches)
            .ToLookup(setting => setting.GetCategory());

        // Assign each selection before calling Select, which always fires OnSelected.
        var mod = SelectVisibleTab(ModTabs.buttons, selectedMod, matches.Contains);
        bool browse = mod != null && search.MatchesMod(matches[mod.category].First());
        noResults = mod == null;
        if (mod != null)
        {
            bool samePage = selectedMod == mod.category && SectionTabController.gameObject.activeSelf;
            if (selectedMod != mod.category)
                selectedSection = null;
            selectedMod = mod.category;
            ModTabs.Select(mod);
            ModTabs.ShowResults(matches, showCounts: !search.IsEmpty);

            // A mod-name query only changes the sidebar. Keep controls and scroll position intact.
            if (queryChanged && browse && samePage && !settingsReloaded)
                return;
        }

        ClearSettingsContent();
        SectionLabel.gameObject.SetActive(mod != null);
        SectionTabController.gameObject.SetActive(browse);
        if (mod == null)
        {
            AddHeading(FilterValue == 0 ? "Select a setting type" : "No matching settings");
            return;
        }

        SectionLabel.TextMesh.text = browse ? "SECTIONS" : mod.category;

        var sections = matches[selectedMod].ToLookup(item => item.ConfigBase.Definition.Section);
        if (browse)
        {
            UpdateSectionTabs(selectedMod);
            var section = SelectVisibleTab(SectionTabs.buttons, selectedSection, sections.Contains);
            if (section == null)
                return;

            selectedSection = section.category;
            SectionTabs.Select(section);
            SectionTabs.ScrollIntoView(section);
            AddSettings(sections[selectedSection]);
            if (search.IsEmpty)
                m_fadeInCoroutine = StartCoroutine(FadeInCells());
        }
        else
        {
            // Prefer the current section when it matched, otherwise open the first hit on clear.
            if (selectedSection == null || !sections.Contains(selectedSection))
                selectedSection = sections.First().Key;
            foreach (var group in sections)
            {
                AddHeading(group.Key);
                AddSettings(group, trackEdits: true);
            }
        }

        InputBindingSettingUI.RefreshDuplicates();
        if (restore is { } previous && previous.Mod == selectedMod)
        {
            ModTabs.ScrollPosition = previous.ModsY;
            if (previous.Section == selectedSection)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
                SettingsScroll.verticalNormalizedPosition = previous.SettingsY;
            }
        }
    }

    private void ClearSettingsContent()
    {
        StopTrackingEdits();
        if (m_fadeInCoroutine != null)
        {
            StopCoroutine(m_fadeInCoroutine);
            m_fadeInCoroutine = null;
        }

        // Remove section headings as well as the cells. Destroy runs at the end of the frame.
        foreach (Transform child in Content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        m_spawnedCells.Clear();

        SettingsScroll.StopMovement();
        Content.anchoredPosition = Vector2.zero;
    }

    private void AddHeading(string title)
    {
        var heading = MenuAPI.CreateText(title).SetFontSize(28).ParentTo(Content);
        heading.TextMesh.textWrappingMode = TextWrappingModes.NoWrap;
        heading.TextMesh.overflowMode = TextOverflowModes.Ellipsis;
        heading.TextMesh.alignment = TextAlignmentOptions.MidlineLeft;
    }

    private void AddSettings(IEnumerable<IBepInExProperty> items, bool trackEdits = false)
    {
        if (Templates.SettingsCellPrefab == null)
        {
            ModConfigPlugin.Log.LogError("SettingsCellPrefab has not been loaded.");
            return;
        }

        foreach (var item in items)
        {
            if (item is not Setting setting)
            {
                ModConfigPlugin.Log.LogError("Invalid IExposedSetting");
                continue;
            }

            item.RefreshValueFromConfig();

            SettingsUICell component = Instantiate(Templates.SettingsCellPrefab, Content)
                .GetComponent<SettingsUICell>();
            m_spawnedCells.Add(component);

            // component.Setup(item as Setting);
            // temporary fix - uncomment component.Setup and remove the region when they set printDebug default to false in LocalizedText.GetText(string id, bool printDebug = true)

            #region temporary fix
            component.m_text.text = item.GetDisplayName();
            component.m_canvasGroup = component.GetComponent<CanvasGroup>();
            component.m_canvasGroup.alpha = search.IsEmpty ? 0f : 1f;

            Instantiate(setting.GetSettingUICell(), component.m_settingsContentParent)
                .GetComponent<SettingInputUICell>()
                .Setup(setting, GameHandler.Instance.SettingsHandler);
            #endregion

            if (trackEdits)
            {
                setting.RegisterListener(OnResultEdited);
                groupedSettings.Add(setting);

                // DEFAULT and CLEAR can write directly to the config without raising
                // the setting's normal change event.
                var controls = component.m_settingsContentParent;
                foreach (var button in controls.GetComponentsInChildren<PeakMenuButton>())
                    button.OnClick(() => OnResultEdited(setting));
            }
        }
    }

    private bool MatchesFilter(IBepInExProperty setting)
    {
        int flag = setting switch
        {
            BepInExOffOn => 1,
            BepInExString => 2,
            BepInExInt or BepInExFloat or BepInExDouble => 4,
            BepInExEnum => 8,
            BepInExKeyPath or BepInExKeyCode => 16,
            _ => 0,
        };
        return (FilterValue & flag) != 0;
    }

    private static ModdedTABSButton? SelectVisibleTab(
        List<ModdedTABSButton> buttons,
        string? current,
        Func<string, bool> matches
    )
    {
        ModdedTABSButton? selected = null;
        foreach (var tab in buttons)
        {
            bool visible = matches(tab.name);
            tab.gameObject.SetActive(visible);
            if (visible && (selected == null || tab.name == current))
                selected = tab;
        }

        return selected;
    }

    private static string GetKeyValue(IBepInExProperty item)
    {
        if (item is BepInExKeyPath keyCodePath)
            return keyCodePath.Value;

        if (item is BepInExKeyCode keyCode)
            return keyCode.Value.ToString();

        return string.Empty;
    }

    public static string GetMatchingValues(IBepInExProperty item)
    {
        string keyvalue = GetKeyValue(item);

        if (keyvalue == "None" || Instance == null || Instance.settings == null)
            return string.Empty;

        bool itemIsKeyCode = (item.ConfigBase.SettingType == typeof(KeyCode));
        bool itemIsPath = (item.ConfigBase.SettingType == typeof(string));

        // assume a control is kbm unless otherwise found
        InputBindingDevice deviceType = InputBindingDevice.Keyboard;

        if (itemIsKeyCode)
        {
            KeyCode key = item.GetKeyValue<KeyCode>();
            keyvalue = InputBindingDisplay.GetSpriteTagText(key);
            if (key.ToString().StartsWith("Joystick", StringComparison.Ordinal))
                deviceType = InputBindingDevice.Gamepad; // this is the only time keycode changes from kbm
        }

        if (itemIsPath)
        {
            string keyPath = item.GetKeyValue<string>();
            keyvalue = InputBindingDisplay.GetSpriteTagText(keyPath);
            deviceType = InputBindingPath.GetDevice(keyPath);
        }

        ModConfigPlugin.Log.LogDebug($"comparing {keyvalue}");

        string matchingControls = string.Empty;

        foreach (var key in Instance.settings)
        {
            bool match = false;

            if (key != item && key is BepInExKeyCode keyCode)
            {
                match = keyvalue == InputBindingDisplay.GetSpriteTagText(keyCode.Value);

                ModConfigPlugin.Log.LogDebug($"{keyCode.Value} - {match}");
            }

            if (key != item && key is BepInExKeyPath keyPath)
            {
                match = keyvalue == InputBindingDisplay.GetSpriteTagText(keyPath.Value);

                ModConfigPlugin.Log.LogDebug($"{keyPath.Value} - {match}");
            }

            if (match)
                matchingControls += $"({key.GetCategory()}) {key.ConfigBase.Definition.Key}, ";
        }

        // This should just be vanilla controls, modders don't need to insert controls in here usually
        List<string> matchingvanilla = [];
        foreach (InputAction action in InputSystem.actions)
        {
            foreach (var bind in action.bindings)
            {
                if (bind.action.Equals("AnyKey", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (
                    InputBindingDisplay.CompareVanillaToSprite(
                        keyvalue,
                        bind.effectivePath,
                        deviceType
                    )
                )
                    matchingvanilla.Add(bind.action);
            }
        }

        matchingvanilla = [.. matchingvanilla.Distinct()];

        foreach (string match in matchingvanilla)
            matchingControls += $"{match}, ";

        return matchingControls;
    }

    private bool RefreshSettings()
    {
        if (GameHandler.Instance == null)
        {
            settings = null;
            return false;
        }

        // After a plugin reload the visible cells can still reference the old settings.
        var handler = GameHandler.Instance.SettingsHandler;
        int removed = handler.settings.RemoveAll(setting =>
            setting is IBepInExProperty item && item.Pluginfo.Instance == null
        );
        if (removed > 0)
            ModConfigPlugin.ProcessModEntries();

        settings = handler.GetSettingsThatImplements<IBepInExProperty>();
        return removed > 0;
    }

    private void UpdateSectionTabs(string modName)
    {
        if (!ModSectionNames.TryGetModSections(modName, out var sections))
            return;

        var tabs = SectionTabController.Tabs;
        if (tabs.Select(tab => tab.name).SequenceEqual(sections))
            return;

        SectionTabs.buttons.Clear();
        // Empty section names are valid in BepInEx, but DeleteTab ignores them.
        foreach (var tab in tabs)
        {
            tab.SetActive(false);
            Destroy(tab);
        }
        tabs.Clear();

        foreach (string section in sections)
        {
            GameObject tab = SectionTabController.AddTab(section);
            var button = tab.AddComponent<ModdedTABSButton>();
            button.category = section;
            button.text = tab.GetComponentInChildren<TextMeshProUGUI>();
            button.SelectedGraphic = tab.transform.Find("Selected").gameObject;
            SectionTabs.buttons.Add(button);
        }
    }

    private IEnumerator FadeInCells()
    {
        int i = 0;
        foreach (SettingsUICell spawnedCell in m_spawnedCells)
        {
            spawnedCell.FadeIn();
            yield return new WaitForSecondsRealtime(0.05f);
            i++;
        }

        m_fadeInCoroutine = null;
    }
}
