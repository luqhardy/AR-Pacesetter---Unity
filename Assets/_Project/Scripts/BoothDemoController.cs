using System.Collections;
using System.Globalization;
using UnityEngine;

/// <summary>
/// 展示ブース(Kobe Calling)の体験モード。来場者は実物のARグラスを掛け、走らずに
/// 「走っているときの見え方」を体験する。実機ビルドにも含める(Swiftの体験モード画面から起動)。
///
/// <list type="bullet">
/// <item><b>Standing(立ったまま)</b>: 目標ペースどおりの距離を本番と同じブリッジ経路
/// (StartSession / UpdateMetrics)へ流し、アバターが3.0m前方でずっと走り続ける(ジャスト・緑)。
/// ゴールは無く、スタッフの中断(StopBoothDemo)で終わる(2026-12-03 — 以前の52秒の台本
/// <see cref="BoothDemoScript"/>(遅れ・追い抜き・ゴール)は使わない)。</item>
/// <item><b>Walking(数歩あるく)</b>: 来場者自身の移動(ARKit)でアバターが3m前方を追従する。
/// 合成値は流さない。<see cref="walkingDurationSeconds"/> で終了。</item>
/// </list>
///
/// <para><b>アバターは体験中に一度も消さない</b>(2026-10-07 チーム判断): どちらのモードも
/// GPSロスト判定(F-09/F-10)を止め、アバターを来場者の正面に保つ
/// (<see cref="AvatarEngine.SetPresentationFollowsView"/> — 立ったまま向きを変えても視野から外れない)。
/// 走行本番の F-10 は仕様どおり。</para>
///
/// <para><b>アバターの身長は145cm</b>(2026-10-09): グラスの垂直画角(約25.8°)では、3.0m先の足元が
/// 眼高1.55mから27°下にあり、175cmでは全身が入らない(俯角の上限15°)。145cmなら3.0mのまま
/// 頭から足元まで(足元のオーラも)収まる。距離ではなく大きさを譲ったのは、台本の距離
/// (遅れ9m・離隔待機10m)をそのまま使えるため。走行本番も 2026-10-13 からグラス出力中は同じ考え方で
/// 縮む(`GlassViewRig` の身長上限 — AGENTS.md §7-1)。適用されるのは小さい方。
/// 合成のGPS座標は送らない — 体を揺らしただけで追跡側の方位が「北」へ引っ張られうる。</para>
///
/// <para><b>アニメーションは展示専用</b>: 体験の間だけアバターの Animator を
/// <c>Resources/BoothAnimatorController</c>(Breathing Idle ⇄ Running・<c>BoothAnimatorControllerGenerator</c> が生成)
/// へ差し替え、終了で元へ戻す。走行本番の Y Bot のブレンドツリーには触らない。</para>
///
/// デモの走行は履歴・CSV・HealthKit に残さない(<see cref="ARSessionManagerBridge.IsPresentationSession"/>)。
/// 終了は BoothDemoEnded で Swift へ通知する(SessionEnded は送らない)。
/// </summary>
[DisallowMultipleComponent]
public sealed class BoothDemoController : MonoBehaviour
{
    public enum Mode { Standing, Walking }

    /// <summary>立ったまま(終わりなし)の BoothDemoProgress の beat 名。Swift の BoothBeat と同じ</summary>
    public const string EndlessBeatName = "Endless";
    /// <summary>体験中だけ使う AnimatorController(Resources 内の名前)</summary>
    public const string BoothAnimatorResource = "BoothAnimatorController";

    [Header("Standing (立ったまま)")]
    [Tooltip("台本の目標ペース(km/h)。StartBoothDemo の targetPaceKmH が優先")]
    [SerializeField, Range(6f, 20f)] private float standingPaceKmH = 12f;

    [Header("Walking (数歩あるく)")]
    [Tooltip("アバターの目標ペース(km/h)。歩く来場者の3m前をゆっくり走らせる")]
    [SerializeField, Range(3f, 12f)] private float walkingPaceKmH = 6f;
    [Tooltip("この秒数(START以降)で自動終了する")]
    [SerializeField, Range(15f, 300f)] private float walkingDurationSeconds = 60f;

