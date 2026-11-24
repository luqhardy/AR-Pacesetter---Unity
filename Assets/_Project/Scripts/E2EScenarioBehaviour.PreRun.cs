#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>E2Eシナリオ: 走行前: 疲労補正係数・床の確定・天井の下の断崖誤判定・前方の壁。シナリオの順序は E2EScenarioBehaviour.Start。</summary>
public partial class E2EScenarioBehaviour
{

    private IEnumerator RunPreRunChecks(ARSessionManagerBridge bridge, AvatarEngine engine, AnalyticsManager analytics, GroundSnap groundSnap)
    {
        // ── Step 0b: 疲労補正係数 (企画書4.4 — 気温閾値。純関数なので走行前に検証) ──
        if (analytics != null)
        {
            float originalTemp = analytics.AmbientTemperature;
            analytics.AmbientTemperature = 25f;
            Check(Mathf.Approximately(analytics.GetFatigueMultiplier(), 1.0f), "fatigue: Cf=1.0 below 28C");
            analytics.AmbientTemperature = 29f;
            Check(Mathf.Approximately(analytics.GetFatigueMultiplier(), 1.5f), "fatigue: Cf=1.5 at 28-31C");
            analytics.AmbientTemperature = 32f;
            Check(Mathf.Approximately(analytics.GetFatigueMultiplier(), 2.0f), "fatigue: Cf=2.0 at/above 31C");
            analytics.AmbientTemperature = originalTemp; // 走行の疲労計算を汚さない
        }

        // ── Step 0c: 床の確定 (F-05 — 「アバターが接地せず浮き上がる」不具合の回帰防止) ──
        // エディタのシーンにはコライダーもARプレーンも無いため実測フロアは得られない。
        // その状況で暫定床を1回だけ採用して固定し、以降カメラが上下しても
        // 床(=アバターY)が追従しないことを検証する。走行前に発生する不具合なので
        // StartSession より前に確認する。
        Check(groundSnap != null, "ground: GroundSnap present");
        if (groundSnap != null)
        {
            Check(!groundSnap.HasMeasuredFloor,
                "ground: no measured floor in editor scene (provisional latch expected)");

            yield return WaitScaled(0.3f);
            float floorBefore   = groundSnap.ResolvedFloorY;
            float avatarYBefore = groundSnap.transform.position.y;
            float camYBefore    = _cameraMover.position.y;

            // 端末を持ち上げる / グラスで上を向く動作の再現
            MoveRig(Vector3.up * 2.0f);
            yield return WaitScaled(0.6f);

            Check(Mathf.Abs(groundSnap.ResolvedFloorY - floorBefore) < 0.01f,
                "ground: latched floor does not move when camera rises 2m");
            Check(Mathf.Abs(groundSnap.transform.position.y - avatarYBefore) < 0.25f,
                "ground: avatar does not fly up with the camera (F-05 regression)");

            _cameraMover.position = new Vector3(_cameraMover.position.x, camYBefore,
                                                _cameraMover.position.z);
            yield return WaitScaled(0.3f);

            // 天井を床と誤認する不具合(実機で報告)の回帰。
            // ARKitは床も天井も「法線が上向きの水平面」で返すため、向きでは弾けない。
            // 床が常にカメラより下にあることが、唯一プラットフォームに依存しない不変条件。
            // 比較対象は _cameraMover(XR Originのroot)ではなく**実カメラ** —
            // rig内でカメラには高さオフセットがあり、rootで測ると判定がずれる
            Transform camT = Camera.main != null ? Camera.main.transform : _cameraMover;
            Check(groundSnap.ResolvedFloorY < camT.position.y,
                $"ground: floor stays below the camera (floor {groundSnap.ResolvedFloorY:F2} " +
                $"< camera {camT.position.y:F2})");

            // 天井にラッチしてしまった状態からの自己回復。実カメラが確定済みの床より
            // 下へ来ると「床がカメラより上」= ありえない状態になるので破棄される。
            // これが無いと、一度天井を掴んだアバターは再起動するまで戻らない
            float floorLatched = groundSnap.ResolvedFloorY;
            float dropNeeded   = (camT.position.y - floorLatched) + 2.0f;
            _cameraMover.position -= Vector3.up * dropNeeded;
            yield return WaitScaled(0.6f);

            Check(groundSnap.ResolvedFloorY < camT.position.y,
                $"ground: floor above the camera is discarded and re-acquired below it " +
                $"(floor {groundSnap.ResolvedFloorY:F2} < camera {camT.position.y:F2})");

            // 後続シナリオのため元の高さで掴み直させる
            _cameraMover.position = new Vector3(_cameraMover.position.x, camYBefore,
                                                _cameraMover.position.z);
            groundSnap.ResetFloor();
            yield return WaitScaled(0.6f);
            Check(groundSnap.ResolvedFloorY < camT.position.y,
                $"ground: floor re-latched below the camera after reset " +
                $"(floor {groundSnap.ResolvedFloorY:F2} < camera {camT.position.y:F2})");

            // ── 実際に天井と床を置いて「選ばれる方」を確かめる ──────────────
            // ここまでの検証は暫定床(カメラ高からの推定)しか通っていない。
            // エディタのシーンにはコライダーもARプレーンも無いので、
            // **候補が複数あるときにどちらを床に選ぶか**という肝心の分岐が
            // 一度も実行されていなかった。実物を置いて選択そのものを試す。
            //
            // ARKitは床も天井も「水平・法線上向き」で返すため、天井コライダーの
            // 法線も上向きにする — 法線チェックだけでは弾けない条件を再現する
            float camNow      = camT.position.y;
            float realFloorY  = camNow - 1.2f;
            float ceilingY    = camNow + 1.3f;

            GameObject floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floorGo.name = "E2E_TestFloor";
            floorGo.transform.position   = new Vector3(camT.position.x, realFloorY - 0.05f, camT.position.z);
            floorGo.transform.localScale = new Vector3(20f, 0.1f, 20f);
            Destroy(floorGo.GetComponent<MeshRenderer>());

            GameObject ceilGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceilGo.name = "E2E_TestCeiling";
            ceilGo.transform.position   = new Vector3(camT.position.x, ceilingY + 0.05f, camT.position.z);
            ceilGo.transform.localScale = new Vector3(20f, 0.1f, 20f);
            Destroy(ceilGo.GetComponent<MeshRenderer>());

            groundSnap.ResetFloor();
            yield return WaitScaled(0.8f);

            Check(groundSnap.HasMeasuredFloor,
                "ground: a real collider is picked up as a measured floor");
            Check(Mathf.Abs(groundSnap.ResolvedFloorY - realFloorY) < 0.12f,
                $"ground: the floor is chosen, not the ceiling " +
                $"(picked {groundSnap.ResolvedFloorY:F2}, floor {realFloorY:F2}, ceiling {ceilingY:F2})");
            Check(groundSnap.ResolvedFloorY < camT.position.y,
                $"ground: the ceiling above the camera is never chosen " +
                $"(picked {groundSnap.ResolvedFloorY:F2} < camera {camT.position.y:F2})");

            // 壁: 垂直面は法線が水平なので床候補にならない。
            // カメラより下に置いても選ばれないこと(高さ帯だけに頼っていない証明)
            GameObject wallGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wallGo.name = "E2E_TestWall";
            wallGo.transform.position   = new Vector3(camT.position.x, camNow - 0.6f, camT.position.z);
            wallGo.transform.localScale = new Vector3(0.1f, 3f, 20f); // 薄い縦板 = 壁
            Destroy(wallGo.GetComponent<MeshRenderer>());

            groundSnap.ResetFloor();
            yield return WaitScaled(0.8f);
            Check(Mathf.Abs(groundSnap.ResolvedFloorY - realFloorY) < 0.12f,
                $"ground: a wall between camera and floor is not mistaken for the floor " +
                $"(picked {groundSnap.ResolvedFloorY:F2}, floor {realFloorY:F2})");

            // 後片付けは順序が重要。Destroy は当該フレーム末に効くため、
            // 先に ResetFloor を呼ぶと「まだ生きているコライダー」を掴み直してしまい、
            // ラッチ(実測床は保持される設計)が残って後続の検証が落ちる。
            // コライダーが消えたのを待ってから確定をやり直す
            Destroy(floorGo);
            Destroy(ceilGo);
            Destroy(wallGo);
            yield return null;              // Destroy の反映を待つ
            yield return WaitScaled(0.1f);
            groundSnap.ResetFloor();
            yield return WaitScaled(0.6f);
            Check(!groundSnap.HasMeasuredFloor,
                "ground: measured-floor latch is released once the test colliders are gone");
        }

        // ── Step 0d: 天井の下で「断崖」と誤判定しないこと (壁・天井でアバターが消える件) ──
        // 断崖判定は「ユーザー真下の地面」と「3m先の地面」の落差で行うが、
        // ユーザー真下は Physics.Raycast の**最初の1ヒット**を採るため、
        // 頭上に天井コライダー(ARKitは天井も水平面としてコライダー付きで返す)が
        // あると天井の高さが「地面」になる。3m先の天井がまだ未検出なら
        // 「天井 − 床 ≒ 2m 以上の落差」= 断崖として停止し、ユーザーが追い越して
        // アバターが視界から消える。天井は**ユーザーの上だけ**に置いて再現する
        if (groundSnap != null && _cameraMover != null)
        {
            Transform camT2 = Camera.main != null ? Camera.main.transform : _cameraMover;
            float camY2 = camT2.position.y;

            GameObject floor2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor2.name = "E2E_CliffTestFloor";
            floor2.transform.position   = new Vector3(camT2.position.x, camY2 - 1.2f - 0.05f, camT2.position.z);
            floor2.transform.localScale = new Vector3(20f, 0.1f, 20f);
            Destroy(floor2.GetComponent<MeshRenderer>());

            // 天井パッチ: ユーザー頭上 1.3m、4m四方 = 3m先の判定点には届かない
            GameObject ceil2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceil2.name = "E2E_CliffTestCeilingPatch";
            ceil2.transform.position   = new Vector3(camT2.position.x, camY2 + 1.3f + 0.05f, camT2.position.z);
            ceil2.transform.localScale = new Vector3(4f, 0.1f, 4f);
            Destroy(ceil2.GetComponent<MeshRenderer>());

            groundSnap.ResetFloor();
            yield return WaitScaled(0.6f);

            Check(groundSnap.HasMeasuredFloor,
                "cliff: the floor collider is measured under the ceiling patch");
            Check(!engine.IsHalted,
                "cliff: a ceiling above the user is not mistaken for a cliff drop ahead (no halt)");

            Destroy(floor2);
            Destroy(ceil2);
            yield return null;
            yield return WaitScaled(0.1f);
            groundSnap.ResetFloor();
            yield return WaitScaled(0.6f);
            Check(!groundSnap.HasMeasuredFloor && !engine.IsHalted,
                "cliff: test colliders removed, latch released, not halted");
        }

        // ── Step 0e: 前方の壁 — §4.2の足踏み停止と第1期の既定(OFF) ──────────
        // 室内では前方3m以内に必ず壁があり、停止するとユーザーが追い越して
        // アバターが視界から消える。第1期(トラック検証)の既定はOFF。
        // 仕様どおりの挙動(ON)も壊れていないことを同じ壁で確かめる
        if (groundSnap != null && _cameraMover != null)
        {
            Transform camT3 = Camera.main != null ? Camera.main.transform : _cameraMover;
            Vector3 flatForward = camT3.forward;
            flatForward.y = 0f;
            flatForward = flatForward.sqrMagnitude > 0.0001f ? flatForward.normalized : Vector3.forward;

            GameObject wallAhead = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wallAhead.name = "E2E_WallAhead";
            wallAhead.transform.position = camT3.position + flatForward * 2.0f;
            wallAhead.transform.rotation = Quaternion.LookRotation(flatForward);
            wallAhead.transform.localScale = new Vector3(4f, 3f, 0.1f); // 進路を塞ぐ縦板
            Destroy(wallAhead.GetComponent<MeshRenderer>());

            bool defaultHalt = groundSnap.HaltOnObstacles;
            yield return WaitScaled(0.3f);
            Check(!defaultHalt && !engine.IsHalted,
                "obstacle: a wall ahead does not halt the avatar by default (第1期トラック設定)");

            // §4.2 の挙動自体は生きていること
            groundSnap.HaltOnObstacles = true;
            yield return WaitScaled(0.3f);
            Check(engine.IsHalted,
                "obstacle: the wall does halt the avatar when §4.2 halting is enabled");

            groundSnap.HaltOnObstacles = defaultHalt;
            Destroy(wallAhead);
            yield return null;
            yield return WaitScaled(0.3f);
            Check(!engine.IsHalted, "obstacle: halting clears once the wall is gone");
        }
    }
}
#endif
