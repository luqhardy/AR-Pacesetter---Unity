# AGENTS.md — AR Vision (AR Pacesetter) 共通エージェント指針

**すべてのAIエージェント(Claude Code / Codex / Cursor / GitHub Copilot / Gemini CLI 等)と開発者が従う単一の一次情報。**
ツール別の指示ファイル(`CLAUDE.md` / `.github/copilot-instructions.md` / `GEMINI.md`)はこのファイルを指すだけ。
ルールを変えるときは**ここだけを直す**。仕組みの説明は [Docs/AI_AGENTS.md](Docs/AI_AGENTS.md)。

ソースコードのコメントが `AGENTS.md §3 / §4.1 / §4.2 / §5` を参照しているため、**節番号は変えない**。

ARランニング支援システム。3.0m前方を走る半透明アバターとの「距離感」でペーシングする。
Unityプロジェクト(本リポジトリのルート)+ SwiftUIホスト(`ios/`)の Unity as a Library モノレポ。

## 1. 読み方

### 仕様の優先順位
1. **Aチーム基本設計書 v1**(2025/06/09 梁・PDF、要点は本ファイル §2 に転記)— 第1期の正式仕様
2. 本ファイル — 数式・FSM・レイテンシ予算・検証ワークフロー・実装の約束
3. [HANDOVER.md](HANDOVER.md) — 機能→実装→検証の対応表と未完了事項(§5)

### いつ何を読むか
- コードを変更する前 → §6(検証ワークフローと実装の約束)
- アバター位置・接地・カルマンフィルタ・同期率に触れる → §4
- GPSロスト/FSM(`GameStateController` / `GpsSignalMonitor`)に触れる → §5
- Swift⇄Unity のメッセージを追加・変更する → [SWIFT_INTEGRATION.md](SWIFT_INTEGRATION.md)
- グラス表示・画角・頭部姿勢・HUDの見た目 → [Docs/XREAL_ONE_INTEGRATION.md](Docs/XREAL_ONE_INTEGRATION.md)
  (HUD は加算表示なので黒は透ける。見た目を変えたら `HudPreviewRunner` で画像に書き出して確かめる — §3-4)
- 屋外路面の分類(ARCore) → [Docs/ARCORE_SCENE_SEMANTICS.md](Docs/ARCORE_SCENE_SEMANTICS.md)
- 差し替えアバター(VRM) → [Docs/VRM_AVATARS.md](Docs/VRM_AVATARS.md)
- 自走モードのペースセッター(`set_speed` 走行・WAIT・OVERTAKEN・サウンド・レーン) → [Docs/PACESETTER_BEHAVIOR_SPEC.md](Docs/PACESETTER_BEHAVIOR_SPEC.md)。
  実装は `PacesetterModel` ほか(§6)。§1 の優先順位には入っておらず、既定の走行(常時+3m追従)は変えていない
- 実地テストの計画・実機での初回確認 → [Docs/FIELD_TEST_PLAN.md](Docs/FIELD_TEST_PLAN.md)(実機で一度も見ていない項目は §0-A)。
  結果は [Docs/field-tests/](Docs/field-tests/README.md) に1セッション1フォルダで残す
- 展示ブースの体験モード(Kobe Calling・立ったまま/数歩あるく) → [Docs/KOBE_CALLING_DEMO.md](Docs/KOBE_CALLING_DEMO.md)
- 走行ログCSVを解析する(T2 の M2P p95・記録レート・GPS途絶) → [tools/analyze-run-log](tools/analyze-run-log/README.md)
- iOSビルド(Mac) → [SWIFT_INTEGRATION.md](SWIFT_INTEGRATION.md) ② / [Docs/BUILD_ON_BORROWED_MAC.md](Docs/BUILD_ON_BORROWED_MAC.md)。
  Unity エクスポートの公開は `tools/publish-unity-export.sh`、Mac での取得は `tools/fetch-unity-export.sh`。
  Mac に挿した iPhone へ1コマンドで入れるのは `tools/build-to-iphone.sh`。TestFlight 配布(`ios-testflight.yml`・有料アカウント待ち)は [Docs/TESTFLIGHT.md](Docs/TESTFLIGHT.md)
