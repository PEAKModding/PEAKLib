using PEAKLib.UI;
using PEAKLib.UI.Elements;
using UnityEngine;
using Zorro.Settings;
using Zorro.Settings.UI;

namespace PEAKLib.ModConfig.SettingOptions.SettingUI;

public class BepInExFloat_SettingUI : FloatSettingUI
{
    public PeakMenuButton SetDefaultButton { get; internal set; } = null!;
    public Setting KeySetting { get; set; } = null!;

    public override void Setup(Setting setting, ISettingHandler settingHandler)
    {
        if (setting == null || setting is not BepInExFloat)
            return;

        KeySetting = setting;
        ScootAndScaleSlider();
        AddDefaultButton();

        if (setting is FloatSetting floatSetting)
        {
            RegisterSettingListener(setting);
            _displayType = floatSetting.GetDisplayType();
            slider.maxValue = floatSetting.MaxValue;
            slider.minValue = floatSetting.MinValue;
            slider.value = floatSetting.Value;
            inputField.SetTextWithoutNotify(GetFormattedStringFromFloat(floatSetting.Value));
            inputField.onValueChanged.AddListener(OnChanged);
            slider.onValueChanged.AddListener(OnSliderChanged);
        }

        void OnChanged(string str)
        {
            if (str.Contains("%"))
            {
                str = str.Replace("%", "");
            }

            if (float.TryParse(str, out var result))
            {
                float num = result;
                if (_displayType == FloatSetting.DisplayType.Percentage)
                {
                    num = result * 0.01f;
                }
                else if (_displayType == FloatSetting.DisplayType.HalfPercentage)
                {
                    num = result * 0.02f;
                }

                inputField.SetTextWithoutNotify(GetFormattedStringFromString(str));

                slider.SetValueWithoutNotify(num);
                floatSetting.SetValue(num, settingHandler, fromUI: true);
            }
        }

        void OnSliderChanged(float value)
        {
            value = Mathf.Clamp(value, floatSetting.MinValue, floatSetting.MaxValue);
            inputField.SetTextWithoutNotify(GetFormattedStringFromFloat(value));
            floatSetting.SetValue(value, settingHandler, fromUI: true);
        }
    }

    public string GetFormattedStringFromString(string original)
    {
        // We just don't fuck up the formatting so the formatting doesn't get fucked.
        return original;
    }

    public string GetFormattedStringFromFloat(float value)
    {
        if (_displayType == FloatSetting.DisplayType.Number)
        {
            // Also here we don't touch the formatting.
            return value.ToString();
        }

        // Our class probably doesn't support other types than DisplayType.Number
        // but whatever, let's pretend to handle that case here.
        return GetFormattedString(value);
    }

    private void ScootAndScaleSlider()
    {
        var slider = base.slider.gameObject.GetComponent<RectTransform>();
        slider.anchoredPosition = new(16f, 0f);
        slider.sizeDelta = new(-220f, 20f);
    }

    private void AddDefaultButton()
    {
        SetDefaultButton = MenuAPI
            .CreateMenuButton("DefaultsButton")
            .ParentTo(transform)
            .SetSize(new(90f, 30f))
            .SetAnchorMin(new(0.5f, 0.5f))
            .SetAnchorMax(new(0.5f, 0.5f))
            .SetPosition(new(186f, 0f))
            .OnClick(SetDefaultValue)
            .SetText("DEFAULT")
            .SetBorderColor(Color.white)
            .SetColor(Color.dodgerBlue);

        SetDefaultButton.Text.rectTransform.offsetMin = new(10f, 10f);
        SetDefaultButton.Text.rectTransform.offsetMax = new(-10f, -10f);
        SetDefaultButton.Text.fontSizeMax = 16f;
        SetDefaultButton.Text.fontSizeMin = 16f;
    }

    public void SetDefaultValue()
    {
        if (KeySetting is not IBepInExProperty bep)
            return;

        bep.SetDefaultValue();
        OnSettingChangedExternal(KeySetting);
    }
}
