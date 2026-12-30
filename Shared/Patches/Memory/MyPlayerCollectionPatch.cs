using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using Sandbox.Game.Multiplayer;
using Shared.Config;
using Shared.Plugin;

namespace Shared.Patches
{
    // Torch builds apply this through Torch's PatchManager instead, see SendDirtyBlockLimitsTorchPatch
#if !TORCH
    [HarmonyPatch(typeof(MyPlayerCollection))]
#endif
    [SuppressMessage("ReSharper", "UnusedType.Global")]
    [SuppressMessage("ReSharper", "UnusedMember.Global")]
    public static class MyPlayerCollectionPatch
    {
        private static IPluginConfig Config => Common.Config;

#if !TORCH
        [HarmonyPrefix]
        [HarmonyPatch(nameof(MyPlayerCollection.SendDirtyBlockLimits))]
#endif
        public static bool SendDirtyBlockLimitsPrefix()
        {
            if (!Config.Enabled || !Config.FixBlockLimit)
                return true;

            return Common.Plugin.Tick % 180 == 0;
        }
    }
}