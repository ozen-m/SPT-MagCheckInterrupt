using System.Reflection;
using EFT;
using EFT.InputSystem;
using HarmonyLib;
using MagCheckInterrupt.Components;
using SPTushonka.Reflection.Patching;

namespace MagCheckInterrupt.Patches;

/// <summary>
/// This patch allows the player to quick reload during a MagCheckReloadOperation
/// </summary>
public class CanQuickReloadPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(FirearmHandsInputTranslator), nameof(FirearmHandsInputTranslator.TranslateCommand));
    }

    [PatchPostfix]
    protected static void Postfix(FirearmHandsInputTranslator __instance, ECommand command)
    {
        if (command != ECommand.QuickReloadWeapon)
        {
            return;
        }

        if (__instance._controller is FirearmController { CurrentOperation: MagCheckReloadOperation })
        {
            __instance.QuickReload();
        }
    }
}
