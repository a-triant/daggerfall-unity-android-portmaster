using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Applies the device text factor to an already-built UI panel.
    ///
    /// The setup wizard and its Advanced settings window are the first screens
    /// on the handheld and their bitmap labels are unreadably small at 640x480.
    /// TextLabel.TextScale is per label, so this walker scales every label,
    /// button, checkbox, slider indicator and list row exactly once per
    /// component.  DFU_TEXT_SCALE_WIZARD raises the default without a rebuild.
    /// </summary>
    internal static class PortableRuntimeV2UiTextScale
    {
        internal const float WizardDefault = 1.3f;
        internal const float AdvancedDefault = 1.25f;

        internal static float WizardFactor
        {
            get
            {
                return Mathf.Max(WizardDefault,
                    PortableRuntimeV2TextScale.FactorFor("WIZARD"));
            }
        }

        internal static float AdvancedFactor
        {
            get
            {
                return Mathf.Max(AdvancedDefault,
                    PortableRuntimeV2TextScale.FactorFor("WIZARD"));
            }
        }

        internal static void Apply(BaseScreenComponent component, float factor,
            HashSet<TextLabel> scaledLabels, HashSet<ListBox> scaledLists)
        {
            if (component == null)
                return;
            TextLabel label = component as TextLabel;
            if (label != null)
            {
                if (scaledLabels.Add(label))
                    label.TextScale = Mathf.Min(2.5f,
                        label.TextScale * factor);
                return;
            }
            // The welcome header keeps its own fixed layout.
            if (component is MultiFormatTextLabel)
                return;
            Button button = component as Button;
            if (button != null)
            {
                Apply(button.Label, factor, scaledLabels, scaledLists);
                return;
            }
            Checkbox checkbox = component as Checkbox;
            if (checkbox != null)
            {
                Apply(checkbox.Label, factor, scaledLabels, scaledLists);
                return;
            }
            ListBox list = component as ListBox;
            if (list != null)
            {
                if (scaledLists.Add(list))
                    list.TextScale = Mathf.Min(2.5f,
                        list.TextScale * factor);
                foreach (ListBox.ListItem item in list.ListItems)
                    Apply(item.textLabel, factor, scaledLabels, scaledLists);
                return;
            }
            HorizontalSlider slider = component as HorizontalSlider;
            if (slider != null)
            {
                Apply(slider.Indicator, factor, scaledLabels, scaledLists);
                return;
            }
            Panel panel = component as Panel;
            if (panel != null)
            {
                foreach (BaseScreenComponent child in panel.Components)
                    Apply(child, factor, scaledLabels, scaledLists);
            }
        }
    }
}
