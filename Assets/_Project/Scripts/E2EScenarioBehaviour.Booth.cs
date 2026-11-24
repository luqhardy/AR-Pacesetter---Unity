#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: 展示ブースの体験モード(Kobe Calling)。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{
    // ════════════════════════════════════════════════════════════════════════
    // 展示ブースの体験モード: 台本の見せ場が本番の経路で起き、何も保存されないこと
    // ════════════════════════════════════════════════════════════════════════
    private IEnumerator RunBoothDemoTest(ARSessionManagerBridge bridge, AvatarEngine engine,
                                         GameStateController fsm, PeripheralHUDManager hud)
    {
        var demo = FindFirstObjectByType<BoothDemoController>(FindObjectsInactive.Include);
        Check(demo != null, "booth: BoothDemoController auto-created by bootstrap");
        if (demo == null || fsm == null) yield break;

        var gps = FindFirstObjectByType<GpsSignalMonitor>(FindObjectsInactive.Include);
        var visuals = FindFirstObjectByType<AvatarVisualsAndActions>(FindObjectsInactive.Include);
        var aura = FindFirstObjectByType<AvatarAuraEffect>(FindObjectsInactive.Include);
        var telemetry = FindFirstObjectByType<RunTelemetryLogger>(FindObjectsInactive.Include);
        Transform cam = _cameraMover.GetComponentInChildren<Camera>().transform;

        // 前の手順の走行が残っていれば締める(利用者の走行中は体験モードを開始しない仕様)
        if (engine.HasStarted && !engine.IsSessionEnded)
        {
            bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
            yield return WaitScaled(0.3f);
        }

        int historyBefore = SessionDataStore.LoadAllSessions().Count;
        int resultsBefore = bridge.SessionResultSendCount;
        int csvBefore = CountRunLogs();
        bool gpsHandlingBefore = gps != null && gps.AutoLostHandlingEnabled;

        // ブースは実物のグラスで体験する。グラスの視点(GlassViewRig)で向き・俯角を確かめる
        var glassRig = FindFirstObjectByType<GlassViewRig>(FindObjectsInactive.Include);
        var device = FindFirstObjectByType<DeviceManagerBridge>(FindObjectsInactive.Include);
        if (device != null)
            device.OnSwiftCommand("{\"command\":\"ConnectXREAL\",\"pixelWidth\":1920,\"pixelHeight\":1080,\"refreshHz\":60}");

        // ── 立ったまま: Swift と同じ入口から起動 ──
        bridge.OnSwiftCommand("{\"command\":\"StartBoothDemo\",\"mode\":\"standing\"}");
        yield return null;
        Check(demo.IsRunning && demo.CurrentMode == BoothDemoController.Mode.Standing,
              "booth: StartBoothDemo starts the standing script");
        Check(bridge.IsPresentationSession, "booth: the session is marked as a demo");
        StartCoroutine(WatchBoothVisibility(demo, engine, fsm));

        yield return WaitForDemoTime(demo, 5f);
        Check(engine.IsRunMotionActive, "booth: countdown completed and the avatar is running");
        Check(telemetry == null || !telemetry.IsLogging, "booth: no CSV is written for a demo run");
        Check(visuals == null || visuals.PaceColorState == "Just",
              $"booth: on-pace beat is green ({(visuals != null ? visuals.PaceColorState : "-")})");
        Check(gps == null || !gps.AutoLostHandlingEnabled,
              "booth: GPS-loss handling is off for the whole standing demo (the avatar never fades)");
        Check(gps == null || !gps.IsMonitoring,
              "booth: no fake GPS fixes are sent (a synthetic 'north' fix could steer the view direction)");
        float boothHeight = BoothDemoScript.AvatarHeightCm / 100f;
        Check(Mathf.Abs(engine.MeasuredAvatarHeightMeters - boothHeight) < 0.08f,
              $"booth: the avatar is {boothHeight:F2}m tall so head-to-feet fits the glasses at 3m " +
              $"({engine.MeasuredAvatarHeightMeters:F2}m)");
        bool glassActive = glassRig != null && glassRig.IsGlassOutputActive && glassRig.OutputCamera != null;
        Check(glassActive, "booth: the glasses output view is active for the booth checks");

        // 立ったまま体の向きを90°変えても、アバターは1秒以内に正面へ回り込む(部屋に置き去りにしない)。
        // 以前は 不感帯12°・45°/s で90°に約2.5秒かかり「すぐ反応しない」と言われた(2026-10-09 実機)
        FaceRig(Quaternion.Euler(0f, 90f, 0f) * CamForwardFlat());
        yield return WaitScaled(1.0f);
        Vector3 ahead = engine.transform.position - cam.position;
        ahead.y = 0f;
        float offAxis = Vector3.Angle(ahead, CamForwardFlat());
        Check(offAxis < 15f,
              $"booth: within 1s of a 90° turn, the avatar is back in front ({offAxis:F0}° off-centre)");
        if (glassActive)
        {
            // グラスの視点も同じ向きへ回る(以前は開始時の向きに残り、アバターだけが回り込んでいた)
            Transform outCam = glassRig.OutputCamera.transform;
            Vector3 outForward = outCam.forward; outForward.y = 0f;
            Vector3 toAvatar2 = engine.transform.position - outCam.position; toAvatar2.y = 0f;
            float glassOff = Vector3.Angle(outForward, toAvatar2);
            Check(glassOff < 15f,
                  $"booth: the glasses view turns with the visitor and the avatar stays centred ({glassOff:F0}° off-centre)");
        }

        // Swift の実測(屋内の悪い精度)は無視される — 台本と無関係にアバターが消えないこと
        bridge.OnSwiftCommand("{\"command\":\"UpdateMetrics\",\"paceKmH\":3,\"distanceKm\":0.001," +
                              "\"gpsAccuracy\":55,\"locationSampleFresh\":true,\"speedSampleValid\":true}");
        Check(gps == null || gps.LastAccuracyMeters < 10f,
              $"booth: Swift's own UpdateMetrics is ignored during the demo (accuracy {(gps != null ? gps.LastAccuracyMeters : -1f):F0}m)");

        // ── 遅れ: アバターが離れ、赤・オーラ・減速、HUDペース赤 ──
        yield return WaitForDemoTime(demo, 19f);
        Vector3 toAvatar = engine.transform.position - cam.position;
        toAvatar.y = 0f;
        Check(toAvatar.magnitude > 7.5f && toAvatar.magnitude < 10f,
              $"booth: falling behind moves the avatar out to ~9m ({toAvatar.magnitude:F1}m)");
        Check(visuals == null || visuals.PaceColorState == "Behind",
              $"booth: falling behind turns the avatar red ({(visuals != null ? visuals.PaceColorState : "-")})");
        Check(aura == null || aura.IsAuraActive, "booth: falling behind raises the aura (§7.2)");
        {
            // タスク表 ARグラス「ペース遅延時: アバターが離れ、色が変わって手招き」
            var lagGestures = FindFirstObjectByType<ProceduralGestureDriver>(FindObjectsInactive.Include);
            Check(lagGestures == null || aura == null || !aura.IsAuraActive || lagGestures.ActiveGesture == "Beckon",
                  $"booth: falling behind makes the avatar beckon ({(lagGestures != null ? lagGestures.ActiveGesture : "-")})");
        }
        Check(engine.GetTargetSpeed() < engine.GetBaseTargetSpeed() * 0.9f,
              "booth: the elastic band slows the avatar while the runner is behind");
        Check(!engine.IsWaitingForUser, "booth: falling behind stays short of the 10m wait-for-user");
        Check(hud == null || hud.CurrentPaceState == PaceHudDisplay.PaceState.Behind,
              "booth: HUD pace turns red while behind");
        Check(hud == null || (hud.CurrentDistanceText != "0.00 km" && hud.CurrentDistanceText.EndsWith("km")),
              $"booth: HUD distance counts up while standing still ({(hud != null ? hud.CurrentDistanceText : "-")})");

        // ── 追い抜き: 寄って緑→青、HUDペース緑 ──
        yield return WaitForDemoTime(demo, 33f);
        Check(visuals == null || visuals.PaceColorState == "OverPace",
              $"booth: overtaking shifts the avatar toward blue ({(visuals != null ? visuals.PaceColorState : "-")})");
        Check(hud == null || hud.CurrentPaceState == PaceHudDisplay.PaceState.Maintaining,
              "booth: HUD pace is green while overtaking");

        // ── ゴール: 自動終了・何も保存しない ──
        float deadline = Time.time + 30f;
        while (demo.IsRunning && Time.time < deadline) yield return null;
        Check(_boothWatchedFrames > 0 && _boothHiddenFrames == 0,
              $"booth: the avatar stayed visible on every frame of the standing demo " +
              $"({_boothHiddenFrames} hidden / {_boothWatchedFrames} frames; first: {_boothFirstHiddenReason})");
        Check(!demo.IsRunning && demo.LastRunCompleted, "booth: the standing script reaches the goal and ends itself");
        Check(engine.IsSessionEnded, "booth: the session is ended at the goal");
        Check(!bridge.IsPresentationSession, "booth: the demo flag clears when the session ends");
        Check(SessionDataStore.LoadAllSessions().Count == historyBefore, "booth: the demo run is not saved to history");
        Check(bridge.SessionResultSendCount == resultsBefore,
              "booth: no SessionEnded is sent (Swift would save it to HealthKit)");
        Check(CountRunLogs() == csvBefore, "booth: no RunLogs CSV file was created");
        Check(gps == null || gps.AutoLostHandlingEnabled == gpsHandlingBefore,
              "booth: GPS-loss handling is restored afterwards");

        // ── 次の来場者: 遅れ区間の途中で中断しても、次の人のために元へ戻る ──
        demo.Begin(BoothDemoController.Mode.Standing);
        yield return WaitForDemoTime(demo, 15f);
        Check(engine.PresentationFollowsView, "booth: a new visitor's run keeps the avatar in front");
        bridge.OnSwiftCommand("{\"command\":\"StopBoothDemo\"}");
        yield return null;
        Check(!demo.IsRunning && !demo.LastRunCompleted, "booth: StopBoothDemo ends the script early");
        Check(fsm.currentState == GameStateController.ARVisionState.Normal && engine.gameObject.activeInHierarchy,
              "booth: stopping mid-run leaves the avatar visible for the next visitor");
        Check(Mathf.Approximately(engine.PresentationLeadOffsetMeters, 0f) && !engine.PresentationFollowsView,
              "booth: the lead offset and face-forward override are cleared after a stop");

        // ── 数歩あるく: 来場者の移動でアバターが3m前を追従、ロスト判定は止める ──
        demo.Begin(BoothDemoController.Mode.Walking);
        yield return null;
        Check(gps == null || !gps.AutoLostHandlingEnabled, "booth: walking mode switches GPS-loss handling off");
        deadline = Time.time + 10f;
        while (!engine.IsRunMotionActive && Time.time < deadline) yield return null;
        Check(engine.IsRunMotionActive, "booth: walking mode starts after the countdown");

        Vector3 walkDir = cam.forward; walkDir.y = 0f; walkDir.Normalize();
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            MoveRig(walkDir * 1.2f * Time.deltaTime); // 歩行 ≒ 4.3km/h で約3.6m
            yield return null;
        }
        yield return WaitScaled(1.5f);
        Vector3 lead = engine.transform.position - cam.position;
        lead.y = 0f;
        float along = Vector3.Dot(lead, walkDir);
        Check(along > 2.0f && along < 4.0f, $"booth: walking keeps the avatar about 3m ahead ({along:F2}m)");
        // 表示は km 小数2桁なので数mでは "0.00 km" のまま。計測値(m)で見る
        Check(hud == null || hud.DistanceMeters > 2.5f,
              $"booth: walking distance comes from real movement ({(hud != null ? hud.DistanceMeters : -1f):F1}m)");

        bridge.OnSwiftCommand("{\"command\":\"StopBoothDemo\"}");
        yield return null;
        Check(!demo.IsRunning, "booth: walking mode stops on request");
        Check(gps == null || gps.AutoLostHandlingEnabled == gpsHandlingBefore,
              "booth: walking mode restores GPS-loss handling");
        Check(SessionDataStore.LoadAllSessions().Count == historyBefore && CountRunLogs() == csvBefore,
              "booth: none of the demo runs left history or CSV behind");
    }

    private int _boothWatchedFrames;

    private int _boothHiddenFrames;

    private string _boothFirstHiddenReason = "-";

    /// <summary>
    /// 立ったまま体験の START からゴールまで、アバターが毎フレーム見えていたかを数える。
    /// 「消えない」は台本の特定時刻だけを測っても縛れない(2026-10-07 チーム判断)
    /// </summary>
    private IEnumerator WatchBoothVisibility(BoothDemoController demo, AvatarEngine engine, GameStateController fsm)
    {
        _boothWatchedFrames = 0;
        _boothHiddenFrames = 0;
        _boothFirstHiddenReason = "-";
        while (demo.IsRunning)
        {
            if (engine.IsRunMotionActive)
            {
                _boothWatchedFrames++;
                string why = null;
                if (!engine.gameObject.activeInHierarchy) why = "avatar inactive";
                else if (fsm.currentState != GameStateController.ARVisionState.Normal) why = "FSM " + fsm.currentState;
                else if (fsm.AvatarMaterials.Alpha < 0.4f) why = $"alpha {fsm.AvatarMaterials.Alpha:F2}";
                if (why != null)
                {
                    if (_boothHiddenFrames == 0) _boothFirstHiddenReason = $"{why} at t={demo.ElapsedSeconds:F1}s";
                    _boothHiddenFrames++;
                }
            }
            yield return null;
        }
    }

    private IEnumerator WaitForDemoTime(BoothDemoController demo, float scriptSeconds)
    {
        // 台本時刻で待つ(START までのカウントダウンを含めない)。止まっていたら抜ける
        float deadline = Time.time + scriptSeconds + 20f;
        while (demo.IsRunning && demo.ElapsedSeconds < scriptSeconds && Time.time < deadline)
            yield return null;
    }
}
#endif
