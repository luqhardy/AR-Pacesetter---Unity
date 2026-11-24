#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: 本走行(60m): 追従・シンクロ率・HUD・接地・ゴール自動終了・記録保存・§10 非機能要件。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{

    private IEnumerator RunMainRun(ARSessionManagerBridge bridge, AvatarEngine engine, RunSessionController session, AnalyticsManager analytics, GoalLineController goalLine, PeripheralHUDManager hud, CountdownDisplay countdown, AvatarVisualsAndActions visualsForColor, string telemetryPath)
    {
        // ── Step 2: 走行シミュレーション(カメラを前進させる) ────────────────
        float elapsed = 0f;
        bool syncObserved = false;
        bool justColorObserved = false;
        bool livePaceObserved = false;   // F-07: 実際の数値が出ること
        bool paceGreenObserved = false;  // F-07: 目標を保っている間は緑
        bool goalLineObserved = false;

        // 接地誤差 (§10: 上下5cm以内)。GroundSnap が床に合わせるのは「原点」なので、
        // 原点が足裏に無いと床の推定が完璧でも足は浮く/沈む。見えるのは足裏なので、
        // **足裏の実際の高さと床の差**を測る — これが「浮遊感」の正体かを切り分ける。
        // 1フレームだと歩幅の位相で値が動く(遊脚期は両足が浮く)ため、走行中に1歩幅ぶん
        // 毎フレーム採取し、立脚期(=最下点)で判定する(GroundContactMath)。
        // 足裏は**スキンメッシュを焼いた最下頂点**で測る — 補正(FootPlanting)が使う足裏の点とは
        // 独立した真値なので、補正の推定が外れていればここで落ちる
        var gs = FindFirstObjectByType<GroundSnap>(FindObjectsInactive.Include);
        var planting = engine.GetComponent<FootPlanting>();
        var soleSamples = new List<float>();
        float maxLift = 0f;
        var bakedMesh = new Mesh();
        const float SoleSampleStart = 2f;   // 走り出しの加速が落ち着いてから

        Vector3 runDirection = Vector3.forward;
        while (!engine.IsSessionEnded && elapsed < StepTimeoutSeconds)
        {
            MoveRig(runDirection * RunSpeedMetersPerSecond * Time.deltaTime);
            elapsed += Time.deltaTime;

            if (!syncObserved && analytics != null && analytics.GetLiveSyncRate() > 30f)
                syncObserved = true;

            // §7.1: 目標ペース(3m先行)を保っている間はジャスト=緑
            if (!justColorObserved && elapsed > 2f && visualsForColor != null
                && visualsForColor.PaceColorState == "Just")
                justColorObserved = true;

            // F-07 右上: 走行中は "--" ではなく実ペースが出て、目標維持中は緑であること
            if (hud != null && elapsed > 4f)
            {
                if (!livePaceObserved && !hud.CurrentPaceText.StartsWith("--"))
                    livePaceObserved = true;
                if (!paceGreenObserved
                    && hud.CurrentPaceState == PaceHudDisplay.PaceState.Maintaining)
                    paceGreenObserved = true;
            }

            if (!goalLineObserved && goalLine != null && goalLine.IsVisible)
                goalLineObserved = true;

            if (gs != null && elapsed >= SoleSampleStart
                && elapsed < SoleSampleStart + GroundContactMath.StrideWindowSeconds)
            {
                float lowestVertex = LowestSkinnedVertexY(engine.transform, bakedMesh);
                if (!float.IsNaN(lowestVertex)) soleSamples.Add(lowestVertex - gs.ResolvedFloorY);
                if (planting != null) maxLift = Mathf.Max(maxLift, planting.CurrentLiftMeters);
            }

            // 途中でSwiftメトリクスも1回注入(実機経路の確認)
            if (!_metricsSent && elapsed > 3f)
            {
                _metricsSent = true;
                bridge.OnSwiftCommand("{\"command\":\"UpdateMetrics\",\"paceKmH\":13.0,\"heartRate\":150,\"distanceKm\":0.012}");
            }
            yield return null;
        }

        Check(engine.IsSessionEnded, "goal: session auto-finished by goal distance");

        // 自動ゴールの直後に利用者が「終了」を押しても、結果(SessionEnded)は1回しか送らない。
        // Swiftは受信のたびにHealthKitへワークアウトを保存するため、以前は2件残った
        Check(bridge.SessionResultSent, "goal: session result sent to Swift on auto-finish");
        int resultsBeforeEnd = bridge.SessionResultSendCount;
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return null;
        Check(bridge.SessionResultSendCount == resultsBeforeEnd,
            $"goal: a late EndSession does not send the result twice (HealthKit duplicate, sent {bridge.SessionResultSendCount - resultsBeforeEnd} more)");

        Check(goalLineObserved, "goal: AR goal line appeared before target distance");
        Check(goalLine != null && goalLine.IsReached,
            "goal: AR goal line remains visible briefly after crossing");
        Check(goalLine != null && goalLine.IsCelebrationVisible,
            "goal: CONGRATULATIONS text animation is visible");
        Check(goalLine != null && goalLine.IsConfettiPlaying,
            "goal: confetti VFX is playing");
        var goalAudio = FindFirstObjectByType<RunAudioEngine>(FindObjectsInactive.Include);
        Check(goalAudio != null && goalAudio.HasGoalJingles,
            "goal: imported win jingle is available");
        Check(goalAudio != null && !string.IsNullOrEmpty(goalAudio.LastGoalJingleName),
            "goal: imported win jingle started playing");
        Check(syncObserved, "run: live sync rate exceeded 30% during run");

        Destroy(bakedMesh);
        Check(planting != null, "bootstrap: FootPlanting auto-attached to avatar");
        Check(planting != null && planting.UsesMeshSolePoints,
            $"ground: foot planting found sole points on the mesh ({(planting != null ? planting.SolePointCount : 0)} points)");
        if (gs != null)
        {
            bool measured = GroundContactMath.TryContactError(soleSamples, out float contactErr);
            float swingPeak = soleSamples.Count > 0 ? Mathf.Max(soleSamples.ToArray()) : 0f;
            Check(measured && GroundContactMath.IsWithinTolerance(contactErr),
                $"ground: soles meet the floor within ±5cm (§10) — stance error {contactErr:+0.000;-0.000}m " +
                $"(lowest mesh vertex over {soleSamples.Count} frames, swing peak {swingPeak:+0.000;-0.000}m, " +
                $"max lift {maxLift:F3}m, floor {gs.ResolvedFloorY:F3})");
        }
        Check(justColorObserved, "color: pace-sync GREEN (just) while on target pace (§7.1)");
        Check(livePaceObserved, "hud: live pace value rendered during run (not '--')");
        if (countdown != null)
            Check(!countdown.IsShowing, "countdown: cleared once the run is underway");
        Check(paceGreenObserved, "hud: pace reads GREEN while holding target pace (F-07)");

        // §7.2: 目標ペース維持中はオーラ(5m以上の遅れ表示)を出さないこと
        var aura = FindFirstObjectByType<AvatarAuraEffect>(FindObjectsInactive.Include);
        Check(aura != null && !aura.IsAuraActive,
            "aura: not emitted while on target pace (§7.2 threshold 5m)");

        // 終了直後の挨拶(お辞儀)ジェスチャーが再生されること
        yield return null; // LateUpdate反映待ち
        var goalGestures = FindFirstObjectByType<ProceduralGestureDriver>(FindObjectsInactive.Include);
        Check(goalGestures != null && goalGestures.ActiveGesture == "Goodbye",
            "goal: procedural goodbye gesture playing");

        // ── §10 非機能要件の実測 (位置誤差1.0m / 60分連続稼働) ────────────────
        // 実証(§11.2)でCSVを解析するまで分からない、という状態を避けるための計測。
        // 位置誤差は「目標リード距離(3.0m)と実際の水平距離の差」で定義している
        var nonFunctional = FindFirstObjectByType<NonFunctionalRequirementsMonitor>(FindObjectsInactive.Include);
        Check(nonFunctional != null, "bootstrap: NonFunctionalRequirementsMonitor exists");
        if (nonFunctional != null)
        {
            Check(nonFunctional.Position.SampleCount > 0,
                $"§10: position error was actually sampled during the run ({nonFunctional.Position.SampleCount} samples)");
            Check(nonFunctional.Position.MeetsRequirement,
                $"§10: average lead error stays within 1.0m — {nonFunctional.Position.Summarize()}");

            // 短い走行から「60分もつ」と断定しないこと。
            // (バッテリー残量が取れるかは環境次第 — ノートPCのエディタでは取れる。
            //  取れる/取れないに関わらず、外挿に足りない計測で達成を名乗らないのが不変条件)
            Check(nonFunctional.SummarizeEndurance().Contains("判定不能"),
                $"§10: endurance is reported as undecidable rather than passing ({nonFunctional.SummarizeEndurance()})");
            Check(!nonFunctional.SummarizeEndurance().Contains("§10達成"),
                "§10: a short run never claims the 60-minute endurance requirement is met");
        }

        // F-11 テレメトリCSV: 終了後にファイルが生成され、正しいヘッダーと
        // 100Hz相当の行数を持つこと(§5.2)
        yield return null; // ロガーのStopLogging/Flush完了待ち
        if (!string.IsNullOrEmpty(telemetryPath) && System.IO.File.Exists(telemetryPath))
        {
            string[] lines = System.IO.File.ReadAllLines(telemetryPath);
            bool headerOk = lines.Length > 0 && lines[0].StartsWith("timestamp,gps_latitude,gps_longitude");
            int dataRows = lines.Length - 1;
            // 走行elapsed秒 × 100Hz の概ね妥当な行数(下限を緩めに)
            Check(headerOk, "telemetry: CSV header matches §5.2 spec");
            Check(dataRows > 100, $"telemetry: ~100Hz rows written ({dataRows} rows)");

            // latency_m2p (9列目) に捏造値が入っていないこと。
            // 合成ベンチマークやフレーム時間で埋めると、60fpsでは約16msという
            // 「§10の20ms要求を満たしているように見える」値が全行に並び、
            // §11.2「CSV解析で20msを評価する」が測定ではなく構造によって合格する。
            // 実測経路ができるまでは -1 (未計測) でなければならない
            bool latencyHonest = true;
            int latencyChecked = 0;
            for (int i = 1; i < lines.Length && latencyChecked < 300; i++)
            {
                string[] cols = lines[i].Split(',');
                if (cols.Length < 9) { latencyHonest = false; break; }
                if (!double.TryParse(cols[8], System.Globalization.NumberStyles.Float,
                                     System.Globalization.CultureInfo.InvariantCulture,
                                     out double m2p)) { latencyHonest = false; break; }
                if (m2p >= 0) { latencyHonest = false; break; } // 実測が無いのに値が入っている
                latencyChecked++;
            }
            Check(latencyHonest && latencyChecked > 0,
                $"telemetry: latency_m2p reports -1 while no real M2P measurement exists " +
                $"(checked {latencyChecked} rows)");

            // タイムスタンプが単調増加かつ10ms刻み(100Hz)であること。
            // 書込時刻を使うと1フレーム内の複数行が同一msになり解析不能になる
            bool monotonic10ms = true;
            long prev = -1;
            int checkedRows = 0;
            for (int i = 1; i < lines.Length && checkedRows < 300; i++)
            {
                string[] cols = lines[i].Split(',');
                if (cols.Length < 9) { monotonic10ms = false; break; }
                if (!long.TryParse(cols[0], out long ts)) { monotonic10ms = false; break; }
                if (prev >= 0 && ts - prev != 10) { monotonic10ms = false; break; }
                prev = ts;
                checkedRows++;
            }
            Check(monotonic10ms, "telemetry: timestamps monotonic at 10ms (100Hz) spacing");
        }
        else
        {
            Check(false, "telemetry: CSV file created on disk");
        }

        var record = session.LastRecord;
        Check(record != null, "record: LastRecord created");
        if (record != null)
        {
            Check(record.distanceMeters >= 55f, $"record: distance ~goal ({record.distanceMeters:F1}m)");
            Check(!string.IsNullOrEmpty(record.grade), "record: grade assigned");
            Check(record.paceTimeline.Count >= 2, $"record: paceTimeline sampled ({record.paceTimeline.Count})");

            // 走った経路(ホームの地図・ルート選択の過去ルートカード)。ノイズ下の直進(Step 1c)で
            // 送った GPS fix から作られる。カウントダウン中の静止テストの fix は経路に入らない
            Check(record.route.Count >= 2, $"record: route recorded from the run's GPS fixes ({record.route.Count} points)");
            bool routeNearRun = record.route.Count > 0;
            foreach (RoutePoint p in record.route)
                routeNearRun &= System.Math.Abs(p.lat - NoiseBaseLat) < 0.001 && System.Math.Abs(p.lon - NoiseBaseLon) < 0.001;
            Check(routeNearRun, "record: route points are where the run happened (no 0,0 or stray fixes)");
            string historyJson = SwiftMessageSender.BuildHistoryJson(new List<RunSessionRecord> { null, record });
            Check(historyJson.StartsWith("{\"event\":\"HistoryData\",\"sessions\":[{") && historyJson.Contains("\"route\":[[34.69"),
                "history: HistoryData carries the route to Swift (and skips null records without a stray comma)");

            // 保存できたかを結果に載せる(失敗すると Swift の結果画面が「保存に失敗しました」を出す)
            Check(session.LastSaveSucceeded, "record: the run was saved to the history store");
            Check(SwiftMessageSender.BuildSessionResultJson(record, session.LastSaveSucceeded).Contains("\"saved\":true"),
                "result: SessionEnded tells Swift the run was saved");
            Check(SwiftMessageSender.BuildSessionResultJson(record, false).EndsWith(",\"saved\":false}"),
                "result: a failed save reaches Swift as saved:false");
            // 結果画面(S7)の「詳細」に出す疲労度(§4.3)
            Check(SwiftMessageSender.BuildSessionResultJson(record, true).Contains("\"fatigue\":"),
                "result: SessionEnded carries the fatigue index for the details sheet");
            // 保存済みの走行で「再試行」が来ても二重に保存しない(成功扱いで何もしない)
            int savedFilesBefore = SessionDataStore.LoadAllSessions().Count;
            Check(session.RetrySave() && SessionDataStore.LoadAllSessions().Count == savedFilesBefore,
                "result: retrying the save of an already-saved run does not write it twice");
        }
    }
}
#endif
