#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// エディタ専用のE2Eシナリオ検証。ビルドには含まれない(#if UNITY_EDITOR)。
/// メニュー「Build → Run E2E Scenario」またはバッチモード
/// (-executeMethod E2EScenarioRunner.Run)から起動され、Play Mode内で
/// 「開始→走行→ゴール自動終了→記録保存→ゴースト再走→GPS喪失/復帰」を
/// 自動実行して各ステップを判定する。
/// partial クラス: このファイルの <see cref="Start"/> がシナリオの実行順(走行の状態を次のステップへ引き継ぐ)で、
/// 各ステップの中身は領域ごとの E2EScenarioBehaviour.*.cs にある。
/// </summary>
public partial class E2EScenarioBehaviour : MonoBehaviour
{
    private const string SessionFlag = "ARV_E2E_PENDING";
    private const float RunSpeedMetersPerSecond = 3.6f; // ≒ 4:37/km
    private const float StepTimeoutSeconds = 45f;

    private readonly List<string> _failures = new List<string>();
    private int _passCount = 0;

    private Transform _cameraMover;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoStart()
    {
        if (!SessionState.GetBool(SessionFlag, false)) return;
        SessionState.SetBool(SessionFlag, false); // one-shot

        var go = new GameObject("[E2E Scenario]");
        go.AddComponent<E2EScenarioBehaviour>();
        Debug.Log("[E2E] Scenario runner spawned.");
    }

    /// <summary>E2EScenarioRunner から設定される起動フラグ。</summary>
    public static void RequestRun() => SessionState.SetBool(SessionFlag, true);

