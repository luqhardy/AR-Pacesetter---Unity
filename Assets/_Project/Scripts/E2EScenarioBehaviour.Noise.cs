#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: 手ブレ+測位ノイズの注入と、ノイズ下の静止・直進。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{
    // ── ノイズ注入の共通部 ────────────────────────────────────────────────
    private const double NoiseBaseLat = 34.6937, NoiseBaseLon = 135.5023;
    private const float  NoiseGpsAccuracy = 8f;        // 屋内〜街中の典型
    private const float  NoiseGpsMeters = 4f;          // 精度8mなら ±4m のふらつきは普通
    private const float  NoiseHandJitterMeters = 0.02f; // 手ブレ ±2cm
    private readonly System.Random _noiseRng = new System.Random(20260911);
    private float Noise(float amp) => (float)(_noiseRng.NextDouble() * 2.0 - 1.0) * amp;
    private Vector3 _noiseOrigin;      // GPS座標の原点に対応するAR位置
    private bool _noiseOriginSet;

    /// <summary>AR の +Z を北、+X を東として緯度経度へ写し、UpdateMetrics として送る。</summary>
    private void SendNoisyGpsFix(ARSessionManagerBridge bridge, Vector3 truePos,
                                 double distanceKm, double paceKmH, bool speedValid)
    {
        if (!_noiseOriginSet) { _noiseOrigin = truePos; _noiseOriginSet = true; }
        Vector3 posFromStart = truePos - _noiseOrigin;
        double north = posFromStart.z + Noise(NoiseGpsMeters);
        double east  = posFromStart.x + Noise(NoiseGpsMeters);
        double lat = NoiseBaseLat + north / 111320.0;
        double lon = NoiseBaseLon + east / (111320.0 * System.Math.Cos(NoiseBaseLat * System.Math.PI / 180.0));
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        bridge.OnSwiftCommand(
            "{\"command\":\"UpdateMetrics\"," +
            $"\"paceKmH\":{paceKmH.ToString("F1", ci)}," +
            "\"heartRate\":140," +
            $"\"distanceKm\":{distanceKm.ToString("F4", ci)}," +
            $"\"gpsLatitude\":{lat.ToString("F7", ci)}," +
            $"\"gpsLongitude\":{lon.ToString("F7", ci)}," +
            $"\"gpsAccuracy\":{NoiseGpsAccuracy.ToString("F1", ci)}," +
            "\"locationSampleFresh\":true," +
            $"\"speedSampleValid\":{(speedValid ? "true" : "false")}}}");
    }

    private IEnumerator RunNoiseStationaryTest(AvatarEngine engine, ARSessionManagerBridge bridge)
    {
        Vector3 truePos = _cameraMover.position; // 手ブレを載せる前の「本当の」位置
        Transform camT = Camera.main != null ? Camera.main.transform : _cameraMover;
        float nextFix = 0f, elapsed = 0f;
        var samples = new List<Vector3>();
        float maxJump = 0f;
        Vector3 lastAvatar = engine.transform.position;

        while (elapsed < 6f)
        {
            elapsed += Time.deltaTime;
            _cameraMover.position = truePos + new Vector3(Noise(NoiseHandJitterMeters), Noise(NoiseHandJitterMeters), Noise(NoiseHandJitterMeters));

            if (elapsed >= nextFix) { SendNoisyGpsFix(bridge, truePos, 0.0, 0.0, false); nextFix += 1f; }

            if (elapsed > 2f)
            {
                Vector3 a = engine.transform.position; a.y = 0f;
                samples.Add(a);
                Vector3 l = lastAvatar; l.y = 0f;
                maxJump = Mathf.Max(maxJump, Vector3.Distance(a, l));
            }
            lastAvatar = engine.transform.position;
            yield return null;
        }

        Vector3 centroid = Vector3.zero;
        foreach (var v in samples) centroid += v;
        if (samples.Count > 0) centroid /= samples.Count;
        float maxSpread = 0f;
        foreach (var v in samples) maxSpread = Mathf.Max(maxSpread, Vector3.Distance(v, centroid));

        Vector3 toAvatarStill = engine.transform.position - camT.position; toAvatarStill.y = 0f;
        Check(maxSpread < 0.5f,
            $"noise: avatar stays put while the user stands still under hand jitter + 8m GPS noise " +
            $"(max drift from centroid {maxSpread:F2}m, max frame jump {maxJump:F2}m)");
        Check(maxJump < 0.3f,
            $"noise: no frame-to-frame jumps while stationary (max {maxJump:F2}m)");
        Check(Mathf.Abs(toAvatarStill.magnitude - engine.LeadDistanceMeters) < 1.0f,
            $"noise: lead distance holds near 3.0m while stationary ({toAvatarStill.magnitude:F2}m)");

        _cameraMover.position = truePos; // ノイズを外して後続へ
        // 測位の供給を止めるので監視も未受信へ戻す。
        // F-09 は既定でONなので、供給を止めたまま放置すると 1.5秒後に「更新途絶=ロスト」が
        // 正しく成立してしまい、以降のステップが慣性移動から始まる。E2Eは測位を必要な
        // ステップだけへ注入する作りなので、ここで「一度も受信していない」状態へ戻す
        // (GpsSignalMonitor は未受信の間は一切介入しない)
        ResetGpsMonitor();
    }

    /// <summary>
    /// 手ブレ + 測位ノイズ下で目標ペースの直進5秒。
    /// リード距離誤差の平均(§10 位置誤差 1.0m)とフレーム間ジャンプを縛る。
    /// </summary>
    private IEnumerator RunNoiseMovingTest(AvatarEngine engine, ARSessionManagerBridge bridge)
    {
        Vector3 truePos = _cameraMover.position;
        Transform camT = Camera.main != null ? Camera.main.transform : _cameraMover;
        float elapsed = 0f, nextFix = 0f, maxJump = 0f;
        double leadErrSum = 0; int leadN = 0;
        Vector3 lastAvatar = engine.transform.position;
        Vector3 dir = Vector3.forward;
        double distKm = 0;

        while (elapsed < 5f)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            truePos += dir * RunSpeedMetersPerSecond * dt;
            distKm  += RunSpeedMetersPerSecond * dt / 1000.0;
            MoveRig(Vector3.zero); // 向きだけ維持
            _cameraMover.position = truePos + new Vector3(Noise(NoiseHandJitterMeters), Noise(NoiseHandJitterMeters), Noise(NoiseHandJitterMeters));
            FaceRig(dir);

            if (elapsed >= nextFix) { SendNoisyGpsFix(bridge, truePos, distKm, RunSpeedMetersPerSecond * 3.6, true); nextFix += 1f; }

            if (elapsed > 2f)
            {
                Vector3 toAvatar = engine.transform.position - camT.position; toAvatar.y = 0f;
                leadErrSum += Mathf.Abs(toAvatar.magnitude - engine.LeadDistanceMeters); leadN++;
                Vector3 a = engine.transform.position; a.y = 0f; Vector3 l = lastAvatar; l.y = 0f;
                maxJump = Mathf.Max(maxJump, Vector3.Distance(a, l));
            }
            lastAvatar = engine.transform.position;
            yield return null;
        }

        float meanLeadErr = leadN > 0 ? (float)(leadErrSum / leadN) : 99f;
        Check(meanLeadErr < 1.0f,
            $"noise: lead error stays within §10 1.0m while running under noise (mean {meanLeadErr:F2}m)");
        Check(maxJump < 0.5f,
            $"noise: no frame-to-frame jumps while running under noise (max {maxJump:F2}m)");

        _cameraMover.position = truePos; // ノイズを外して後続へ
        // 測位の供給を止めるので監視も未受信へ戻す。
        // F-09 は既定でONなので、供給を止めたまま放置すると 1.5秒後に「更新途絶=ロスト」が
        // 正しく成立してしまい、以降のステップが慣性移動から始まる。E2Eは測位を必要な
        // ステップだけへ注入する作りなので、ここで「一度も受信していない」状態へ戻す
        // (GpsSignalMonitor は未受信の間は一切介入しない)
        ResetGpsMonitor();
        yield return WaitScaled(0.5f);
    }
}
#endif
