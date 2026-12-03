using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 展示モード(体験モード)専用の AnimatorController を作る。Breathing Idle ⇄ Running の2状態だけ。
/// 走行本番の <c>AvatarAnimatorController</c>(Y Bot のブレンドツリー)には触らない。
///
/// <para>BoothDemoController が体験の間だけアバターの Animator をこれへ差し替え、終わったら戻す。
/// パラメータ名は本番と同じにしてある(<c>OvertakeBehaviourController</c> が Speed / IsHalted を毎フレーム書く)。</para>
///
/// 手編集せず再生成する: Menu &gt; Assets &gt; Create Booth Animator Controller
/// (batchmode: <c>-executeMethod BoothAnimatorControllerGenerator.Generate</c>)。
/// </summary>
[InitializeOnLoad]
public static class BoothAnimatorControllerGenerator
{
    public const string ControllerPath = "Assets/_Project/Resources/BoothAnimatorController.controller";
    private const string IdlePath = "Assets/_Project/Animations/Booth/Booth@BreathingIdle.fbx";
    private const string RunningPath = "Assets/_Project/Animations/Booth/Booth@Running.fbx";
    private const string YBotPath = "Assets/Y Bot.fbx";

    // 本番と同じ「歩行の下限」(0.1km/h)。これを超えたら走りへ
    private const float MovingThresholdMetersPerSec = 0.0278f;

    static BoothAnimatorControllerGenerator()
    {
        EditorApplication.delayCall += () =>
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) == null
                && AssetImporter.GetAtPath(IdlePath) != null && AssetImporter.GetAtPath(RunningPath) != null)
                Generate();
        };
    }

    [MenuItem("Assets/Create Booth Animator Controller")]
    public static void Generate()
    {
        Avatar ybot = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(YBotPath))
            if (asset is Avatar a) { ybot = a; break; }
        if (ybot == null)
            Debug.LogError("[BoothAnimator] Y Bot のヒューマノイドAvatarが見つかりません。");

        ConfigureClipImporter(IdlePath, ybot);
        ConfigureClipImporter(RunningPath, ybot);

        AnimationClip idle = LoadClip(IdlePath);
        AnimationClip running = LoadClip(RunningPath);
        if (idle == null || running == null)
        {
            Debug.LogError("[BoothAnimator] クリップを読めませんでした: " + IdlePath + " / " + RunningPath);
            return;
        }

        // 同じパスへ作り直す(GUIDは変わるが、参照はコードの Resources.Load だけ)
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        // 本番の AvatarAnimatorController と同じ名前・型(どのコンポーネントが書いても警告にならない)
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "PlaybackSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f
        });
        controller.AddParameter("IsHalted", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsInPlaceJog", AnimatorControllerParameterType.Bool);
        foreach (string trigger in new[] { "Overtaken", "Sprint", "RunResume", "Nod", "Beckon", "Goodbye", "CalmDownSign" })
            controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);

        var sm = controller.layers[0].stateMachine;
        var idleState = sm.AddState("BreathingIdle", new Vector3(50, 100, 0));
        idleState.motion = idle;
        var runState = sm.AddState("Running", new Vector3(300, 100, 0));
        runState.motion = running;
        sm.defaultState = idleState;

        // 走り出す: 速度が出た / その場ジョグ(崖検知などの停止中も脚は動かす)
        var toRun = idleState.AddTransition(runState);
        toRun.AddCondition(AnimatorConditionMode.Greater, MovingThresholdMetersPerSec, "Speed");
        toRun.hasExitTime = false;
        toRun.duration = 0.25f;
        var toRunHalted = idleState.AddTransition(runState);
        toRunHalted.AddCondition(AnimatorConditionMode.If, 0f, "IsHalted");
        toRunHalted.hasExitTime = false;
        toRunHalted.duration = 0.25f;

        // 止まる: 速度0 かつ その場ジョグでもない(カウントダウン前・終了後)
        var toIdle = runState.AddTransition(idleState);
        toIdle.AddCondition(AnimatorConditionMode.Less, MovingThresholdMetersPerSec, "Speed");
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsHalted");
        toIdle.hasExitTime = false;
        toIdle.duration = 0.35f;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[BoothAnimator] ✓ " + ControllerPath + " を生成しました(BreathingIdle ⇄ Running)");
    }

    /// <summary>
    /// Mixamo のクリップ(スキン無し)を Y Bot のヒューマノイドAvatarで読み、ループさせる。
    /// 位置はスクリプトが動かすので、旋回・上下はポーズへ焼き込み、前進はルートモーションとして捨てる。
    /// </summary>
    private static void ConfigureClipImporter(string path, Avatar source)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[BoothAnimator] 見つかりません: " + path);
            return;
        }

        importer.animationType = ModelImporterAnimationType.Human;
        if (source != null)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = source;
        }
        importer.importCameras = false;
        importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.loopTime = true;
            c.loopPose = true;
            c.lockRootRotation = true;      // Bake Into Pose: 旋回
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;       // Bake Into Pose: 上下
            c.keepOriginalPositionY = true;
            // 前進(XZ)はポーズへ焼き込まない — ルートモーションとして取り出され、
            // applyRootMotion=false(AvatarModelSwitcher)で捨てられる = その場で走る。
            // 焼き込むと In Place でないクリップは1周ごとに前へずれて戻る
            c.lockRootPositionXZ = false;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    private static AnimationClip LoadClip(string path)
    {
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        return null;
    }
}
