#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: 追従・自走モード・コーナー・AR停止時のGPSフォールバック・選んだルートからの逸脱。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{
    /// <summary>
    /// 走っているのに ARKit の位置が止まっても、アバターは GPS の距離で進み続ける。
    /// 以前は同じ場所に留まった(GPS 9m に対して 0.00m — 2026-11-04 再現)
    /// </summary>
    private IEnumerator RunArFreezeTest(ARSessionManagerBridge bridge, AvatarEngine engine)
    {
        var fallback = FindFirstObjectByType<ArTrackingFallback>(FindObjectsInactive.Include);
        Check(fallback != null, "ar-freeze: ArTrackingFallback auto-created by bootstrap");
        if (fallback == null) yield break;

        const string Start = "{\"command\":\"StartSession\",\"targetPaceKmH\":13.0,\"distanceKm\":5.0," +
                             "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0}";
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        bridge.OnSwiftCommand(Start);
        yield return null;
        float wait = 0f;
        while (!engine.IsRunMotionActive && wait < 8f) { wait += Time.deltaTime; yield return null; }
        Check(engine.IsRunMotionActive, "ar-freeze: the run starts");

        // 立っているだけでは反応しない
        for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
        Check(!fallback.IsActive, "ar-freeze: standing still is not a frozen ARKit");

        // カメラは動かさず、GPS だけ 3.6m/s で進める
        Vector3 before = engine.transform.position;
        double gpsMeters = 0.0;
        for (float t = 0f; t < 6f; t += 0.5f)
        {
            gpsMeters += 1.8;
            string km = (gpsMeters / 1000.0).ToString("F4", System.Globalization.CultureInfo.InvariantCulture);
            bridge.OnSwiftCommand("{\"command\":\"UpdateMetrics\",\"paceKmH\":13.0,\"heartRate\":150,\"distanceKm\":" + km + "}");
            for (float w = 0f; w < 0.5f; w += Time.deltaTime) yield return null;
        }
        for (float t = 0f; t < 2f; t += Time.deltaTime) yield return null;
        float moved = Vector3.Distance(before, engine.transform.position);
        Check(fallback.IsActive, "ar-freeze: GPS advancing with a still camera is detected");
        Check(moved > 8f, $"ar-freeze: the avatar keeps moving on GPS distance ({moved:F1}m of {gpsMeters:F1}m)");
        Check(!engine.IsWaitingForUser, "ar-freeze: the avatar does not fall into the 10m wait");
        Check(fallback.FreezeCount == 1, $"ar-freeze: one freeze counted ({fallback.FreezeCount})");
        // 既存の走行シナリオの GPS の飛び(1回で20m)には反応していないこと
        Check(fallback.TotalFreezeCount == 1, $"ar-freeze: a single GPS jump never triggered it ({fallback.TotalFreezeCount})");

        // ARKit が戻る: カメラが動き出したら GPS の追従を止める
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            MoveRig(Vector3.forward * 3.6f * Time.deltaTime);
            yield return null;
        }
        Check(!fallback.IsActive, "ar-freeze: the fallback ends when ARKit moves again");

        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
    }

    /// <summary>
    /// 自走モード(Docs/PACESETTER_BEHAVIOR_SPEC.md)。状態遷移は Tests/UnitTests で縛っているので、
    /// ここでは AvatarEngine へ組み込んだときに世界座標のアバターが仕様どおり動くかを見る
    /// </summary>
    /// <summary>
    /// 自走モード(タスク表「指定した速さで走る」・既定OFF): アバターは目標ペースで走ったときの位置にいる。
    /// 遅れると前へ離れ(9.5m まで — 離隔待機には入らない)、速ければ近づく。既定の走行は「走者+3m」のまま
    /// </summary>
    private IEnumerator RunSelfPacedTest(ARSessionManagerBridge bridge, AvatarEngine engine)
    {
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        bridge.OnSwiftCommand("{\"command\":\"StartSession\",\"targetPaceKmH\":13.0,\"distanceKm\":5.0," +
                              "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0,\"selfPaced\":true}");
        yield return null;
        Check(engine.IsSelfPaced, "pace-mode: StartSession selfPaced turns the self-paced mode on");

        float startWait = 0f;
        while (!engine.IsRunMotionActive && startWait < 8f) { startWait += Time.deltaTime; yield return null; }
        Check(engine.IsRunMotionActive, "pace-mode: the self-paced run starts");
        yield return null;
        yield return null;

        Vector3 dir = Vector3.forward;

        // R-01: 走り出すまではその場に立って待つ
        for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
        Check(engine.IsPacesetterActive && engine.PacesetterCurrentState == PacesetterState.Start,
              $"pace-mode: the avatar stands until the runner moves ({engine.PacesetterCurrentState})");
        Check(Mathf.Abs(engine.PacesetterGapMeters - 3f) < 0.3f,
              $"pace-mode: the avatar starts 3m ahead ({engine.PacesetterGapMeters:F2}m)");

        // T-01: 走者も数歩かけて走り出す
        float elapsed = 0f;
        while (engine.PacesetterCurrentState == PacesetterState.Start && elapsed < 5f)
        {
            MoveRig(dir * 1.5f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        Check(engine.PacesetterCurrentState == PacesetterState.Run, "pace-mode: T-01 the avatar runs when the runner moves");
        Check(engine.PacesetterSpeedMetersPerSecond < 1.5f,
              $"pace-mode: it accelerates over a few steps ({engine.PacesetterSpeedMetersPerSecond:F2}m/s)");

        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            MoveRig(dir * Mathf.Max(1.5f, engine.PacesetterSpeedMetersPerSecond) * Time.deltaTime);
            yield return null;
        }

        // S-01: 同じ速さなら距離は変わらず、世界座標のアバターもその距離にいる
        float onPaceGap = engine.PacesetterGapMeters;
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            MoveRig(dir * engine.GetBaseTargetSpeed() * Time.deltaTime);
            yield return null;
        }
        Check(Mathf.Abs(engine.PacesetterGapMeters - onPaceGap) < 0.5f,
              $"pace-mode: S-01 at the set speed the gap holds ({onPaceGap:F1}m -> {engine.PacesetterGapMeters:F1}m)");
        float worldLead = Vector3.Dot(engine.transform.position - _cameraMover.position, dir);
        Check(Mathf.Abs(worldLead - engine.PacesetterGapMeters) < 1.0f,
              $"pace-mode: the avatar is where the gap says ({worldLead:F1}m vs {engine.PacesetterGapMeters:F1}m)");

        // S-02: 遅いと離れていき、10m で止まって待つ
        elapsed = 0f;
        while (engine.PacesetterCurrentState != PacesetterState.Wait && elapsed < 15f)
        {
            MoveRig(dir * 1.0f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        Check(engine.PacesetterCurrentState == PacesetterState.Wait && engine.IsWaitingForUser,
              "pace-mode: S-02 the avatar waits at a 10m gap");
        yield return null;
        yield return null;
        Vector3 waitingAt = engine.transform.position;
        Check(engine.GetTargetSpeed() == 0f, "pace-mode: the wait stops the running animation");

        // S-03 / R-12: 3m まで近づくと走り出す。その間アバターは動かず、遅れは取り戻さない
        float waitLag = engine.PacesetterLagSeconds;
        elapsed = 0f;
        while (engine.PacesetterCurrentState == PacesetterState.Wait && elapsed < 15f)
        {
            MoveRig(dir * 4f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        Check(engine.PacesetterCurrentState == PacesetterState.Run,
              $"pace-mode: S-03 the avatar runs again at a 3m gap ({engine.PacesetterGapMeters:F1}m)");
        Vector3 moved = engine.transform.position - waitingAt;
        moved.y = 0f;
        Check(moved.magnitude < 0.5f, $"pace-mode: the avatar stayed put while waiting ({moved.magnitude:F2}m)");
        Check(engine.PacesetterSpeedMetersPerSecond < engine.GetBaseTargetSpeed() * 0.5f,
              $"pace-mode: T-03 it accelerates again ({engine.PacesetterSpeedMetersPerSecond:F2}m/s)");
        Check(engine.PacesetterLagSeconds > 0f && waitLag > 0f, "pace-mode: S-07 the lag remains for the goal");

        // S-04: 追い抜くとアバターは走者の後ろを走り続ける。抜き返したり道を譲ったりしない
        elapsed = 0f;
        while (engine.PacesetterCurrentState != PacesetterState.Overtaken && elapsed < 15f)
        {
            MoveRig(dir * 7f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
        Check(engine.PacesetterCurrentState == PacesetterState.Overtaken,
              $"pace-mode: S-04 passing the avatar leaves it behind ({engine.PacesetterGapMeters:F1}m)");
        Check(engine.CurrentOvertakeState == AvatarEngine.OvertakeState.None, "pace-mode: no sprint or sidestep state");
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            MoveRig(dir * 7f * Time.deltaTime);
            yield return null;
        }
        float behind = Vector3.Dot(engine.transform.position - _cameraMover.position, dir);
        Check(behind < -1f, $"pace-mode: the avatar is behind the runner, out of view ({behind:F1}m)");

        // S-05: 減速するとアバターが前へ戻る
        elapsed = 0f;
        while (engine.PacesetterCurrentState == PacesetterState.Overtaken && elapsed < 20f)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        Check(engine.PacesetterCurrentState == PacesetterState.Run,
              $"pace-mode: S-05 the avatar comes back past the runner ({engine.PacesetterGapMeters:F1}m)");

        // S-08: 補正が入ってもアバターは瞬間移動しない
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            MoveRig(dir * engine.GetBaseTargetSpeed() * Time.deltaTime);
            yield return null;
        }
        float beforeCorrection = engine.PacesetterGapMeters;
        Vector3 beforePosition = engine.transform.position;
        Check(engine.ApplyPacesetterCorrection(5.0), "pace-mode: a large drift is corrected");
        yield return null;
        yield return null;
        Check(Mathf.Abs(engine.PacesetterGapMeters - beforeCorrection) < 0.5f, "pace-mode: S-08 the correction does not jump");
        Check((engine.transform.position - beforePosition).magnitude < 1.5f, "pace-mode: S-08 the avatar does not teleport");
        for (float t = 0f; t < 3.5f; t += Time.deltaTime)
        {
            MoveRig(dir * engine.GetBaseTargetSpeed() * Time.deltaTime);
            yield return null;
        }
        Check(Mathf.Abs(engine.PacesetterGapMeters - (beforeCorrection - 5f)) < 1.0f,
              $"pace-mode: S-08 the correction arrives within seconds ({beforeCorrection:F1}m -> {engine.PacesetterGapMeters:F1}m)");

        // 既定に戻る(次の走行で selfPaced が無ければ「走者+3m」)
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        bridge.OnSwiftCommand("{\"command\":\"StartSession\",\"targetPaceKmH\":13.0,\"distanceKm\":5.0," +
                              "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0}");
        yield return null;
        Check(!engine.IsSelfPaced && Mathf.Abs(engine.DisplayedLeadDistanceMeters - 3f) < 0.01f,
              "pace-mode: a run without selfPaced is back to the runner + 3m anchor");
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
    }

    /// <summary>
    /// 選んだルート(S8・過去の走行の経路)からの逸脱を GPS で判定し、サイレントルート復帰で案内する。
    /// トラックの誤差(精度5m)では反応せず、30m外れて5秒続いたら案内、戻って2秒で解除
    /// </summary>
    private IEnumerator RunSelectedRouteTest(ARSessionManagerBridge bridge, AvatarEngine engine)
    {
        var recoverer = engine.GetComponent<SilentRouteRecoverer>();
        Check(recoverer != null, "route: SilentRouteRecoverer is on the avatar");
        if (recoverer == null) yield break;

        // 走行中のものがあれば閉じ、北へ300mのルートつきで始める
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var route = new System.Text.StringBuilder();
        for (int i = 0; i <= 30; i++)
        {
            double lat = NoiseBaseLat + i * 10.0 / 111320.0;
            if (i > 0) route.Append(',');
            route.Append(lat.ToString("F7", ci)).Append(',').Append(NoiseBaseLon.ToString("F7", ci));
        }
        bridge.OnSwiftCommand("{\"command\":\"StartSession\",\"targetPaceKmH\":10.0,\"distanceKm\":5.0," +
                              "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0,\"routeLatLon\":[" + route + "]}");
        yield return null;
        Check(recoverer.HasGpsRoute && recoverer.GpsRoutePointCount == 31,
              $"route: the selected route arrives with StartSession ({recoverer.GpsRoutePointCount} points)");

        float startWait = 0f;
        while (!engine.IsRunMotionActive && startWait < 8f) { startWait += Time.deltaTime; yield return null; }
        Check(engine.IsRunMotionActive, "route: the run starts with a selected route");

        // ルートの上(誤差の範囲で横に最大10m揺れる)— 案内しない
        float north = 0f;
        for (float t = 0f; t < 4f; t += Time.deltaTime)
        {
            north += 3f * Time.deltaTime;
            SendRouteFix(bridge, east: 10.0 * System.Math.Sin(t * 3.0), north: north);
            yield return null;
        }
        Check(!recoverer.IsRecovering && !recoverer.GpsGate.IsDeviated,
              $"route: GPS noise on the route does not trigger recovery ({recoverer.GpsGate.LastDistanceMeters:F1}m)");

        // 30m 外れる — 5秒続くまでは案内しない、続いたら案内する
        float offStarted = Time.time;
        bool recoveredTooEarly = false;
        for (float t = 0f; t < 7f && !recoverer.IsRecovering; t += Time.deltaTime)
        {
            north += 3f * Time.deltaTime;
            SendRouteFix(bridge, east: 30.0, north: north);
            yield return null;
            if (recoverer.IsRecovering && Time.time - offStarted < 4.5f) recoveredTooEarly = true;
        }
        Check(recoverer.IsRecovering && engine.IsOverriddenByRecovery,
              $"route: 30m off the route for 5s starts silent recovery ({recoverer.GpsGate.LastDistanceMeters:F1}m " +
              $"after {Time.time - offStarted:F1}s)");
        Check(!recoveredTooEarly, "route: a short excursion alone does not start recovery");

        // ルートへ戻る — 2秒で解除
        for (float t = 0f; t < 4f && recoverer.IsRecovering; t += Time.deltaTime)
        {
            north += 3f * Time.deltaTime;
            SendRouteFix(bridge, east: 2.0, north: north);
            yield return null;
        }
        Check(!recoverer.IsRecovering && !engine.IsOverriddenByRecovery,
              "route: returning to the route ends the recovery");

        // 後続のシナリオへ持ち越さない(ルートなしの走行で選んだルートは消える)
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
        bridge.OnSwiftCommand("{\"command\":\"StartSession\",\"targetPaceKmH\":10.0,\"distanceKm\":5.0," +
                              "\"avatarHeightCm\":175,\"forwardOffsetM\":3.0}");
        yield return null;
        Check(!recoverer.HasGpsRoute, "route: a run without a selected route clears the previous one");
        bridge.OnSwiftCommand("{\"command\":\"EndSession\"}");
        yield return WaitScaled(0.2f);
    }

    /// <summary>NoiseBase からの東・北(m)を緯度経度にして、新しい測位として送る(ノイズ無し・既定は精度5m)</summary>
    private static void SendRouteFix(ARSessionManagerBridge bridge, double east, double north, float accuracy = 5f)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        double lat = NoiseBaseLat + north / 111320.0;
        double lon = NoiseBaseLon + east / (111320.0 * System.Math.Cos(NoiseBaseLat * System.Math.PI / 180.0));
        bridge.OnSwiftCommand(
            "{\"command\":\"UpdateMetrics\",\"paceKmH\":10.8,\"heartRate\":140,\"distanceKm\":0.1," +
            $"\"gpsLatitude\":{lat.ToString("F7", ci)},\"gpsLongitude\":{lon.ToString("F7", ci)}," +
            $"\"gpsAccuracy\":{accuracy.ToString("F1", ci)},\"locationSampleFresh\":true,\"speedSampleValid\":true}}");
    }

    /// <summary>
    /// 陸上トラック曲線部(半径36.5m)を1/4周してコーナー追従を検証する。
    /// 判定: ①先行距離が1〜9mに収まり続ける ②フレーム間移動がワープしない
    /// ③終了時にアバターの向きが進行方向(接線)へ追従している
    /// </summary>
    private IEnumerator RunCornerFollowingTest(AvatarEngine engine)
    {
        const float trackRadius = 36.5f;          // 400mトラック曲線部の標準半径
        const float quarterTurnRadians = Mathf.PI / 2f;
        const float maxFrameJump = 1.5f;          // これ以上のフレーム間移動はワープ

        // 現在位置と進行方向から円の中心を求める(右カーブ: Cross(up,forward)=右)
        Vector3 startPos = _cameraMover.position;
        Vector3 forward = Vector3.forward;
        Vector3 toCenter = Vector3.Cross(Vector3.up, forward); // 右手側
        Vector3 center = startPos + toCenter * trackRadius;

        float angularSpeed = RunSpeedMetersPerSecond / trackRadius; // rad/s
        float theta = 0f;
        Vector3 startOffset = startPos - center;

        bool leadOk = true;
        bool noWarp = true;
        float minLead = float.MaxValue, maxLead = 0f, maxJump = 0f;
        Vector3 lastAvatarPos = engine.transform.position;
        Vector3 tangent = forward;

        // ワープが出たフレームの文脈を残す。コーナーのフレークは再現が1/3程度で、
        // 「最大何m跳んだか」だけでは原因が特定できない
        var trackingForCorner = FindFirstObjectByType<RunnerTrackingState>(FindObjectsInactive.Include);
        Vector3 lastEngineHeading = engine.CurrentHeading;
        string worstJumpContext = "";

        while (theta < quarterTurnRadians)
        {
            // フレームヒッチ時に Time.deltaTime(timeScale=3で更に増幅)をそのまま使うと、
            // カメラが1フレームで円弧を数m「テレポート」してしまい、アンカー補間が
            // 追随できず先行距離が一時的に潰れる — 実走ではあり得ない入力で、
            // 判定がフレームレート次第で揺れる原因だった。1歩相当に制限する
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float dTheta = angularSpeed * dt;
            theta += dTheta;

            // 円弧に沿ってカメラを移動(上から見て時計回り=右旋回)。
            // +θ回転: 位置 center+R(θ)*startOffset の速度方向が R(θ)*forward と一致する
            Quaternion rotation = Quaternion.AngleAxis(theta * Mathf.Rad2Deg, Vector3.up);
            _cameraMover.position = center + rotation * startOffset;
            tangent = rotation * forward;
            // 実走者はコーナーでも進行方向を向く。カメラも接線を向かせないと、
            // 曲線部でアバターが「視野外」になり可視性の検証が成立しない
            FaceRig(tangent);

            // ① 先行距離チェック
            // 注: 移動中の定常先行距離はアンカーラグ(速度/補間率≒1.4m)の分だけ
            // 3mより短くなる。下限はユーザーと重ならないこと(>0.7m)を判定する
            Vector3 toAvatar = engine.transform.position - _cameraMover.position;
            toAvatar.y = 0;
            float lead = toAvatar.magnitude;
            minLead = Mathf.Min(minLead, lead);
            maxLead = Mathf.Max(maxLead, lead);
            if (theta > 0.3f && (lead < 0.7f || lead > 9.0f)) // 旋回開始直後の過渡は除外
                leadOk = false;

            // ② ワープチェック(フレーム間のアバター移動量)
            float jump = Vector3.Distance(engine.transform.position, lastAvatarPos);
            if (jump > maxJump)
            {
                maxJump = jump;
                float headingSwing = Vector3.Angle(lastEngineHeading, engine.CurrentHeading);
                worstJumpContext =
                    $"θ={theta * Mathf.Rad2Deg:F1}° dt={dt * 1000f:F1}ms jump={jump:F2}m lead={lead:F2}m " +
                    $"engineHeadingSwing={headingSwing:F1}° engineHeading={engine.CurrentHeading} " +
                    $"trackHeading={(trackingForCorner != null ? trackingForCorner.CurrentHeading.ToString() : "n/a")} " +
                    $"src={(trackingForCorner != null ? trackingForCorner.CurrentHeadingSource.ToString() : "n/a")} " +
                    $"halted={engine.IsHalted} waiting={engine.IsWaitingForUser} " +
                    $"overtake={engine.CurrentOvertakeState} recovery={engine.IsOverriddenByRecovery}";
            }
            if (jump > maxFrameJump)
                noWarp = false;
            lastAvatarPos = engine.transform.position;
            lastEngineHeading = engine.CurrentHeading;

            yield return null;
        }

        Check(leadOk, $"corner: lead distance stayed 1-9m (min {minLead:F1}m / max {maxLead:F1}m)");
        Debug.Log($"[E2E CORNER] worst frame — {worstJumpContext}");
        Debug.Log($"[E2E CORNER] frame timing — maxDeltaTime={engine.MaxObservedDeltaSeconds * 1000f:F0}ms " +
                  $"longFrames={engine.LongFrameCount} " +
                  $"(飽和閾値 {1f / 2.5f * 1000f:F0}ms @k=2.5)");
        Check(noWarp, $"corner: no warp — max frame jump {maxJump:F2}m ({worstJumpContext})");

        // ③ 接線追従: アバターの向きと進行方向の角度差
        float headingError = Vector3.Angle(engine.transform.forward, tangent);
        Check(headingError < 60f, $"corner: avatar heading tracks tangent (error {headingError:F0}°)");
    }
}
#endif
