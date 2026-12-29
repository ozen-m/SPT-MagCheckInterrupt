using System;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.Injection;
using MagCheckInterrupt.External;
using MagCheckInterrupt.Patches;
using MagCheckInterrupt.Utils;
using UnityEngine;

namespace MagCheckInterrupt.Components;

public class MagCheckReloadOperation : UtilityOperation
{
    public MagCheckReloadOperation(IntPtr pointer)
        : base(pointer) { }

    private bool _inCheckAnimation;
    private bool _reloadCalled;
    private RemoveSuboperation _swapRemoveSuboperation;
    private AmmoDetailsState _ammoDetailsState = AmmoDetailsState.NotShown;

    #region Slow Down Animation Fields
    private float _currentSpeed = 1f;
    private float _targetSpeed = 1f;
    private SpeedState _animSpeedState = SpeedState.Normal;
    #endregion

    protected MagCheckReloadOperation(IntPtr pointer, FirearmController controller)
        : base(pointer)
    {
        ClassInjector.DerivedConstructorBody(this);
        ClassInjector.InvokeBaseConstructor<UtilityOperation>(this, controller);
    }

    public MagCheckReloadOperation(FirearmController controller)
        : this(ClassInjector.DerivedConstructorPointer<MagCheckReloadOperation>(), controller) { }

#if DEBUG
    public new void Start(EUtilityType utilityType)
    {
        base.Start(utilityType);

        L.Debug("MagCheckReloadOperation::Start");
        PlayerStateDebug.Instance.SetPlayer(Player);
    }
#endif

    public override void Update(float deltaTime)
    {
        // Some weapons don't immediately start with the check animation
        if (!_inCheckAnimation)
        {
            _inCheckAnimation = FirearmsAnimator.IsMagazineCheckAnimation();
            return;
        }

        var normalizedTime = FirearmsAnimator.GetHandsNormalizedTime();

        if (Player.FirstPersonPointOfView)
        {
            switch (_ammoDetailsState)
            {
                case AmmoDetailsState.NotShown when normalizedTime >= ConfigUtil.ReloadWindowStart.Value:
                    // Show ammo details at the start of the reload window
                    AnimationUtil.ShowAmmoDetails(Controller);
                    _ammoDetailsState = AmmoDetailsState.Shown;
                    break;
                case AmmoDetailsState.Shown when normalizedTime >= ConfigUtil.ReloadWindowEnd.Value:
                    if (ConfigUtil.FloatingAmmoDetails.Value)
                    {
                        // Hide only when using floating panel
                        FloatingPanelController.Instance.Hide();
                    }
                    _ammoDetailsState = AmmoDetailsState.Hidden;
                    break;
            }
        }

        if (!ConfigUtil.SlowAnimation.Value)
        {
            return;
        }

        switch (_animSpeedState)
        {
            case SpeedState.Normal when normalizedTime > ConfigUtil.SlowAnimationStart.Value:
                _targetSpeed = ConfigUtil.SlowPercentage.Value;
                _animSpeedState = SpeedState.Slowed;
                break;
            case SpeedState.Slowed when normalizedTime >= ConfigUtil.SlowAnimationEnd.Value:
                RestoreSpeed();
                break;
        }

        // Smoothing
        _currentSpeed = Mathf.MoveTowards(_currentSpeed, _targetSpeed, ConfigUtil.SlowSmoothing.Value * deltaTime);
        FirearmsAnimator.SetAnimationSpeed(_currentSpeed); // Set every frame okay?
    }

    public override void Reset()
    {
        _inCheckAnimation = false;
        _reloadCalled = false;
        _swapRemoveSuboperation = null;
        _ammoDetailsState = AmmoDetailsState.NotShown;
        _currentSpeed = 1f;
        _targetSpeed = 1f;
        _animSpeedState = SpeedState.Normal;
        _reloadFixed = false;
        _inInventory = false;
        base.Reset();
    }

    public override void OnUtilityOperationStartEvent()
    {
        base.OnUtilityOperationStartEvent();

        if (!Player.FirstPersonPointOfView || ConfigUtil.ReloadMode.Value != KeybindsUtil.EReloadMode.Press)
        {
            return;
        }

        if (KeybindsUtil.AreCheckAndReloadKeysConflicting())
        {
            ReloadConflictPatch.SkipReload();
        }
    }

    public override bool CanStartReload(bool checkWeaponMalfunctions = true)
    {
        if (!_inCheckAnimation)
        {
            return false;
        }

        var normalizedTime = FirearmsAnimator.GetHandsNormalizedTime();
        return normalizedTime > ConfigUtil.ReloadWindowStart.Value && normalizedTime < ConfigUtil.ReloadWindowEnd.Value;
    }

    /// <summary>
    /// Based on <see cref="Idling.ReloadMag"/>
    /// </summary>
    public override void ReloadMag(Magazine magazine, ItemAddress itemAddress, Callback finishCallback, Callback startCallback)
    {
        L.Debug("MagCheckReloadOperation::ReloadMag");
        FirearmsAnimator.SetAnimationSpeed(1f);

        DisableAimingOnReload();
        SetTriggerPressed(false);
        var reloadResult = ReloadExternalMagResult.Run(
            Player.InventoryController,
            Weapon,
            magazine,
            false,
            Weapon.MalfState.IsKnownMalfunction(Player.RaidId),
            itemAddress
        );
        if (reloadResult.Failed)
        {
            L.Error($"MagCheckReloadOperation::ReloadMag Failed to reload. Error: {reloadResult.Error}");
            finishCallback?.Invoke(reloadResult);
            return;
        }

        this.TransitionToReload(false, false);
        State = EOperationState.Finished;
        Controller.InitiateOperation<ReloadExternalMagOperation>().Start(reloadResult.Value, finishCallback);
        startCallback?.Succeed();
    }

