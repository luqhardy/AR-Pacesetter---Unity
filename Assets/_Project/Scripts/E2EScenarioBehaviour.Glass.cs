#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: ARグラス: 首振り(頭の向き)とグラス出力中の走行の終わり。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{
    /// <summary>
    /// 首振り(タスク表 ARグラス「首を振り向けた時に想定する場所を走る」)。本走行の外で行う —
    /// 走行中に止まって待つと、後の「走行中のシンクロ率」の検査がその分だけ下がる(2026-10-19 に 32% → 26% で落ちた)
    /// </summary>
    private IEnumerator RunHeadTurnTest()
    {
        var deviceBridge = FindFirstObjectByType<DeviceManagerBridge>(FindObjectsInactive.Include);
        var glassRig = FindFirstObjectByType<GlassViewRig>(FindObjectsInactive.Include);
        if (deviceBridge == null || glassRig == null) yield break;

        deviceBridge.OnSwiftCommand(
            "{\"command\":\"ConnectXREAL\",\"pixelWidth\":1920,\"pixelHeight\":1080,\"refreshHz\":60}");
        yield return null;
        Check(glassRig.IsGlassOutputActive, "head: glass output is on for the head-turn checks");

        // 頭マウント(既定): AirPods の向きは足さない — ARKitカメラの向きに首振りが含まれている
        deviceBridge.OnSwiftCommand("{\"command\":\"UpdateHeadYaw\",\"yaw\":100}");
        yield return null;
        deviceBridge.OnSwiftCommand("{\"command\":\"UpdateHeadYaw\",\"yaw\":130}");
        yield return null;
        Check(glassRig.OrientationSource == HeadOrientationSource.HeadMountedCamera
              && Mathf.Abs(glassRig.AppliedHeadYawDegrees) < 0.01f,
            $"head: a head-mounted camera ignores AirPods yaw ({glassRig.AppliedHeadYawDegrees:F1}°)");

        // 開発者モード「頭の向き: グラスのIMU」: 頭マウントでも外部IMUのヨーで描画を回す
        deviceBridge.OnSwiftCommand("{\"command\":\"SetHeadYawSource\",\"source\":\"glassImu\"}");
        deviceBridge.OnSwiftCommand("{\"command\":\"UpdateHeadYaw\",\"yaw\":100}");
        yield return null;
        Check(glassRig.IsHeadYawFromImu && Mathf.Abs(glassRig.AppliedHeadYawDegrees) < 0.5f,
            $"head-source: with the IMU selected, the first sample is taken as straight ahead ({glassRig.AppliedHeadYawDegrees:F1}°)");
        deviceBridge.OnSwiftCommand("{\"command\":\"UpdateHeadYaw\",\"yaw\":130}");
        yield return null;
        Check(glassRig.OrientationSource == HeadOrientationSource.HeadMountedCamera
              && Mathf.Abs(glassRig.AppliedHeadYawDegrees - 30f) < 2f,
            $"head-source: the IMU yaw turns the head-mounted view ({glassRig.AppliedHeadYawDegrees:F1}°)");
        if (glassRig.OutputCamera != null && Camera.main != null)
        {
            float yawGap = Mathf.DeltaAngle(Camera.main.transform.eulerAngles.y, glassRig.OutputCamera.transform.eulerAngles.y);
            float pitchGap = Mathf.DeltaAngle(Camera.main.transform.eulerAngles.x, glassRig.OutputCamera.transform.eulerAngles.x);
            Check(Mathf.Abs(yawGap - 30f) < 2f && Mathf.Abs(pitchGap) < 0.5f,
                $"head-source: only the yaw comes from the IMU; pitch stays with the ARKit camera (yaw {yawGap:F1}°, pitch {pitchGap:F1}°)");
        }
        deviceBridge.OnSwiftCommand("{\"command\":\"SetHeadYawSource\",\"source\":\"phone\"}");
        deviceBridge.OnSwiftCommand("{\"command\":\"UpdateHeadYaw\",\"yaw\":160}");
        yield return null;
        Check(!glassRig.IsHeadYawFromImu && Mathf.Abs(glassRig.AppliedHeadYawDegrees) < 0.01f,
            $"head-source: switching back to the phone drops the IMU yaw at once ({glassRig.AppliedHeadYawDegrees:F1}°)");

        // 頭を向けた先を描く: ヨーとピッチは ARKitカメラのまま、ロールだけ足さない
        Camera headCamera = Camera.main;
        if (headCamera != null && glassRig.OutputCamera != null)
        {
            Quaternion savedHead = headCamera.transform.rotation;
            Quaternion headPose = Quaternion.Euler(10f, 40f, 25f);
            headCamera.transform.rotation = headPose;
            yield return null;
            Transform view = glassRig.OutputCamera.transform;
            float viewError = Vector3.Angle(view.forward, headPose * Vector3.forward);
            Check(viewError < 0.5f,
                $"head: the glass view follows the head-mounted camera's yaw and pitch ({viewError:F1}° off)");
            Check(Mathf.Abs(glassRig.AppliedDownPitchDegrees - 10f) < 0.5f,
                $"head: the view pitch is the real head pitch ({glassRig.AppliedDownPitchDegrees:F1}°)");
            Check(Mathf.Abs(view.right.y) < 0.01f, "head: head roll is not added to the view");
            headCamera.transform.rotation = savedHead;
            yield return null;
        }

        // 以下は胸マウントの経路
        glassRig.SetCameraMount(CameraMount.Chest);
        yield return WaitScaled(HeadPoseMath.DefaultHeadYawMaxAgeSeconds + 0.2f);
        Check(glassRig.AppliedDownPitchDegrees > 1f && glassRig.AppliedDownPitchDegrees <= 15f,
            $"head: a chest mount pitches the view down to fit the avatar ({glassRig.AppliedDownPitchDegrees:F1}°)");

        // 首振り(タスク表 ARグラス「首を振り向けた時に想定する場所を走る」): AirPods の頭の向きを
        // 進行方向との差にして描画の向きへ足す。最初のサンプルを「まっすぐ前」とみなす
        deviceBridge.OnSwiftCommand("{\"command\":\"UpdateHeadYaw\",\"yaw\":100}");
        yield return null;
        Check(Mathf.Abs(glassRig.AppliedHeadYawDegrees) < 0.5f,
            $"head: the first AirPods sample is taken as looking straight ahead ({glassRig.AppliedHeadYawDegrees:F1}°)");
        deviceBridge.OnSwiftCommand("{\"command\":\"UpdateHeadYaw\",\"yaw\":130}");
        yield return null;
        Check(Mathf.Abs(glassRig.AppliedHeadYawDegrees - 30f) < 2f,
            $"head: turning the head 30° right turns the glass view with it ({glassRig.AppliedHeadYawDegrees:F1}°)");

        // 挿し直したら「まっすぐ前」を取り直す。AirPods が送り続けている間に抜き挿しすると、
        // 以前は切断前の基準を引きずり、進行方向が変わっていれば最大90°ずれた向きから始まった
        deviceBridge.OnSwiftCommand("{\"command\":\"DisconnectXREAL\"}");
        yield return null;
        deviceBridge.OnSwiftCommand("{\"command\":\"UpdateHeadYaw\",\"yaw\":130}");
        deviceBridge.OnSwiftCommand(
            "{\"command\":\"ConnectXREAL\",\"pixelWidth\":1920,\"pixelHeight\":1080,\"refreshHz\":60}");
        yield return null;
        Check(glassRig.IsGlassOutputActive && Mathf.Abs(glassRig.AppliedHeadYawDegrees) < 0.5f,
            $"head: reconnecting the glasses takes a fresh straight-ahead baseline ({glassRig.AppliedHeadYawDegrees:F1}°)");
        yield return WaitScaled(HeadPoseMath.DefaultHeadYawMaxAgeSeconds + 0.2f);
        Check(Mathf.Abs(glassRig.AppliedHeadYawDegrees) < 0.01f,
            "head: the view falls back to the travel heading when AirPods stop sending");
        glassRig.SetCameraMount(CameraMount.Head);

        deviceBridge.OnSwiftCommand("{\"command\":\"DisconnectXREAL\"}");
        yield return null;
        // 切断はスタンバイへ遷移させるため、後続シナリオのために通常へ戻す
        var fsm = FindFirstObjectByType<GameStateController>(FindObjectsInactive.Include);
        if (fsm != null) fsm.TransitionToState(GameStateController.ARVisionState.Normal);
        yield return null;
    }

    private IEnumerator RunGlassFinishTest(ARSessionManagerBridge bridge, PeripheralHUDManager hud)
    {
        var card = FindFirstObjectByType<GlassRunSummaryCard>(FindObjectsInactive.Include);
        var device = FindFirstObjectByType<DeviceManagerBridge>(FindObjectsInactive.Include);
        Check(card != null, "glass-finish: GlassRunSummaryCard auto-created by bootstrap");
        if (card == null || device == null) yield break;

        // 走行中のものがあれば閉じてから、グラスへ出した新しい走行を始めて終える
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        bridge.OnSwiftCommand("{\"command\":\"StartSession\",\"targetPaceKmH\":10.0,\"distanceKm\":5.0," +
                              "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0}");
        yield return WaitScaled(0.3f);
        Check(!card.IsCardVisible && !card.IsGlassDisplayOff, "glass-finish: no card while running");
        device.OnSwiftCommand("{\"command\":\"ConnectXREAL\",\"pixelWidth\":1920,\"pixelHeight\":1080,\"refreshHz\":60}");
        yield return null;
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return null;
        Check(!card.IsCardVisible, "glass-finish: the card waits for the avatar's farewell");

        yield return WaitScaled(GlassRunSummaryCard.FarewellSeconds + 0.6f);
        Check(card.IsCardVisible,
              $"glass-finish: a summary card appears after the farewell ({card.LastRankText} / {card.LastBodyText.Replace('\n', ' ')})");
        Check(card.LastBodyText.Contains("%") && card.LastBodyText.Contains("km") && card.LastRankText.Length > 0,
              "glass-finish: the card shows the rank, sync, distance and time");

        yield return WaitScaled(GlassRunSummaryCard.CardSeconds + 0.5f);
        Check(!card.IsCardVisible && card.IsGlassDisplayOff && (hud == null || !hud.IsHudVisible),
              "glass-finish: the card and the HUD turn off afterwards (details on the iPhone)");

        device.OnSwiftCommand("{\"command\":\"DisconnectXREAL\"}");
        yield return null;
        // 切断はスタンバイへ遷移させるため、後続シナリオのために通常へ戻す
        var fsm = FindFirstObjectByType<GameStateController>(FindObjectsInactive.Include);
        if (fsm != null) fsm.TransitionToState(GameStateController.ARVisionState.Normal);
        yield return null;
    }
}
#endif