- Android のテストAPK(第1期のスコープ外) → [Docs/ANDROID_BUILD.md](Docs/ANDROID_BUILD.md)
- 過去の経緯(なぜそうなっているか) → [CHANGELOG.md](CHANGELOG.md) を検索する(全文は長いので読み通さない)

---

## 2. スコープ・構成・仕様値

### 第1期検証フェーズのスコープ(基本設計書 §1.2)
**iPhone単体 + ARグラス(USB-C有線)の2台構成**。Apple Watch・外部サーバー・バイタルセンサーは
意図的にスコープ外 — 通信ボトルネックを排し M2P 20ms を守るため。
ゴールは「陸上トラックにおけるARペーシング技術の完全確立」。技術限界データのCSV蓄積がソラド社への譲渡基盤になる。

Watch/HealthKit/ゴースト等の企画書由来機能も実装済み。削除はせず、触るときは影響を最小に留める。
検証・デモ・実装の優先度は F-01〜F-11 が先。

### Component Roles
1. **iPhone (Core Engine)**: 空間処理・センサー融合・状態管理・描画命令生成。
2. **AR Glass (Visual Output)**: XREAL One / Eye。アバターとHUDを投影(USB-C有線・DisplayPort Alt Mode)。
3. **Apple Watch (Biometric Sensing)**: 心拍・ピッチ。**第1期スコープ外**。

- **Swift** (`ios/`): UI/UX・デバイス接続・ARKit/CoreLocation のライフサイクル。Unityをライブラリとして内包する。
- **C# / Unity** (`Assets/_Project/Scripts/`): 空間エンジン・カルマンフィルタ(`SpatialKalmanFilter`)・FSM・描画。
  旧C++版カルマンフィルタは 2026-09-11 に廃止し、エディタと実機で同じC#実装を使う。

### 機能一覧(F-01〜F-11)

| ID | 機能 | 要点 |
|---|---|---|
| F-01 | 走行条件設定 | 目標ペース・トラック距離(400m等)の入力・保持 |
| F-02 | レディチェック | グラス接続+GPS測位精度の確認、全緑で走行開始活性化 |
| F-03 | 3.0m前方維持 | 進行方向3.0m前方へ配置・追従 |
| F-04 | 曲線部接線維持 | コーナーで向きを接線方向へ100%一致(前後フレーム座標から逆算) |
| F-05 | グラウンドスナップ | LiDAR/空間認識で接地。異常値(断崖等)は前フレーム高さを維持 |
| F-06 | アニメーション制御 | Idle(0)/Walk(0.1〜5.0km/h・再生速度同期)/Run(5.0km/h+)のブレンド |
| F-07 | 周辺視野レイアウト | 左上=時間・距離 / 右上=現在ペース(遅れ=赤・維持=緑) / 中央=完全透過(アバターのみ) / 下部=警告時のみ |
| F-08 | 視覚的安定化 | 1.5秒移動平均(IMU 150フレーム)で首振りブレを排除 |
| F-09 | GPSロスト慣性移動 | 判定: 更新1.5秒途絶 or 水平精度10m超。直前1秒の平均速度・方向で最大5秒慣性。復帰時は1秒かけて同期 |
| F-10 | フェードアウト | ロスト5秒継続で1秒(60f)かけてα100→0%。HUD下部に赤字警告「GPS信号を探索中：安全のため減速してください」 |
| F-11 | リアルタイムログ保存 | 位置・IMU・描画遅延をローカルCSVへ100Hz出力(下記) |

