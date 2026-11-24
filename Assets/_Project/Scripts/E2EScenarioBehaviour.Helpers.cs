#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: リグの移動・時間の固定・メッシュ計測など、シナリオ共通の小道具。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{
    private static int CountRunLogs()
    {
        string dir = System.IO.Path.Combine(Application.persistentDataPath, "RunLogs");
        return System.IO.Directory.Exists(dir) ? System.IO.Directory.GetFiles(dir, "*.csv").Length : 0;
    }

    private bool _metricsSent = false;

    /// <summary>
    /// リグを動かし、実走者と同じく移動方向を向かせる。
    /// 位置だけ動かすとカメラが保存姿勢のまま横や後ろを向いて走ることになり、
    /// 視野に基づく検証(アバターが見えているか)が成立しない。
    /// 垂直移動(上下)では向きを変えない
    /// </summary>
    private void MoveRig(Vector3 delta)
    {
        _cameraMover.position += delta;
        Vector3 flat = delta; flat.y = 0f;
        if (flat.sqrMagnitude > 1e-8f)
            FaceRig(flat);
    }

    /// <summary>
    /// 次フレーム以降の <c>Time.deltaTime</c> を <paramref name="seconds"/> に固定する
    /// (captureDeltaTime は timeScale 倍されるので割り戻す)。0 を直接代入すれば解除。
    /// </summary>
    private static void PinFrameTime(float seconds)
    {
        Time.captureDeltaTime = seconds / Time.timeScale;
    }

    /// <summary>
    /// GPS監視を「実測サンプル未受信」へ戻す。測位を注入したステップの後始末。
    /// </summary>
    private void ResetGpsMonitor()
    {
        var monitor = FindFirstObjectByType<GpsSignalMonitor>(FindObjectsInactive.Include);
        if (monitor != null) monitor.ResetSession();
    }

    /// <summary>走者(カメラ)の水平前方。ルートの forward はカメラの向きと一致しないので使わない。</summary>
    private Vector3 CamForwardFlat()
    {
        Camera cam = Camera.main;
        Vector3 f = (cam != null ? cam.transform : _cameraMover).forward;
        f.y = 0f;
        return f.sqrMagnitude > 1e-8f ? f.normalized : Vector3.forward;
    }

    /// <summary>
    /// **カメラの**水平前方が <paramref name="direction"/> を向くようにリグのルートを回す。
    /// ルートを LookRotation で向けるだけでは足りない — このシーンではカメラがルートに
    /// 対してローカル回転(約50°)を持っており、ルートの向き ≠ カメラの向きになる。
    /// 視野に基づく検証で見るのはカメラの向きなので、必ずカメラ基準で揃える
    /// </summary>
    private void FaceRig(Vector3 direction)
    {
        Camera cam = Camera.main;
        Transform camT = cam != null ? cam.transform : _cameraMover;
        Vector3 camFlat = camT.forward; camFlat.y = 0f;
        Vector3 dirFlat = direction;   dirFlat.y = 0f;
        if (camFlat.sqrMagnitude < 1e-8f || dirFlat.sqrMagnitude < 1e-8f) return;

        float yaw = Vector3.SignedAngle(camFlat.normalized, dirFlat.normalized, Vector3.up);
        if (Mathf.Abs(yaw) > 0.01f)
            _cameraMover.Rotate(0f, yaw, 0f, Space.World);
    }

    private static bool HasFloatParam(Animator animator, string name)
    {
        foreach (var p in animator.parameters)
            if (p.type == AnimatorControllerParameterType.Float && p.name == name) return true;
        return false;
    }

    /// <summary>
    /// 表示中のスキンメッシュを現在の姿勢で焼き、最も低い頂点のワールド高さを返す(足裏の真値)。
    /// </summary>
    private static float LowestSkinnedVertexY(Transform root, Mesh scratch)
    {
        float lowest = float.PositiveInfinity;
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!smr.enabled || smr.sharedMesh == null) continue;
            smr.BakeMesh(scratch, true);
            Matrix4x4 toWorld = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            foreach (Vector3 v in scratch.vertices)
                lowest = Mathf.Min(lowest, toWorld.MultiplyPoint3x4(v).y);
        }
        return float.IsPositiveInfinity(lowest) ? float.NaN : lowest;
    }

    private static IEnumerator WaitScaled(float seconds)
    {
        // WaitForSecondsはtimeScaleの影響を受ける(=シナリオ内の体感時間)
        yield return new WaitForSeconds(seconds);
    }
}
#endif
