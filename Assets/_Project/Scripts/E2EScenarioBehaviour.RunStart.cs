#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: START 直後: アニメーション・影・CSVログ・M2P・開発者モードの書き出し・HUD・グラス切断。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{
    /// <summary>START 直後の走行の CSV(本走行の終わりに「書き出しに出ているか」を見る)。</summary>
    private string _telemetryPath;

    private IEnumerator RunStartedChecks(ARSessionManagerBridge bridge, AvatarEngine engine, GameStateController stateController, CountdownDisplay countdown, PeripheralHUDManager hud, DeviceManagerBridge deviceBridge)
    {
        float startWait = 0f;
        while (!engine.IsRunMotionActive && startWait < 6f)
        {
            startWait += Time.deltaTime;
            yield return null;
        }
        Check(engine.IsRunMotionActive, "countdown: START activates runner motion");
        if (countdown != null)
            Check(countdown.HasCompleted, "countdown: full 3-2-1-START sequence completed");
        yield return null; // allow telemetry/VFX listeners to observe the transition
        var startedAnimator = AvatarRigLocator.FindBestAnimator(engine.transform);
        Check(startedAnimator != null && startedAnimator.GetFloat("Speed") > 0.1f,
            "confirmation: avatar running animation begins after countdown START");

        // サイズの異常系: START直後のスケールイン(0.15→1.0倍)の途中でアバターごと非アクティブになる
        // (GPSロスト・グラス切断のスタンバイ)と、復帰後も途中の大きさのまま走っていた
        {
            var vfx = engine.GetComponent<AvatarVFXController>();
            float fullScale = vfx != null ? vfx.FullScale.y : 1f;
            if (vfx != null)
            {
                // timeScale=3 ではスケールインが数フレームで終わるので、時間を止め気味にして途中を確実に踏む
                float savedTimeScale = Time.timeScale;
                Time.timeScale = 0.01f;
                vfx.RestartSpawnForVerification();
                yield return null;
                yield return null;
                float midSpawn = engine.transform.localScale.y;
                Check(midSpawn < fullScale * 0.9f, $"size: the spawn scale-in is in progress ({midSpawn:F2})");
                engine.gameObject.SetActive(false);
                yield return null;
                engine.gameObject.SetActive(true);
                yield return null;
                Time.timeScale = savedTimeScale;
                Check(Mathf.Abs(engine.transform.localScale.y - fullScale) < 0.02f,
                    $"size: a spawn interrupted by standby resumes at full size ({midSpawn:F2} -> {engine.transform.localScale.y:F2})");
            }

            // 演出の外で倍率がずれたら戻す(原因を問わない見張り)
            engine.transform.localScale = Vector3.one * 0.4f;
            yield return null;
            Check(vfx == null || Mathf.Abs(engine.transform.localScale.y - fullScale) < 0.02f,
                $"size: a drifted root scale is restored during the run ({engine.transform.localScale.y:F2})");
        }

        var fakeShadow = FindFirstObjectByType<FakeShadowRenderer>(FindObjectsInactive.Include);
        Check(fakeShadow != null && fakeShadow.IsVisible,
            "render: fake shadow visible under avatar");

        // 要件定義 6.1: 60fps維持(iOS既定30fpsを明示的に引き上げていること)
        Check(Application.targetFrameRate == 60, "render: target frame rate set to 60fps");

        // §7.3: 再生速度同期。PlaybackSpeedが0だとロコモーションが停止するため、
        // 走行中は必ず正であること(既定1.0 + 毎フレーム供給)
        var runAnimator = AvatarRigLocator.FindBestAnimator(engine.transform);
        if (runAnimator != null && HasFloatParam(runAnimator, "PlaybackSpeed"))
            Check(runAnimator.GetFloat("PlaybackSpeed") > 0.01f,
                "anim: PlaybackSpeed > 0 during run (locomotion not frozen)");

        // F-11 テレメトリCSV: 走行中にログが開始していること
        var telemetry = FindFirstObjectByType<RunTelemetryLogger>(FindObjectsInactive.Include);
        Check(telemetry != null && telemetry.IsLogging, "telemetry: 100Hz CSV logging active during run");

        // H5: IMUの供給元。エディタにはジャイロが無いので近似にフォールバックするのが正。
        // 実機では "device"(CoreMotion)、Swift供給時は "external" になる
        // CSVのtimestamp列がどの時間軸かを明示できること。解析側がこれを知らないと
        // 「合成100Hzの等間隔タイムライン」を実時間として読んでしまう
        Check(telemetry != null && telemetry.TimelineSource == "synthetic 100Hz",
            $"telemetry: editor CSV declares the synthetic timeline (got {telemetry?.TimelineSource})");
        // ドリフトの符号は環境依存(合成タイムラインはスケール時間で進むため、
        // timeScale=3 のE2Eでは壁時計より先行する)。ここでは「測れていること」だけを縛り、
        // 値そのものは開発者モードで実機の timeScale=1 のときに読む
        if (telemetry != null)
            Debug.Log($"[E2E TELEMETRY] timeline={telemetry.TimelineSource} " +
                      $"logged={telemetry.LoggedSpanSeconds:F2}s wall={telemetry.WallClockSpanSeconds:F2}s " +
                      $"drift={telemetry.TimelineDriftSeconds:F2}s (timeScale={Time.timeScale})");
        Check(telemetry != null && telemetry.LoggedSpanSeconds > 0.0
              && telemetry.WallClockSpanSeconds > 0.0,
            "telemetry: both the CSV timeline span and the wall-clock span are measurable");

        Check(telemetry != null && telemetry.ImuSource == "approximated",
            "telemetry: IMU source falls back to approximation in editor (device/external on hardware)");

        // ── M2P実測(§10)の窓口。エディタにはネイティブが無いので「未計測」を貫くこと ──
        // ここが緩むと、合成値が実測として記録され §11.2 の評価が意味を失う
        var timing = FindFirstObjectByType<SensorTimingBridge>(FindObjectsInactive.Include);
        Check(timing != null, "bootstrap: SensorTimingBridge exists");
        Check(!SensorTimingBridge.NativeAvailable,
            "m2p: native timing is reported unavailable in the editor");
        Check(timing != null && timing.IsMeasuring,
            "m2p: measurement is started together with the run");
        Check(timing != null && !timing.TryGetLatencyMs(out double _),
            "m2p: no latency is reported while there is no real measurement");
        Check(timing != null && timing.Stats.SampleCount == 0,
            "m2p: nothing synthetic leaks into the run statistics");
        Check(timing != null && !timing.IsImuStreaming,
            "m2p: native 100Hz IMU is not claimed in the editor");
        Check(telemetry != null && telemetry.NativeImuRowCount == 0,
            "telemetry: editor rows come from the frame-synced fallback, not native samples");

        // Swiftへ報告するM2Pが、CSVと同じ SensorTimingBridge から来ていること。
        // 以前ここは LatencyBenchmarkRunner.ProvidesRealMotionToPhoton (常にfalse) を見ており、
        // 実測経路が出来た後も Swift へは -1 しか流れていなかった。
        // FIELD_TEST_PLAN T2 はこの経路の1Hz LatencyReport で §10 を評価する計画なので、
        // 「実測があれば実測が流れる / 無ければ -1」の両側を縛る
        if (bridge != null)
        {
            bool timingHasMeasurement = timing != null && timing.TryGetLatencyMs(out double _);
            Check(!timingHasMeasurement,
                "m2p: editor has no real measurement to report (native timing is iOS-only)");
            Check(bridge.LastReportedMotionToPhotonMs == MotionToPhotonMath.Unmeasured,
                $"m2p: Swift is told -1 rather than a fabricated latency " +
                $"(got {bridge.LastReportedMotionToPhotonMs:F2})");
            Check(!MotionToPhotonMath.MeetsBudget(bridge.LastReportedMotionToPhotonMs),
                "m2p: an unmeasured report never counts as meeting the 20ms budget");
        }
        _telemetryPath = telemetry != null ? telemetry.CurrentFilePath : null;

        // ── 開発者モード: 第1期の成果物(CSV)を端末から取り出せること ──────────
        // CSVは persistentDataPath 配下にあり、これまでアプリからは存在すら見えなかった。
        // 一覧と状態スナップショットが壊れていないことをここで縛る
        string devSnapshot = DevDiagnostics.BuildSnapshotJson();
        Check(devSnapshot.StartsWith("{\"event\":\"Diagnostics\""),
            "dev: diagnostics snapshot is a Diagnostics event");
        Check(devSnapshot.Contains("m2p.native") && devSnapshot.Contains("gps.autoLostHandling")
              && devSnapshot.Contains("render.targetFps"),
            "dev: snapshot carries the keys the field test needs");
        // 実機の初回確認(FIELD_TEST_PLAN §0-A)で読む項目
        Check(devSnapshot.Contains("render.maxFrameMs") && devSnapshot.Contains("render.longFrames")
              && devSnapshot.Contains("avatar.footPlanting"),
            "dev: snapshot carries frame-time and foot-planting keys for the device pre-check");
        // 改行・タブが混ざるとSwift側のJSON解釈が壊れる。エスケープ済みであること
        Check(devSnapshot.IndexOf((char)10) < 0 && devSnapshot.IndexOf((char)9) < 0,
            "dev: snapshot values are escaped so the JSON survives paths and reports");

        string devLogs = DevDiagnostics.BuildLogFilesJson();
        Check(devLogs.StartsWith("{\"event\":\"LogFiles\"") && devLogs.EndsWith("]}"),
            "dev: log listing is a well-formed LogFiles event");
        Check(devLogs.Contains(DevDiagnostics.Escape(DevDiagnostics.LogDirectory)),
            "dev: log listing reports the RunLogs directory so Swift can show where files live");
        if (!string.IsNullOrEmpty(_telemetryPath))
            Check(devLogs.Contains(DevDiagnostics.Escape(System.IO.Path.GetFileName(_telemetryPath))),
                $"dev: the run in progress appears in the log listing ({System.IO.Path.GetFileName(_telemetryPath)})");

        // ── F-07 現在ペース表示 / F-10 安全警告 ────────────────────────────
        Check(hud != null, "hud: PeripheralHUDManager present");
        if (hud != null)
        {
            // 走行前・平常時は下部の警告ゾーンが空であること(F-07: 下部=警告時のみ)
            Check(!hud.IsSafetyWarningVisible, "hud: no safety warning while GPS is healthy (F-07 bottom zone clear)");

            // 目標ペースの定数ではなく現在ペース書式であること(F-07 右上)
            Check(!hud.CurrentPaceText.StartsWith("Target"),
                $"hud: pace shows current pace, not the target constant (got '{hud.CurrentPaceText}')");

            // F-07: 補助表示を伏せ、時間/距離=左上・ペース=右上へ再配置していること
            Check(hud.VisibleAuxiliaryReadoutCount == 0,
                $"hud: auxiliary readouts hidden for F-07 centre clearance (visible {hud.VisibleAuxiliaryReadoutCount})");
            Check(hud.TimeAnchor == new Vector2(0f, 1f), $"hud: time anchored top-left (got {hud.TimeAnchor})");
            Check(hud.DistanceAnchor == new Vector2(0f, 1f), $"hud: distance anchored top-left (got {hud.DistanceAnchor})");
            Check(hud.PaceAnchor == new Vector2(1f, 1f), $"hud: pace anchored top-right (got {hud.PaceAnchor})");
        }

        // HUD所有権: hideUnityHud 未送信なら従来どおりUnityが描く(エディタ/E2E)
        if (hud != null)
            Check(hud.IsHudVisible, "hud: Unity HUD owns the display when hideUnityHud is not sent");

        // 光学シースルー対応: グラス接続でカメラ映像を切り、切断で戻すこと
        var passthrough = FindFirstObjectByType<ARPassthroughController>(FindObjectsInactive.Include);
        Check(passthrough != null, "passthrough: ARPassthroughController auto-created by bootstrap");
        if (passthrough != null && deviceBridge != null)
        {
            Check(passthrough.IsPassthroughEnabled, "passthrough: camera feed shown on the phone by default");

            // iPhone の画面のカメラ映像は開発者モードの SetPhonePassthrough で切り替わる(既定ON)
            Check(passthrough.PhoneCameraWanted, "phone-passthrough: the setting is ON by default");
            deviceBridge.OnSwiftCommand("{\"command\":\"SetPhonePassthrough\",\"enabled\":false}");
            Check(!passthrough.IsPassthroughEnabled && !passthrough.PhoneCameraWanted,
                "phone-passthrough: SetPhonePassthrough(false) hides the camera feed on the phone");
            deviceBridge.OnSwiftCommand("{\"command\":\"SetPhonePassthrough\",\"enabled\":true}");
            Check(passthrough.IsPassthroughEnabled,
                "phone-passthrough: SetPhonePassthrough(true) shows it again");

            // ── ARグラス出力リグ: グラスの画角・眼の位置で描く ──────────────
            var glassRig = FindFirstObjectByType<GlassViewRig>(FindObjectsInactive.Include);
            Check(glassRig != null, "glass: GlassViewRig auto-created by bootstrap");
            Check(glassRig != null && !glassRig.IsGlassOutputActive,
                "glass: output rig dormant while the phone screen is the display");

            Camera phoneCamera = Camera.main;
            int phoneCullingMask = phoneCamera != null ? phoneCamera.cullingMask : 0;

            // 外部画面が無いときの手動接続: iPhone の画面にカメラ映像を残す
            // (以前はグラス用の描画へ切り替わり、ARCameraBackground が止まったままになった)
            deviceBridge.OnSwiftCommand("{\"command\":\"ConnectXREAL\",\"phoneDisplayOnly\":true}");
            yield return null;
            Check(passthrough.IsPassthroughEnabled,
                "manual-connect: camera feed stays on the phone when there is no external screen");
            Check(glassRig == null || !glassRig.IsGlassOutputActive,
                "manual-connect: the glass rig does not take over the phone screen");
            Check(phoneCamera == null || phoneCamera.cullingMask == phoneCullingMask,
                "manual-connect: the AR camera keeps drawing");

            // ミラーリング中の手動接続(メトリクスなし)はグラス用の描画のまま。抜いた後の手動接続で解ける
            deviceBridge.OnSwiftCommand("{\"command\":\"ConnectXREAL\"}");
            yield return null;
            Check(glassRig == null || glassRig.IsGlassOutputActive,
                "manual-connect: while mirroring, the rig still renders for the glasses");
            deviceBridge.OnSwiftCommand("{\"command\":\"ConnectXREAL\",\"phoneDisplayOnly\":true}");
            yield return null;
            Check(passthrough.IsPassthroughEnabled && (glassRig == null || !glassRig.IsGlassOutputActive),
                "manual-connect: after the glasses are gone, a manual connect returns rendering to the phone");

            // 同じ戻り道でも、iPhone のカメラ映像を OFF にしていれば映像は出さない(描画だけ iPhone へ戻る)
            deviceBridge.OnSwiftCommand("{\"command\":\"SetPhonePassthrough\",\"enabled\":false}");
            deviceBridge.OnSwiftCommand("{\"command\":\"ConnectXREAL\"}");
            yield return null;
            deviceBridge.OnSwiftCommand("{\"command\":\"ConnectXREAL\",\"phoneDisplayOnly\":true}");
            yield return null;
            Check(!passthrough.IsPassthroughEnabled && (glassRig == null || !glassRig.IsGlassOutputActive),
                "phone-passthrough: with the phone setting OFF, returning to the phone does not bring the camera feed back");
            deviceBridge.OnSwiftCommand("{\"command\":\"SetPhonePassthrough\",\"enabled\":true}");
            Check(passthrough.IsPassthroughEnabled,
                "phone-passthrough: turning it ON on the phone shows the feed at once");

            deviceBridge.OnSwiftCommand(
                "{\"command\":\"ConnectXREAL\",\"pixelWidth\":1920,\"pixelHeight\":1080,\"refreshHz\":60}");
            yield return null;
            Check(!passthrough.IsPassthroughEnabled,
                "passthrough: camera feed off while output goes to see-through glasses");
            // グラス出力中は設定を覚えるだけで、ARKit カメラの背景は出さない(描画はグラスの出力カメラ)
            deviceBridge.OnSwiftCommand("{\"command\":\"SetPhonePassthrough\",\"enabled\":false}");
            deviceBridge.OnSwiftCommand("{\"command\":\"SetPhonePassthrough\",\"enabled\":true}");
            Check(passthrough.PhoneCameraWanted && !passthrough.IsPassthroughEnabled,
                "phone-passthrough: turning the phone setting ON does not draw on the phone while glasses own the output");

            if (glassRig != null)
            {
                Check(GlassViewRig.VerificationDefaultGlassOutput,
                    "verification: glass output rig is enabled by default");
                Check(glassRig.IsGlassOutputActive, "glass: output rig takes over rendering on connect");

                // グラスの背景のカメラ映像: 既定ON、開発者モードの SetGlassPassthrough で接続中に切り替わる
                Check(glassRig.CameraPassthroughOnGlass && glassRig.IsCameraPassthroughShowing,
                    "glass-passthrough: camera feed shown on the glasses by default");
                deviceBridge.OnSwiftCommand("{\"command\":\"SetGlassPassthrough\",\"enabled\":false}");
                Check(!glassRig.IsCameraPassthroughShowing,
                    "glass-passthrough: SetGlassPassthrough(false) hides the camera feed while connected");
                deviceBridge.OnSwiftCommand("{\"command\":\"SetGlassPassthrough\",\"enabled\":true}");
                Check(glassRig.IsCameraPassthroughShowing,
                    "glass-passthrough: SetGlassPassthrough(true) shows it again");

                // iPhone の縦横(AR設定): 既定は縦。横は倒した向き(重力)で左右を決める
                Check(glassRig.PhoneMount == PhoneMountOrientation.Portrait && glassRig.MountAngleDegrees == 0,
                    "phone-mount: portrait by default");
                deviceBridge.OnSwiftCommand("{\"command\":\"SetPhoneMountOrientation\",\"orientation\":\"landscape\"}");
                glassRig.VerificationDeviceAngleDegrees = 90f;
                yield return null;
                Check(glassRig.PhoneMount == PhoneMountOrientation.Landscape && glassRig.MountAngleDegrees == 90,
                    $"phone-mount: landscape tipped counter-clockwise resolves to +90° (got {glassRig.MountAngleDegrees}°)");
                glassRig.VerificationDeviceAngleDegrees = -85f;
                yield return null;
                Check(glassRig.MountAngleDegrees == -90,
                    $"phone-mount: landscape tipped clockwise resolves to -90° (got {glassRig.MountAngleDegrees}°)");
                glassRig.VerificationDeviceAngleDegrees = float.NaN; // エディタはジャイロが無い — 前の向きを保つ
                yield return null;
                Check(glassRig.MountAngleDegrees == -90,
                    "phone-mount: keeps the last side while gravity gives no answer");
                deviceBridge.OnSwiftCommand("{\"command\":\"SetPhoneMountOrientation\",\"orientation\":\"portrait\"}");
                yield return null;
                Check(glassRig.PhoneMount == PhoneMountOrientation.Portrait && glassRig.MountAngleDegrees == 0,
                    "phone-mount: back to portrait");
                Check(glassRig.ActiveProfile != null && glassRig.ActiveProfile.Model == "XREAL One",
                    $"glass: 1920x1080 resolves to the XREAL One profile (got {glassRig.ActiveProfile?.Model})");

                Camera outCam = glassRig.OutputCamera;
                Check(outCam != null, "glass: output camera created at runtime");
                if (outCam != null)
                {
                    // 垂直画角はビューポートのアスペクトで変わるので、不変量である水平画角で縛る
                    float hFov = 2f * Mathf.Atan(Mathf.Tan(outCam.fieldOfView * 0.5f * Mathf.Deg2Rad) * outCam.aspect)
                                 * Mathf.Rad2Deg;
                    Check(Mathf.Abs(hFov - 44.2f) < 0.6f,
                        $"glass: projection matches the glass optics, not the iPhone camera (H-FoV {hFov:F1}°)");
                    Check(outCam.backgroundColor == Color.black && outCam.clearFlags == CameraClearFlags.SolidColor,
                        "glass: output camera clears to black (see-through glasses treat black as transparent)");
                    Check(!ReferenceEquals(Camera.main, outCam),
                        "glass: output camera does not steal Camera.main from the AR camera");

                    // 描画面がグラスの縦横比と一致しているかを機械的に判定できること。
                    // 実機で「グラスを埋めているか」はこの値で判断する(バッチモードの
                    // ビューポートは16:9ではないので、ここでは判定が機能することだけを縛る)
                    Check(glassRig.ViewportAspect > 0f,
                        $"glass: viewport aspect is measurable ({glassRig.ViewportAspect:F3})");
                    Check(glassRig.ViewportMatchesGlass ==
                          (Mathf.Abs(glassRig.ViewportAspect - (float)glassRig.ActiveProfile.Aspect) <= 0.01f),
                        "glass: fills-the-screen check agrees with the measured aspect");
                }

                Check(phoneCamera == null || phoneCamera.cullingMask == 0,
                    "glass: AR camera stops drawing but stays enabled for ARKit tracking");

                // 頭マウント: 描画の位置と向きは ARKit カメラ(頭)のまま。ロールだけ足さない
                Check(glassRig.Mount == CameraMount.Head, "glass: the iPhone is head-mounted by default");
                Check(glassRig.OrientationSource == HeadOrientationSource.HeadMountedCamera,
                    $"glass: orientation comes from the head-mounted camera (got {glassRig.OrientationSource})");
                if (outCam != null && phoneCamera != null)
                {
                    Check(Vector3.Distance(outCam.transform.position, phoneCamera.transform.position) < 0.001f,
                        "glass: the view stays at the head-mounted camera position (no chest-to-eye lift)");
                    Check(Vector3.Angle(outCam.transform.forward, phoneCamera.transform.forward) < 0.5f,
                        "glass: the view looks where the head-mounted camera looks");
                    Check(Vector3.Angle(outCam.transform.right, Vector3.ProjectOnPlane(outCam.transform.right, Vector3.up)) < 0.5f,
                        "glass: the view has no roll");
                }

                // §7-1(2026-10-13 チーム判断): 3.0m前方(F-03)は保ち、グラスの画角に全身が収まる身長へ縮める。
                // 以前は「175cmは収まらない・足元は視野外」をここで固定していた
                float glassHeight = engine.MeasuredAvatarHeightMeters;
                Check(glassRig.FitHeightLimitCm > 100f && glassRig.FitHeightLimitCm < 175f,
                    $"glass: a height limit that fits the XREAL One FoV at 3.0m is set ({glassRig.FitHeightLimitCm:F0}cm)");
                Check(Mathf.Abs(glassHeight - glassRig.FitHeightLimitCm / 100f) < 0.03f,
                    $"glass: the avatar is scaled to that limit while on the glasses ({glassHeight:F2}m)");
                Check(glassRig.FullBodyFitsInFov,
                    "glass: head to feet of the avatar at 3.0m now fits in the XREAL One FoV");
                Check(glassRig.NearestVisibleGroundMeters <= 3.0f,
                    $"glass: the avatar's feet (and the aura at its feet) are inside the FoV " +
                    $"(ground visible from {glassRig.NearestVisibleGroundMeters:F2}m)");

                if (hud != null)
                    Check(Mathf.Abs(hud.EdgeInsetFraction - 0.90f) < 0.001f,
                        $"glass: HUD pulled into the glass safe area (got {hud.EdgeInsetFraction:F2})");

                // 将来のグラス実姿勢供給。来れば採用し、途切れれば進行方向ヨーへ自動で戻る
                deviceBridge.OnSwiftCommand(
                    "{\"command\":\"UpdateGlassPose\",\"yaw\":30,\"pitch\":0,\"roll\":0,\"timestamp\":0}");
                yield return null;
                Check(glassRig.OrientationSource == HeadOrientationSource.ExternalGlassPose,
                    "glass: a fresh external head pose is adopted while the screen mode is Follow(locked)");
            }

            deviceBridge.OnSwiftCommand("{\"command\":\"DisconnectXREAL\"}");
            yield return null;
            Check(passthrough.IsPassthroughEnabled,
                "passthrough: camera feed restored when back on the phone");

            if (glassRig != null)
            {
                Check(!glassRig.IsGlassOutputActive, "glass: output rig stops on disconnect");
                Check(!glassRig.IsCameraPassthroughShowing && glassRig.CameraPassthroughOnGlass,
                    "glass-passthrough: feed stops on disconnect but the setting is kept");
                Check(glassRig.OutputCamera == null || !glassRig.OutputCamera.enabled,
                    "glass: output camera disabled on disconnect");
                Check(phoneCamera == null || phoneCamera.cullingMask == phoneCullingMask,
                    "glass: AR camera rendering restored on disconnect");
                if (hud != null)
                    Check(Mathf.Abs(hud.EdgeInsetFraction - 1f) < 0.001f,
                        "glass: HUD returns to the full phone screen on disconnect");
                // iPhone画面は画角が広いので、要求どおりの身長(175cm)へ戻る
                Check(engine.HeightLimitCm == 0f
                      && Mathf.Abs(engine.MeasuredAvatarHeightMeters - engine.RequestedHeightCm / 100f) < 0.05f,
                    $"glass: the avatar returns to its requested height on the phone " +
                    $"({engine.MeasuredAvatarHeightMeters:F2}m / requested {engine.RequestedHeightCm:F0}cm)");
            }

            // 切断はスタンバイへ遷移させるため、後続シナリオのために通常へ戻す
            if (stateController != null)
                stateController.TransitionToState(GameStateController.ARVisionState.Normal);
            yield return null;
        }
    }
}
#endif
