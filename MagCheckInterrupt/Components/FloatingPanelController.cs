using System;
using Comfort.Common;
using EFT;
using EFT.CameraControl;
using EFT.UI;
using Il2CppSystem.Threading.Tasks;
using MagCheckInterrupt.Patches;
using MagCheckInterrupt.Utils;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace MagCheckInterrupt.Components;

public class FloatingPanelController : MonoBehaviour
{
    public FloatingPanelController(IntPtr pointer)
        : base(pointer) { }

    private AmmoCountPanel _panel;
    private Transform _panelTransform;
    private Transform _magazineTransform;
    private Transform _cameraTransform;
    private Il2CppSystem.Action<Task> _onFinish;

    public static FloatingPanelController Instance
    {
        get
        {
            if (field == null)
            {
                field = Create();
            }

            return field;
        }
    }

    public static FloatingPanelController Create()
    {
        var localPlayer = GamePlayerOwner.MyPlayer.gameObject;
        var controllerObject = new GameObject(nameof(FloatingPanelController));
        controllerObject.transform.SetParent(localPlayer.transform);

        var canvasObject = new GameObject(nameof(Canvas), typeof(RectTransform).ToIl2Cpp(), typeof(Canvas).ToIl2Cpp());
        canvasObject.transform.SetParent(controllerObject.transform, false);

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = CameraManager.Instance.Camera;

        var canvasTransform = canvas.transform;
        canvasTransform.localScale = Vector3.one * 0.000375f;

        var ammoPanel = Singleton<CommonUI>.Instance.EftBattleUIScreen._ammoCountPanel;
        var panel = Instantiate(ammoPanel, canvasTransform, false);

        var panelTransform = panel.transform;
        panelTransform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        panelTransform.localScale = Vector3.one;

        var controller = controllerObject.AddComponent<FloatingPanelController>();
        controller._panelTransform = panelTransform;
        controller._panel = panel;
        controller._cameraTransform = CameraManager.Instance.Camera.transform;
        controller._onFinish = new Action<Task>(controller.AnimationFinished); // Cache the action
        controller.gameObject.SetActive(false);

        return controller;
    }

    public void LateUpdate()
    {
        _panelTransform.localScale = Vector3.one * ConfigUtil.Scale.Value;
        _panelTransform.SetPositionAndRotation(
            _magazineTransform.position
                + (_magazineTransform.right * ConfigUtil.OffsetPosX.Value)
                + (_magazineTransform.up * ConfigUtil.OffsetPosY.Value)
                + (_magazineTransform.forward * ConfigUtil.OffsetPosZ.Value),
            Quaternion.LookRotation(_magazineTransform.position - _cameraTransform.position, _cameraTransform.up)
        );
    }

    public void ShowAmmoDetails(FirearmController controller)
    {
        var magazine = controller.GunBaseTransform.GetComponentInChildren<MagazineInHandsVisualController>();
        if (magazine == null)
        {
            L.Warning("Could not find magazine!");
            AmmoDetailsPatch.ShowLastAmmoDetails();
            return;
        }

        _magazineTransform = magazine.transform;

        var ammoDetails = AmmoDetailsPatch.GetLastAmmoDetails();
        var message = ammoDetails.FoldingMechanimWeapon
            ? AmmoCountPanel.GetAmmoCountByLevelForFoldingMechanismWeapon(ammoDetails.AmmoCount, ammoDetails.MaxAmmoCount)
            : AmmoCountPanel.GetAmmoCountByLevel(ammoDetails.AmmoCount, ammoDetails.MaxAmmoCount, ammoDetails.Mastering);

        gameObject.SetActive(true);
        Show(message, ammoDetails.Details);
    }

    public void Show(string message, string details = null)
    {
        _panel.ShowGameObject();
        if (_panel._animation == null)
        {
            _panel._animation = _panel.gameObject.GetComponent<BattleUIComponentAnimation>();
        }
        _panel._ammoCount.text = message;
        _panel._ammoDetails.gameObject.SetActive(details != null);
        _panel._ammoDetails.text = details;
        _ = _panel._animation.Show(false);
    }

    public void Hide()
    {
        if (_panel._animation == null)
        {
            return;
        }
        _ = _panel._animation.Hide().ContinueWith(_onFinish, TaskScheduler.Current);
    }

    private void AnimationFinished(Task _)
    {
        gameObject.SetActive(false);
        _magazineTransform = null;
    }
}
