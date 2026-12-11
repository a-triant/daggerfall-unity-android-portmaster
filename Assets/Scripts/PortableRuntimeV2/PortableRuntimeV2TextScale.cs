// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Device-tunable text multipliers.
    ///
    /// DFU scales every label independently (TextLabel.TextScale,
    /// ListBox.TextScale, DaggerfallMessageBox.TextScale), but nothing applies
    /// a device-wide factor. This class supplies one global value plus optional
    /// per-area overrides, so a screen that needs more than the rest (the
    /// journal, the talk window prompt) can be raised on its own without
    /// dragging every other window with it.
    ///
    /// DFU_TEXT_SCALE sets the global factor; DFU_TEXT_SCALE_&lt;AREA&gt; overrides
    /// it for one area. Values are read once, so a change needs a relaunch, and
    /// anything below 1 or above the ceiling falls back to the given fallback,
    /// so a bad value cannot make the interface unusable.
    /// </summary>
    internal static class PortableRuntimeV2TextScale
    {
        private const string Variable = "DFU_TEXT_SCALE";
        private const string AreaVariablePrefix = "DFU_TEXT_SCALE_";
        private const float MaxFactor = 2.5f;

        private static float factor = -1f;

        internal static float Factor
        {
            get
            {
                if (factor < 0f)
                    factor = Read(Variable, 1f);
                return factor;
            }
        }

        /// <summary>
        /// Factor for one area, falling back to the global value. Area names are
        /// upper case and become the suffix of the environment variable, e.g.
        /// FactorFor("LOG") reads DFU_TEXT_SCALE_LOG.
        /// </summary>
        internal static float FactorFor(string area)
        {
            if (string.IsNullOrEmpty(area))
                return Factor;
            return Read(AreaVariablePrefix + area.ToUpperInvariant(), Factor);
        }

        /// <summary>True when the operator asked for larger text at all.</summary>
        internal static bool IsEnabled { get { return Factor > 1.0001f; } }

        private static float Read(string variable, float fallback)
        {
            try
            {
                string raw = System.Environment.GetEnvironmentVariable(variable);
                float value;
                if (!string.IsNullOrEmpty(raw) &&
                    float.TryParse(raw, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out value) &&
                    value >= 1f && value <= MaxFactor)
                {
                    return value;
                }
            }
            catch (System.Exception)
            {
            }
            return fallback;
        }
    }
}
