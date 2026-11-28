using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace XboxGamingBar
{
    public sealed partial class GamingWidget
    {
        /// <summary>Legion sub-section containers, in the same order as the LegionSectionTabs items.</summary>
        private UIElement[] LegionSections => new UIElement[]
        {
            LegionControllerSection, LegionViiperSection, LegionInputSection, LegionLightingSection, LegionDeviceSection,
        };

        // Per sub-section scroll offset; NaN until the section has been left once.
        private readonly double[] legionSectionOffsets = { double.NaN, double.NaN, double.NaN, double.NaN, double.NaN };

        private void LegionSectionTab_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateSegmentLabels(LegionSectionTabs);
            // Fires once from InitializeComponent (IsSelected="True") before the containers exist.
            if (LegionDeviceSection == null) return;
            int index = LegionSectionTabs.SelectedIndex;
            // The sub-sections share LegionScrollViewer: remember each one's offset.
            if (e.RemovedItems.Count > 0)
            {
                legionSectionOffsets[LegionSectionTabs.Items.IndexOf(e.RemovedItems[0])] = LegionScrollViewer.VerticalOffset;
            }
            var sections = LegionSections;
            for (int i = 0; i < sections.Length; i++)
            {
                sections[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
            }
            if (index >= 0)
            {
                // A section seen for the first time starts at the sub-tab strip (or higher, if the strip is
                // still on screen), not at the top of the Legion tab.
                double tabsTop = LegionSectionTabs.TransformToVisual((UIElement)LegionScrollViewer.Content).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
                double target = double.IsNaN(legionSectionOffsets[index])
                    ? Math.Min(LegionScrollViewer.VerticalOffset, tabsTop)
                    : legionSectionOffsets[index];
                // Wait for the new section's layout, or the offset is clamped to the old extent.
                var ignore = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low,
                    () => LegionScrollViewer.ChangeView(null, target, null, true));
            }
            if (index >= 0) PlayTabEntrance(sections[index], SelectionDirection(LegionSectionTabs, e));
        }

        /// <summary>Selects the Legion sub-section that contains <paramref name="section"/>.</summary>
        internal void ShowLegionSection(UIElement section)
        {
            int index = Array.IndexOf(LegionSections, section);
            if (index >= 0) LegionSectionTabs.SelectedIndex = index;
        }

        /// <summary>LB/RB: previous/next Legion sub-section, wrapping around.</summary>
        private void CycleLegionSection(int delta)
        {
            int count = LegionSectionTabs.Items.Count;
            LegionSectionTabs.SelectedIndex = (LegionSectionTabs.SelectedIndex + delta + count) % count;
        }
    }
}