    /// <summary>
    /// Based on <see cref="Idling.QuickReloadMag"/>
    /// </summary>
    public override void QuickReloadMag(Magazine magazine, Callback finishCallback, Callback startCallback)
    {
        L.Debug("MagCheckReloadOperation::QuickReloadMag");
        FirearmsAnimator.SetAnimationSpeed(1f);

        DisableAimingOnReload();
        SetTriggerPressed(false);
        var reloadResult = ReloadExternalMagResult.Run(
            Player.InventoryController,
            Weapon,
            magazine,
            true,
            Weapon.MalfState.IsKnownMalfunction(Player.RaidId),
            null
        );
        if (reloadResult.Failed)
        {
            L.Error($"MagCheckReloadOperation::QuickReloadMag Failed to reload. Error: {reloadResult.Error}");
            finishCallback?.Invoke(reloadResult);
            return;
        }

        this.TransitionToReload(true, false);
        State = EOperationState.Finished;
        Controller.InitiateOperation<ReloadExternalMagOperation>().Start(reloadResult.Value, finishCallback);
        startCallback?.Succeed();
    }

    /// <summary>
    /// UI Fixes' reload in place feature uses a SwapOperation.
    /// This override handles that swap.
    ///
    /// Flow is RemoveSuboperation -> AddSuboperation (1) -> AddSuboperation (2).
    /// </summary>
    public override void Execute(IInventoryOperation operation, Callback callback)
    {
        if (operation is not IOneItemOperation { Item1: Magazine } oneItemOperation)
        {
            base.Execute(operation, callback);
            return;
        }

        // AddSuboperation (2) - Insert magazine operation
        if (oneItemOperation.To1 is not null && oneItemOperation.To1.IsChildOf(Weapon))
        {
            L.Debug("MagCheckReloadOperation::Execute Insert mag operation");
            FirearmsAnimator.SetAnimationSpeed(1f);

            if (_swapRemoveSuboperation is null)
            {
                // Should not be null at this point, rollback the swap operation
                L.Error("MagCheckReloadOperation::Execute Something unexpected happened while swapping magazines!");
                callback.Fail("Remove magazine operation is missing during execution of swap reload");
                return;
            }

            State = EOperationState.Finished;
            Controller
                .InitiateOperation<SwapReloadOperation>()
                .Start((Magazine)_swapRemoveSuboperation._item, (Slot)_swapRemoveSuboperation._from.Container, callback);
            return;
        }

        // RemoveSubOperation - Remove magazine operation
        if (
            oneItemOperation.From1 is not null
            && oneItemOperation.From1.IsChildOf(Weapon)
            && oneItemOperation is RemoveSuboperation removeOp
        )
        {
            L.Debug("MagCheckReloadOperation::Execute Remove mag operation...skipped");
            _swapRemoveSuboperation = removeOp;
            callback.Succeed();
            return;
        }

        // AddSuboperation (1) - Add previous magazine to rig
        callback.Succeed();
    }

    public override void SetInventoryOpened(bool opened)
    {
        Controller.InventoryOpened = opened;
        FirearmsAnimator.SetInventory(opened);
    }

    public override void SetTriggerPressed(bool pressed)
    {
        if (!pressed)
        {
            return;
        }
        if (!ConfigUtil.SlowAnimation.Value)
        {
            return;
        }
        if (_animSpeedState == SpeedState.Restored)
        {
            return;
        }

        RestoreSpeed();

        if (FikaHandler.IsPresent)
        {
            FikaHandler.SendTriggerPressedPacket();
        }
    }

    public override void FastForward()
    {
        // Fika runs FastForward before calling ReloadMag,
        // so we need a packet to set _reloadCalled or else it finishes this operation and ReloadMag won't be called.
        L.Debug("MagCheckReloadOperation::FastForward");
        if (_reloadCalled)
        {
            L.Debug("MagCheckReloadOperation::FastForward Skipped FastForward");
            return;
        }

        FirearmsAnimator.SetAnimationSpeed(1f);
        State = EOperationState.Ready;
        OnIdleStartEvent();
    }

    public override void OnIdleStartEvent()
    {
        L.Debug("MagCheckReloadOperation::OnIdleStartEvent");

        base.OnIdleStartEvent();

        if (!Player.FirstPersonPointOfView)
        {
            return;
        }

        AnimationUtil.HideAmmoDetails();

        if (ConfigUtil.ReloadMode.Value != KeybindsUtil.EReloadMode.Release)
        {
            return;
        }

        if (KeybindsUtil.AreCheckAndReloadKeysConflicting())
        {
            ReloadConflictPatch.SkipReload();
        }
    }

    public override void OnEnd()
    {
        base.OnEnd();

        if (!_inCheckAnimation)
        {
            // Magazine check hash was not recognized
            L.Error($"Unrecognized magazine check hash for weapon: {Weapon.ToFullString()}");
            AmmoDetailsPatch.ShowLastAmmoDetails();
        }
    }

    public void RestoreSpeed()
    {
        _targetSpeed = 1f;
        _animSpeedState = SpeedState.Restored;
    }

    public void SetReloadCalled()
    {
        _reloadCalled = true;
    }

    private enum SpeedState
    {
        Normal,
        Slowed,
        Restored,
    }

    private enum AmmoDetailsState
    {
        NotShown,
        Shown,
        Hidden,
    }
}
