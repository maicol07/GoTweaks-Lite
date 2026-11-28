using System;
using System.Collections.Generic;
using System.Linq;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace XboxGamingBar
{
    public sealed partial class GamingWidget
    {
        private const string AccentModeKey = "Accent_Mode";
        private const string AccentCustomKey = "Accent_Custom";
        private const string AccentModeSystem = "System";
        private const string AccentModeCustom = "Custom";

        // Legion has no official brand hex (its wordmark is white/black only); this is the blue-violet of the
        // Legion Space UI. Lenovo red is the official brand red.
        private static readonly Dictionary<string, Color> AccentPresets = new Dictionary<string, Color>
        {
            ["Legion"] = Color.FromArgb(255, 0x7A, 0x5C, 0xFA),
            ["Xbox"] = Color.FromArgb(255, 0x10, 0x7C, 0x10),
            ["Lenovo"] = Color.FromArgb(255, 0xE1, 0x25, 0x1B),
        };

        // Windows accent palette, darkest to lightest, with the matching UISettings value and how far a
        // preset is mixed towards black (-) or white (+) for that shade.
        private static readonly string[] AccentShadeKeys =
        {
            "SystemAccentColorDark3", "SystemAccentColorDark2", "SystemAccentColorDark1", "SystemAccentColor",
            "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3",
        };
        private static readonly UIColorType[] AccentShadeTypes =
        {
            UIColorType.AccentDark3, UIColorType.AccentDark2, UIColorType.AccentDark1, UIColorType.Accent,
            UIColorType.AccentLight1, UIColorType.AccentLight2, UIColorType.AccentLight3,
        };
        private static readonly double[] AccentShadeMix = { -0.6, -0.4, -0.2, 0, 0.2, 0.4, 0.6 };

        // WinUI accent brushes (dark theme values) as shade index + opacity. They are replaced at the app root
        // and then only recoloured, so controls that already hold them update live.
        // ponytail: dark-theme mapping only; the widget follows Game Bar, which is dark by default.
        private static readonly (string Key, int Shade, double Opacity)[] AccentBrushes =
        {
            ("AccentFillColorDefaultBrush", 5, 1), ("AccentFillColorSecondaryBrush", 5, 0.9),
            ("AccentFillColorTertiaryBrush", 5, 0.8), ("AccentTextFillColorPrimaryBrush", 6, 1),
            ("AccentTextFillColorSecondaryBrush", 6, 1), ("AccentTextFillColorTertiaryBrush", 5, 1),
            ("SystemControlHighlightAccentBrush", 3, 1), ("SystemControlForegroundAccentBrush", 3, 1),
            ("SystemControlBackgroundAccentBrush", 3, 1),
        };

        private bool isLoadingAccentControls;

        private static string SavedAccentMode =>
            Windows.Storage.ApplicationData.Current.LocalSettings.Values[AccentModeKey] as string ?? AccentModeSystem;

        private static Color SavedCustomAccent
        {
            get
            {
                var argb = Windows.Storage.ApplicationData.Current.LocalSettings.Values[AccentCustomKey] as uint?;
                return argb is uint v
                    ? Color.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v)
                    : AccentPresets["Legion"];
            }
        }

        /// <summary>The seven accent shades for <paramref name="mode"/>, darkest to lightest.</summary>
        private static Color[] AccentShades(string mode, Color custom)
        {
            if (mode != AccentModeCustom && !AccentPresets.TryGetValue(mode, out custom))
            {
                var ui = new UISettings();
                return AccentShadeTypes.Select(ui.GetColorValue).ToArray();
            }
            return AccentShadeMix.Select(mix => MixAccent(custom, mix)).ToArray();
        }

        private static Color MixAccent(Color color, double amount)
        {
            double target = amount < 0 ? 0 : 255;
            double t = Math.Abs(amount);
            byte Mix(byte channel) => (byte)Math.Round(channel + (target - channel) * t);
            return Color.FromArgb(255, Mix(color.R), Mix(color.G), Mix(color.B));
        }

        /// <summary>
        /// Writes the accent colours and brushes into the app's root resources (System mode uses the
        /// current Windows accent). Call before InitializeComponent so templates pick up these brush instances.
        /// </summary>
        internal static void ApplyAccent(string mode, Color custom)
        {
            var resources = Application.Current.Resources;
            var shades = AccentShades(mode, custom);
            for (int i = 0; i < AccentShadeKeys.Length; i++) resources[AccentShadeKeys[i]] = shades[i];
            foreach (var (key, shade, opacity) in AccentBrushes)
            {
                if (resources.TryGetValue(key, out var existing) && existing is SolidColorBrush brush) brush.Color = shades[shade];
                else resources[key] = new SolidColorBrush(shades[shade]) { Opacity = opacity };
            }
        }

        private void InitializeAccentControls()
        {
            isLoadingAccentControls = true;
            try
            {
                string mode = SavedAccentMode;
                AccentModeComboBox.SelectedItem = AccentModeComboBox.Items.OfType<ComboBoxItem>()
                    .FirstOrDefault(i => (string)i.Tag == mode) ?? AccentModeComboBox.Items[0];
                AccentCustomColorPicker.Color = SavedCustomAccent;
                UpdateAccentDetails();
            }
            finally
            {
                isLoadingAccentControls = false;
            }
        }

        /// <summary>Swatch, description and hex code of the selected accent.</summary>
        private void UpdateAccentDetails()
        {
            string mode = SavedAccentMode;
            bool custom = mode == AccentModeCustom;
            var color = AccentShades(mode, SavedCustomAccent)[3];
            var brush = new SolidColorBrush(color);
            AccentPreviewSwatch.Background = brush;
            AccentCustomColorPreview.Background = brush;
            AccentPreviewSwatch.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
            AccentCustomColorButton.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            string description;
            switch (mode)
            {
                case "Legion": description = LocalizedString("Accent_Desc_Legion", "Legion Space blue-violet (unofficial)"); break;
                case "Xbox": description = LocalizedString("Accent_Desc_Xbox", "Xbox green"); break;
                case "Lenovo": description = LocalizedString("Accent_Desc_Lenovo", "Lenovo brand red"); break;
                case AccentModeCustom: description = LocalizedString("Accent_Desc_Custom", "Pick a color with the swatch"); break;
                default: description = LocalizedString("Accent_Desc_System", "Windows accent color"); break;
            }
            AccentDescriptionText.Text = $"{description} · #{color.R:X2}{color.G:X2}{color.B:X2}";
        }

        private void AccentModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (isLoadingAccentControls || !(AccentModeComboBox.SelectedItem is ComboBoxItem item)) return;
            Windows.Storage.ApplicationData.Current.LocalSettings.Values[AccentModeKey] = (string)item.Tag;
            RefreshAccent();
        }

        private void AccentCustomColorPicker_ColorChanged(Microsoft.UI.Xaml.Controls.ColorPicker sender, Microsoft.UI.Xaml.Controls.ColorChangedEventArgs args)
        {
            if (isLoadingAccentControls) return;
            var c = args.NewColor;
            Windows.Storage.ApplicationData.Current.LocalSettings.Values[AccentCustomKey] = (uint)(c.R << 16 | c.G << 8 | c.B);
            RefreshAccent();
        }

        /// <summary>Recolours the shared accent brushes, the page's own accent brush and the Quick tiles.</summary>
        private void RefreshAccent()
        {
            ApplyAccent(SavedAccentMode, SavedCustomAccent);
            ((SolidColorBrush)Resources["SystemAccentBrush"]).Color = CurrentAccentColor;
            // Quick tiles keep the accent brushes built in InitializeQuickSettings.
            if (tileOnBrush != null) tileOnBrush.Color = CurrentAccentColor;
            if (tileAccentBrush != null) tileAccentBrush.Color = CurrentAccentColor;
            UpdateQuickSettingsTileStates();
            PaintProfileQuickButtons();
            UpdateAccentDetails();
        }
    }
}
