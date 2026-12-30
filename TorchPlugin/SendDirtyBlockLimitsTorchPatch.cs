using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Sandbox.Game.Multiplayer;
using Shared.Logging;
using Shared.Patches;
using Shared.Plugin;
using Torch.Managers.PatchManager;
using Torch.Managers.PatchManager.MSIL;

namespace TorchPlugin
{
    /// <summary>
    /// Throttles MyPlayerCollection.SendDirtyBlockLimits through Torch's PatchManager.
    ///
    /// Harmony and Torch both overwrite the entry point of the method, so only the last one to patch it has any
    /// effect. Going through Torch combines the throttle with the patches of other Torch plugins (Profiler).
    ///
    /// This is a transpiler, because a Torch prefix returning false skips the prefixes after it, but no suffixes.
    /// That would unbalance start/stop pairs. PatchPriority can't solve it: Torch's sorting throws an exception
    /// if a prefix added later has to be moved ahead.
    /// </summary>
    internal static class SendDirtyBlockLimitsTorchPatch
    {
        private static PatchManager patchManager;
        private static PatchContext context;

        public static void Apply(PatchManager manager, IPluginLogger log)
        {
            try
            {
                var target = AccessTools.DeclaredMethod(typeof(MyPlayerCollection), nameof(MyPlayerCollection.SendDirtyBlockLimits));
                var transpiler = AccessTools.DeclaredMethod(typeof(SendDirtyBlockLimitsTorchPatch), nameof(Transpiler));

                patchManager = manager;
                context = manager.AcquireContext();
                context.GetPattern(target).Transpilers.Add(transpiler);
                manager.Commit();

                var config = Common.Config;
                log.Info($"Block limit sync throttle is applied via Torch PatchManager (Enabled={config.Enabled}, FixBlockLimit={config.FixBlockLimit})");
            }
            catch (Exception e)
            {
                log.Critical(e, "Block limit sync throttle is NOT applied");
                Remove(log);
            }
        }

        public static void Remove(IPluginLogger log)
        {
            if (context == null)
                return;

            try
            {
                patchManager.FreeContext(context);
                patchManager.Commit();
            }
            catch (Exception e)
            {
                log.Critical(e, "Failed to remove the block limit sync throttle");
            }

            context = null;
        }

        private static IEnumerable<MsilInstruction> Transpiler(IEnumerable<MsilInstruction> instructions)
        {
            MethodInfo shouldRun = AccessTools.DeclaredMethod(typeof(MyPlayerCollectionPatch), nameof(MyPlayerCollectionPatch.SendDirtyBlockLimitsPrefix));
            var runOriginal = new MsilLabel();

            yield return new MsilInstruction(OpCodes.Call).InlineValue(shouldRun);
            yield return new MsilInstruction(OpCodes.Brtrue).InlineTarget(runOriginal);
            // Torch replaces this with a jump to the suffixes
            yield return new MsilInstruction(OpCodes.Ret);
            yield return new MsilInstruction(OpCodes.Nop).LabelWith(runOriginal);

            foreach (var instruction in instructions)
                yield return instruction;
        }
    }
}
