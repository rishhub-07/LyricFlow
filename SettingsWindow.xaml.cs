using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using LyricFlow.Services;
using WinUIEx;

namespace LyricFlow;

public sealed partial class SettingsWindow : WindowEx
{
    private bool _isInitialized = false;

    public SettingsWindow()
    {
        InitializeComponent();
        
        // Load current settings into UI
        var settings = SettingsService.Instance.CurrentSettings;
        
        FontSizeSlider.Value = settings.FontSize;
        OuterGlowToggle.IsOn = settings.EnableOuterGlow;
        FontComboBox.SelectedItem = settings.FontFamily ?? "Outfit";
        ParseColor(settings.GlowColor);
        PositionSlider.Value = settings.VerticalPositionPercentage;
        UpdateGlowPanelVisibility();

        _isInitialized = true;
    }

    private void UpdateGlowPanelVisibility()
    {
        GlowColorPanel.Visibility = OuterGlowToggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ParseColor(string hex)
    {
        try {
            hex = hex.Replace("#", "");
            if (hex.Length == 6) hex = "FF" + hex;
            byte a = System.Convert.ToByte(hex.Substring(0, 2), 16);
            byte r = System.Convert.ToByte(hex.Substring(2, 2), 16);
            byte g = System.Convert.ToByte(hex.Substring(4, 2), 16);
            byte b = System.Convert.ToByte(hex.Substring(6, 2), 16);
            GlowColorPicker.Color = Windows.UI.Color.FromArgb(a, r, g, b);
        } catch { }
    }

    private void FontSizeSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!_isInitialized) return;
        SettingsService.Instance.CurrentSettings.FontSize = e.NewValue;
        SettingsService.Instance.SaveSettings();
    }

    private void OuterGlowToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        SettingsService.Instance.CurrentSettings.EnableOuterGlow = OuterGlowToggle.IsOn;
        UpdateGlowPanelVisibility();
        SettingsService.Instance.SaveSettings();
    }

    private void GlowColorPicker_ColorChanged(ColorPicker sender, ColorChangedEventArgs args)
    {
        if (!_isInitialized) return;
        var c = args.NewColor;
        SettingsService.Instance.CurrentSettings.GlowColor = $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
        SettingsService.Instance.SaveSettings();
    }

    private void PositionSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (!_isInitialized) return;
        SettingsService.Instance.CurrentSettings.VerticalPositionPercentage = e.NewValue;
        SettingsService.Instance.SaveSettings();
    }

    private void FontComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        if (FontComboBox.SelectedItem is string fontName)
        {
            SettingsService.Instance.CurrentSettings.FontFamily = fontName;
            SettingsService.Instance.SaveSettings();
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        this.Close();
    }
}
