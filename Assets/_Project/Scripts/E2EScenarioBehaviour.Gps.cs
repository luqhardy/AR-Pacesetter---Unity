#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: GPSロスト(走行中)と、GPSが使えないときのHUDだけの開始。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{
    /// <summary>
    /// GPSが使えないときはHUDだけ(タスク表 ARグラス・AR設定のスイッチ・既定OFF)。START の時点で測位が無ければ
    /// アバターを出さず HUD に警告を出し、精度5m以内の測位で現れる。スイッチの無い走行は従来どおりアバターを出し、
    /// GPS待ちのまま終えた状態も次の走行へ持ち越さない
    /// </summary>
    private IEnumerator RunHudOnlyWithoutGpsTest(ARSessionManagerBridge bridge, AvatarEngine engine,
                                                 GameStateController fsm, PeripheralHUDManager hud)
    {
        var gps = FindFirstObjectByType<GpsSignalMonitor>(FindObjectsInactive.Include);
        Check(fsm != null && gps != null && hud != null, "hud-only: GameStateController, GpsSignalMonitor and the HUD exist");
        if (fsm == null || gps == null || hud == null) yield break;
        const string start = "{\"command\":\"StartSession\",\"targetPaceKmH\":10.0,\"distanceKm\":5.0," +
                             "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0";

        // スイッチ ON で始める。測位は送らない(GPS が使えない)
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        bridge.OnSwiftCommand(start + ",\"hudOnlyWithoutGps\":true}");
        yield return null;
        Check(bridge.HudOnlyWithoutGps, "hud-only: StartSession hudOnlyWithoutGps turns the switch on");
        Check(fsm.currentState == GameStateController.ARVisionState.Normal,
              "hud-only: nothing is hidden before START (countdown)");

        float startWait = 0f;
        while (!engine.IsRunMotionActive && startWait < 8f) { startWait += Time.deltaTime; yield return null; }
        yield return WaitScaled(0.1f);
        Check(fsm.IsAwaitingInitialGps && !engine.gameObject.activeInHierarchy,
              $"hud-only: no GPS at START hides the avatar ({fsm.currentState}/{fsm.CurrentStandbyCause})");
        Check(hud.IsHudVisible && hud.IsSafetyWarningVisible
              && (hud.SafetyWarningText.Contains("アバターが現れます") || hud.SafetyWarningText.Contains("AVATAR WILL APPEAR")),
              $"hud-only: the HUD stays on with a waiting-for-GPS warning ('{hud.SafetyWarningText}')");

        // HUD は走行を数え続ける。精度12m(ロストの10m以上)では出さない
        float hudTime = hud.ElapsedTimeSeconds;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            SendRouteFix(bridge, east: 0.0, north: 0.0, accuracy: 12f);
            yield return null;
        }
        // HUD のタイムは壁時計(E2E は時間を早回しするので、ゲーム内1.5秒は実時間0.5秒)
        Check(hud.ElapsedTimeSeconds > hudTime + 0.2f, $"hud-only: the HUD keeps timing the run ({hudTime:F1}s -> {hud.ElapsedTimeSeconds:F1}s)");
        Check(fsm.IsAwaitingInitialGps && !engine.gameObject.activeInHierarchy,
              "hud-only: a 12m fix is not enough to bring the avatar out");

        // 精度4m の測位が続く — 再集積(1.5秒)を経てアバターが走者の前に現れる
        float waited = 0f;
        while (fsm.currentState != GameStateController.ARVisionState.Normal && waited < 6f)
        {
            SendRouteFix(bridge, east: 0.0, north: 0.0, accuracy: 4f);
            waited += Time.deltaTime;
            yield return null;
        }
        yield return null;
        Vector3 gap = engine.transform.position - _cameraMover.position;
        gap.y = 0f;
        Check(fsm.currentState == GameStateController.ARVisionState.Normal && engine.gameObject.activeInHierarchy,
              $"hud-only: a 4m fix brings the avatar out ({waited:F1}s)");
        Check(gap.magnitude < 6f, $"hud-only: the avatar appears ahead of the runner ({gap.magnitude:F1}m)");
        Check(!hud.IsSafetyWarningVisible, "hud-only: the warning clears once the avatar is out");

        // GPS待ちのまま終える → スイッチの無い次の走行は、GPSが無くても従来どおりアバターを出す
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        bridge.OnSwiftCommand(start + ",\"hudOnlyWithoutGps\":true}");
        yield return null;
        startWait = 0f;
        while (!engine.IsRunMotionActive && startWait < 8f) { startWait += Time.deltaTime; yield return null; }
        yield return WaitScaled(0.1f);
        Check(fsm.IsAwaitingInitialGps, "hud-only: a second run without GPS also starts HUD-only");
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        bridge.OnSwiftCommand(start + "}");
        yield return null;
        startWait = 0f;
        while (!engine.IsRunMotionActive && startWait < 8f) { startWait += Time.deltaTime; yield return null; }
        yield return WaitScaled(0.3f);
        Check(!bridge.HudOnlyWithoutGps && fsm.currentState == GameStateController.ARVisionState.Normal
              && engine.gameObject.activeInHierarchy && !hud.IsSafetyWarningVisible,
              $"hud-only: without the switch the avatar shows with no GPS, as before ({fsm.currentState}/{fsm.CurrentStandbyCause})");
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
    }

    /// <summary>
    /// 走りながらのGPSロスト。2点を縛る:
    ///   ① 慣性移動の速度は「直前1秒のアバター自身の平均速度」(F-09)。立ち止まった直後の
    ///      ロストなら慣性も0 — 以前は目標ペースでアバターだけ走り去っていた
    ///   ② 復帰の瞬間にアバターが後ろへ引き戻されない。慣性移動の間は平滑器が観測を受けず、
    ///      以前は古い推定のまま再開して数m後方へ引かれた
    /// </summary>
    private IEnumerator RunGpsLossWhileMovingTest(AvatarEngine engine, GameStateController stateController)
    {
        ResetGpsMonitor(); // 測位は注入しない(監視は介入しない)
        stateController.TransitionToState(GameStateController.ARVisionState.Normal);
        Vector3 dir = CamForwardFlat();

        // ① 立ち止まって1.5秒 → ロスト: 慣性は0のはず
        yield return WaitScaled(1.5f);
        stateController.TransitionToState(GameStateController.ARVisionState.InertialMovement);
        yield return null;
        yield return null;
        Check(engine.InertialVelocity.magnitude < 0.5f,
            $"inertia: GPS loss right after standing still keeps the avatar still " +
            $"(F-09 last-1s average, got {engine.InertialVelocity.magnitude:F2}m/s; target pace {engine.GetBaseTargetSpeed():F2}m/s)");
        stateController.TransitionToState(GameStateController.ARVisionState.Normal);

        // ② 走り続けながら 2秒ロスト → 復帰
        // 走者は**ゲーム時間に対して等速**で動かす(1歩を50msで頭打ちにしない)。コーナー試験の
        // 頭打ちをここで使うと、フレームが50msを超えた間だけ走者が減速する: ロスト中に108msへ
        // 伸びると走者は3.6→1.67m/sに落ち、アバターはF-09どおりロスト前の速度で進むので数m先行し、
        // 復帰の同期(§5)で正しく後ろへ戻る — それを「後退」と誤判定していた(2026-10-05 に1回
        // 「1.11m後退」。エンジン側の Jitter Guard/再同期は無関係: 復帰直後の長→短フレームでも0.00m)。
        // フレーム時間も成り行きに任せず固定する: ロスト前33ms・ロスト中108ms・復帰直後は長→短
        PinFrameTime(0.033f);
        for (float t = 0f; t < 2.0f; t += Time.deltaTime)
        {
            MoveRig(dir * RunSpeedMetersPerSecond * Time.deltaTime);
            yield return null;
        }
        stateController.TransitionToState(GameStateController.ARVisionState.InertialMovement);
        PinFrameTime(0.108f);
        yield return null;
        float inertialSpeed = engine.InertialVelocity.magnitude;
        Check(inertialSpeed > RunSpeedMetersPerSecond * 0.6f && inertialSpeed < RunSpeedMetersPerSecond * 1.4f,
            $"inertia: GPS loss while running continues at the avatar's own recent speed " +
            $"({inertialSpeed:F2}m/s vs run {RunSpeedMetersPerSecond:F2}m/s)");

        for (float t = 0f; t < 2.0f; t += Time.deltaTime)
        {
            MoveRig(dir * RunSpeedMetersPerSecond * Time.deltaTime);
            yield return null;
        }

        stateController.TransitionToState(GameStateController.ARVisionState.Normal);
        float backward = 0f;
        float last = Vector3.Dot(engine.transform.position, dir);
        int resumeFrame = 0;
        for (float t = 0f; t < 1.0f; t += Time.deltaTime, resumeFrame++)
        {
            PinFrameTime(resumeFrame < 2 ? 0.108f : resumeFrame == 2 ? 0.024f : 0.033f);
            MoveRig(dir * RunSpeedMetersPerSecond * Time.deltaTime);
            yield return null;
            float along = Vector3.Dot(engine.transform.position, dir);
            if (along < last) backward += last - along;
            last = along;
        }
        Time.captureDeltaTime = 0f; // 以降のステップは成り行きのフレーム時間へ戻す
        Check(backward < 0.3f,
            $"inertia: no backward snap when tracking resumes after GPS loss (moved back {backward:F2}m)");
    }

    private IEnumerator RunGpsFsmTest(ARSessionManagerBridge bridge, AvatarEngine engine, GameStateController stateController, PeripheralHUDManager hud, DeviceManagerBridge deviceBridge)
    {
        // ── Step 4: GPS喪失→復帰 FSM ──────────────────────────────────────
        // 併せて「なぜ見えないか」の診断が症状ではなく経路を報告することを縛る。
        // 実機で「消えた」と言われても、この行を見れば7つある非表示経路のどれかが分かる
        var visibility = FindFirstObjectByType<AvatarVisibilityDiagnostics>(FindObjectsInactive.Include);
        Check(visibility != null, "bootstrap: AvatarVisibilityDiagnostics exists");
        if (visibility != null)
        {
            yield return null;
            Check(visibility.IsVisible,
                $"visibility: avatar reported visible during normal pacing ({visibility.CurrentReason})");
        }

        if (stateController != null)
        {
            stateController.TransitionToState(GameStateController.ARVisionState.InertialMovement);
            yield return WaitScaled(0.5f);

            if (visibility != null)
            {
                yield return null;
                Check(visibility.CurrentReason.Contains("GPS"),
                    $"visibility: inertial movement is attributed to GPS loss ({visibility.CurrentReason})");
            }

            // 5秒でフェードアウト→1秒後にスタンバイ(SetActive(false))。
            // この「消えた」が GPS 経路として報告されること
            // 透過率・発光はモデル配下の全マテリアルへ。Y Bot は2メッシュ・2マテリアルで、
            // 以前は1枚目だけを操作していた(半身だけ色が変わり、フェード中も半身は不透明のまま)
            var fadeMaterials = stateController.AvatarMaterials;
            Check(fadeMaterials.Count >= 2,
                $"materials: fade covers every material of the model (got {fadeMaterials.Count})");
            var glowVisuals = engine.GetComponent<AvatarVisualsAndActions>();
            if (glowVisuals != null)
            {
                Check(glowVisuals.GlowMaterialCount == fadeMaterials.Count,
                    $"materials: pace colour/glow covers the same materials ({glowVisuals.GlowMaterialCount} vs {fadeMaterials.Count})");
                Check(glowVisuals.LastGlowIntensity >= 0f,
                    $"materials: glow intensity is never negative ({glowVisuals.LastGlowIntensity:F2})");
            }

            stateController.TransitionToState(GameStateController.ARVisionState.FadeOut);
            float fadeStartedAt = Time.time;
            yield return WaitScaled(0.5f);
            bool allFading = fadeMaterials.Count > 0;
            string alphas = "";
            for (int m = 0; m < fadeMaterials.Count; m++)
            {
                float a = fadeMaterials[m].color.a;
                alphas += $"{a:F2} ";
                if (a >= GameStateController.AvatarBaseAlpha - 0.01f) allFading = false;
            }
            Check(allFading, $"materials: every material is fading mid fade-out (alphas {alphas.Trim()})");
            yield return WaitScaled(1.0f);
            // フェードの最後の1フレームと、このコルーチンの再開が同じフレームに重なると、遷移の直前に
            // 判定してしまう(2026-10-19 に一度だけ落ちた — 直後のログで Standby に入っていた)。
            // 1秒のフェードに対し最大2.5秒まで待ち、実際にかかった時間を結果に残す
            for (float extra = 0f; extra < 1.0f
                 && stateController.currentState != GameStateController.ARVisionState.Standby; extra += Time.deltaTime)
                yield return null;
            Check(stateController.currentState == GameStateController.ARVisionState.Standby,
                $"gps: fade-out completes into Standby (F-10) after {Time.time - fadeStartedAt:F2}s (fade 1s)");
            if (visibility != null)
            {
                yield return null;
                Check(!visibility.IsVisible && visibility.CurrentReason.Contains("GPSロスト"),
                    $"visibility: standby is attributed to GPS loss, not left unexplained ({visibility.CurrentReason})");
            }

            // F-10: ロスト中はHUD下部に赤字の減速警告が出ること。
            // 実機で「アバターが理由も分からず消える」状態だったのを塞ぐ回帰テスト
            if (hud != null)
            {
                Check(hud.IsSafetyWarningVisible,
                    "hud: safety warning shown while GPS is lost (F-10)");
                // 「出ている」だけでは足りない: 以前は ARテンプレートの別キャンバスに載り、同梱フォントに
                // 日本語が無いため1文字も描かれていなかった(2026-10-16 HUD のプレビュー書き出しで発覚)
                Check(hud.SafetyWarningOnHudCanvas,
                    "hud: safety warning sits on the HUD canvas (not the AR template's UI canvas)");
                int drawn = hud.SafetyWarningDrawnCharacterCount;
                Check(drawn >= 10,
                    $"hud: safety warning actually draws its text — the font has the glyphs ({drawn} characters drawn)");
            }

            stateController.TransitionToState(GameStateController.ARVisionState.Reaccumulation);
            // 注意: Reaccumulation遷移は精度を99にリセットする(要再確認ゲート)ため、
            // 遷移後に精度を設定する(実機ではCoreLocationの精度更新に相当)
            yield return WaitScaled(0.2f);
            stateController.SimulatedGPSAccuracyRadius = 3f;
            yield return WaitScaled(3.0f); // 1.5s粒子演出 + 精度ゲート + 頷き
            Check(stateController.currentState == GameStateController.ARVisionState.Normal,
                "gps: recovered to Normal after reaccumulation");

            // 復帰したら警告は消えること(下部ゾーンを空へ戻す)
            yield return null;
            if (hud != null)
                Check(!hud.IsSafetyWarningVisible,
                    "hud: safety warning cleared after GPS recovery (F-10)");
            if (visibility != null)
            {
                yield return null;
                Check(visibility.IsVisible,
                    $"visibility: avatar reported visible again after GPS recovery ({visibility.CurrentReason})");
            }
        }

        // ── Step 4b: GPSロスト自動判定 (F-09 / 基本設計書§8.1) ────────────────
        // 良好な測位を供給 → 精度10m超で即ロスト → 良好復帰でNormalへ
        var gpsMonitor = FindFirstObjectByType<GpsSignalMonitor>(FindObjectsInactive.Include);
        if (gpsMonitor != null && stateController != null && !engine.IsSessionEnded)
        {
            // 既定は基本設計書どおりON。屋内検証のための一時OFF(2026-09-11〜09-16)は
            // 「良好な初回測位まではロスト判定しない」で恒久化したので戻してある
            Check(GpsSignalMonitor.VerificationDefaultAutoLostHandling && gpsMonitor.AutoLostHandlingEnabled,
                "verification: GPS-lost auto handling is ON by default (F-09/F-10 armed for the track test)");
            Check(gpsMonitor.RequireInitialFixBeforeLost,
                "verification: lost detection waits for the first usable fix by default");

            stateController.TransitionToState(GameStateController.ARVisionState.Normal);
            yield return null;

            // 屋内の再現: 良好な測位を一度も得ないまま精度25mが続いても、アバターは消えない。
            // 「掴んでいない信号は失えない」— これが無いと屋内では走り出す前に消える
            gpsMonitor.ResetSession();
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 25.0f);
            yield return WaitScaled(0.3f);
            Check(!gpsMonitor.HasHadGoodFix, "gps-auto: a 25m fix never counts as acquiring the signal");
            Check(!gpsMonitor.IsSignalLost,
                "gps-auto: indoors (no usable fix yet) is not reported as signal loss");
            Check(stateController.currentState == GameStateController.ARVisionState.Normal,
                "gps-auto: the avatar survives indoors where accuracy never gets below 10m");

            // 良好サンプル(精度3m)ではロストしない
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 3.0f);
            yield return null;
            Check(!gpsMonitor.IsSignalLost, "gps-auto: good fix (3m) is not treated as lost");

            // 精度10m以上へ悪化した瞬間にロスト判定 → 慣性移動へ自動遷移
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 12.0f);
            yield return null;
            yield return null;
            Check(gpsMonitor.IsSignalLost, "gps-auto: accuracy >=10m detected as signal loss (§8.1)");
            Check(stateController.currentState == GameStateController.ARVisionState.InertialMovement,
                "gps-auto: FSM auto-transitioned to InertialMovement");

            // 精度が回復すると通常追従へ自動復帰
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 3.0f);
            yield return null;
            yield return null;
            Check(stateController.currentState == GameStateController.ARVisionState.Normal,
                "gps-auto: FSM auto-recovered to Normal on good fix");

            // 後続ステップへ影響しないよう監視を解除(未受信状態=非介入へ戻す)
            gpsMonitor.ResetSession();

            // 実行時スイッチ(SetGpsLostHandling)がコード変更なしで効くこと。
            // 定数を書き換えて戻し忘れる運用を無くすためのスイッチなので、経路ごと縛る
            bridge.OnSwiftCommand("{\"command\":\"SetGpsLostHandling\",\"enabled\":false}");
            yield return null;
            Check(!gpsMonitor.AutoLostHandlingEnabled,
                "gps-auto: SetGpsLostHandling(false) disarms F-09/F-10 at runtime");

            // OFFなら、良好な測位を掴んだ後に悪化してもFSMは Normal のまま
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 3.0f);
            yield return null;
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 25.0f);
            yield return WaitScaled(0.3f);
            Check(gpsMonitor.HasHadGoodFix, "gps-auto: a 3m fix counts as acquiring the signal");
            Check(stateController.currentState == GameStateController.ARVisionState.Normal,
                "gps-auto: with handling off, a 25m fix after acquisition still does not hide the avatar");

            bridge.OnSwiftCommand("{\"command\":\"SetGpsLostHandling\",\"enabled\":true}");
            yield return null;
            Check(gpsMonitor.AutoLostHandlingEnabled,
                "gps-auto: SetGpsLostHandling(true) re-arms F-09/F-10 at runtime");

            // ── 実測サンプルだけで FadeOut / Standby から戻ること (AGENTS.md §5) ──
            // 以前の監視は InertialMovement からしか復帰させず、FadeOut→Normal と
            // Standby→ReAccumulation はRキーにしか無かった。実機では5秒を超えるロストの後、
            // アバターが走行終了まで戻らなかった。ここは TransitionToState で復帰させず、
            // 測位サンプルの供給だけで戻ることを縛る
            gpsMonitor.ResetSession();
            stateController.TransitionToState(GameStateController.ARVisionState.Normal);
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 3.0f);
            yield return null;
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 12.0f);
            yield return null;
            yield return null;
            stateController.TransitionToState(GameStateController.ARVisionState.FadeOut); // 5秒経過を短絡
            yield return null;
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 3.0f);
            yield return null;
            yield return null;
            Check(stateController.currentState == GameStateController.ARVisionState.Normal,
                $"gps-auto: a good fix during fade-out returns to Normal (§5, got {stateController.currentState})");

            // 5〜10mは復帰ではない(ヒステリシス): 慣性移動のまま
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 12.0f);
            yield return null;
            yield return null;
            gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 7.0f);
            yield return null;
            yield return null;
            Check(stateController.currentState == GameStateController.ARVisionState.InertialMovement,
                $"gps-auto: a 7m fix is not a recovery (needs <=5m, got {stateController.currentState})");

            // フェード完了まで進めてGPS起因のスタンバイへ
            var telemetryForGps = FindFirstObjectByType<RunTelemetryLogger>(FindObjectsInactive.Include);
            stateController.TransitionToState(GameStateController.ARVisionState.FadeOut);
            yield return WaitScaled(1.5f);
            Check(stateController.currentState == GameStateController.ARVisionState.Standby
                  && stateController.CurrentStandbyCause == GameStateController.StandbyCause.GpsLost,
                $"gps-auto: fade-out completes into a GPS-caused Standby ({stateController.currentState}/{stateController.CurrentStandbyCause})");

            // スタンバイはアバターのGameObjectを非アクティブにする。CSVはその間も書かれること
            // (以前はロガーがアバターに同居しており、IsLogging は true のまま行が止まっていた)
            long rowsAtStandby = telemetryForGps != null ? telemetryForGps.WrittenRowCount : 0;
            yield return WaitScaled(0.5f);
            Check(telemetryForGps != null && telemetryForGps.WrittenRowCount > rowsAtStandby,
                $"telemetry: CSV rows keep growing during GPS Standby ({rowsAtStandby} → {telemetryForGps?.WrittenRowCount})");

            // 測位の復帰だけで 再集積 → 1.5秒の演出 + 精度ゲート → Normal
            bool sawReaccumulation = false;
            for (float t = 0f; t < 3.5f && stateController.currentState != GameStateController.ARVisionState.Normal; t += 0.25f)
            {
                gpsMonitor.ReportGpsUpdate(34.6937, 135.5023, 3.0f);
                yield return null;
                sawReaccumulation |= stateController.currentState == GameStateController.ARVisionState.Reaccumulation;
                yield return WaitScaled(0.25f);
            }
            Check(sawReaccumulation, "gps-auto: a good fix moves a GPS Standby into ReAccumulation");
            Check(stateController.currentState == GameStateController.ARVisionState.Normal,
                $"gps-auto: GPS recovery alone brings the avatar back to Normal (got {stateController.currentState})");

            gpsMonitor.ResetSession();
            gpsMonitor.AutoLostHandlingEnabled = GpsSignalMonitor.VerificationDefaultAutoLostHandling;
            stateController.TransitionToState(GameStateController.ARVisionState.Normal);
            yield return null;
        }

        // ── Step 4c: ARグラス切断→再スタート (§8.3) ──────────────────────────
        // 切断でスタンバイ(アバター消去)へ移行しつつCSVログは継続、
        // 準備画面からの再スタート(ResumeSession)で通常追従へ復帰する
        if (deviceBridge != null && stateController != null && !engine.IsSessionEnded)
        {
            var telemetryForGlass = FindFirstObjectByType<RunTelemetryLogger>(FindObjectsInactive.Include);

            deviceBridge.OnSwiftCommand("{\"command\":\"DisconnectXREAL\"}");
            yield return null;
            Check(stateController.currentState == GameStateController.ARVisionState.Standby,
                "glass: disconnect moves FSM to Standby (avatar hidden, §8.3)");
            Check(stateController.CurrentStandbyCause == GameStateController.StandbyCause.GlassDisconnected,
                "glass: standby records the glass disconnect as its cause");
            // IsLogging だけでは不十分 — 以前はアバターごと非アクティブになったロガーが
            // フラグを true のまま1行も書いていなかった。行数が実際に増えることを見る
            long rowsAtDisconnect = telemetryForGlass != null ? telemetryForGlass.WrittenRowCount : 0;
            yield return WaitScaled(0.5f);
            Check(telemetryForGlass != null && telemetryForGlass.IsLogging
                  && telemetryForGlass.WrittenRowCount > rowsAtDisconnect,
                $"glass: CSV rows keep growing while disconnected (§8.3, {rowsAtDisconnect} → {telemetryForGlass?.WrittenRowCount})");

            // グラス切断のスタンバイは、GPSが良好でも戻さない(再スタート操作を待つ)
            var gpsForGlass = FindFirstObjectByType<GpsSignalMonitor>(FindObjectsInactive.Include);
            if (gpsForGlass != null)
            {
                gpsForGlass.ReportGpsUpdate(34.6937, 135.5023, 3.0f);
                yield return null;
                yield return null;
                Check(stateController.currentState == GameStateController.ARVisionState.Standby,
                    "glass: a good GPS fix does NOT resurrect a glass-disconnect standby (§8.3)");
                gpsForGlass.ResetSession();
            }

            // グラス切断はGPS喪失ではない: 「GPS再取得中」系の表示を出さない
            var visGlass = FindFirstObjectByType<AvatarVisibilityDiagnostics>(FindObjectsInactive.Include);
            if (visGlass != null)
                Check(!visGlass.IsVisible && visGlass.CurrentReason.Contains("グラス切断"),
                    $"glass: hidden avatar is attributed to the glass disconnect, not GPS ({visGlass.CurrentReason})");
            Check(!stateController.IsGpsLossState, "glass: a glass-disconnect standby is not a GPS-loss state");
            var hudGlass = FindFirstObjectByType<PeripheralHUDManager>(FindObjectsInactive.Include);
            if (hudGlass != null)
                Check(!hudGlass.IsHudVisible && !hudGlass.IsSafetyWarningVisible,
                    "glass: Unity HUD yields to SwiftUI on the phone, with no GPS warning");

            // 再接続だけではアバターを復帰させない(準備画面からの再スタートを待つ)。
            // 実機の外部ディスプレイ接続と同じく表示メトリクスを付ける
            deviceBridge.OnSwiftCommand("{\"command\":\"ConnectXREAL\",\"pixelWidth\":1920,\"pixelHeight\":1080,\"refreshHz\":60}");
            yield return null;
            Check(stateController.currentState == GameStateController.ARVisionState.Standby,
                "glass: reconnect alone does NOT resurrect avatar (§8.3)");
            if (hudGlass != null)
                Check(hudGlass.IsHudVisible,
                    "glass: plugging the glasses in mid-run hands the HUD back to Unity (F-07 on the glasses)");

            // 準備画面からの再スタート操作で復帰
            bridge.OnSwiftCommand("{\"command\":\"ResumeSession\"}");
            yield return null;
            Check(stateController.currentState == GameStateController.ARVisionState.Normal,
                "glass: ResumeSession restores normal pacing");
        }
    }
}
#endif
