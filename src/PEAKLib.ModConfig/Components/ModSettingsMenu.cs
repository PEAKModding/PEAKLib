using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PEAKLib.ModConfig.SettingOptions;
using PEAKLib.ModConfig.SettingOptions.SettingUI;
using PEAKLib.UI.Elements;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Zorro.Settings;

namespace PEAKLib.ModConfig.Components;

internal class ModSettingsMenu : MonoBehaviour
{
    private void OnEnable()
    {
        if (ModTabs != null)
            ShowSettings();
    }

    internal static ModSettingsMenu Instance { get; private set; } = null!;

    public ModdedSettingsTABS ModTabs { get; set; } = null!;
    public ModdedSettingsSectionTABS SectionTabs { get; set; } = null!;

    public Transform Content { get; set; } = null!;

    private List<IBepInExProperty>? settings;

    private readonly List<SettingsUICell> m_spawnedCells = [];

    private Coroutine? m_fadeInCoroutine;

    private string search = "";
    private string? selectedSection;
    private string selectedMod = "";
    public PeakHorizontalTabs SectionTabController { get; set; } = null!;
    public PeakHorizontalTabs ModTabController { get; set; } = null!;

    internal PeakChildPage MainPage = null!;
    internal PeakDropdown FilterDropdown { get; set; } = null!;

    public int FilterValue = 31; // all options (bits) selected to be shown

    private void Awake()
    {
        ModConfigPlugin.Log.LogDebug("ModdedSettingsMenu Awake");
        Instance = this;
    }

    public void SetSearch(string query)
    {
        search = query;
        ShowSettings();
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

    private void ShowSettings()
    {
        if (!isActiveAndEnabled)
            return;

        if (m_fadeInCoroutine != null)
        {
            StopCoroutine(m_fadeInCoroutine);
            m_fadeInCoroutine = null;
        }

        foreach (SettingsUICell spawnedCell in m_spawnedCells)
        {
            spawnedCell.gameObject.SetActive(false);
            Destroy(spawnedCell.gameObject);
        }

        m_spawnedCells.Clear();
        RefreshSettings();

        if (settings == null)
            return;

        var matches = settings
            .Where(setting =>
                setting is not IConditionalSetting conditional || conditional.ShouldShow()
            )
            .Where(MatchesFilter)
            .Where(setting =>
                setting.GetDisplayName().Contains(search, StringComparison.OrdinalIgnoreCase)
            )
            .ToLookup(setting => setting.GetCategory());

        // Resolve both selections before notifying TABS. Select also calls OnSelected
        // when the current tab is reselected.
        var mod = SelectVisibleTab(ModTabController, selectedMod, matches.Contains);
        if (mod == null)
        {
            foreach (var tab in SectionTabController.Tabs)
                tab.SetActive(false);
            return;
        }

        if (selectedMod != mod.category)
            selectedSection = null;
        selectedMod = mod.category;
        ModTabs.Select(mod);

        var sections = matches[selectedMod].ToLookup(item => item.ConfigBase.Definition.Section);
        UpdateSectionTabs(selectedMod);
        var section = SelectVisibleTab(SectionTabController, selectedSection, sections.Contains);
        if (section == null)
            return;

        selectedSection = section.category;
        SectionTabs.Select(section);

        foreach (IBepInExProperty item in sections[selectedSection])
        {
            if (Templates.SettingsCellPrefab == null)
            {
                ModConfigPlugin.Log.LogError("SettingsCellPrefab has not been loaded.");
                return;
            }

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
            component.m_canvasGroup.alpha = 0f;

            Instantiate(setting.GetSettingUICell(), component.m_settingsContentParent)
                .GetComponent<SettingInputUICell>()
                .Setup(setting, GameHandler.Instance.SettingsHandler);
            #endregion
        }

        // get duplicate bindings
        InputBindingSettingUI.RefreshDuplicates();

        m_fadeInCoroutine = StartCoroutine(FadeInCells());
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
        PeakHorizontalTabs controller,
        string? current,
        Func<string, bool> matches
    )
    {
        GameObject? selected = null;
        foreach (var tab in controller.Tabs)
        {
            bool visible = matches(tab.name);
            tab.SetActive(visible);
            if (visible && (selected == null || tab.name == current))
                selected = tab;
        }

        return selected?.GetComponent<ModdedTABSButton>();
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

    public void RefreshSettings()
    {
        if (GameHandler.Instance != null)
        {
            // remove settings with dead (null) plugin instances, fixes autoreload plugins with duplicate settings issue
            var deadSettings = GameHandler.Instance.SettingsHandler.GetSettingsThatImplements<IBepInExProperty>().FindAll(x => x.Pluginfo.Instance == null).Cast<Setting>();
            if (deadSettings.Any())
            {
                GameHandler.Instance.SettingsHandler.settings.RemoveAll(x => deadSettings.Contains(x));
                // get fresh config items
                ModConfigPlugin.ProcessModEntries();
            }
            

            settings = GameHandler.Instance.SettingsHandler.GetSettingsThatImplements<IBepInExProperty>();
        }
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
