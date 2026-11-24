#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: 走行開始の確認前・カウントダウン中のアバター(足踏みしない)。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{
    /// <summary>
    /// 手ブレ + 測位ノイズ下で静止6秒(最初の2秒は収束待ち)。
    /// アバター位置の重心からの最大ずれ / フレーム間ジャンプ / リード距離を縛る。
    /// </summary>
    private IEnumerator RunUnconfirmedPreviewTest(AvatarEngine engine, RunSessionController session,
                                                  GroundSnap groundSnap)
    {
        yield return WaitScaled(0.5f);
        Vector3 heldPosition = engine.transform.position;
        float maxTravel = 0f;
        bool stayedDisarmed = true;
        for (float t = 0f; t < 6f; t += Time.deltaTime)
        {
            stayedDisarmed &= !engine.HasStarted && !engine.IsRunMotionActive;
            Vector3 moved = engine.transform.position - heldPosition;
            moved.y = 0f;
            maxTravel = Mathf.Max(maxTravel, moved.magnitude);
            yield return null;
        }
        Check(stayedDisarmed, "confirmation: waiting 6s without Start never arms or activates motion");
        Check(maxTravel < 0.05f, $"confirmation: unconfirmed pacer does not run forward ({maxTravel:F3}m)");
        Check(!engine.IsPacesetterActive, "confirmation: self-paced model remains inactive without Start");
        var countdown = FindFirstObjectByType<CountdownDisplay>(FindObjectsInactive.Include);
        Check(countdown != null && !countdown.IsShowing,
            "confirmation: countdown does not appear without Start");
        var logger = FindFirstObjectByType<RunTelemetryLogger>(FindObjectsInactive.Include);
        Check(logger != null && !logger.IsLogging, "confirmation: preview does not start recording");
        Check(session.AuthoritativeDistanceMeters == 0f,
            "confirmation: preview does not accumulate run distance");
        CheckAvatarIdle(engine, "preview");

        // GroundSnap is another writer of the halt/jog animator flags.
        if (groundSnap != null)
        {
            bool haltBefore = groundSnap.HaltOnObstacles;
            bool simulateBefore = groundSnap.SimulateObstacle;
            groundSnap.HaltOnObstacles = true;
            groundSnap.SimulateObstacle = true;
            yield return WaitScaled(0.5f);
            Check(engine.IsHalted, "confirmation: obstacle detection remains active in preview");
            CheckAvatarIdle(engine, "preview with obstacle");
            groundSnap.SimulateObstacle = simulateBefore;
            groundSnap.HaltOnObstacles = haltBefore;
            yield return WaitScaled(0.5f);
        }
    }

    private void CheckAvatarIdle(AvatarEngine engine, string phase)
    {
        Animator animator = AvatarRigLocator.FindBestAnimator(engine.transform);
        Check(animator != null, $"confirmation: {phase} has the visible rig animator");
        if (animator == null) return;
        Check(Mathf.Abs(animator.GetFloat("Speed")) < 0.001f,
            $"confirmation: {phase} animation Speed is zero");
        Check(!animator.GetBool("IsHalted") && !animator.GetBool("IsInPlaceJog"),
            $"confirmation: {phase} cannot select the in-place jogging state");
        var clips = animator.GetCurrentAnimatorClipInfo(0);
        bool idleOnly = clips.Length > 0;
        foreach (var clip in clips)
        {
            if (clip.weight <= 0.01f || clip.clip == null) continue;
            string clipPath = AssetDatabase.GetAssetPath(clip.clip);
            if (!clipPath.EndsWith("Y Bot@Idle.fbx", System.StringComparison.OrdinalIgnoreCase))
                idleOnly = false;
        }
        Check(idleOnly, $"confirmation: {phase} plays only the idle animation clip");
    }
}
#endif
