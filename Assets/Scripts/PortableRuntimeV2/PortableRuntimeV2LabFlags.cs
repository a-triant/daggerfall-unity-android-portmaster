// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Lab isolation switches for the dungeon FPS work. Every one of them is
    /// dormant unless the launcher exports the variable, and each removes one
    /// cost source so a single run can attribute the frame time:
    ///
    ///   DFU_INTERIOR_LIGHTS_OFF=1   no interior point lights at all
    ///   DFU_INTERIOR_LIGHT_ANIM=0   lights kept, per-frame intensity animation off
    ///   DFU_BILLBOARDS_OFF=1        no billboard renderers (alpha fire, props)
    ///
    /// Values are read once per process, so a change needs a relaunch.
    /// </summary>
    internal static class PortableRuntimeV2LabFlags
    {
        private static int billboardsOff = -1;
        private static int interiorLightsOff = -1;

        /// <summary>
        /// True when the interior light rig must be instantiated dark. The rig
        /// is a set of directional lights with no DaggerfallLight component, so
        /// DaggerfallLight.InteriorLight cannot switch them off.
        /// </summary>
        internal static bool InteriorLightsOff
        {
            get
            {
                if (interiorLightsOff < 0)
                    interiorLightsOff = System.Environment.GetEnvironmentVariable("DFU_INTERIOR_LIGHTS_OFF") == "1" ? 1 : 0;
                return interiorLightsOff == 1;
            }
        }

        /// <summary>True when billboard renderers must stay disabled.</summary>
        internal static bool BillboardsOff
        {
            get
            {
                if (billboardsOff < 0)
                    billboardsOff = System.Environment.GetEnvironmentVariable("DFU_BILLBOARDS_OFF") == "1" ? 1 : 0;
                return billboardsOff == 1;
            }
        }
    }
}