    [Header("Common")]
    [Tooltip("アバターの前方距離(m)。仕様どおり3.0のまま(全身は身長で収める)")]
    [SerializeField, Range(2f, 6f)] private float leadDistanceMeters = 3.0f;
    [Tooltip("体験中のアバターの身長(cm)。145cmなら3.0m先でグラスの垂直画角に頭から足元まで収まる。" +
             "150cm以上は足元か頭が切れる。走行本番はSwiftが175cmを送る")]
    [SerializeField, Range(100f, 200f)] private float avatarHeightCm = BoothDemoScript.AvatarHeightCm;
    [SerializeField, Range(0.05f, 1f)] private float metricIntervalSeconds = 0.2f;
    [Tooltip("カウントダウン完了(START)を待つ上限(秒)")]
    [SerializeField] private float startTimeoutSeconds = 8f;

    [Header("References (auto-found if empty)")]
    [SerializeField] private ARSessionManagerBridge bridge;
    [SerializeField] private AvatarEngine avatarEngine;
    [SerializeField] private GpsSignalMonitor gpsMonitor;
    [SerializeField] private PeripheralHUDManager hudManager;
    [SerializeField] private GameStateController stateController;

    private Coroutine _routine;
    private Mode _mode;
    private bool _gpsHandlingSaved;
    private bool _savedGpsHandling;
    private Animator _swappedAnimator;
    private RuntimeAnimatorController _savedAnimatorController;

    /// <summary>体験用の AnimatorController へ差し替え中か(E2E検証用)</summary>
    public bool IsBoothAnimatorActive => _swappedAnimator != null;

    public bool IsRunning => _routine != null;
    public Mode CurrentMode => _mode;
    /// <summary>START からの経過秒(台本の時刻)。開始前は負。</summary>
    public float ElapsedSeconds { get; private set; } = -1f;
    /// <summary>現在の台本の区間(歩行モードでは OnPace のまま)。</summary>
    public BoothDemoScript.Beat CurrentBeat { get; private set; }
    /// <summary>直近に終了したデモが最後まで進んだか(E2E検証用)。</summary>
    public bool LastRunCompleted { get; private set; }

    public static Mode ParseMode(string mode)
        => string.Equals(mode, "walking", System.StringComparison.OrdinalIgnoreCase) ? Mode.Walking : Mode.Standing;

    private static string ModeName(Mode mode) => mode == Mode.Walking ? "walking" : "standing";

    /// <summary>
    /// デモを開始する。実行中なら中断してやり直す(次の来場者へすぐ回せるように)。
    /// </summary>
    /// <param name="targetPaceKmH">0以下ならモードの既定ペース</param>
    public void Begin(Mode mode, float targetPaceKmH = 0f)
    {
        ResolveReferences();
        if (bridge == null || avatarEngine == null)
        {
            Debug.LogError("[BOOTH DEMO] ARSessionManagerBridge / AvatarEngine が見つかりません。");
            SwiftMessageSender.SendBoothDemoEnded(ModeName(mode), false, "システムが初期化されていません");
            return;
        }

        if (IsRunning)
            Stop();

        // 利用者本人の走行を体験モードで上書きしない
        if (avatarEngine.HasStarted && !avatarEngine.IsSessionEnded && !bridge.IsPresentationSession)
        {
            Debug.LogWarning("[BOOTH DEMO] 走行中のため体験モードを開始しません。");
            SwiftMessageSender.SendBoothDemoEnded(ModeName(mode), false, "走行中は開始できません");
            return;
        }

        _mode = mode;
        float pace = targetPaceKmH > 0.1f ? targetPaceKmH : (mode == Mode.Walking ? walkingPaceKmH : standingPaceKmH);
        _routine = StartCoroutine(mode == Mode.Walking ? RunWalking(pace) : RunStanding(pace));
    }

    /// <summary>スタッフによる中断。走行を終了し、BoothDemoEnded(completed=false)を送る。</summary>
    public void Stop()
    {
        if (!IsRunning) return;
        StopCoroutine(_routine);
        _routine = null;
        EndSessionIfActive();
        Finish(completed: false, reason: "stopped");
    }

