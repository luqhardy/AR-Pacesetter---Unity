#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: 本走行の後: ゴースト再走・バイタル警告・追い抜き・障害物停止・強制終了・ルート逸脱・離隔待機。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{

    private IEnumerator RunPostRunScenarios(ARSessionManagerBridge bridge, AvatarEngine engine, RunSessionController session, GhostPaceDriver ghost, GroundSnap groundSnap, RunSessionRecord record)
    {
        Vector3 runDirection = Vector3.forward; // 本走行と同じ方向(+Z)
        // ── Step 3: ゴースト再走(保存した記録と競走) ──────────────────────
        string ghostIso = record != null ? record.dateIso : "";
        bridge.OnSwiftCommand(
            "{\"command\":\"StartSession\",\"targetPaceKmH\":13.0,\"distanceKm\":0.5," +
            "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0," +
            $"\"mode\":\"ghost\",\"ghostDateIso\":\"{ghostIso}\"}}");
        yield return WaitScaled(0.5f);

        Check(engine.HasStarted && !engine.IsSessionEnded, "restart: second run started after reset");
        Check(ghost != null && ghost.IsActive, "ghost: GhostPaceDriver active");

        float startWait = 0f;
        while (!engine.IsRunMotionActive && startWait < 6f)
        {
            startWait += Time.deltaTime;
            yield return null;
        }
        Check(engine.IsRunMotionActive, "restart: second countdown reaches START");

        // 少し走ってゴーストペース追従を確認
        for (float t = 0; t < 3f; t += Time.deltaTime)
        {
            MoveRig(runDirection * RunSpeedMetersPerSecond * Time.deltaTime);
            yield return null;
        }
        Check(engine.GetTargetSpeed() > 0.5f, "ghost: avatar moving at ghost pace");

        // ── Step 3b: バイタル警告 (HR185以上 → 深青 + CalmDownサイン) ─────────
        var visuals = FindFirstObjectByType<AvatarVisualsAndActions>(FindObjectsInactive.Include);
        var gestures = FindFirstObjectByType<ProceduralGestureDriver>(FindObjectsInactive.Include);
        bool sawVitalWarning = false;
        bool sawCalmGesture = false;
        // エディタHRシミュレータが値を上書きするため、毎フレーム注入しつつ監視
        for (float t = 0; t < 1.5f && !(sawVitalWarning && sawCalmGesture); t += Time.deltaTime)
        {
            bridge.OnSwiftCommand("{\"command\":\"UpdateMetrics\",\"paceKmH\":13.0,\"heartRate\":195,\"distanceKm\":0.02}");
            if (visuals != null && visuals.IsVitalWarningActive) sawVitalWarning = true;
            if (gestures != null && gestures.ActiveGesture == "CalmDown") sawCalmGesture = true;
            yield return null;
        }
        Check(sawVitalWarning, "vital: deep-blue warning at HR>=185");
        Check(sawCalmGesture, "vital: procedural calm-down gesture playing");
        bridge.OnSwiftCommand("{\"command\":\"UpdateMetrics\",\"paceKmH\":13.0,\"heartRate\":150,\"distanceKm\":0.02}");
        yield return WaitScaled(0.3f);

        // ── Step 3b-2: 追い抜きリアクション (Features #8/#9) ──────────────────
        // ユーザーがアバターより速く走り続けると、アバターは「譲る(BeingOvertaken)」
        // または「抜き返しスプリント(Overtaking)」で反応する
        bool sawOvertakeReaction = false;
        float otElapsed = 0f;
        while (otElapsed < 6f)
        {
            otElapsed += Time.deltaTime;
            MoveRig(runDirection * 9f * Time.deltaTime); // 全力疾走
            if (engine.CurrentOvertakeState != AvatarEngine.OvertakeState.None)
            {
                sawOvertakeReaction = true;
                break;
            }
            yield return null;
        }
        Check(sawOvertakeReaction, "overtake: reaction state triggered by fast user");

        // 通過後は通常ペーシングへ復帰する
        otElapsed = 0f;
        while (engine.CurrentOvertakeState != AvatarEngine.OvertakeState.None && otElapsed < 8f)
        {
            otElapsed += Time.deltaTime;
            MoveRig(runDirection * 9f * Time.deltaTime);
            yield return null;
        }
        Check(engine.CurrentOvertakeState == AvatarEngine.OvertakeState.None,
            "overtake: returned to normal pacing");

        // 通常速度へ戻して体勢回復
        for (float t = 0; t < 1.5f; t += Time.deltaTime)
        {
            MoveRig(runDirection * RunSpeedMetersPerSecond * Time.deltaTime);
            yield return null;
        }

        // ── Step 3c: 障害物停止 (断崖・壁 → 足踏み待機 → 解除で再開) ──────────
        if (groundSnap != null)
        {
            groundSnap.SimulateObstacle = true;
            yield return WaitScaled(0.4f);
            Check(engine.IsHalted, "obstacle: avatar halts at simulated wall");

            // 停止中にユーザーが追い越す状況を作る(実機で「アバターが消えた」ケース)
            MoveRig(CamForwardFlat() * 4.0f);
            yield return WaitScaled(0.3f);

            groundSnap.SimulateObstacle = false;
            yield return WaitScaled(0.4f);
            Check(!engine.IsHalted, "obstacle: avatar resumes when path clears");

            // 解除後、置き去りにされたアバターが前方の定位置へ戻ってくること。
            // アンカーを取り直していないと古い位置から復帰するため視界に戻らない
            yield return WaitScaled(2.0f);
            Vector3 toAvatar = engine.transform.position - _cameraMover.position;
            toAvatar.y = 0f;
            float leadAfterClear = toAvatar.magnitude;
            bool inFront = Vector3.Dot(toAvatar.normalized, CamForwardFlat()) > 0f;
            Check(inFront && leadAfterClear < 6.0f,
                $"obstacle: avatar returns in front after the wall clears (lead {leadAfterClear:F1}m, inFront={inFront})");
        }

        // ── Step 3c2: 走行中にアプリを終了(スワイプ)されても記録が消えないこと ──
        // 記録は FinishRun でしか保存されないため、走行中に殺されるとその走行は
        // まるごと消えていた。背面移行のたびにスナップショットを書き、次回起動で昇格する
        {
            int historyBefore = SessionDataStore.LoadAllSessions().Count;

            session.PersistInterruptedSnapshot(); // = OnApplicationPause(true) と同じ経路
            Check(SessionDataStore.HasInterruptedSnapshot(),
                "interrupt: a snapshot is written when the app backgrounds mid-run");
            Check(SessionDataStore.LoadAllSessions().Count == historyBefore,
                "interrupt: the snapshot stays out of the history until promoted");

            RunSessionRecord restored = SessionDataStore.TryPromoteInterruptedSnapshot(out string promotedPath);
            Check(restored != null && restored.wasInterrupted,
                "interrupt: the snapshot is promoted into the history on the next launch");
            Check(restored != null && restored.distanceMeters > 0f,
                $"interrupt: the restored run keeps its distance ({(restored != null ? restored.distanceMeters : 0f):F0}m)");
            Check(!SessionDataStore.HasInterruptedSnapshot(),
                "interrupt: the snapshot is consumed by the promotion");
            Check(SessionDataStore.LoadAllSessions().Count == historyBefore + 1,
                "interrupt: the interrupted run now appears in the history");

            // 検証で作った履歴を残さない
            if (!string.IsNullOrEmpty(promotedPath) && System.IO.File.Exists(promotedPath))
                System.IO.File.Delete(promotedPath);
        }

        // 地面判定は上向きの面のみを採用する(壁を床と誤認するとアバターが跳ね上がる)。
        // エディタのシーンには実測フロアが無いため、暫定床が維持されることで代替検証する
        if (groundSnap != null)
            Check(!groundSnap.HasMeasuredFloor,
                "ground: no wall/ceiling was mistaken for a measured floor");

        // LiDARの検出範囲外へ出ても床を保持し続けること。
        // (実機ではPlaneWithinInfinityで平面を延長し、それも無ければ確定床を保持する)
        //
        // 注意: ここでカメラを一瞬でテレポートさせると、アンカー補間が追随できず
        // 後続シナリオの初期状態まで壊す。実走と同じく**連続的に**前進させる
        if (groundSnap != null && _cameraMover != null)
        {
            float floorBeforeWalk = groundSnap.ResolvedFloorY;
            bool floorHeld = true;
            float walked = 0f;

            while (walked < 6.0f)
            {
                float step = RunSpeedMetersPerSecond * Mathf.Min(Time.deltaTime, 0.05f);
                MoveRig(CamForwardFlat() * step);
                walked += step;

                if (Mathf.Abs(groundSnap.ResolvedFloorY - floorBeforeWalk) > 0.01f)
                    floorHeld = false;

                yield return null;
            }

            Check(floorHeld,
                $"ground: floor holds while walking beyond any detected surface " +
                $"({floorBeforeWalk:F2} → {groundSnap.ResolvedFloorY:F2})");

            // 前進を止めてアバターが定位置へ戻るのを待つ
            yield return WaitScaled(1.5f);
            Vector3 lead = engine.transform.position - _cameraMover.position;
            lead.y = 0f;
            Check(lead.magnitude < 6.0f,
                $"ground: avatar still tracking after leaving the mapped area (lead {lead.magnitude:F1}m)");
        }

        // ── Step 3d: ルート逸脱 → サイレント復帰 ─────────────────────────────
        var recoverer = FindFirstObjectByType<SilentRouteRecoverer>(FindObjectsInactive.Include);
        var safetyLogger = FindFirstObjectByType<SafetyEventLogger>(FindObjectsInactive.Include);
        if (recoverer != null)
        {
            int eventsBefore = safetyLogger != null ? safetyLogger.Events.Count : 0;

            recoverer.SimulateDeviation = true;
            yield return WaitScaled(0.4f);
            Check(recoverer.IsRecovering && engine.IsOverriddenByRecovery,
                "deviation: silent recovery engaged");
            Check(safetyLogger == null || safetyLogger.Events.Count > eventsBefore,
                "deviation: safety event logged with position");

            recoverer.SimulateDeviation = false;
            yield return WaitScaled(0.4f);
            Check(!engine.IsOverriddenByRecovery, "deviation: normal pacing restored");
        }

        // ── Step 3e: 離隔待機 (10mで座標固定+手招き → 7mで再開) ─────────────
        // 通常追従ではアバターは常にユーザー+3mへアンカーされるため、
        // 10m離隔は「アバターが停止中(障害物等)にユーザーが離れる」ケースで発生する。
        // その実運用シナリオを再現する: 壁で停止→ユーザーが先へ進む→待機+手招き
        if (groundSnap != null)
        {
            groundSnap.SimulateObstacle = true; // アバターを座標固定
            yield return WaitScaled(0.2f);

            float waitElapsed = 0f;
            while (!engine.IsWaitingForUser && waitElapsed < 15f)
            {
                waitElapsed += Time.deltaTime;
                MoveRig(runDirection * RunSpeedMetersPerSecond * Time.deltaTime);
                yield return null;
            }
            Check(engine.IsWaitingForUser, "wait: avatar holds & beckons at 10m separation");
            yield return null; // ジェスチャー判定はLateUpdateで更新される
            Check(gestures != null && gestures.ActiveGesture == "Beckon",
                "wait: procedural beckon gesture playing");

            groundSnap.SimulateObstacle = false; // 障害解除(待機状態は距離条件で継続)

            // アバター方向へ戻って追いつく(7mで再開)
            waitElapsed = 0f;
            while (engine.IsWaitingForUser && waitElapsed < 15f)
            {
                waitElapsed += Time.deltaTime;
                Vector3 toAvatar = engine.transform.position - _cameraMover.position;
                toAvatar.y = 0;
                if (toAvatar.sqrMagnitude > 0.01f)
                    MoveRig(toAvatar.normalized * 6f * Time.deltaTime);
                yield return null;
            }
            Check(!engine.IsWaitingForUser, "wait: pacing resumes when user catches up (7m)");
        }

        // コーナー前に直進で体勢を整える(待機解除直後の過渡を収束させる)
        for (float t = 0; t < 4.0f; t += Time.deltaTime)
        {
            MoveRig(runDirection * RunSpeedMetersPerSecond * Time.deltaTime);
            yield return null;
        }
    }
}
#endif
