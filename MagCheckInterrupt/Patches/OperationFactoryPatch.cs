using System.Reflection;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;
using MagCheckInterrupt.Components;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace MagCheckInterrupt.Patches;

public class OperationFactoryPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(FirearmController).GetMethod(nameof(FirearmController.GetOperationFactoryDelegates));
    }

    [PatchPostfix]
    public static void Postfix(FirearmController __instance, Dictionary<Type, ItemHandsController.OperationFactoryDelegate> __result)
    {
        __result.TryAdd(
            typeof(MagCheckReloadOperation).ToIl2Cpp(),
            new System.Func<ObjectInHandsOperation>(() => new MagCheckReloadOperation(__instance))
        );
        __result.TryAdd(
            typeof(SwapReloadOperation).ToIl2Cpp(),
            new System.Func<ObjectInHandsOperation>(() => new SwapReloadOperation(__instance))
        );
    }
}