    private IEnumerator Start()
    {
        // ブートストラップ(RuntimeInitializeOnLoadMethod)完了を待つ
        yield return null;
        yield return null;

        Time.timeScale = 3f; // 実時間短縮(deltaTimeベースのロジックは等価にスケール)

        var bridge = FindFirstObjectByType<ARSessionManagerBridge>(FindObjectsInactive.Include);
        var engine = FindFirstObjectByType<AvatarEngine>(FindObjectsInactive.Include);
        var session = FindFirstObjectByType<RunSessionController>(FindObjectsInactive.Include);
        var ghost = FindFirstObjectByType<GhostPaceDriver>(FindObjectsInactive.Include);
        var analytics = FindFirstObjectByType<AnalyticsManager>(FindObjectsInactive.Include);
        var stateController = FindFirstObjectByType<GameStateController>(FindObjectsInactive.Include);
        var goalLine = FindFirstObjectByType<GoalLineController>(FindObjectsInactive.Include);
        var runnerTracking = FindFirstObjectByType<RunnerTrackingState>(FindObjectsInactive.Include);

        Check(bridge != null, "bootstrap: ARSessionManagerBridge exists");
        Check(engine != null, "bootstrap: AvatarEngine exists");
        Check(session != null, "bootstrap: RunSessionController exists");
        Check(ghost != null, "bootstrap: GhostPaceDriver exists");
        Check(goalLine != null, "bootstrap: GoalLineController exists");
        Check(runnerTracking != null, "bootstrap: invisible RunnerTrackingState exists");

        // 検出平面がアバターを隠さないこと(第1期の既定)。プレーンの材質は深度だけ書く
        // ため、ONだと壁・机の向こうのアバターが描画されず「壁で消える」ことになる
        var planeOcclusion = FindFirstObjectByType<ARPlaneOcclusionController>(FindObjectsInactive.Include);
        Check(planeOcclusion != null, "bootstrap: ARPlaneOcclusionController exists");
        Check(planeOcclusion != null && !planeOcclusion.OccludeAvatarBehindPlanes,
            "occlusion: detected planes do not occlude the avatar by default");

        var sceneScanner = FindFirstObjectByType<EnvironmentSceneScanner>(FindObjectsInactive.Include);
        Check(sceneScanner != null, "bootstrap: EnvironmentSceneScanner exists under XROrigin");

        // 屋外の画像分類(ARCore Scene Semantics)。パッケージ未導入のこの環境では休眠し、
        // 接地判定が従来の幾何+ARKit面分類のまま変わらないことを縛る
        var outdoorSemantics = FindFirstObjectByType<OutdoorSemanticClassifier>(FindObjectsInactive.Include);
        Check(outdoorSemantics != null, "bootstrap: OutdoorSemanticClassifier auto-created");
        if (outdoorSemantics != null)
        {
            Check(OutdoorSemanticClassifier.VerificationDefaultImageSemantics,
                "verification: outdoor image semantics enabled by default");
            Check(!outdoorSemantics.IsSupported,
                $"semantics: dormant without ARCore Extensions (source: {outdoorSemantics.Source})");
            Check(!outdoorSemantics.IsAvailable,
                "semantics: no classification offered while dormant");
            Check(outdoorSemantics.SampleCount == 0,
                "semantics: no semantic image sampled (no ML cost on the 60fps path)");

            // 休眠中に問い合わせても false を返すこと = 接地判定は1ミリも変わらない
            Check(!outdoorSemantics.TryClassify(Vector3.zero, out SurfaceSemantic _),
                "semantics: TryClassify refuses while dormant, so grounding is unchanged");

            // ARKitに road が無い穴を埋める、という設計そのものの確認
            Check(SurfaceSemanticMath.GroundPriority(SurfaceSemantic.Road)
                  == SurfaceSemanticMath.GroundPriority(SurfaceSemantic.Floor),
                "semantics: outdoor Road ranks as explicit ground, same as indoor Floor");
            Check(SurfaceSemanticMath.Combine(SurfaceSemantic.Ceiling, SurfaceSemantic.Road)
                  == SurfaceSemantic.Ceiling,
                "semantics: a 3D face classification is never overridden by the image label");
        }

        Camera cam = Camera.main;
        Check(cam != null, "scene: main camera exists");
        if (bridge == null || engine == null || session == null || cam == null)
        {
            Finish();
            yield break;
        }

        _cameraMover = cam.transform.root != null ? cam.transform.root : cam.transform;

        // エディタのリグはカメラが走行方向(+Z)と無関係な向きで保存されている。
        // 実機ではARKitがカメラ姿勢を与え、走者は走る方向を向くので、E2Eでも
        // 「カメラは進行方向を見ている」状態に揃える。これが無いと視野に基づく検証
        // (アバターが見えているか)がリグの保存姿勢に左右され、意味を持たない
        FaceRig(Vector3.forward);
        Debug.Log("[E2E] rig aligned so the camera faces the run direction (+Z)");

        // ── Step 0b〜0e: 走行前(疲労補正係数・床の確定・天井・前方の壁) — E2EScenarioBehaviour.PreRun.cs ──
        var groundSnap = FindFirstObjectByType<GroundSnap>(FindObjectsInactive.Include);
        yield return StartCoroutine(RunPreRunChecks(bridge, engine, analytics, groundSnap));

        // AR preview must remain idle even after the old countdown fallback expires.
        // Check the actual rig animator as well as the engine's movement flags.
        yield return StartCoroutine(RunUnconfirmedPreviewTest(engine, session, groundSnap));

        // ── Step 1: StartSession (目標60m — ゴール自動終了を早く踏むため) ──
        bridge.OnSwiftCommand(
            "{\"command\":\"StartSession\",\"targetPaceKmH\":13.0,\"distanceKm\":0.06," +
            "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0}");
        yield return WaitScaled(0.5f);
        Check(engine.HasStarted, "start: engine.HasStarted after StartSession");
        Check(engine.IsStartCountdownActive, "confirmation: tapping Start arms the countdown");
        CheckAvatarIdle(engine, "countdown");

        // 開始の瞬間、アバターは走者の**正面**に出ること。
        // 待機中の手ブレで立った移動履歴を優先すると、ほぼランダムな方向の3m先に現れ、
        // 立ち止まっている限り視線固定(F-08)でそこに留まる = 「開始したのに見えない」
        {
            Transform camNow = Camera.main != null ? Camera.main.transform : _cameraMover;
            Vector3 toAvatarStart = engine.transform.position - camNow.position; toAvatarStart.y = 0f;
            Vector3 camFwd = camNow.forward; camFwd.y = 0f;
            float startAngle = Vector3.Angle(camFwd, toAvatarStart);
            Check(startAngle < 45f,
                $"start: avatar is staged in front of the user's view ({startAngle:F0}° off, {toAvatarStart.magnitude:F1}m)");
        }

        // 企画書 §4.1 実寸: StartSessionで175cmを指定しているので、実際の描画身長も
        // それに一致すること。旧実装は固定倍率(cm/175)で、モデルの素の大きさ次第で
        // 実物より大きく表示されていた(実機で報告された不具合)
        float avatarHeight = engine.MeasuredAvatarHeightMeters;
        Check(avatarHeight > 0.01f, $"scale: avatar height is measurable ({avatarHeight:F2}m)");

        // 接地誤差 (§10) は走行ループ内で1歩幅ぶん採取して判定する(Step 2 の後)
        if (avatarHeight > 0.01f)
            Check(Mathf.Abs(avatarHeight - 1.75f) < 0.15f,
                $"scale: avatar renders at real-world height for 175cm (measured {avatarHeight:F2}m)");

        // サイズの異常系(タスク表 ARグラス): 桁外れの身長指定でも豆粒・巨人にしない。
        // 範囲外は端へ寄せて異常として残し、正常な指定で元へ戻ること
        if (avatarHeight > 0.01f)
        {
            engine.ApplyHeightCm(9999f);
            Check(Mathf.Approximately(engine.RequestedHeightCm, AvatarScale.MaxRequestedHeightCm)
                  && Mathf.Abs(engine.MeasuredAvatarHeightMeters * 100f - engine.EffectiveHeightCm) < 5f,
                $"size: a 9999cm request is clamped to {AvatarScale.MaxRequestedHeightCm:F0}cm " +
                $"(measured {engine.MeasuredAvatarHeightMeters:F2}m)");
            Check(!string.IsNullOrEmpty(engine.HeightAnomaly), "size: the out-of-range request is reported");

            engine.ApplyHeightCm(float.NaN);
            Check(Mathf.Approximately(engine.RequestedHeightCm, AvatarScale.BaselineHeightCm),
                $"size: a NaN request falls back to {AvatarScale.BaselineHeightCm:F0}cm");

            engine.ApplyHeightCm(175f);
            Check(Mathf.Abs(engine.MeasuredAvatarHeightMeters - 1.75f) < 0.15f && string.IsNullOrEmpty(engine.HeightAnomaly),
                $"size: a normal request restores 175cm and clears the anomaly ({engine.MeasuredAvatarHeightMeters:F2}m)");
        }

        // ── 差し替えアバター(VRM) — E2EScenarioBehaviour.Avatar.cs ──
        yield return StartCoroutine(RunVrmAvatarChecks(bridge, engine));

        // StartSession first arms the 3-2-1-START presentation. Movement,
        // analytics, telemetry, clock and distance must still be paused here.
        var countdown = FindFirstObjectByType<CountdownDisplay>(FindObjectsInactive.Include);
        Check(countdown != null, "countdown: CountdownDisplay auto-created by bootstrap");
        if (countdown != null)
            Check(countdown.IsShowing, $"countdown: visible right after start (showing '{countdown.CurrentText}')");
        Check(!engine.IsRunMotionActive, "countdown: runner motion remains paused before START");

        // ── Step 1b: ノイズ下の静止 — iPhone 15 Pro Max「アバターが不規則に飛び回る」の再現 ──
        // エディタには手ブレも測位ノイズも無いので、実機だけが持つ2つの入力をブリッジ経由で注入する:
        //   ① 手ブレ: カメラ位置に毎フレーム ±2cm の白色ノイズ
        //   ② 測位ノイズ: 精度8mの GPS fix を1Hzで、真位置から ±4m ずれた座標で送る
        // カウントダウン中はペース採点が止まっている一方、アバターは同じ進行方向推定で
        // 3m前方に「置かれ続ける」ので、方位が揺れればここで振り回される(修正前: 3.56m ずれ)
        yield return StartCoroutine(RunNoiseStationaryTest(engine, bridge));

        // ── START 直後(アニメーション・影・CSV・M2P・開発者モード・HUD・グラス切断) — E2EScenarioBehaviour.RunStart.cs ──
        var hud = FindFirstObjectByType<PeripheralHUDManager>(FindObjectsInactive.Include);
        var deviceBridge = FindFirstObjectByType<DeviceManagerBridge>(FindObjectsInactive.Include);
        yield return StartCoroutine(RunStartedChecks(bridge, engine, stateController, countdown, hud, deviceBridge));

        var visualsForColor = FindFirstObjectByType<AvatarVisualsAndActions>(FindObjectsInactive.Include);

        // ── Step 1c: ノイズ下の直進 — 目標ペースで走りながら手ブレ+測位ノイズを注入 ──
        // (静止フェーズはカウントダウン中に実施済み。ここは走行中に飛ばないことを縛る。
        //  目標ペースどおりに走るので、後続のシンクロ率検証を汚さない)
        yield return StartCoroutine(RunNoiseMovingTest(engine, bridge));

        // ── Step 2: 本走行(60m・ゴール自動終了・記録保存) — E2EScenarioBehaviour.MainRun.cs ──
        yield return StartCoroutine(RunMainRun(bridge, engine, session, analytics, goalLine, hud, countdown, visualsForColor, _telemetryPath));

        // ── Step 3〜3e: ゴースト再走・バイタル・追い抜き・障害物・強制終了・ルート逸脱・離隔待機 — E2EScenarioBehaviour.PostRun.cs ──
        yield return StartCoroutine(RunPostRunScenarios(bridge, engine, session, ghost, groundSnap, session.LastRecord));

        // ── Step 3f: コーナー追従 (企画書§6 技術的成功基準①) ────────────────
        // 400mトラックの曲線部(半径36.5m)を1/4周。アバターが先行を維持し、
        // ワープせず、進行方向(接線)に追従して旋回することを検証する。
        yield return StartCoroutine(RunCornerFollowingTest(engine));

        // HUD所有権の切り替え: hideUnityHud=true でUnity側が引っ込むこと
        if (hud != null)
        {
            hud.SetHudVisible(false);
            yield return null;
            Check(!hud.IsHudVisible, "hud: Unity HUD hides when SwiftUI owns the display");
            hud.SetHudVisible(true);
            yield return null;
            Check(hud.IsHudVisible, "hud: Unity HUD returns when it owns the display again");
        }

        // ── Step 4〜4c: GPS喪失→復帰 FSM・自動判定・ARグラス切断 — E2EScenarioBehaviour.Gps.cs ──
        yield return StartCoroutine(RunGpsFsmTest(bridge, engine, stateController, hud, deviceBridge));

        // ── Step 4d: 走行中のGPSロスト → 慣性移動 → 復帰 (F-09 / §5) ───────────
        if (stateController != null && !engine.IsSessionEnded)
            yield return StartCoroutine(RunGpsLossWhileMovingTest(engine, stateController));

        // ── Step 5: 履歴取得 ────────────────────────────────────────────────
        bridge.OnSwiftCommand("{\"command\":\"RequestHistory\"}");
        yield return WaitScaled(0.3f);
        Check(SessionDataStore.LoadAllSessions().Count > 0, "history: at least one session persisted");

        // ── Step 6: HUD自動抑制 (首振り検知で四隅表示をフェード) ──────────────
        if (hud != null)
        {
            // フレーム数でも下限を切る: バッチモードでは1フレームが330msに達することがあり、
            // 経過時間だけで回すとループが2回しか回らずに抑制を観測し損ねる
            // (2026-09-17に1回だけ落ちたのはこれ)
            bool sawSuppressed = false;
            int hudFrames = 0;
            for (float t = 0; t < 0.7f || hudFrames < 20; t += Time.deltaTime)
            {
                hudFrames++;
                _cameraMover.Rotate(0f, 300f * Time.deltaTime, 0f); // 素早い首振り(>120°/s)
                if (hud.CurrentHudVisibility < 0.85f) sawSuppressed = true;
                yield return null;
            }
            Check(sawSuppressed, "hud: suppressed during fast head turn");

            yield return WaitScaled(2.0f); // 首振り終了 → 0.8秒保持 → 復帰
            Check(hud.CurrentHudVisibility > 0.9f, "hud: restored after gaze settles");
        }

        // ── Step 6a: 首振り(AirPods の頭の向き)— 本走行のシンクロ率を乱さないよう走行の外で ──
        yield return StartCoroutine(RunHeadTurnTest());
        yield return StartCoroutine(RunArFreezeTest(bridge, engine));

        // ── Step 6a'': 自走モード(タスク表「指定した速さで走る」)— GPS を送る前に(カメラの移動だけでペースを測る) ──
        yield return StartCoroutine(RunSelfPacedTest(bridge, engine));

        // ── Step 6a': 選んだルート(GPS)から外れたらサイレントルート復帰(HANDOVER §5「ルート同期」) ──
        yield return StartCoroutine(RunSelectedRouteTest(bridge, engine));

        // ── Step 6a(hud): GPSが使えないときはHUDだけ(タスク表 ARグラス・AR設定のスイッチ・既定OFF) ──
        yield return StartCoroutine(RunHudOnlyWithoutGpsTest(bridge, engine, stateController, hud));

        // ── Step 6b: グラスへ出している走行の終わり(タスク表 ARグラス「ランニング終了」) ──
        // 挨拶 → 消滅 → 結果カード → グラスの表示 OFF(詳しい結果は iPhone の結果画面で)
        yield return StartCoroutine(RunGlassFinishTest(bridge, hud));

        // ── Step 7: 展示ブースの体験モード (Kobe Calling) ─────────────────────
        yield return StartCoroutine(RunBoothDemoTest(bridge, engine, stateController, hud));

        Finish();
    }

    private void Check(bool condition, string label)
    {
        if (condition)
        {
            _passCount++;
            Debug.Log($"[E2E] PASS: {label}");
        }
        else
        {
            _failures.Add(label);
            Debug.LogError($"[E2E] FAIL: {label}");
        }
    }

    private void Finish()
    {
        Time.timeScale = 1f;
        Debug.Log($"[E2E] SUMMARY pass={_passCount} fail={_failures.Count}" +
                  (_failures.Count > 0 ? " | failed: " + string.Join(" / ", _failures) : ""));

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(_failures.Count == 0 ? 0 : 1);
        }
        else
        {
            EditorApplication.isPlaying = false;
        }
    }
}
#endif
