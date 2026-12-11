using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using MagCheckInterrupt.Components;
using MagCheckInterrupt.External;
using MagCheckInterrupt.Utils;
using SPTushonka.Reflection.Patching;

namespace MagCheckInterrupt.Patches;

/// <summary>
/// This patch replaces mag check <see cref="UtilityOperation"/> with <see cref="MagCheckReloadOperation"/>.
/// </summary>
public class RunUtilityOpPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return typeof(Idling).GetMethod(nameof(Idling.RunUtilityOperation));
    }

    [PatchPrefix]
    public static bool Prefix(Idling __instance, UtilityOperation.EUtilityType utilityType)
    {
        if (
            utilityType != UtilityOperation.EUtilityType.CheckMagazine
            || __instance.Player.IsAI
            || FikaHandler.IsObservedAI(__instance.Player)
        )
        {
            return true;
        }

        if (!WeaponUsesExternalMag(__instance.Weapon))
        {
            // Show ammo details since we skip it through `AmmoDetailsPatch`
            if (__instance.Player.FirstPersonPointOfView)
            {
                AmmoDetailsPatch.ShowLastAmmoDetails();
            }

            return true;
        }

        L.Debug("RunUtilityOpPatch::Prefix Initiate MagCheckReloadOperation");

        __instance.Player.BodyAnimatorCommon.SetFloat(PlayerAnimator.RELOAD_FLOAT_PARAM_HASH, 1f);
        __instance.State = EOperationState.Finished;
        __instance.Controller.InitiateOperation<MagCheckReloadOperation>().Start(utilityType);
        return false;
    }

    private static bool WeaponUsesExternalMag(Weapon weapon)
    {
        return weapon.ReloadMode == Weapon.EReloadMode.ExternalMagazine
            || weapon.ReloadMode == Weapon.EReloadMode.ExternalMagazineWithInternalReloadSupport;
    }
}