### 主要仕様値
- **アバター色(§7.1)**: ジャスト(目標リード±1.5m)=緑 / 遅延(3.0m以上離れ)=橙→赤グラデ / 超過(追い抜き)=青。`AvatarPaceColor`
- **オーラ(§7.2)**: 5.0m以上遅れで足元からランナー側へ光のライン。`AvatarAuraEffect`
- **非機能(§10)**: M2P 20ms以内(最大許容30ms) / 位置誤差1.0m以内・接地誤差上下5cm以内 / 連続稼働60分(バッテリー30%以上)
- **描画**: 60fps。映像はDisplayPort Alt Mode(USB-C有線・無圧縮1080p)、グラスはバスパワー給電
- **グラス切断時(§8.3)**: CSVログはBGで継続しスタンバイへ。再接続だけではアバターを出さず、準備画面からの再スタート(`ResumeSession`)で復帰
- **設定データ(§5.1)**: `targetPaceMinutesPerKm`(**秒**で保持、例270=4分30秒)・`trackLength`(m)・`avatarDistance`(3.0)・`isGlassConnected`・`gpsAccuracyStatus`(0=圏外/1=低/2=高)
- **走行ログCSV(§5.2)**: `<persistentDataPath>/RunLogs/Log_YYYYMMDD_HHMMSS.csv`、100Hz、列=`timestamp, gps_latitude, gps_longitude, imu_accel_x/y/z, avatar_pos_x, avatar_pos_z, latency_m2p`。`RunTelemetryLogger`
- **開発環境(§11)**: Unity 6000.3.17f1 / C#+Swift / iOS 26+ / iPhone 12 Pro以上
- **テスト3フェーズ(§11.2)**: ①室内ベンチ(100Hz+CSV確認) → ②歩行・低速(3m追従・ワープなし) → ③400mトラック実証(旋回・HUD・フェードアウト+CSVで20ms評価)

---

## 3. Motion-to-Photon Latency & Timing Budget

酔い防止と同期維持のため、**Motion-to-Photon ≤ 20ms**(最大許容30ms)を守る。