    // ════════════════════════════════════════════════════════════════════════
    // 立ったまま: 台本を流す
    // ════════════════════════════════════════════════════════════════════════
    private IEnumerator RunStanding(float paceKmH)
    {
        float speed = paceKmH / 3.6f;

        // 体験中はアバターを消さない。合成GPSは常に良好だが、念のため判定自体を止める
        OverrideGpsHandling(false);
        StartSession(paceKmH, 0f); // ゴールなし(スタッフの中断まで走り続ける)

        // カウントダウン中もペース・距離0を送り、HUDに目標ペースを出しておく
        float nextMetricAt = 0f;
        float waitUntil = Time.time + startTimeoutSeconds;
        while (!avatarEngine.IsRunMotionActive)
        {
            if (Time.time >= waitUntil)
            {
                Debug.LogError("[BOOTH DEMO] 3-2-1-START を待ちきれませんでした。");
                EndSessionIfActive();
                _routine = null;
                Finish(false, "カウントダウンが完了しませんでした");
                yield break;
            }
            if (Time.time >= nextMetricAt)
            {
                nextMetricAt = Time.time + metricIntervalSeconds;
                SendMetrics(0f, paceKmH);
            }
            yield return null;
        }

        float startTime = Time.time;
        CurrentBeat = BoothDemoScript.Beat.OnPace;
        // totalSeconds=0 は「終わりなし」(スタッフ画面は経過秒を出す)
        SwiftMessageSender.SendBoothDemoProgress(ModeName(_mode), EndlessBeatName, 0f, 0f);
        Debug.Log($"[BOOTH DEMO] 立ったまま体験を開始 — {paceKmH:F1}km/h, 終わりなし(中断で終了)");

        // 2026-12-03: 台本(遅れ・追い抜き・ゴール)をやめ、3.0m前方でずっとジャストで走らせる
        nextMetricAt = 0f;
        while (true)
        {
            float t = Time.time - startTime;
            ElapsedSeconds = t;
            if (Time.time >= nextMetricAt)
            {
                nextMetricAt = Time.time + metricIntervalSeconds;
                SendMetrics(speed * t, paceKmH);
            }
            yield return null;
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    // 数歩あるく: 来場者の移動そのものでアバターを動かす
    // ════════════════════════════════════════════════════════════════════════
    private IEnumerator RunWalking(float paceKmH)
    {
        // 屋内ではGPSが届かない。Swiftの実測もブリッジが無視するが、念のため判定自体を止める
        OverrideGpsHandling(false);
        StartSession(paceKmH, 0f); // ゴールなし(時間で終了)

        float waitUntil = Time.time + startTimeoutSeconds;
        while (!avatarEngine.IsRunMotionActive)
        {
            if (Time.time >= waitUntil)
            {
                EndSessionIfActive();
                _routine = null;
                Finish(false, "カウントダウンが完了しませんでした");
                yield break;
            }
            yield return null;
        }

        float startTime = Time.time;
        SwiftMessageSender.SendBoothDemoProgress(ModeName(_mode), "Walking", 0f, walkingDurationSeconds);
        Debug.Log($"[BOOTH DEMO] 歩行体験を開始 — アバター {paceKmH:F1}km/h, {walkingDurationSeconds:F0}秒");

        while ((ElapsedSeconds = Time.time - startTime) < walkingDurationSeconds)
            yield return null;

        EndSessionIfActive();
        _routine = null;
        Finish(true, "");
    }

    // ── 共通 ────────────────────────────────────────────────────────────────

    private void StartSession(float paceKmH, float goalKm)
    {
        LastRunCompleted = false;
        ElapsedSeconds = -1f;
        CurrentBeat = BoothDemoScript.Beat.OnPace;

        // 前の状態が通常追従以外(スタンバイ=アバター非表示 等)でも、
        // 新しい走行はアバターが見える通常状態から始める
        if (stateController != null && stateController.currentState != GameStateController.ARVisionState.Normal)
            stateController.TransitionToState(GameStateController.ARVisionState.Normal);

        // 閉じ括弧は String.Format の外に置く(PovRunnerDemoController と同じ理由)
        string json = string.Format(CultureInfo.InvariantCulture,
            "{{\"command\":\"StartSession\",\"targetPaceKmH\":{0:F3},\"distanceKm\":{1:F6}," +
            "\"forwardOffsetM\":{2:F2},\"avatarHeightCm\":{3:F0},\"hideUnityHud\":false",
            paceKmH, goalKm, leadDistanceMeters, avatarHeightCm) + "}";
        bridge.OnPresentationCommand(json);

        // StartSession は前の走行をリセットするので、正面追従はその後に立てる
        avatarEngine.SetPresentationFollowsView(true);
        UseBoothAnimator();

        if (hudManager != null && _mode == Mode.Standing)
            hudManager.PresentationDistanceMeters = 0f;
    }

    private void SendMetrics(float distanceMeters, float paceKmH)
    {
        if (hudManager != null)
            hudManager.PresentationDistanceMeters = distanceMeters;

        // 距離とペースだけを送る。GPS座標(gpsAccuracy)は付けない — 付けると追跡側
        // (RunnerTrackingState)が合成の「北へ進む」fixを方位に使い、来場者が15cm揺れただけで
        // その方位をARの任意の向きへ結び付けてしまう(グラスの視点の向きが狂う)
        string json = string.Format(CultureInfo.InvariantCulture,
            "{{\"command\":\"UpdateMetrics\",\"paceKmH\":{0:F3},\"heartRate\":0," +
            "\"distanceKm\":{1:F6},\"locationSampleFresh\":true,\"speedSampleValid\":true",
            paceKmH, distanceMeters / 1000.0) + "}";
        bridge.OnPresentationCommand(json);
    }

    private void EndSessionIfActive()
    {
        if (bridge != null && avatarEngine != null && avatarEngine.HasStarted && !avatarEngine.IsSessionEnded)
            bridge.OnPresentationCommand("{\"command\":\"EndSession\"}");
    }

    private void Finish(bool completed, string reason)
    {
        LastRunCompleted = completed;
        if (avatarEngine != null)
        {
            avatarEngine.SetPresentationLeadOffset(0f);
            avatarEngine.SetPresentationFollowsView(false);
        }

        // 通常追従以外で終わっていても、次の来場者を待つ間はアバターを見える状態に戻す
        if (stateController != null && stateController.currentState != GameStateController.ARVisionState.Normal)
            stateController.TransitionToState(GameStateController.ARVisionState.Normal);

        RestoreAnimator();
        RestoreGpsHandling();
        Debug.Log($"[BOOTH DEMO] 終了 — {ModeName(_mode)} completed={completed} {reason}");
        SwiftMessageSender.SendBoothDemoEnded(ModeName(_mode), completed, reason);
    }

    private void OverrideGpsHandling(bool enabled)
    {
        if (gpsMonitor == null) return;
        if (!_gpsHandlingSaved)
        {
            _savedGpsHandling = gpsMonitor.AutoLostHandlingEnabled;
            _gpsHandlingSaved = true;
        }
        gpsMonitor.AutoLostHandlingEnabled = enabled;
    }

    private void RestoreGpsHandling()
    {
        if (gpsMonitor == null || !_gpsHandlingSaved) return;
        gpsMonitor.AutoLostHandlingEnabled = _savedGpsHandling;
        _gpsHandlingSaved = false;
    }

    private void ResolveReferences()
    {
        if (bridge == null) bridge = FindFirstObjectByType<ARSessionManagerBridge>(FindObjectsInactive.Include);
        if (avatarEngine == null) avatarEngine = FindFirstObjectByType<AvatarEngine>(FindObjectsInactive.Include);
        if (gpsMonitor == null) gpsMonitor = FindFirstObjectByType<GpsSignalMonitor>(FindObjectsInactive.Include);
        if (hudManager == null) hudManager = FindFirstObjectByType<PeripheralHUDManager>(FindObjectsInactive.Include);
        if (stateController == null) stateController = FindFirstObjectByType<GameStateController>(FindObjectsInactive.Include);
    }

    private void OnDisable()
    {
        // 再コンパイル・破棄で黙って走行を残さない。設定(ロスト判定)だけは必ず戻す
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }
        if (avatarEngine != null)
        {
            avatarEngine.SetPresentationLeadOffset(0f);
            avatarEngine.SetPresentationFollowsView(false);
        }
        RestoreAnimator();
        RestoreGpsHandling();
    }

    // ── 展示用アニメーション(Breathing Idle ⇄ Running) ─────────────────────────

    private void UseBoothAnimator()
    {
        if (_swappedAnimator != null) return; // 次の来場者へ続けて開始したときは差し替え済み
        var controller = Resources.Load<RuntimeAnimatorController>(BoothAnimatorResource);
        if (controller == null)
        {
            Debug.LogWarning("[BOOTH DEMO] Resources/" + BoothAnimatorResource + " が無いため本番のアニメーションのまま。");
            return;
        }

        var overtake = avatarEngine.GetComponent<OvertakeBehaviourController>();
        Animator animator = overtake != null && overtake.ActiveAnimator != null
            ? overtake.ActiveAnimator
            : AvatarRigLocator.FindBestAnimator(avatarEngine.transform);
        if (animator == null) return;

        _swappedAnimator = animator;
        _savedAnimatorController = animator.runtimeAnimatorController;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false; // Running はその場で(位置は AvatarEngine が動かす)
    }

    private void RestoreAnimator()
    {
        if (_swappedAnimator == null) return;
        if (_savedAnimatorController != null)
            _swappedAnimator.runtimeAnimatorController = _savedAnimatorController;
        _swappedAnimator = null;
        _savedAnimatorController = null;
    }
}
