#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: 差し替えアバター(VRM)の判定と入れ替え経路。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{

    private IEnumerator RunVrmAvatarChecks(ARSessionManagerBridge bridge, AvatarEngine engine)
    {
        // ── 差し替えアバター(VRM): 判定と入れ替え経路 ──────────────────────
        // 一番壊れやすいのはVRMのパースではなく「差し替えた後の再配線」なので、
        // UniVRM が無い環境でも、拒否経路と既定アバターの無事を常時縛る
        var vrmLoader = FindFirstObjectByType<VrmAvatarLoader>(FindObjectsInactive.Include);
        Check(vrmLoader != null, "bootstrap: VrmAvatarLoader auto-created");
        if (vrmLoader != null)
        {
#if UNIVRM
            Check(VrmAvatarLoader.IsRuntimeLoadAvailable,
                "vrm: runtime .vrm loading is available with UniVRM (Packages/manifest.json + UNIVRM)");
            Check(!vrmLoader.TryLoadFromFile("nonexistent.vrm", out VrmRejectReason _),
                "vrm: a missing .vrm file fails cleanly (no exception escapes)");
#else
            Check(!VrmAvatarLoader.IsRuntimeLoadAvailable,
                "vrm: runtime .vrm loading is dormant without UniVRM");
            Check(!vrmLoader.TryLoadFromFile("nonexistent.vrm", out VrmRejectReason _),
                "vrm: loading refuses cleanly when UniVRM is absent");
#endif

            // 現在表示中のモデルを実測できること(計測はUniVRMに依存しない)
            Animator shownRig = AvatarRigLocator.FindBestAnimator(engine.transform);
            if (shownRig != null)
            {
                VrmAvatarProfile shown = VrmAvatarLoader.Measure(shownRig.gameObject, "scene");
                Check(shown.RendererCount > 0,
                    $"vrm: the live model is measurable ({shown.TriangleCount} tris, {shown.MaterialCount} materials)");
            }

            // リグの無いモデルは断り、**既定アバターには手を触れない**こと。
            // 断ったついでに表示を壊すのが最悪の失敗なので、そこを縛る
            float heightBefore = engine.MeasuredAvatarHeightMeters;
            // コライダーを持たせないこと。CreatePrimitive は BoxCollider 付きの立方体を
            // 原点に作るため、GroundSnap の真下レイがそれを「地面」として拾い、
            // 接地判定(§10 ±5cm)が壊れる。描画だけの器で十分
            var bogus = new GameObject("E2E_BogusAvatar",
                                       typeof(MeshFilter), typeof(MeshRenderer));
            bogus.transform.position = new Vector3(0f, -500f, 0f); // 走行空間から離す
            var bogusPrimitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bogus.GetComponent<MeshFilter>().sharedMesh = bogusPrimitive.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(bogusPrimitive);
            bool adopted = vrmLoader.TryAdopt(bogus, "bogus", out VrmRejectReason why);

            Check(!adopted, "vrm: a model without a humanoid rig is rejected");
            Check(why == VrmRejectReason.NoHumanoidRig,
                $"vrm: rejection names the real reason (got {why})");
            Check(Mathf.Abs(engine.MeasuredAvatarHeightMeters - heightBefore) < 0.01f,
                "vrm: a rejected model leaves the running avatar untouched");
            DestroyImmediate(bogus); // 次のフレームまで残すと接地レイに拾われる
            yield return null;

            // Swiftからの取り込み経路。UniVRM未導入でも「黙って失敗」せず理由を返すこと —
            // ここで無言だと利用者にはアプリが壊れたようにしか見えない
            VrmAvatarCatalog.EnsureImportedDirectory();
            Check(System.IO.Directory.Exists(VrmAvatarCatalog.ImportedDirectory),
                "vrm: the import directory is created for Swift to copy into");

            bridge.OnSwiftCommand("{\"command\":\"RequestVrmAvatars\"}");
            yield return null;
            bridge.OnSwiftCommand(
                "{\"command\":\"ImportVrmAvatar\",\"path\":\"" +
                DevDiagnostics.Escape(System.IO.Path.Combine(VrmAvatarCatalog.ImportedDirectory, "sample.vrm")) +
                "\"}");
            yield return null;
            Check(Mathf.Abs(engine.MeasuredAvatarHeightMeters - heightBefore) < 0.01f,
                "vrm: an import attempt without UniVRM leaves the running avatar untouched");
        }
    }
}
#endif