### Latency Allocation Breakdowns
- **IMU Data Acquisition (USB-C)**: ≤ 2ms
- **Kalman Filter Sensor Fusion (C#)**: ≤ 4ms
- **AR Frame Command Generation (Metal/ARKit)**: ≤ 6ms
- **USB-C Frame Transmission to Glass**: ≤ 8ms
- **Total Pipeline Target**: **≤ 20ms**

### Core Sampling and Rendering Constraints
- **IMU Sampling Rate**: ≥ 100Hz。
- **HUD Frame Rate**: 60fps(16.6ms/frame)。
- **Jitter Tolerance**: フレーム間隔の変動は ±5ms 以内。超えたフレームは生の測定値を捨て、
  カルマンフィルタ(`SpatialKalmanFilter`)の予測補間を優先する。判定は `JitterGuard`:
  基準はフレーム時間の移動平均、予測だけで進めるのは最大0.1秒(交互フレームで永久に直進しないため)。

---

## 4. Core Mathematical Formulae & Geometric Domain Logic

### 4.1 Avatar Position Calculation (Vector_Forward Purification)
頭や視線の瞬間的な動きでアバターが左右に揺れる(=酔う)のを防ぐため、進行方向はグラスのコンパスではなく
iPhoneの移動ベクトルの移動平均から求める。

```
P_avatar = P_user + 3.0 × V_forward
```

- `V_forward` は直近 **1.5秒** のGPS移動ベクトル(+IMU)を積算。指数重み付き移動平均(新しいほど重い):
  `w_i = e^(-2.5 × age_i)`、`V_forward = Σ(w_i × d_i) / Σ(w_i)`
- **Gaze Lock**: GPS移動が微小(< 0.02m)の間は方向を保持する。視線(`userCamera.forward`)は使わない。
- 旋回は最大 **45°/s**(`Quaternion.RotateTowards`)。

### 4.2 Ground Snap & Vertical Smoothing (LiDAR Enhanced)
- **Vertical Threshold**: 接地面の高さ変化が ±15cm を超えたら即スナップせず、**0.3秒**かけて補間
  (`Mathf.SmoothDamp`)。垂直レイは `Physics.RaycastNonAlloc(origin, down, 20m)`。
- **Cliff/Obstacle Exception**: 前方 **3.0m** 以内に高さ **1.5m** 以上の崖・壁を検知したら
  (`Physics.CapsuleCastNonAlloc`, 半径0.3m・床から0.4〜1.5mの高さ帯 — 縁石など低い障害物も拾う)
  前進を止め、ユーザーと向き合う「その場ジョグ」で待つ。
- **足のめり込み補正**: GroundSnap はアバターの原点を床に合わせ、`FootPlanting` が立脚期の足裏を床へ合わせる(§6)。

### 4.3 Analytics & Environmental Models
- **Synchronicity Rate (S)**: `S = 100 × (1 − d/10)`(d = 目標ペースとの累積距離偏差、d ≥ 10m で 0%)。
  1km / 5km 単位で集計し、走行終了時に平均同期率 90 / 80 / 65 / 50% を閾値として **S〜D** の評価を出す。
- **Fatigue Correction Coefficient (C_f)**: 気温 T < 28°C → 1.0 / 28 ≤ T < 31°C → 1.5 / T ≥ 31°C → 2.0。
  `Fatigue += (100 − S) × 0.01 × Δt × C_f`

### 4.4 その他の実装式
- **ペース→速度**: `v = 1000 / (P × 60)` m/s(P = 分/km。5:00/km → 3.33 m/s)。`PaceSynchronicityMath.PaceToMetersPerSecond`
- **エラスティックバンド**: ユーザーが遅れると 0.5× まで減速、接近で 1.2×、スプリント追い抜き 1.25×。
- **カルマンフィルタ**(各軸独立、`SpatialKalmanFilter`): 予測 `x' = x + v·dt`(dt は 0.5s で頭打ち)、
  `p += Q·dt`、`g = p/(p+R)`、`x = x' + g(z − x')`、`p *= (1−g)`。既定 Q=3.0/s, R=0.80。
  **時間(dt)基準**であり、フレーム数基準に戻さないこと(30fpsと60fpsで挙動が変わる)。
- **ルート逸脱**(Cross-Track Error): `t = clamp(dot(AP,AB)/|AB|², 0, 1)`、`d = |P − (A + t·AB)|`。d ≥ 5m でサイレントリカバリー。
- **TTC**: `TTC = d_obstacle / v_closing`、≤ 1.5s で警告。実装の `SafetyAndSystemController` は**未配線**(§7)。
- **バイオルミネッセンス**(第1期スコープ外): `intensity = base + sin(t × (HR/60)·π) × amplitude`。

---

## 5. State Machine Lifecycle (GPS Fault Tolerance)

GPSロストと再測位を扱うFSM。実装は `GameStateController`、ロスト判定の入力は `GpsSignalMonitor`
(更新1.5秒途絶 or 水平精度10m超でロスト、精度5m以内で復帰)。

```mermaid
stateDiagram-v2
    [*] --> Normal

    Normal --> InertialMovement : GPS Signal Lost
    InertialMovement --> Normal : GPS Signal Restored

    InertialMovement --> FadeOut : Timeout (Signal Lost for 5s)
    FadeOut --> Normal : GPS Signal Restored (Before 1s Complete)

    FadeOut --> Standby : Fade-Out Complete (1s Elapsed, Opacity = 0%)

    Standby --> ReAccumulation : GPS Signal Restored
    ReAccumulation --> Normal : Accuracy Radius <= 5m AND Position Settled (1.5s Animation)
```

- `TransitionToState(Reaccumulation)` は `SimulatedGPSAccuracyRadius` を 99 に戻す。精度を設定するのは**遷移の後**。
- 復帰の遷移表は `GpsSignalPolicy`(純ロジック)。Standby へは原因つき(`EnterStandby`)で入る。
  GPS復帰で ReAccumulation へ進むのは原因が `GpsLost` と `AwaitingGps`(START の時点でGPSが無くHUDだけで始めた —
  AR設定のスイッチ・既定OFF)のときだけ — グラス切断(§8.3)は再スタート操作を待つ。
  StartSession は前の走行のGPS起因の状態を Normal へ戻す(GPS待ちのまま終えた走行を持ち越さない)。

---

## 6. Working Agreements

### 変更時の検証ワークフロー
**`tools/verify.sh` を実行し、終了コード0(`ALL CHECKS PASSED`)で完了とする。** Windows(Git Bash)と macOS で共通。
途中で失敗すればそこで止まる。E2E を省く `--fast`(数十秒)は途中確認用で、完了判定には使わない。

| # | ステップ | 個別コマンド | 備考 |
|---|---|---|---|
| 1 | C#コンパイル | `dotnet build tools/compile-check`(+ `-p:CompileCheckEditor=true`) | Unityを開かずに `Assets/_Project/Scripts` を検証。2回目は `UNITY_EDITOR` を定義して `#if UNITY_EDITOR` の中(E2E シナリオ等)も通す。要: Unity 6000.3.17f1 と一度生成済みの `Library/` |
| 2 | ユニットテスト | `dotnet test Tests/UnitTests` | Unity非依存・数秒。PRでもCIが自動実行する |
| 3 | Swift構文 | `swiftc -parse <file>` | 構文のみ。型検査はMacのXcodeでのみ可能。併せて `import Combine` の漏れを grep で検査(Xcode 26 は SwiftUI 経由で Combine を見せない — `@Published`・`ObservableObject`・`Timer.publish().autoconnect()` 等を使うファイルは自分で import する) |
| 3b | Swiftロジックテスト | `swift test --package-path ios` | **macOSでのみ**(WindowsのSwiftはリンクに Visual Studio が要る)。CI は `swift-logic-tests.yml` |
| 4 | E2E回帰 | Unity を `-batchmode -projectPath <repo> -executeMethod E2EScenarioRunner.Run -logFile e2e.log` | 2〜10分。**Unityエディタでプロジェクトを開いていると失敗する**(verify.sh は最初に検知して止まる)。失敗時は `e2e.log` の `[E2E] FAIL` 行を読む |

- Unityやswiftcが既定の場所に無い場合は `UNITY_PATH=...` / `SWIFTC=...` を付けて `tools/verify.sh` を実行する。
- E2Eのシナリオ追加は `Assets/_Project/Scripts/E2EScenarioBehaviour.*.cs`(partial クラス。実行順は本体 `E2EScenarioBehaviour.cs` の `Start`、
  中身は領域ごとのファイル — `PreRun` / `RunStart` / `MainRun` / `PostRun` / `Gps` / `Pacing` / `Glass` / `Booth` 等)。
  走行の状態を引き継ぐので、新しい検査は既存の走行の流れのどこに挟むかを `Start` で決める。アニメーションする値は1フレームで測らない(歩幅の位相で合否が変わる)。
- 純ロジックは `PaceMath` のような依存ゼロの静的クラスへ書き、MonoBehaviour は委譲する — そうすれば `Tests/UnitTests` でテストできる
  (テスト対象ファイルは `ARVision.UnitTests.csproj` の `<Compile Include>` に足す)。
- Swift も同じ: UI に依存しない判断は `ios/AR_Runner_UI/AR_Runner_UI/AppLogic/`(Foundation のみ・`nonisolated`)へ書き、
  画面はそれを呼ぶだけにする。テストは `ios/AppLogicTests`(アプリ本体は同じファイルを Xcode がそのままコンパイルする)。
  画面は `Features/<機能>/`、共通部品は `Core/`(hsuyaminmyat625/AR_project と同じ構成)。
- **走者が見る文言は `Core/Localization/AppStrings.swift` のキーで書き、日本語・英語を `Resources/Localizable.xcstrings` に足す**。
  カタログに無いキーは画面にそのまま出る(CI の `LocalizationCatalogTests` が対応を確かめる)。
  体験モードのスタッフ画面・開発者モード・Unity から届く文言は日本語のみ。
  表示言語はスマホ設定で選ぶ(`AppLanguage`・**既定は日本語** — iPhone が英語でも日本語)。文言を String で作るときは
  `AppStrings.resolve` を使う(`String(localized:)` は iPhone の言語で引くため、選んだ言語にならない)。
  許可ダイアログの文言(`INFOPLIST_KEY_*UsageDescription`)の英語は `Resources/InfoPlist.xcstrings` — 日本語を変えたらカタログも揃える
  (CI の `InfoPlistCatalogTests`)。許可ダイアログは iPhone の言語で出る

### コミットの規約
- コミット前に [CHANGELOG.md](CHANGELOG.md) の先頭へ**5行以内**のエントリを足す(変更・理由・検証結果)。
- コミットメッセージは**日本語**で、検証結果(例: `dotnet test 340/340、E2E 209/209`)を書く。

### 実装の約束(破ると壊れる)
- **`AvatarEngine.IsHalted` は `GroundSnap` が毎フレーム上書きする**。恒久的な停止には `IsSessionEnded` を使う
- **距離の単一ソース原則**: Swift主導中(`ARSessionManagerBridge.ExternalMetricsActive`)はUnity内部計測をスプリット判定へ流さない。記録・ゴール判定は `RunSessionController.AuthoritativeDistanceMeters`(新鮮なGPS優先・5秒でUnity計測へフォールバック)を共用
- **アバターは常時「ユーザー+3m」アンカー追従**(自走ではない)。10m離隔待機は「アバター停止中にユーザーが離れる」場合にのみ発生する。
  ARKit の位置が走行中に止まると一緒に止まるので、`ArTrackingFallback` が GPS の距離でカメラのリグごと進める(判定は `ArTrackingWatch`・診断は `ar.gpsFallback`)。
  例外は**自走モード**(AR設定のスイッチ・既定OFF・StartSession の `selfPaced`): [Docs/PACESETTER_BEHAVIOR_SPEC.md](Docs/PACESETTER_BEHAVIOR_SPEC.md) の挙動。
  判定はすべて `PacesetterModel`(純ロジック)で、`AvatarEngine` は前方距離を `gap` にするだけ(負なら走者の後ろ)。
  user_pos は `RunnerDistanceEstimator` — 正規の距離を単一ソースのまま、1秒ごとの段差だけをフレームの移動でならす。
  シンクロ率の距離偏差(速さの積分)は使わない(平滑化した速さの立ち上がりの偏りが数mの一定の遅れとして残る)。
  仕様の UNDECIDED の仮の値は `PacesetterModel` / `PacesetterSound` / `StartLineCheckpoint` に「仮」と書いてある。
  スタートラインの検知(U-07)が未決なので、`StartLineCheckpoint` は START の地点へ GPS が最も近づいた瞬間を通過とする
- **Animator取得は `AvatarRigLocator.FindBestAnimator`** — コンテナに無効化された旧Animatorが残っており、素の `GetComponentInChildren<Animator>` はそれを拾う
- **AnimatorControllerはジェネレータ管理**(`AvatarAnimatorControllerGenerator`)。手編集せず再生成する(同一パスならGUID維持でシーン参照は無傷)。閾値は km/h 基準を m/s に換算した値(Walk 0.0278 / Run 1.3889 / Sprint 4.1667)
- **Unity が自前で作る全画面ウインドウは SwiftUI のウインドウの後ろへ下げる**(`UnityLauncher.sendUnityWindowBehindApp`)。
  描画ビューは SwiftUI へ移しているので、そのウインドウは中身が空のまま最前面に残り、**全てのボタンのタップを吸い込む**。
  `showUnityWindow()` は呼ばない(空のウインドウを前へ出し直す)
- **UnitySendMessage対象のGameObject名は固定**: "ARSessionManager" / "DeviceManager"(Bootstrapが自動生成)。
  Swiftは `UnityReady` を受けるまでコマンドを溜める — Unity起動前に送ると受け手が無く消える
- 追従を止めていた後の再開(GPS復帰・離隔待機)は `ResyncAfterPause`、位置を外部が飛ばした後は `ResyncPacingAnchor`。
  前者は走者の速度推定を残す(捨てると先回り約1.4mが消えてアバターが下がる)
- **他コンポーネントの状態は型安全な公開APIで触る**(例: `AvatarEngine.ResyncPacingAnchor`)。リフレクション(`field?.SetValue`)は名前変更時に無言で失敗するため使わない
- **平滑化はフレーム時間依存にする**(`FrameSmoothing.Factor(Time.deltaTime, k)`)。`Lerp(a, b, Time.deltaTime * k)` は長いフレームで瞬間移動に化ける
- **モデル(Animatorの付いた子)の `localPosition` は `FootPlanting` が毎フレーム書く**(足のめり込み補正)。位置を変えたいときはルートを動かす。足裏の点はメッシュから取るので、アバターのFBXは **Read/Write 有効**にする
- 新規マネージャーは `ARVisionSystemsBootstrap` に登録すればシーン配線不要
- **Standby はアバターのGameObjectごと非アクティブにする**。走行中ずっと動くべきもの(`RunTelemetryLogger` 等)をアバターに同居させない
- アバターの色は発光で出すので、アバターのmaterialは **Emission 対応**にする
- アバターの透過率・発光は `AvatarMaterialSet`(モデル配下の全レンダラーの全マテリアル)で操作する。
  `renderer.material` は1枚目だけ — Y Bot は2メッシュなので半身しか変わらない
- GPSロスト判定を止めたいときは実行時コマンド `SetGpsLostHandling {enabled}` を使う(iPhoneでは開発者モードの「屋内テスト」スイッチ)。既定値(`true`)は仕様どおりに保つ。
- **GPSが使えないときはHUDだけ**(AR設定「HUDだけで走り始める」・**既定OFF**・StartSession の `hudOnlyWithoutGps`):
  START の時点で新鮮な測位が無いか精度10m以上なら `EnterStandby(StandbyCause.AwaitingGps)`(アバター非表示・HUD下部に
  「測位後にアバターが現れます」)。精度5m以内で ReAccumulation → Normal。判定は `GpsSignalPolicy.ShouldStartHudOnly`。
  GPSロスト判定OFF(屋内テスト)と展示デモでは入らない — 復帰を判定する者がいない/アバターを消さないため
  屋内で消えないのは `GpsSignalMonitor.RequireInitialFixBeforeLost` のおかげ(良好な初回測位前はロスト判定しない)
- 実測GPSサンプルが来ない間 `GpsSignalMonitor` は介入しない — エディタの G/R/A キー検証はこれに依存する
- IMU加速度の供給元は `RunTelemetryLogger.ImuSource` で判別する(実機=`Input.gyro.userAcceleration`、エディタ=カメラ差分近似)。`SetImuAcceleration` はC#専用で、Swiftからは呼べない
- **グラスの背景には iPhone のカメラ映像を出す(既定ON)**。`GlassViewRig` の `GlassPassthroughLayer` がグラスの画角で切り出して描く
  (ARKit カメラの `ARCameraBackground` はグラス出力中は止めたまま)。切替は AR設定「グラスにカメラ映像を出す」(開発者モードの同名スイッチと値を共有)→ `SetGlassPassthrough`。OFF は背景が黒＝加算表示で透ける。
  詳細は [Docs/XREAL_ONE_INTEGRATION.md](Docs/XREAL_ONE_INTEGRATION.md) §3-5
- グラスの画面モードは **Follow(固定)**。Anchor だと頭部補正が二重にかかる。XREAL SDK の姿勢は iOS から取れない(XREAL One の生IMUは下の `XrealImuReceiver`)
- 屋外路面分類(ARCore)は `#if ARCORE_EXTENSIONS` の中だけで触る。**3D面分類を画像分類で上書きしない**
- VRMアバターの受け入れ基準(三角形70,000・マテリアル8等)は 60fps と M2P 20ms のための値。`.vrca`(VRChat)は使えない
- **第1期スコープ外のセンサーは既定OFF**: 心拍BLE(`HeartRateReceiver.scanOnStart`)とマイクによる音量自動調整
  (`RunAudioEngine.adaptiveVolumeFromMicrophone`)。ONだと起動時に許可ダイアログが出て走行中ずっと無線/マイクを使う(§10 60分稼働)。
  BLEは近く(-70dBm以上)の1台にだけ繋ぐ — トラックでは他の走者のストラップも同じサービスを広告している
- `SessionDataStore.SaveSession` は失敗しても例外を投げず null を返す。走行終了処理(Swiftへの `SessionEnded`)を止めないため
- **展示デモの走行(`ARSessionManagerBridge.IsPresentationSession`)は何も残さない**: 履歴・CSV・`SessionEnded`(=HealthKit保存)を止めている。走行の記録や送信を新しく足すときはこのフラグを見る
- **アバターの身長は `AvatarEngine.ApplyHeightCm` / `SetHeightLimitCm` だけで変える**(モデルの `localScale` を直接書かない)。
  適用されるのは要求身長と上限の小さい方(`EffectiveHeightCm`)— グラス出力中の上限が §7-1 の決定を実現している
- **展示デモではアバターを一度も消さない**(GPSロスト判定OFF)。向きは iPhone の正面から取る(`AvatarEngine.SetPresentationFollowsView`)— §4.1 Gaze Lock の**唯一の例外**で、走行には持ち込まない
- **iPhone は頭のマウントに付ける(`CameraMount.Head`・既定)**。グラスの描画は ARKit カメラの位置・ヨー・ピッチのまま(`HeadMountedCamera`)で、
  ロールは足さない(マウントの縦横で90°変わるため)。§4.1 が禁じているのはアバターの位置・進行方向に視線を使うことで、描画の向きは別。
  縦横は AR設定「マウントに付ける iPhone の向き」(既定は縦・`SetPhoneMountOrientation`)で選び、効くのはグラスのカメラ映像の回転だけ(`PhoneMountMath`)。
  `GroundSnap.assumedCameraHeightMeters` も眼高(1.55m)。胸マウントの経路(`CameraMount.Chest` = 進行方向ヨー+俯角+`UpdateHeadYaw`)は残してある
- **AirPods の頭の向き(`HeadphoneHeadTracker` → `UpdateHeadYaw`)は準備画面(S4)で「接続」を押したときだけ使う**(既定OFF・走行の終了で止める)。
  足すのは胸マウントのときだけ(`HeadYawBaseline`)。頭マウントではカメラの向きに首振りが含まれているので Unity は使わない。Anchor モードでは足さない
- **XREAL One 自身のIMU(`XrealImuReceiver`・USBネットワーク TCP 169.254.2.1:52998)も準備画面の「グラスのセンサー」で「接続」したときだけ使う**
  (既定OFF・走行の終了で止める・**読むだけ**で 52999 の設定口は触らない)。届いている間は AirPods より優先して `UpdateHeadYaw` を送り
  (AirPods は送らない)、重力を除いた100Hzの加速度を `ARV_PushGlassImuSample` 経由で CSV の imu_accel 列へ渡す(軸はグラスの x=右・y=下・z=前)。
  形式・軸・変換は `AppLogic/XrealImuStream.swift` / `XrealImuFusion.swift`
- 準備画面(S4)では **ARグラスが必須**(未接続・ミラーリングでは「次へ」を押せない — `DeviceGate`)。
  iPhone 画面だけで試すときは開発者モード「ARグラスなしで走行を始める」を使い、走者に渡す前に OFF へ戻す
- **選んだルートからの逸脱(`RouteDeviation`)は GPS の座標のまま測る** — 経路を AR の世界へ置かない(原点・ヨーが任意で位置合わせの誤差が乗る)。
  案内は既定OFF(S8 のスイッチ)で、しきい値・持続時間は `RouteDeviationGate`(トラックの GPS 誤差で反応しない値)。作った往復ルートは渡さない
- `tools/prepare-free-signing.sh` の実行結果(Bundle ID・署名設定の一時改変)はコミットしない。CIが検知して落とす

### ペース単位の規約
Swift⇄ブリッジ境界は km/h、Unity内部は 分/km(変換: 分/km = 60 ÷ km/h)。
設定データ `targetPaceMinutesPerKm` は名前に反して**秒**で保持する(例 270 = 4分30秒)。

---

## 7. 未決事項(チーム判断待ち — エージェントは独断で解決しない)

1. ~~**3.0m前方と画角の両立(F-03 × グラス)**~~ → **決定(2026-10-13 チーム判断)**: 3.0m前方は保ち、**大きさを譲る**。
   ARグラスへ出力している間は `GlassViewRig` が「その画角で頭から足元まで収まる身長」を `AvatarEngine.SetHeightLimitCm` で
   上限にする(XREAL One で約144cm。画角の広い One Pro では高い)。iPhone画面では要求どおり(175cm)。
   展示デモは固定の145cm(`BoothDemoScript.AvatarHeightCm`)。経緯: 175cmは3.0mで垂直31.1°を占め、垂直25.7°に収まらなかった。
   頭マウント(2026-11-04)では視点を人工的に傾けないので、全身が入るのは**目線を下げたとき**(約12°)。水平を見ている間は足元が視野の下に出る
2. **`SafetyAndSystemController`(TTC警告・低バッテリー退避)は休眠中**: 実行時に生成されない。有効化には
   (a)障害物検知ソースの接続 (b)非検出時にTTCを `ttcScanRange` で計算する誤りの修正が要る —
   そのまま配線すると19.2km/h超で誤警報が出る。詳細は HANDOVER.md §5
