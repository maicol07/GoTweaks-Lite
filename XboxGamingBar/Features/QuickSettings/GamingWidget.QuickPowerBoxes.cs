using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace XboxGamingBar
{
    // The Power tab FPS presets and the Profiles tab quick buttons (1.9.9a), plus the TDP mode
    // switch shared with the TDP Mode tile. All of them drive the Power tab's own controls
    // (TDPModeComboBox, FPSLimitSlider, or a tile action), so the sending, locking and saving
    // logic stays in one place, and they follow those controls back.
    public sealed partial class GamingWidget
    {
        private static readonly int[] QuickTdpModeValues = { 1, 2, 3, 255 }; // Quiet, Balanced, Performance, Custom

        /// <summary>
        /// Switches the TDP mode the way the Performance tab dropdown does (used by the
        /// TDP Mode tile and its hotkey). Ignored while AutoTDP holds the mode.
        /// </summary>
        private void ApplyTdpModeFromQuickSettings(int nextMode)
        {
            if (AutoTDPToggle?.IsOn == true) return;
            bool isLegion = legionGoDetected?.Value == true;

            if (isLegion && legionPerformanceMode != null)
            {
                legionPerformanceMode.SetValue(nextMode);
            }

            int nextIndex = Array.IndexOf(QuickTdpModeValues, nextMode);
            if (nextIndex >= 0 && TDPModeComboBox != null)
            {
                isUserInitiatedTDPModeChange = true;
                TDPModeComboBox.SelectedIndex = nextIndex;
                isUserInitiatedTDPModeChange = false;
            }

            // Entering Custom on Legion: re-assert the Custom limits once the mode has landed.
            if (isLegion && nextMode == 255)
            {
                ScheduleQsTdpReapply();
            }
        }

        private void FPSLimitPreset_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement fe) || !int.TryParse(fe.Tag as string, out int fps)) return;
            if (FPSLimitSlider == null) return;
            if ((int)Math.Round(FPSLimitSlider.Value) != fps)
                FPSLimitSlider.Value = fps; // the slider's handler sends it
        }

        private void PaintFpsLimitPresets()
        {
            if (FPSLimitPresetGrid == null || FPSLimitSlider == null) return;
            int value = (int)Math.Round(FPSLimitSlider.Value);
            foreach (var child in FPSLimitPresetGrid.Children)
            {
                if (child is Button b && int.TryParse(b.Tag as string, out int fps))
                    PaintSegmentButton(b, fps == value);
            }
        }

        // ---- Profiles tab quick buttons (1.9.9a) ----------------------------------------------

        /// <summary>Runs the same action as the matching Quick Settings tile (tile id in Tag).</summary>
        private void ProfileQuickButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement fe) || !(fe.Tag is string tileId)) return;
            SimulateTileHotkeyFired(tileId);
            // Tile actions update their controls right away or after the helper answers.
            PaintProfileQuickButtons();
            _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, PaintProfileQuickButtons);
        }

        /// <summary>Shows each setting's current value; values that are "on" use the accent colour.</summary>
        private void PaintProfileQuickButtons()
        {
            if (ProfileQuickButtonsGrid == null) return;
            try
            {
                var accent = new SolidColorBrush(CurrentAccentColor);
                var white = new SolidColorBrush(Windows.UI.Colors.White);
                var muted = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x9A, 0xA3, 0xAF));
                void Set(TextBlock text, string value, bool on)
                {
                    if (text == null) return;
                    text.Text = value;
                    text.Foreground = on ? accent : (value == TileStateOff ? muted : white);
                }

                bool autoOn = AutoTDPToggle?.IsOn == true;
                int index = TDPModeComboBox?.SelectedIndex ?? -1;
                int spl = (int)Math.Round(CustomTDPSlowSlider?.Value ?? 15);
                int target = (int)Math.Round(AutoTDPTargetFPSSlider?.Value ?? 60);
                string tdp = autoOn ? LocalizedString("Prof_Auto", "Auto")
                    : IsCustomTdpModeSelected() ? string.Format(LocalizedString("Prof_CustomWatts", "Custom {0} W"), spl)
                    : index >= 0 && index < QuickTdpModeValues.Length ? GetLegionModeShortName(QuickTdpModeValues[index]) : "--";
                Set(ProfileQuickTdpText, tdp, false);
                Set(ProfileQuickAutoTdpText, autoOn ? $"{target} FPS" : TileStateOff, autoOn);

                bool fpsOn = FPSLimitToggle?.IsOn == true;
                Set(ProfileQuickFpsText, fpsOn ? $"{(int)Math.Round(FPSLimitSlider?.Value ?? 0)} FPS" : TileStateOff, fpsOn);

                bool overlayOn = PerformanceOverlayToggle?.IsOn == true;
                Set(ProfileQuickOverlayText, overlayOn ? TileStateOn : TileStateOff, overlayOn);

                string[] powerModes = { LocalizedString("Prof_PowerEfficiency", "Efficiency"), LocalizedString("Prof_PowerBalanced", "Balanced"), LocalizedString("Prof_PowerPerformance", "Performance") };
                int pm = OSPowerModeComboBox?.SelectedIndex ?? -1;
                Set(ProfileQuickPowerModeText, pm >= 0 && pm < powerModes.Length ? powerModes[pm] : "--", false);

                bool boostOn = CPUBoostToggle?.IsOn == true;
                Set(ProfileQuickCpuBoostText, boostOn ? TileStateOn : TileStateOff, boostOn);
            }
            catch (Exception ex)
            {
                Logger.Debug($"PaintProfileQuickButtons failed: {ex.Message}");
            }
        }

        /// <summary>Selected segment: accent background and dark text; otherwise the default button look.</summary>
        private static void PaintSegmentButton(Button button, bool selected)
        {
            if (selected)
            {
                button.Background = new SolidColorBrush(CurrentAccentColor);
                button.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x0A, 0x1A, 0x24));
            }
            else
            {
                button.ClearValue(Control.BackgroundProperty);
                button.Foreground = new SolidColorBrush(Windows.UI.Colors.White);
            }
        }

        /// <summary>Keeps the FPS presets and the Profiles quick buttons in step with the controls they mirror (wired once).</summary>
        private void SubscribeQuickPowerBoxes()
        {
            if (FPSLimitSlider != null) FPSLimitSlider.ValueChanged += (s, e) => { PaintFpsLimitPresets(); PaintProfileQuickButtons(); };
            if (FPSLimitToggle != null) FPSLimitToggle.Toggled += (s, e) => PaintProfileQuickButtons();
            if (TDPModeComboBox != null) TDPModeComboBox.SelectionChanged += (s, e) => PaintProfileQuickButtons();
            if (CustomTDPSlowSlider != null) CustomTDPSlowSlider.ValueChanged += (s, e) => PaintProfileQuickButtons();
            if (AutoTDPToggle != null) AutoTDPToggle.Toggled += (s, e) => PaintProfileQuickButtons();
            if (AutoTDPTargetFPSSlider != null) AutoTDPTargetFPSSlider.ValueChanged += (s, e) => PaintProfileQuickButtons();
            if (PerformanceOverlayToggle != null) PerformanceOverlayToggle.Toggled += (s, e) => PaintProfileQuickButtons();
            if (OSPowerModeComboBox != null) OSPowerModeComboBox.SelectionChanged += (s, e) => PaintProfileQuickButtons();
            if (CPUBoostToggle != null) CPUBoostToggle.Toggled += (s, e) => PaintProfileQuickButtons();
            PaintFpsLimitPresets();
            PaintProfileQuickButtons();
        }
    }
}