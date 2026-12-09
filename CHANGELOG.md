# 更新履歴

新しい順。**1エントリは5行以内**: 何を変えたか・なぜ・検証結果(ビルド/ユニット/E2E)。
詳細は `git log` とコミットメッセージが一次情報なので、ここへ再掲しない。
(2026-09-24 以前のエントリは README から移設したもので、長いまま残している)

### 2026-12-09 — ランニング設定のドラムロールで列の数値を直接入力(ios-ui から取り込み)
- 時間・距離・速度のホイール中央行をタップすると、その列だけ数字キーボードで編集(完了/キャンセル・範囲外は確定しない)。判定は `NumericInput.parseWheelColumn`。
- 理由: ios-ui ブランチ(883921a・zayyarphyo)の機能だけを最新masterへ。統合コミットと署名チームIDの変更は取り込んでいない。
- 検証: verify.sh ALL CHECKS PASSED (C#コンパイル、unit 573/573、Swift構文、E2E 409/409)。Swiftロジックテスト・型検査はCI待ち。実機のスワイプは未確認。

### 2026-12-03 — 展示モード(立ったまま)を「走り続ける」へ、専用アニメーション
- 立ったまま体験の52秒台本(遅れ・追い抜き・ゴール)をやめ、カメラ映像の上で3m前をずっと走り続ける(中断で終了)。スタッフ画面は経過秒。
- 体験中だけ Animator を `BoothAnimatorController`(Mixamo Breathing Idle ⇄ Running・`BoothAnimatorControllerGenerator`)へ差し替え、終了で本番へ戻す。
- 理由: 展示ではシンプルに「前を走るアバター」を見せたいため(チーム依頼)。
- 検証: verify.sh ALL CHECKS PASSED (C#コンパイル、unit 573/573、E2E 409/409)。実機(iPhone+XREAL One)では未確認。

### 2026-11-24 — E2Eシナリオを領域ごとのファイルへ分割
- 2,934行の `E2EScenarioBehaviour.cs` を partial クラス12ファイルへ分割(本体の `Start` は実行順だけの312行)。検査の中身・順序は変えていない。
- 理由: 新しいシナリオが1ファイルに集まり、どの検査がどこにあるか追えず競合もしやすかったため。
- 検証: verify.sh ALL CHECKS PASSED (C#コンパイル、unit 573/573、E2E 409/409 — 分割前と同数)。

### 2026-11-20 — 最新masterへ走行開始確認を統合
- マウントの縦横設定を保持したまま、ARプレビューの開始ボタンと確認待ち・カウントダウン中のIdle制御を統合。
- 検証: verify.sh ALL CHECKS PASSED (C#コンパイル、unit 573/573、Swift 204/204、E2E 409/409)。

### 2026-11-19 — 確認待ち・カウントダウン中のアバターをIdleにする
- 開始前も足踏み用のIsHaltedを立てていた経路と、カウントダウン中に走行速度をAnimatorへ渡していた経路を修正。OvertakeBehaviourControllerとGroundSnapはIsRunMotionActiveまで走行・足踏みを再生しない。
- Unity実体で6秒待機時の移動0m・Idleクリップ・記録停止、障害物下のIdle、3・2・1中のIdle、START後の走行アニメを回帰検証。
- 検証: 新規E2Eで修正前の不具合を再現後、verify.sh ALL CHECKS PASSED (unit 533/533、Swift 203/203、E2E 404/404)。

### 2026-11-18 — AR画面で走行開始を確認してからカウントダウン
- ARプレビューを開いた時点では走行を開始せず、「走行開始」を押してから既存の3・2・1を開始する。戻る操作は設定を保持し、走行記録を作らない。
- 準備中・取り消し後・連打で開始が重複しない純ロジックとテスト、日本語・英語の文言を追加。既存のグラス再接続の復帰経路は維持。
- 検証: verify.sh ALL CHECKS PASSED (unit 533/533、Swift 203/203、E2E 383/383)、iPhone向けXcodeビルド成功。実機の操作確認はこれから。

### 2026-11-18 — AR設定に「マウントに付ける iPhone の向き」(縦/横)
- 頭のマウントに iPhone を縦・横どちらで付けるかを AR設定で選ぶ(既定は縦・`SetPhoneMountOrientation`・接続のたびにも送る)。横の左右は重力で自動判定。
- 3D の描画はロールを足さないので不変。グラスのカメラ映像は Unity の画面の向きで立っているため、iPhone の実際の向きと違えば差だけ回す(`PhoneMountMath`)。90° のときは表示変換の外側まで読んで切り出す。
- 検証: verify.sh 1〜3 通過(C#コンパイル・dotnet test 573/573・Swift 構文 90 ファイル)。E2E(縦横の切替チェックを追加)は Unity のライセンス未認証で起動できず未実施。Xcode の型検査・実機の見え方(回転の向き・縮尺)は未確認。

### 2026-11-17 — AR設定に「グラスにカメラ映像を出す」スイッチ
- 開発者モードにしか無かったグラスのパススルー切替を AR設定の「ARグラス」欄にも出す(同じ `GlassPassthroughSetting` の値を共有・既定ON)。OFF は背景が黒＝加算表示で透け、レンズ越しの景色にアバターとHUDだけ。
- 文言は日英をカタログへ。Unity 側は変更なし(既存の `SetGlassPassthrough` を接続中は即時、接続のたびにも送る)。
- 検証: verify.sh 1〜3(C#コンパイル・dotnet test・Swift 構文 90 ファイル)は通過。E2E は Unity のライセンス未認証で起動できず未実施(変更は Swift のみ)。Xcode での型検査・実機は未確認。

### 2026-11-16 — 検出した平面が描かれ続けていた(グラスで平面の形に黒く抜ける)のを直す
- `ARPlaneOcclusionController` は平面の `Renderer.enabled` を切っていたが、AR Foundation の `ARPlaneMeshVisualizer` が毎フレーム書き戻すので、既定の「遮蔽OFF」が効いていなかった(コードの読みによる特定・実機の表示とは未照合)。深度だけ書く材質がグラスの背景のカメラ映像を隠し、壁や机の後ろのアバターも隠す。
- `forceRenderingOff` で隠す(ビジュアライザは触らない — コライダーのメッシュを更新している)。平面が増えたフレームで掛け、0.5秒ごとにも掛け直す。Renderer の走査は確保なし。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 533/533、Swift 構文 90 ファイル、E2E 383/383)。エディタ・E2E では平面が検出されず、この経路は実行されていない — 実機は未確認。

### 2026-11-13 (2) — グラス出力中に ARKit のカメラのテクスチャを手放す合図を自分で出す
- ARKit はフレームごとに Metal テクスチャを掴み、「背景を描く直前」の合図(`OnBeforeBackgroundRender`)で手放す。合図を出すのは `ARCameraBackground` の描画だけで、グラス出力中はそれを止めているため誰も出していなかった。掴んだままだと ARKit がフレームを配らなくなる疑いがある(映像が出ない・11-04 の「走行中に ARKit の位置が止まる」とも符合する — **仮説・ネイティブ側は読めず実機で未再現**)。
- `GlassPassthroughLayer` が変換の後に AR Foundation と同じ形(CommandBuffer の IssuePluginEvent)で出す。映像OFFの設定でも出す。iPhone の画面へ描いている間は出さない。診断に `glass.cameraFrames`(届いたフレーム数 / 手放した回数 — 2回読んで増えていなければ止まっている)。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 533/533、Swift 構文 90 ファイル、E2E 383/383)。エディタ・E2E ではフレームが届かず、この経路は実行されていない — 実機は未確認。

### 2026-11-13 — グラスのカメラ映像の変換を固め、「映っている」の診断を画素で確かめる
- `GlassPassthroughLayer`: 変換先に深度バッファ(24bit)を持たせ、描画先を明示して色・深度を消してから描く。ARKit の背景シェーダーは深度を書くので、深度の無い描画先では Metal で何も描かれない疑いがあった(**仮説・実機で未再現**)。
- `glass.cameraFeed` は変換を呼んだだけで「表示中」と出ていた。結果を 8x8 に縮めて非同期で読み戻し(確認できるまで1秒に1回)、黒でない画素を見てから「表示中(画素を確認)」、黒なら「結果が黒い」と出す。しきい値は仮(`GlassPassthroughMath.VisiblePixelThreshold`)。
- 実機で映らない原因は未特定のまま。この診断(と 11-10 の `phone.cameraFeed`)は**エクスポートを公開し直すまで実機に入らない**(最新は 11-09 の 7c7994ba)。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 533/533、Swift 構文 90 ファイル、E2E 383/383)。エディタ・E2E ではカメラのフレームが届かないので、変えた経路そのものは実行されていない — 実機は未確認。
### 2026-11-12 — ドキュメントを実装に合わせる(HANDOVER §5・実地テスト計画・Kobe Calling チェックリスト)
- HANDOVER §5: 「XREAL の IMU は取得不能・回避策なし」→ TCP の生IMU経路(`XrealImuReceiver`・iPhone 未確認)と頭マウントへ。「UnityFramework 未リンク・Swift 未コンパイル」→ 実施済み(CI の ios-build / swift test)。実地テストは記録が1件も無いと明記し、T1〜T9 → T1〜T10。
- FIELD_TEST_PLAN: 準備に頭マウントを追加、Apple Watch は任意(第1期スコープ外)、首振りの確認を頭マウント(AirPods 不要)と胸マウントに分ける。
- KOBE_CALLING_CHECKLIST: 冒頭に注意 — 手順は胸マウント・カメラ映像なしのままで、今の既定(頭マウント・カメラ映像ON)と食い違う。どちらへ合わせるかはチーム判断なので手順は書き換えていない。
- 検証: ドキュメントのみ(コード変更なし・verify.sh は実行していない)。

### 2026-11-10 (2) — 使っていない LilLeo アバター(FBX・テクスチャ・マテリアル)を削除
- `Assets/Avatar.fbx`(11MB)・`T_LilLeo_Quest.png`・`M_LilLeo_Quest.mat`・`Mamehinata_LilLeo_Quest.mat` を削除。どのシーン・プレハブからも参照されておらず、第三者のアバターを公開リポジトリに置く根拠(ライセンス・出典)も無かった。
- `AvatarAnimatorControllerGenerator` が再生成のたびに `Assets/Avatar.fbx` をヒューマノイドへ直す呼び出しも外した。過去のコミットには残る(履歴の書き換えはしていない)。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 500/500、Swift 構文 88 ファイル、E2E 352/352)。E2E のログに削除したファイルの参照切れは出ていない。
### 2026-11-11 — Swift ロジックテストの失敗を直す(トラックのレーンを足したときのテストの直し漏れ)
- `RouteCandidatesTests.testPastRoutesNearestToTheTargetComeFirst` が master で落ちていた(2026-11-10 の feature/pacesetter-behavior 取り込み以降)。候補の後ろにトラックのレーンが並ぶようになったのに、テストは一覧全体が過去のルートだけだと見ていた。近い順は過去のルートだけで確かめ、レーンが最後にまとまることも見る。実装は変えていない。
- 未マージのブランチ5本(feat/task-sheet-1019・codex/local-save-2026-10-19・feature/univrm-setup・feature/xreal-imu-probe・merge/hsu-ar-project-1021)を master と突き合わせた: 取り込むべき差分は無い(スカッシュマージ済みか、PacesetterModel・ホイール入力のUIに置き換え済み)。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 529/529、Swift 構文 90 ファイル、E2E 383/383)。直したテスト自体は Windows で実行できない — CI の swift test で確認する。

### 2026-11-10 (4) — 開発者モードで頭の向きの元を iPhone / グラスのIMU から選ぶ
- 頭マウントではグラスのIMUのヨーを捨てていた(2026-11-04)。開発者モード「頭の向きの元」→ `SetHeadYawSource`(既定は iPhone)。「グラスのIMU」では届いている間そのヨーで描画を回し、ピッチと位置は ARKit のまま。IMU の基準のずれ・ドリフトは ARKit のヨーへ時定数10秒で揃える。
- 選んでいれば走行の開始でグラスのIMUを読み始める(準備画面の「接続」を押していなくても)。診断に `glass.headYawSource`。§4.1(アバターの位置・進行方向に視線を使わない)には触れていない — 変えるのは描画の向きだけ。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 529/529、Swift 構文 90 ファイル、E2E 383/383)。Swift の型検査・swift test は CI、実機は未確認。

### 2026-11-10 (3) — iPhone の画面のカメラ映像を切り替えるスイッチと、映像が映らない理由の診断
- 開発者モードに「iPhoneにカメラ映像を出す」(`SetPhonePassthrough`・既定ON)。グラスの分(`SetGlassPassthrough`)と別々に切り替えられる。グラス出力中は設定だけ覚え、iPhone の画面へ戻ったときに使う。
- 診断に `phone.cameraFeed` / `glass.cameraFeed`。グラスは「設定はONなのに映らない」がどの段で止まっているか(フレーム未着・テクスチャ無し・マテリアル無し)まで出す — 実機で両方とも映らなかった報告の切り分け用。映らない原因そのものは未特定。
- 検証: verify.sh ALL CHECKS PASSED(feature/pacesetter-behavior を取り込んだ状態で dotnet test 525/525、Swift 構文 90 ファイル、E2E 379/379)。Swift の型検査・実機は未確認。

### 2026-11-10 — フレーム時間を乱す毎フレームの確保を減らし、履歴の並びと中断の控えを直す
- インクリメンタルGCを有効化(`gcIncremental`)。`Animator.parameters` を毎フレーム4回読むのをやめて一覧を持つ。HUD の文字列は表示が変わるときだけ作る。頭の向き(約30Hz)のたびに `GlassViewRig` をシーン全体から探すのをやめる — いずれも §3 の ±5ms を GC で乱さないため。
- `SessionDataStore.LoadAllSessions` をファイル名順に揃える(iOS は名前順に返さず、履歴の「新しい順20件」が別の20件になり得た)。カウントダウン中は中断の控えを書かない(START 前にアプリを終了すると 0m の走行が履歴に入った)。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 500/500、Swift 構文 88 ファイル、E2E 352/352)。実機でのフレーム時間・GC の改善量は未計測。

### 2026-11-09 — ドキュメントを実装に合わせる(自走モード・障害物検知)
- HANDOVER §2・SWIFT_INTEGRATION の `StartSession` が廃止済みの `SelfPacedLead`/`SelfPacedTarget` を指していたので `PacesetterModel` へ(SWIFT_INTEGRATION の `lapLengthM` に混ざっていた旧文も削除)。
- AGENTS §4.2 の障害物検知を実装どおり `CapsuleCastNonAlloc`(半径0.3m・床から0.4〜1.5m)へ。コード変更なし。
- 検証: ドキュメントのみ(直前の verify.sh は ALL CHECKS PASSED — dotnet test 525/525、E2E 373/373)。

### 2026-11-09 — アバターの走る姿を連番 PNG に書き出すエディタツール(展示ループ動画の素材)
- `Assets/Editor/AvatarClipCapture.cs`(Build → Capture Avatar Run Clip / `-executeMethod AvatarClipCapture.Run`)。目線 1.6m から 3.0m 先の Y Bot(145cm)を黒背景で、ペースの4色ぶん書き出す。動画側で加算合成する前提。
- 空のシーンで描くのでプロジェクトのシーンは変えない。出力は `Builds/AvatarClip/`(git 管理外)。アプリの実行時コードは変更なし。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 500/500、Swift 構文 88 ファイル、E2E 352/352)。書き出しそのものは手元で実行済みの前提で、この検証では走らせていない。

### 2026-11-07 — 外部画面なしの手動「接続」で iPhone のカメラ映像が消えないようにする
- グラス無しで準備画面の「接続」を押すと Unity がグラス扱いになり、`ARCameraBackground` が止まって iPhone にグラス用の描画が出たまま戻らなかった。未検出なら `ConnectXREAL` に `phoneDisplayOnly` を付け、Ready だけ更新して描画は iPhone のままにする(ミラーリング中の予備手段は変えない)。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 525/525、Swift 構文 90 ファイル、E2E 373/373)。Swift の型検査・`swift test` は CI、実機は未確認。

### 2026-11-04 (3) — 自走モードをペースセッター仕様 v0.6 へ(`Docs/PACESETTER_BEHAVIOR_SPEC.md`)
- アバターが `set_speed` で自分で走り、10m で待ち 3m で数歩かけて走り出す。遅れは取り戻さず(`lag` を残す)、抜かれると走者の後ろを走り続けて足音と呼吸だけで伝える。判定は `PacesetterModel`、音は `PacesetterSound`。既定の「走者+3m」は変えない。
- GPS の1秒ごとの段差で gap が脈打つので `RunnerDistanceEstimator` でならす。ルート選択に「400mトラック 第1レーン」、iPhone の HUD に周回数と「あと◯m」。周の補正は `StartLineCheckpoint`(スタートラインの検知は U-07 が未決なので仮)。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 525/525、Swift 構文 90 ファイル、E2E 368/368)。Swift の型検査・`swift test` は CI、実機は未確認。

### 2026-11-04 (2) — ARKit の位置が止まっても GPS の距離でアバターを進める
- 走行中に ARKit が止まるとアバターが同じ場所に留まった(E2E で GPS 9m に対して 0.00m)。`ArTrackingWatch` が GPS とカメラの食い違いで検知し、`ArTrackingFallback` がカメラのリグごと進める。復帰時の飛びは吸収する。
- 立っているだけ・GPSの飛び1回・GPSロスト中・展示デモでは動かない。開発者モードの診断に `ar.gpsFallback`。実機で止まった原因そのものは未確認。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 500/500、Swift 構文 88 ファイル、E2E 352/352)。実機は未確認。

### 2026-11-04 — グラスの描画と接地を頭マウントへ(`CameraMount.Head`・既定)
- iPhone は頭に付ける運用なので、描画は ARKit カメラの位置・ヨー・ピッチのまま(`HeadMountedCamera`)。アバターとカメラ映像が揃う。ロールは足さず、AirPods / グラスIMU のヨーも足さない。
- 人工の俯角をやめたので、全身が入るのは目線を約12°下げたとき。`GroundSnap` の想定カメラ高は 1.55m。胸マウントの経路は `CameraMount.Chest` に残す。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 489/489、Swift 構文 88 ファイル、E2E 343/343)。Swift の型検査・`swift test` は CI、実機は未確認。

### 2026-11-01 (2) — ARグラスの背景に iPhone のカメラ映像を出す(既定ON・開発者モードで切替)
- 頭に付けた iPhone の映像を `GlassPassthroughLayer` がグラスの出力カメラの最背面へ(YCbCr→RenderTexture、遮蔽キーワードは切る)。中央をグラスの垂直画角ぶん切り出す(`GlassPassthroughMath`)。
- 開発者モード「グラスにカメラ映像を出す」→ `SetGlassPassthrough`(接続のたびにも送る)。以前は光学シースルーの二重像を避けて出していなかった。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 488/488、Swift 構文 88 ファイル、E2E 336/336)。Swift の型検査・`swift test` は CI、実機(色・縮尺・M2P)は未確認。

### 2026-11-01 — ar-ui(Hsu の走行条件設定・ホイール入力)を master へ取り込み
- `RunningSettingsView.swift` と `Localizable.xcstrings` は ar-ui のまま(UIは変更しない)。scheme の version 1.8 も取り込む。
- 個人の署名(DEVELOPMENT_TEAM・Bundle ID)と `UIApplicationSceneManifest_Generation = NO`・Info.plist は master のまま — 外したらグラスがミラーリングに戻るため。InfoPlist.xcstrings の衝突は master 側(#17 の NSLocalNetworkUsageDescription と同じ文言)で解消。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 477/477、Swift 構文 88 ファイル、E2E 332/332)。Swift の型検査・`swift test` は CI、実機の見た目は未確認。

### 2026-10-27 (3) — UniVRM を導入し .vrm の取り込みを有効化
- `Packages/manifest.json` に UniVRM v0.131.3(`com.vrmc.gltf` / `com.vrmc.univrm`、新しい `/Packages/` 配置)、`UNIVRM` を Android / Standalone / iPhone に定義。
- `VrmAvatarLoader` の `Load()` を拡張メソッドとして明示呼び出しに。compile-check は VRM.dll があれば `UNIVRM` 付きで検証。ライセンス同意の導線は未実装(チーム判断)。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 477/477、compile-check は UNIVRM 付き、E2E 332/332)。実物の .vrm での読み込みは未確認(同梱モデル無し)。

### 2026-10-27 (2) — XREAL One の IMU を走行で使う(頭のヨー・CSV の加速度・レポート)
- 準備画面に「グラスのセンサー」行(既定OFF)。`XrealImuFusion` が上向きへ射影したジャイロを積分して `UpdateHeadYaw` へ(AirPods より優先)、重力を除いた100Hz加速度を `ARV_PushGlassImuSample` で CSV の imu_accel 列へ(`csv.imuSource=glasses100hz`)。
- 開発者モードの実地テスト書き出しにグラスIMUの節。プローブは `XrealImuReceiver` に改名。較正キャプチャで右80°→+79.8°を検算。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 477/477、Swift 構文 88 ファイル、E2E 332/332)。Swift の型検査・`swift test`(新規テスト9件)は CI、iPhone 実機は未確認。

### 2026-10-27 — 開発者モードに XREAL One の IMU プローブ(試験・既定OFF)
- base One は USB-NCM 越しに TCP 169.254.2.1:52998 で生IMU(134B・1kHz・ジャイロ/加速度/温度)を流している(Mac・Windows で取得し形式と軸を解析)。iPhone で届くかを確かめるため、読むだけのプローブとレート・ヨー角速度(+gyro y)の表示を追加。
- 純ロジック `XrealImuStream`(切り出し・再同期・レート)とテスト。`NSLocalNetworkUsageDescription`(日英)を追加。Unity へはまだ流さない。
- 検証: verify.sh ALL CHECKS PASSED(dotnet test 477/477、Swift 構文 86 ファイル、E2E 332/332)。Swift の型検査と `swift test` は Mac / CI 待ち。iPhone 実機では未確認。

### 2026-10-26 (3) — チーム向けの実機ビルド手順を vrbuild.luqmanhadi.com で公開
- `site/index.html`(日本語の手順書)を GitHub Pages へ。`pages.yml` が master の `site/**` 変更でデプロイ。`Docs/` と `/docs` が大文字小文字で衝突するため Actions で `site/` を直接出す。
- Pages(build_type=workflow)と独自ドメインはリポジトリ設定で有効化済み。DNS(Cloudflare の CNAME vrbuild → luqhardy.github.io)は未設定。
- 検証: YAML の構文のみ。デプロイは master へ入った後。

### 2026-10-26 (2) — チーム全員の iPhone へのビルドを自動化(Mac 1コマンド + TestFlight)
- `tools/build-to-iphone.sh`: Mac に挿した iPhone へ pull → エクスポート取得 → 無料署名(ビルド中だけ・自動で戻す)→ ビルド → インストール → 起動。チームIDは証明書から自動検出。
- `.github/workflows/ios-testflight.yml`: master の iOS 変更・エクスポート公開で TestFlight へ。変数 `TESTFLIGHT_BUNDLE_ID` を設定するまで skipped(有料アカウント待ち)。
- 検証: verify.sh(dotnet test 477/477、E2E 332/332)。新スクリプトとワークフローは bash -n・YAML の構文のみ — Mac 実機・TestFlight へのアップロードは未実行。

### 2026-10-26 — 体験モードのスタッフ画面に電池・温度を出す(Kobe Calling)
- `BoothPowerStatus`(AppLogic)で電池・発熱を3段階に。iOS が絞る手前(thermal fair)で橙の注意、serious 以上で赤。給電中は電池を警告しない。
- 理由: 胸のマウントで長時間回すと絞られてアバターがカクつく。来場者の前で起きる前にスタッフが交代・冷却できるように。`PowerSample` に `charging` を追加(旧保存データも読める)。
- 検証: dotnet test 477/477、E2E 332/332、Swift構文OK。swift test は Mac/CI で。実機の表示は未確認。

### 2026-10-21 (2) — hsuyaminmyat625/AR_project との4回目の合体(身体情報 S9-2・ホームのヘッダー固定)

相手側の6コミット(466dd48..8de6f7a)を精査して移植。**身体情報**(性別・身長・体重・すべて任意): 初回は免責の後に1度(既に使っている人は次の起動で1度)、以降はスマホ設定から編集。補正と判定(全角→半角・上限を超える桁は入れない・下限は欄を離れたとき)は `AppLogic/BodyInfo.swift` へ移してテストを足し、文言は AppStrings で日本語・英語に。保存するだけで走行には未使用。**ホーム**はヘッダーを固定。採らなかったもの: ホームの偽の「前回の記録」とデモ経路(実履歴・現在地があるため)、履歴のデモ値の書式、チュートリアルの設定内導線(ホームのメニューに既存)、scheme の版数。
検証: tools/verify.sh 全通過(dotnet test 477/477・Swift 81ファイル構文OK・E2E 332/332)。キーとカタログの対応(227キー・ja/en)は Python で確認。`BodyInfoTests` と Swift の型検査は CI(macOS)で実行

### 2026-10-21 — Unity 起動後に SwiftUI のボタンが効かない: Unity の空のウインドウがタップを吸い込んでいた

`runEmbedded` の中で Unity 6 はアプリのシーンに全画面の UIWindow を作って最前面に出す(`initUnityWithScene` → `createUI` の `makeKeyAndVisible`。再走行の `showUnityWindow()`・端末の回転でも出し直す)。描画ビューは SwiftUI へ移しているので、そのウインドウは透明・空のまま上に被さり、全てのタップを取っていた → Unity 起動後と再走行でウインドウの段を通常より下げ・タッチを切り・SwiftUI をキーへ戻す。`showUnityWindow()` は呼ばない。
検証: tools/verify.sh 全通過(dotnet test 477/477・Swift 75ファイル構文OK・E2E 332/332)。Unity をリンクした型検査は CI の iOS build、**タップは実機で要確認**(コンソールの `[UnityLauncher] ウインドウ:`)

### 2026-10-20 (2) — 予備の再生ページを MP4 に書き出す

`tools/booth-fallback/render-video.mjs`: ページを `?render=1` で開き、時間を1フレームずつ進めて(乱数も固定)PNG を ffmpeg へ流す。実時間で録画しないのでコマ落ちしない。npm のパッケージは使わない(Node 22+ の WebSocket で Chrome を操作)。動画は git に入れず、必要なときに書き出す。
検証: 10fps の試し書き出しで猶予・カウントダウン・遅れとオーラ・追い抜き・消滅・結果カードを静止画で確認。60fps を書き出して再生を確認

### 2026-10-20 — 展示デモの予備: Mac + グラス + ブラウザだけで見せる再生ページ

`tools/booth-fallback/glasses-fallback.html`(1ファイル・オフラインで動く)。立ったままの台本(52秒)を、アバターの色・オーラ・HUD の配置・ゴールライン・挨拶と消滅・結果カードまで Unity と同じ値で再生する。背景は黒 = グラスでは透明。iPhone・Unity が使えないときの最後の予備で、来場者の動きは追わない。手順は KOBE_CALLING_CHECKLIST B0。
検証: ブラウザで各区間(ジャスト・遅れ9m+オーラ・追い抜き1.2m・ゴールライン・挨拶・消滅・結果カード A/84%)を画像で確認、描画は1フレーム約1.5ms。実機のグラスでは未確認

### 2026-10-19 (10) — HUD プレビューに「GPS待ちのHUDのみ」を追加

AGENTS.md「HUD の見た目を変えたら HudPreviewRunner で画像に書き出す」に従い、5枚目 `5_awaiting_gps` を足した。新しい警告「GPS信号を探索中：測位後にアバターが現れます」は23文字すべて描かれ、F-10 の警告と同じカプセルに余白つきで収まる(変更不要)。
検証: tools/verify.sh 全通過(C#コンパイル 通常・エディタ用とも 0エラー、dotnet test 477/477、Swift 75ファイル構文OK、E2E 332/332)、HudPreviewRunner 終了コード0

### 2026-10-19 (9) — GPSが使えないときはHUDだけで走り始める(既定OFF)

タスク表 ARグラス「GPS未接続時はアバター非表示・HUDのみ」(GPS 分)。AR設定に「HUDだけで走り始める」(既定OFF・StartSession の `hudOnlyWithoutGps`)。ON なら START の時点で新鮮な測位が無いか精度10m以上のとき、`StandbyCause.AwaitingGps` でアバターを出さず、HUD 下部に「測位後にアバターが現れます」、iPhone に「GPS測位待ち」(`GPSLost` の `awaitingFix`)。精度5m以内で再集積を経て現れる。GPSロスト判定OFF(屋内テスト)・展示デモでは入らない。あわせて StartSession が前の走行のGPS起因の状態を Normal へ戻す(GPS待ちのまま終えると次の走行でアバターが出なかった)。
検証: tools/verify.sh 全通過(C#コンパイル 通常・エディタ用とも 0エラー、dotnet test 477/477 — HUDのみ5件を追加、Swift 75ファイル構文OK・Combine OK、E2E 332/332 — GPSなしで非表示・12mでは出ない・4mで出現・スイッチ無しは従来どおり)。追加の Swift テスト4件は CI(macOS)で実行。実機の見え方は未確認

### 2026-10-19 (8) — 自走モード: アバターが目標ペースで走る(既定OFF)

タスク表「指定した速さで走る」。AR設定に「アバターが目標ペースで走る」(既定OFF・StartSession の `selfPaced`)。ON なら前方距離を「3m − 遅れ」にずらし(0.8〜9.5m — 視野から外れず、10mの離隔待機に入らない)、遅れると前へ離れ、速ければ近づく。色・オーラ・手招きはそのまま反応する。遅れ = START からの正規の距離 − 目標ペースで進んだ距離(フレーム時間で積算し、スタンバイ・停止の間は壁時計で補う)。最初はシンクロ率の距離偏差(速さの積分)を使ったが、平滑化した速さの立ち上がりの偏りで目標ペースどおりでも 8.2m に出たため使わない。
検証: tools/verify.sh 全通過(C#コンパイル 通常・エディタ用とも 0エラー、dotnet test 472/472 — 自走モード9件を追加、Swift 73ファイル構文OK・Combine OK、E2E 320/320 — 目標ペースで3.2m・遅れて9.5m・速くて2.2m)。追加の Swift テスト2件は CI(macOS)で実行。実機の見え方は未確認

### 2026-10-19 (7) — S8 で選んだルートを Unity の逸脱判定へ(既定OFF・GPS の誤差を見込む)

HANDOVER §5「ルート同期」: S8 の「ルートを外れたらアバターが案内する」(既定OFF・過去の走行の経路だけ)で、選んだ経路を StartSession の `routeLatLon` で渡し、外れたらサイレントルート復帰で案内する。逸脱は経路を AR へ置かず GPS の座標のまま測り(`RouteDeviation`)、しきい値15m(精度の2倍が大きければそれ)・5秒続いたら・内側に2秒で解除・精度20m超は使わない・100m以内に近づくまで判定しない(`RouteDeviationGate`)。案内の向きだけ AR へ回す。E2E の首振りの検査は本走行の外へ移した(走行中に止まると後のシンクロ率の検査が 32% → 26% で落ちた)。
検証: tools/verify.sh 全通過(C#コンパイル 通常・エディタ用とも 0エラー、dotnet test 463/463 — 逸脱判定12件を追加、Swift 71ファイル構文OK・Combine OK、E2E 313/313 — ルート同期8件。本走行のシンクロ率は 64%)。追加の Swift テスト4件は CI(macOS)で実行。トラックでの誤検知は実機で要確認

### 2026-10-19 (6) — iOS ビルドが3コミット続けて落ちていた(Combine の import 漏れ)/ verify.sh で検出

da80e9a で S4 に足した1秒ごとの時計(`Timer.publish().autoconnect()`)が `import Combine` 無しで、CI の iOS build(compile & link)が da80e9a・d3c7dfd・34f0282 で失敗していた(Swift ロジックテスト・E2E は通っていた)。Windows の構文検査では見えないため、verify.sh の3段目に「Combine を使うファイルが import しているか」の grep 検査を足した。
検証: tools/verify.sh --fast 全通過。修正前のファイルに戻すと新しい検査が落ちることを確認。iOS build は CI で確認

### 2026-10-19 (5) — 首振りの基準をグラスの挿し直しで取り直す / S8 の往復ルートへ地図を合わせる

見直しで見つけた2件。AirPods が送り続けている間にグラスを抜き挿しすると、首振りの「まっすぐ前」が切断前の基準のままで、その間に進行方向が変わっていれば最大90°ずれた向きから始まり戻るまで数十秒かかった → 接続・切断のたびに `HeadYawBaseline` を取り直す(E2E に抜き挿しの検査を追加)。S8 の往復ルートは現在地が取れてから線が引けるが、地図は現在地の拡大のままで数kmの線が画面外だった → 選んだルートに線が付いたら地図を合わせる。E2E「フェードアウト後に Standby」は判定がフェードの最後のフレームと重なって一度落ちた(実測 1.55秒、判定は1.5秒の1回きり)→ 最大2.5秒まで待ち、かかった時間を結果に残す。
検証: tools/verify.sh の1〜3段 全通過(C#コンパイル 通常・エディタ用、dotnet test 451/451、Swift 69ファイル構文OK)、E2E 304/304(抜き挿しの検査を追加)

### 2026-10-19 (4) — AR設定: アバターの一覧が「まだありません」と誤って出ていた / 取り込みも反映待ちを表示

Unity は走行画面で初めて起動するので、一度も走っていないとアバターの一覧は届いていないだけなのに「まだありません。取り込んでください」と出ていた → 一覧を一度も受け取っていない間は「一度ランニングを始めると表示されます」に。.vrm の取り込みも選択と同じく応答を待ち、届かなければ失敗表示と再送信(未起動なら次の走行で反映)。
検証: tools/verify.sh --fast 全通過(C#コンパイル 通常・エディタ用、dotnet test 451/451、Swift 69ファイル構文OK)。文言キー206件とカタログの対応は Python で確認。Unity は無変更のため E2E は 303/303 のまま

### 2026-10-19 (3) — HANDOVER に PR #12 の機能と判断待ちの項目を反映

引き継ぎの対応表(企画書要件 → 実装 → 検証)に、サイズの異常系・首振り(AirPods)・グラスの終了カード・遅れの手招きと、S3〜S8・AR設定の各項目を追加。§5 にタスク表で判断待ちの項目(指定した速さで走る・HUDのみモード・S8-1・概要 4.2・身体情報)を残した — 「概要 4.2 ルート提案の詳細」は手元の資料にも Drive にも見つからなかった。
検証: ドキュメントのみ。tools/verify.sh --fast 全通過(C#コンパイル 通常・エディタ用、dotnet test 451/451、Swift 69ファイル構文OK)。Unity は無変更のため E2E は前のコミットの 303/303

### 2026-10-19 (2) — compile-check が #if UNITY_EDITOR の中を読んでいなかった / S4 の接続中表示・AirPods の切り分け / AR設定の反映失敗

`tools/compile-check` は `UNITY_EDITOR` を定義しておらず、E2E シナリオ(ファイル丸ごと)と7ファイルのエディタ用の部分を**一度もコンパイルしていなかった**(当日、E2E の構文エラーを素通しして Unity の E2E で初めて落ちた)→ `-p:CompileCheckEditor=true` のエディタ用の2回目を足し、verify.sh の1段目で両方を通す。
タスク表の残り: S4 グラスを挿した直後のミラーリングは10秒まで「接続中」(エラーを一瞬出さない・`GlassConnectionProblem.connecting`)。AirPods は音の出力先で「つながっていない」と「つながっているが頭の向きが来ない(非対応の機種)」を分ける(Bluetooth の許可は求めない)。AR設定のアバター選択は応答を待ち、5秒来なければ「ARグラスへの設定反映に失敗しました」と再送信(`SettingDeliveryState`。走行後で止めてある Unity は応答の間だけ動かす)。
検証: tools/verify.sh 全通過(C#コンパイル 通常・エディタ用とも 0エラー、dotnet test 451/451、Swift 69ファイル構文OK、E2E 303/303)。元の構文エラーを戻すとエディタ用の2回目だけが落ちることを確認。追加の Swift テストは CI(macOS)で実行。実機では未確認(FIELD_TEST_PLAN §0-A 13)

### 2026-10-19 — タスク表(スプレッドシート)のルクマン担当・担当なしの項目

チームのタスク表のうち担当がルクマン/空欄の「未」を実装(他メンバー担当には触れていない)。グラス: **サイズの異常系**(要求身長を100〜230cmへ・測れない/桁外れを `avatar.heightAnomaly` に・画角による上限の下限100cm・スケールイン中にスタンバイへ入ると小さいまま走っていた不具合を復元)、**首振り**(AirPods の頭の向き → `UpdateHeadYaw` → `HeadYawBaseline` が進行方向との差を描画へ足す。S4 で「接続」したときだけ)、終了カード(挨拶→消滅→結果カード→表示OFF・`GlassRunSummaryCard`)、5m以上の遅れで手招き。
スマホ: S4 グラス必須(未接続・ミラーリングでは進めない。開発者モードに逃げ道)と切断・AirPods の案内 / S5 3値の相互依存(距離は動かさない・`RunTargetLink`)と進む前の最終チェック / S6 電池・低電力・ロック画面の GPS 警告と自動スリープの解除 / S7「ランニング結果」・詳細(疲労度を `SessionEnded` に追加)・保存失敗の再試行(`RetrySaveSession`)・極端な値の書式 / S8 最初の候補を選択・候補が無ければ往復ルート・詳細ポップアップ・未選択では開始不可 / S3 記録中に落ちた後は「前回の記録」を「-」。
検証: tools/verify.sh 全通過(dotnet test 451/451、Swift 67ファイル構文OK、E2E 303/303 — サイズ・首振り・終了カード・手招き・疲労度・再試行の19件を追加)。キーとカタログ(198キー)・許可文言(7件)の対応は Python で確認。追加の Swift テスト40件は CI(macOS)で実行 — 初回 CI で AirPods の送信間隔の判定が浮動小数の誤差で境界を落とす(60Hz が20Hzになる)ことが分かり修正。実機では未確認(FIELD_TEST_PLAN §0-A 13)

### 2026-10-16 (4) — グラスの HUD を刷新 / F-10 の警告が描かれていなかった不具合

HUD を加算表示(黒は透ける)向けに作り直した(`PeripheralHudSkin`): Inter・数字だけ等幅・ライムのラベルと角の線・数値の淡い発光・ペースの状態(ON PACE / BEHIND)と**ペースゲージ**(±30秒/km、`PaceHudDisplay.GaugePosition`)。F-07 の配置はそのまま。新しい書き出しツール(`HudPreviewRunner`)で画像にして確かめたところ、**F-10 の警告が ARテンプレートの別キャンバスに載り、同梱フォントに日本語が無く1文字も描かれていなかった** → HUD のキャンバスへ移し、端末の日本語フォント(iOS はヒラギノ)で描く(無ければ英語)。E2E に「実際に描かれた文字数」と「HUD のキャンバス」の検査、開発者モードに `hud.jaFont`。
検証: tools/verify.sh 全通過(dotnet test 429/429、Swift 56ファイル構文OK、E2E 284/284 — 警告は HUD のキャンバスで23文字描かれる)。見た目は書き出した画像(維持・遅れ・スプリット・GPS喪失)で確認。グラス実機での見え方は未確認

### 2026-10-16 (3) — 実機の初回確認に PR #5〜#9 の項目を追加 / 許可ダイアログの英語

2026-10-13〜16 の変更(経路・電池の書き出し・位置情報の案内・ロック画面・英語・言語設定 など)はどれも実機で一度も見ていない。PR ごとに散っていた確認項目を FIELD_TEST_PLAN §0-A の 5〜12 と記入欄にまとめ、次の Mac・iPhone の回で通せるようにした。許可ダイアログ(位置情報・カメラ等7件)は iOS が iPhone の言語で出すが日本語しか無かった → `Resources/InfoPlist.xcstrings` に英語を追加し、日本語がビルド設定と揃っているかを `InfoPlistCatalogTests` で検査。
検証: dotnet test 421/421、Swift 56ファイル構文OK。Unity 側は無変更のため E2E は master と同じ 282/282。許可文言7件の日本語がビルド設定と一致することを Python で確認 — InfoPlistCatalogTests は CI(macOS)で実行

### 2026-10-16 (2) — アプリ内の言語設定(既定は日本語)

相手側の 466dd48「force app language to Japanese」は全画面を常に日本語にし、10/14 に入れた英語を誰も使えなくしていた(英語の iPhone で英語が出たため、と推測)。目的(英語の iPhone でも日本語で出す)は採り、スマホ設定に**日本語 / English / 端末に合わせる**を置いた(`AppLanguage`・既定は日本語・選ぶとその場で全画面が切り替わる)。相手側の `String(localized:locale:)` は数値の書式にしか効かず英語の iPhone では英語のままだったため、String の文言は `AppStrings.resolve`(`LocalizedStringResource` に言語を渡す)で引く。日付も選んだ言語。相手側のコミットは履歴のみ取り込み。
検証: tools/verify.sh 全通過(dotnet test 421/421、Swift 55ファイル構文OK、E2E 282/282)。キーとカタログの対応は Python で同じ検査をして 154キー OK。追加の Swift テスト6件は CI(macOS)で実行。言語がその場で切り替わるかは実機で要確認

### 2026-10-16 (1) — 実地テストの書き出し(電池・発熱つき)/ 位置情報の案内を3種類に / verify.sh がエディタを検知 / 使われていない画面の削除

開発者モードに「レポートをコピー」: 端末・グラス・M2P・アバター非表示の履歴・Unity の状態に、走行の開始・終了の電池と最大の発熱(新規 `PowerMonitor`)を加えて TEMPLATE.md に貼れる Markdown にする — §10「連続稼働60分・電池30%以上」を T10 として記録(60分未満は同じ減り方での見込み)。位置情報の案内を拒否・制限(設定を開くを出さない)・位置情報サービスのオフで分けた(タスク表)。`verify.sh` と `publish-unity-export.sh` は Unity エディタが開いていれば最初に止まる(`tools/lib/unity-editor-lock.sh`)。使われていない4画面(ConnectView・CourseSetupView・TabBarView・StatBadge)を削除。PR テンプレート(AGENTS.md の約束)を追加。
検証: tools/verify.sh 全通過(dotnet test 421/421、Swift 53ファイル構文OK、E2E 282/282)。エディタの検知は Windows で「ロック無し・残っただけのロック・エディタ相当の排他ロック」の3通りを確認。追加の Swift テスト20件と文言カタログ(153キー)は CI(macOS)で実行

### 2026-10-14 (3) — hsuyaminmyat625/AR_project との3回目の合体(英語対応・設定画面・ロック画面)

相手側の8コミット(10/06〜10/14)を精査して移植(フォルダ構成は (2)。最後の1件 = ホームの「前回の記録」の下向き矢印を外す、は署名設定の変更を除いて別コミット)。**英語対応**: 相手側の `AppStrings`(キー)+ `Localizable.xcstrings` を移植し、走者が見る全画面(新しい画面の文言を含む148キー)を日本語・英語に。日付も表示言語に合わせる。スタッフ画面・開発者モード・Unity の文言は日本語のみ。**AR設定・スマホ設定**は実際に効く項目だけ(グラスの状態・アバター / 言語・位置情報)— 明るさ・自動再接続・通知・単位のスイッチは iOS から効かないので置かない。**ロック画面**: 相手側の「スワイプで終了確認」は採らず、スワイプで走行画面へ戻る(ランは継続)・停止ボタンは外した(タスク表 S6)。オンボーディングの保持は既存、`#Preview` の置き換えと pbxproj の衝突マーカーは移植しない。
検証: tools/verify.sh 全通過(dotnet test 421/421、Swift 45ファイル構文OK、E2E 282/282)。キーとカタログの対応(148キー・ja/en・差し込み値の数)は Python で同じ検査をして確認 — Swift の `LocalizationCatalogTests` 等は CI(macOS)で実行

### 2026-10-14 (2) — フォルダ構成を hsuyaminmyat625/AR_project に合わせる(ファイルの移動のみ)

iOS の Swift ファイル25本とアセットを相手側の `App/` `Core/` `Features/` `Resources/` へ移動(中身は無変更・`AppLogic/` は据え置き)。Xcode は同期フォルダなのでプロジェクトファイルの変更は不要。相手側がこのリポジトリで作業するときに同じ構成になるように — 3回目の合体 (3) の前段。ドキュメントのファイルへのリンクを新しい場所へ。
検証: dotnet test 421/421、Swift 40ファイル構文OK。Unity 側(Assets・ProjectSettings・Packages)は無変更のため E2E は master と同じ 282/282

### 2026-10-14 (1) — Mac のエクスポート取得を1コマンドに / ランニング設定を再起動後も保持 / 保存失敗を結果画面で知らせる

`tools/fetch-unity-export.sh`: 今のチェックアウトに含まれる最新の `unity-export-*` を選び、既存フォルダを消してから展開・実行権限を修復(CI と同じ手順)。Unity 側がエクスポート後に変わっていれば警告、`ios/` の Finder 重複コピーも警告 — 手作業の4手順で起きていた duplicate symbol・PhaseScriptExecution failed の対策。S5 の確定値を端末に保存(`RunTargetSettings`・範囲外/NaN は補正)。Unity が `SessionEnded` に `saved` を載せ、履歴への保存に失敗したら結果画面に警告(タスク表 S7)。
検証: tools/verify.sh 全通過(dotnet test 421/421、Swift 40ファイル構文OK — 追加の Swift テストは CI(macOS)で実行、E2E 282/282)。取得スクリプトは Windows で実際に取得・展開・再実行(入れ済み)・古いタグ(鮮度の警告)・存在しないタグを確認

### 2026-10-13 (8) — 作り物の表示を廃止(履歴・ラン結果・ホームの地図)/ 過去ルート / ランニング設定の入力

チームのタスク表との突き合わせで発覚: 記録が無いと履歴画面が作り物の4件、結果が届かないと結果画面が作り物の数字(前回の結果が残っていればそれ)、ホームの地図が現在地の周りの作った「提案ループ」を出していた → 無ければ「-」/空の案内に。Unity が走った経路を間引いて記録(`RouteRecorder`・約10m間隔・最大240点)し `HistoryData` で送る → ホームの前回ルート・ルート選択の過去ルートカード(目標距離に近い順・選ぶと地図に表示)が実データに。履歴は端末にも保存(Unity 起動前でも出る)。S5: 全角の数字も読む・＋/− は境界で押せない・前回確定した値から始まる。
検証: tools/verify.sh 全通過(dotnet test 421/421、Swift 38ファイル構文OK — AppLogic のテスト追加分(22件)は CI(macOS)で実行、E2E 279/279)

### 2026-10-13 (7) — 実地テストの記録先 / TestFlight 配布の計画

`Docs/field-tests/`(README・TEMPLATE)を用意 — T1〜T9 はまだ一度も記録が無かった。1セッション1フォルダに CSV・解析結果・記入済みテンプレートを置く。テンプレートにグラスでの見え方とアバター非表示の履歴を追加。`Docs/TESTFLIGHT.md`: 借りた Mac 無しで実機配布するための計画(有料アカウント・Bundle ID・API キーはチーム判断のため未導入)。
検証: ドキュメントのみ

### 2026-10-13 (6) — Unity エクスポートの自動化 / E2E を PR で / Android ビルドの常設化

`IOSBuildExporter` がビルドで空になった `preloadedAssets` を自分で戻す(手作業の `git checkout -- ProjectSettings` が不要に)。`tools/publish-unity-export.sh` がエクスポート→梱包→Release 公開を1コマンドで(CI・Mac が同じものを使う)。`relink-unity-export.sh` に実行権限。`e2e.yml` を PR でも実行(`UNITY_LICENSE` 未設定の間は失敗でなくスキップ)。`AndroidBuildExporter`(AGP 9 の namespace 回避込み)と `Docs/ANDROID_BUILD.md`、Android のパッケージ名を `com.arvision.pacesetter` に。
検証: Windows でエクスポートし `ProjectSettings.asset` が無変更(preloadedAssets 0→3件へ自動復元)を確認。Android は `AndroidBuildExporter.BuildTestApk` でビルド成功(約6分・AGP回避フラグ適用)を確認

### 2026-10-13 (5) — アバター非表示の履歴 / iOS の純ロジックを切り出して `swift test`

走行中に消えた理由(紫のバナー)を本人は読めない → 開発者モードに「アバター非表示の履歴」(時刻・秒数・理由・再起動後も保持)。体験モードの進行・ARグラスの状態・屋内テストの読み取りを `ios/.../AppLogic`(Foundation のみ)へ切り出し、`ios/AppLogicTests` で検証(前回の終了の再送・中断直後の開始の競合・猶予中の不要な Stop 等)。`swift-logic-tests.yml`(macOS)と verify.sh(macOS のみ)で実行。
検証: Swift 32ファイル構文OK。Windows の Swift はリンク・型検査に Visual Studio が要るため、テストの実行は CI で確認する

### 2026-10-13 (4) — グラス出力中はアバターを全身が収まる身長へ(§7-1 決定)

チーム判断: 3.0m前方(F-03)は保ち大きさを譲る。グラス接続時に `GlassViewRig` が `GlassOpticsMath.MaxFullBodyHeightMeters`(−余白3cm)を `AvatarEngine.SetHeightLimitCm` で上限にする — XREAL One で約144cm・地面は2.96m先から見え足元のオーラも視野内。iPhone 画面では175cm のまま。E2E の「175cmは収まらない」を「収まる・足元が見える・切断で戻る」へ置き換え。
検証: tools/verify.sh 全通過(dotnet test 414/414、Swift 32(構文のみ)、E2E 276/276)

### 2026-10-13 (3) — Android ビルドが通るように: ARKit の using を iOS 限定に

Android のテストAPKで `EnvironmentSceneScanner.cs` の `using UnityEngine.XR.ARKit;` が CS0234 で止まった(ARKit のアセンブリは iOS ビルドにしか無い)。ARKit を使うのは同ファイルの `#if UNITY_IOS && !UNITY_EDITOR` のブロックだけなので、using も同じ条件で囲んだ。iOS の挙動は変わらない。
参考: テストAPKはこの修正で生成できた(arm64・ARCore必須)。ただし Unity 6000.3 の AGP 9.0 が ARCore 6.4.2 同梱の arcore_client と unityandroidpermissions の namespace 重複をエラーにするため `android.uniquePackageNames=false` が要る(テスト用スクリプト内でのみ適用・コミットしていない)。Android は第1期のスコープ外(§2)。
検証: tools/verify.sh 全通過(dotnet test 406/406、Swift 25(構文のみ)、E2E 273/273)

### 2026-10-13 (2) — 準備画面の偽の「接続済み」を廃止 / 屋内テスト用のGPSロスト判定スイッチ / iOSビルドCIをPRでも / 体験モードのチェックリスト

準備画面のARグラス行はタップから1.5秒後に実接続が無くても「接続済み」になり、ミラーリングを隠していた → 実際の状態(接続済み/ミラーリング中/手動(未検出))を出す。手動の `ConnectXREAL` は予備手段として残す。
開発者モードに「屋内テスト」— GPSロスト判定(F-09/F-10)のスイッチ。表示は Unity の `gps.autoLostHandling` から作り画面側で状態を持たない。既定ONのまま。iOSビルドCIを pull_request でも実行(master への push だけでは DevModeView のコンパイルエラーに数週間気づけなかった)。`Docs/KOBE_CALLING_CHECKLIST.md`(リハーサル・予備手段・電源/発熱・当日)。体験モードは 2026-10-13 に実機でチームが確認。
検証: tools/verify.sh 全通過(dotnet test 406/406、Swift 25(構文のみ)、E2E 273/273 — 旧間欠失敗の「GPS復帰時に後退しない」は 0.00m)

### 2026-10-13 — E2E「GPS復帰時に後退しない」の間欠失敗はテスト側の時間の扱い(エンジンは無変更)

原因: Step 4d が走者の1歩を50msで頭打ちにしていたため、ロスト中にフレームが伸びると走者だけが減速(108msで3.6→1.67m/s)。アバターはF-09どおり直前速度で進んで数m先行し、復帰の同期(§5)で正しく戻ったのを「後退」と判定していた。疑った「リセット直後のJitter Guard予測」は否定(復帰直後に長→短フレームを強制しても0.00m)。
修正: 走者をゲーム時間で等速に動かし、フレーム時間を `Time.captureDeltaTime` で固定(ロスト前33ms・ロスト中108ms・復帰直後は長→短)= 失敗条件を毎回再現する回帰試験に。修正前は毎回2.40m後退で失敗、修正後0.00m。
検証: 2026-10-05 に別セッションで修正(当時 tools/verify.sh 全通過・E2E 270/270)。master へ取り込み時に再検証 — 2026-10-13 (2) の検証結果を参照

### 2026-10-09 — 体験モード: 体の向きへの追従を速く / アバターを145cmにして全身をグラスへ

実機「体を傾けてもすぐ反応しない」: 正面追従が不感帯12°・走行と同じ45°/s(90°に約2.5秒)だった → 体験モードだけ 4°・180°/s・位置平滑を速める。加えてグラスの視点(`GlassViewRig`)は走行用の追跡方位のままでアバターだけが回り込んでいた → 体験モードはアバターと同じ向き。合成GPS座標も送らない(揺れただけで追跡方位が「北」へ結び付く)。
グラスの垂直画角(約25.8°)では3.0m先の足元が27°下で175cmは収まらない → 体験モードのアバターを145cm(`BoothDemoScript.AvatarHeightCm`)。俯角は実際に置いている距離で決める(9m先で頭が切れない)。走行本番の距離・身長は変えない(§7-1)。
検証: tools/verify.sh 全通過(dotnet test 406/406、Swift 25(構文のみ)、E2E 273/273 — 90°向きを変えて1秒以内に正面1°以内・グラスの視点も1°以内・俯角 14.6°→5.2°(9m先)・全1024フレームで可視)

### 2026-10-07 (2) — Macでのビルド修正(5c68a2b)の検証とドキュメント反映

Mac側の修正: エクスポータが出力先を毎回作り直し、Unityキャッシュの Finder 衝突コピー(`… 2.cpp`)を除去 — duplicate symbol の原因。iOSがアクティブでないと停止(ARKitのネイティブプラグインが入らないため)。エクスポート後処理が `Data` を UnityFramework へ自動で付け替え(`relink-unity-export.sh` は古いエクスポート用に残す)。`DevModeView` は `HomeView` の private な `Color(hex:)` と Combine 未importでコンパイルできていなかった。
ドキュメント: エクスポートのコマンドへ `-buildTarget iOS` を追加、BUILD_ON_BORROWED_MAC の手順3とよくある失敗(duplicate symbol)を更新。
検証: tools/verify.sh 全通過(dotnet test 404/404、Swift 25(構文のみ)、E2E 268/268)。Windowsで `-buildTarget iOS` のエクスポートを実行し、成功・ARKitネイティブプラグイン同梱・`Data` が UnityFramework のResourcesにあり Unity-iPhone から外れていることを確認

### 2026-10-07 — 体験モードでアバターを消さない / グラスがミラーリングになる件

実機: 体験モードがグラスを検出せず、グラスにはiPhone画面のミラーリング。外部ディスプレイのシーン定義を Info.plist の `UIApplicationSceneManifest` へ静的に記述し自動生成をNOに(AppDelegateの動的構成だけでは iOS 26 で作られなかった)。`ExternalDisplayManager.isMirroring` で「未接続」と区別し体験モード画面に表示。準備画面のARグラス行はタップで偽の「接続済み」になるため気づけなかった。
アバターは体験中に消さない(チーム判断): 台本からGPSロスト区間を削除(52秒)・両モードでロスト判定OFF・向きは iPhone の正面から取る(`AvatarEngine.SetPresentationFollowsView` — §4.1 Gaze Lock の展示デモ限定の例外)。走行本番の F-10 は仕様どおり。
検証: tools/verify.sh 全通過(dotnet test 404/404、Swift 25(構文のみ)、E2E 268/268 — 台本の全1041フレームで可視・90°向きを変えても1°以内に正面へ)。ミラーリングの解消は実機で要確認

### 2026-10-06 — Data の Target Membership 未変更の症状をドキュメントで訂正

「リンク時に undefined symbols」と書いていたが、実際はビルドが通り Unity の読み込み中(`runEmbedded`)にクラッシュする(Data はリソースでありリンク対象ではない)。症状から原因に辿り着けなかったため、BUILD_ON_BORROWED_MAC / UNITY_AS_A_LIBRARY(英・日)/ relink スクリプトのコメントを訂正。「未リンク」表示の行は Embed & Sign を指すよう修正。
検証: ドキュメントとコメントのみ(コード変更なし)。relink-unity-export.sh を本日のエクスポートの複製に実行し、Data が UnityFramework の Resources に入ることを確認

### 2026-10-05 (5) — 展示ブースの体験モード: Swiftのスタッフ画面(BoothDemoView)

ホームのメニュー → 体験モード(展示)。モード選択・開始までの猶予(既定10秒 — iPhoneは来場者の胸のマウントに入るため、押してから入れる時間をとる)・実行中の区間と来場者へかける一言・残り秒数・中断・「次の方を開始」。体験中は自動ロックしない。`UnityBridge` に `startBoothDemo`/`stopBoothDemo` と `BoothDemoProgress`/`BoothDemoEnded` の受信を追加(HealthKitへは保存しない)。走行用の CoreLocation/HealthKit は起動しない。
検証: tools/verify.sh 全通過(dotnet test 403/403、Swift 25(構文のみ — 型検査はMacで要確認)、E2E 270/270)

### 2026-10-05 (4) — 展示ブースの体験モード(Kobe Calling): 立ったまま / 数歩あるく(Unity側)

実物のグラスを掛けて走らずに体験する `BoothDemoController`(実機ビルドにも含む。`StartBoothDemo`/`StopBoothDemo`)。立ったままは約65秒の台本(`BoothDemoScript`・純ロジック)を本番の経路へ流し、遅れ・追い抜きは `AvatarEngine.SetPresentationLeadOffset` で追従位置だけずらす(色・オーラの基準3.0mは不変)。歩行はARKitの移動で追従・GPSロスト判定OFF。
デモの走行は履歴・CSV・`SessionEnded`(HealthKit)を残さず、デモ中のSwiftの `UpdateMetrics` は無視する。HUDの距離は台本値を表示。エディタ予備: `Tools → AR Pacesetter → Booth Demo`。Swiftのスタッフ画面は未実装。
検証: tools/verify.sh 全通過(dotnet test 403/403、Swift 24、E2E 270/270 — 新規39件)。前回の実行で既存の「GPS復帰時に後退しない」が1回だけ失敗(1.11m・展示デモとは無関係な経路)

### 2026-10-05 (3) — 監査の低優先度: 半身だけのフェード/色・負の発光・同期率平均の精度

フェード・透過率・ペースシンクロ色が最初のレンダラーの1枚目のマテリアルだけに掛かっていた。Y Bot は2メッシュ(Alpha_Surface/Alpha_Joints)なので半身しか色が変わらず、F-10のフェード中も半身は不透明のままスタンバイで消えていた → `AvatarMaterialSet` でモデル配下の全マテリアルへ。発光強度は周期の約27%が負になっていた・心拍が無くても仮の60bpmで脈動していた → `GlowPulseMath`(0で下限、心拍が届くまで一定)。同期率の平均はフレーム数割り・float積算 → `SyncAverage`(時間重み・double)。監査で挙げた「開始時の不透明度1.0」は誤り(開始時も0.5)で変更なし。無関係な `install.cmd`(Antigravity CLIのインストーラ)と `UpgradeLog.htm` を削除。
検証: tools/verify.sh 全通過(dotnet test 391/391、Swift 24、E2E 231/231 — フェード中の2マテリアルが共に α0.22)

### 2026-10-05 (2) — 監査の中優先度9件: 追従の直進固定・復帰時の後退・慣性速度・M2Pの画面・表示の取り違え・起動前コマンド・距離欠落・二重保存

追従: ±5ms判定を `JitterGuard`(移動平均基準・予測は最大0.1秒)へ — 交互フレームで永久に直進していた。GPS復帰/離隔待機明けは `ResyncAfterPause` で平滑器だけ捨てる(古い推定で後退・速度推定まで捨てると先回り1.4mぶん後退)。慣性移動は直前1秒のアバター自身の平均速度(F-09、以前は目標ペース)。スタンバイ明けはリード位置へ置き直す(置き去りで離隔待機に入っていた)。
表示: グラス切断のスタンバイをGPS喪失と報告しない(Swiftバナー・HUD警告・可視性診断)。グラスの抜き挿しでHUDの所有者を切替。SessionEnded は1走行1回。Swift: `UnityReady` までコマンドを溜める(起動前の StartSession/ConnectXREAL が消えていた)、GPS途絶後の距離を速度で判定(50m固定で欠落)。M2Pはビューが載っている画面(グラス)のvsyncで測る(.mm — **要Mac CIビルド**)。
検証: tools/verify.sh 全通過(dotnet test 384/384、Swift 24、E2E 227/227 — 復帰時の後退 1.39m→0.00m)。.mm はWindowsではコンパイル不可

### 2026-10-05 — GPSロスト後にアバターが戻らない / スタンバイ中にCSVが止まる / CSV時刻の逆行

GPS監視が InertialMovement からしか復帰させず、FadeOut / Standby からの復帰はRキーのみ — 実機では5秒超のロスト後、走行終了までアバターが消えたままだった。判定と遷移を `GpsSignalPolicy`(純ロジック)へ移し、FadeOut→Normal・GPS起因Standby→ReAccumulation を追加。復帰は仕様どおり精度5m以内(以前は10m未満)。Standbyは原因つき(`EnterStandby`)で、グラス切断のスタンバイはGPSでは戻さない。マテリアルが無いとフェードがStandbyへ進まない不具合も修正。
`RunTelemetryLogger` がアバターに同居しており、スタンバイ(アバターごと非アクティブ)の間CSVが1行も書かれていなかった(E2Eは IsLogging フラグだけ見て通過) → 別GameObjectへ。ネイティブIMUが0件のフレームに開始直後の時刻の合成行が混ざる件は `TelemetryTimeline` で単調増加を保証。
検証: tools/verify.sh 全通過(dotnet test 369/369、Swift 24、E2E 218/218 — 新規: 測位だけでFadeOut/Standbyから復帰・7mは復帰でない・スタンバイ中もCSV行が増える・グラス切断のスタンバイはGPSで戻さない)

### 2026-09-25 (3) — 実機の初回確認(FIELD_TEST_PLAN §0-A)と開発者モードのフレーム時間表示

実機で一度も見ていない項目(新しいネイティブ.mmのビルド、Bluetooth/マイクが出ないこと、FootPlantingの見た目、フレーム時間、実機CSVのM2P)を1か所の室内チェックリストに。§0 の許可ダイアログの記述も現状へ。
開発者モードに `render.maxFrameMs`(走行中の最悪フレーム)・`render.longFrames`(約400ms以上)・`avatar.footPlanting`(メッシュ由来の足裏点か)を追加し、E2Eでキーの存在を検証。
検証: tools/verify.sh 全通過(dotnet test 355/355、Swift 24、E2E 210/210)

### 2026-09-25 (2) — 走行ログCSVの解析ツール(tools/analyze-run-log)

実地テストのT2(M2P p95 ≤ 20ms)を手計算させないため、`Log_*.csv` からM2Pのp50/p95/p99/最大・超過率とPASS/FAIL、100Hz記録の実レートと欠落、GPSの途絶(1.5秒以上)と距離(T4)、IMU・アバターのペースを出すツールを追加。複数ファイルは全体のp95も出し、FIELD_TEST_PLAN §3 の記入行をそのまま出力。`--json` 対応。
解析ロジック `RunLogAnalysis.cs` はユニットテスト15件。M2Pの基準値はゲーム本体の `MotionToPhotonMath` を共有。CIと `tools/verify.sh` で解析ツールのビルドも確認。
検証: tools/verify.sh 全通過(dotnet test 355/355、Swift 24、E2E 209/209)。E2Eの実ログと実機相当の合成ログで出力を確認

### 2026-09-25 — 監査の指摘5件: 他人の心拍センサー接続 / マイク常時ON / 保存失敗で終了不能 / ブリッジのnilクラッシュ / 古いコメント

心拍BLEは既定OFF(`scanOnStart`)にし、近く(-70dBm以上)の1台だけに接続(以前は見つけた全センサーに接続し、トラックで他人の心拍がバイタル警告を点けうた)。マイク音量調整も既定OFF(`adaptiveVolumeFromMicrophone`)。
`SaveSession` は失敗で例外を投げずnullを返し、失敗時は中断スナップショットに残して次回復元(以前はSessionEndedが届かず走行画面から戻れなかった。復元も保存前にスナップショットを消していた)。`UnitySwiftBridge.mm` の不正UTF-8でのnilクラッシュを防止。
検証: tools/verify.sh 全通過(dotnet test 340/340、Swift 24、E2E 209/209)。.mm 2件はWindowsでコンパイル不可 — 次のUnityエクスポート後にiOS CIで要確認

### 2026-09-24 (8) — O/Pキーのリフレクション呼び出しを公開APIへ / Tests/README を現状へ

`GameStateController` がリフレクションで `AvatarEngine` のprivateメソッドを呼んでいた(改名で無言で壊れる)ため `SimulateBeingOvertaken` / `SimulateOvertaking` を公開。プロジェクトのスクリプトからリフレクションが無くなった。
Tests/README.md の件数(23件・37+項目)が古かったので、件数を書かず全25テストファイルの対象表・足し方・`tools/verify.sh` へ書き直し。
検証: tools/verify.sh 全通過(dotnet test 340/340、Swift 24ファイル、E2E 209/209)

### 2026-09-24 (7) — .vs/(Visual Studioのローカル状態)を追跡対象から外し gitignore へ

ウィンドウ配置・Copilot索引DB・.suo の5ファイルは個人のエディタ状態で共有物ではない。`git rm --cached` なので各自の手元のファイルは残る。
検証: コード変更なし

### 2026-09-24 (6) — 全AIエージェント共通の指針: AGENTS.md へ一本化 / tools/verify.sh / tools/compile-check

CLAUDE.md にしか無かったスコープ・F-01〜F-11・仕様値・約束・未決事項を AGENTS.md へ移し、CLAUDE.md・GEMINI.md は `@AGENTS.md` の読み込み、`.github/copilot-instructions.md` は要約付きの参照に。
検証を1コマンド化(`tools/verify.sh`、Windows Git Bash / macOS)し、手作りしていたコンパイル検証用csprojを `tools/compile-check` としてコミット。使い方は Docs/AI_AGENTS.md(英語)。
検証: tools/verify.sh 全通過(dotnet test 340/340、Swift 24ファイル、E2E 209/209)。Unity失敗時に非0が伝わることも確認

### 2026-09-24 (5) — .gitattributes を追加(改行コードの統一・UnityシーンのSmartMerge)

`* text=auto` で改行をLFに統一(各自の core.autocrlf に依存しない)。Unityのシーン/プレハブ等に `merge=unityyamlmerge`、FBX・画像・音声等を binary に。
既存でCRLFだった2ファイル(`AR-Pacesetter---Unity.slnx` / `AddBluetoothFramework.cs`)をLFへ正規化(改行以外の差分なし)。SmartMergeのドライバ登録手順はファイル冒頭のコメント。
検証: コード変更なし。renormalize後の差分が改行のみであることを確認

### 2026-09-24 (4) — 足のめり込み補正(FootPlanting): §10 接地誤差を達成

走行クリップが立脚期に足を原点平面より下げ、メッシュ最下頂点で最大-0.104m床へめり込んでいた。`FootPlanting` がバインドポーズのメッシュから足裏の点を選び、最下点が床下ならモデルを持ち上げる(上げるだけ)。Y Bot.fbx を Read/Write 有効に。
E2Eは焼いたメッシュの最下頂点で判定する厳密な±5cmへ戻し **-0.011m で合格**(持ち上げ最大0.096m)。走りの見た目は要目視確認。
検証: dotnet test 340/340、E2E 209/209(終了コード0)

### 2026-09-24 (3) — §10接地判定を歩幅の位相に依存しない形へ / 立脚期の足が約6cm沈む未達が判明

E2Eの接地判定は足裏を1フレームで測っており、位相次第で合格していた。走行中に1歩幅(1.2s)ぶん毎フレーム採取し立脚期(最下点)で判定する `GroundContactMath` を追加(ユニットテスト6件)。
結果は **-0.060m で§10未達**(メッシュ最下頂点では最大-0.104m、推定誤差ではなく実際のめり込み)。E2Eは§10を `[E2E] INFO` で報告し、浮き・-8cm超の沈みのみ失敗とする。HANDOVER §5 へ未解決として記録。
検証: dotnet test 335/335、E2E 207/207(終了コード0)

### 2026-09-24 (2) — PRでユニットテストを自動実行 / FootOffsetMetersのAnimator解決 / IMU供給経路の記述訂正 / 不要ファイル削除

`.github/workflows/unit-tests.yml` を追加(PR・master push で `dotnet test`、Unity不要)。`AvatarEngine.FootOffsetMeters` が無効化された旧Animatorを拾い得たため `AvatarRigLocator.FindBestAnimator` へ(既定Y Botでは結果同一、VRM差し替え時の誤計測を予防)。
`SetImuAcceleration` はSwiftから呼べない(ブリッジコマンド無し)ので、そう書いていたCLAUDE.md・コメントを訂正。`Assets/_Recovery/`(復旧シーン)・`extracted_variables.md`・無関係な`copilot-instructions.md`を削除し `_Recovery` をignore。
検証: dotnet test 329/329、E2E 207/207(終了コード0)

### 2026-09-24 — ドキュメント再編: 更新履歴をCHANGELOG.mdへ分離 / CLAUDE.md・AGENTS.mdを現行ルールへ圧縮

README(164KB→19KB)から更新履歴をCHANGELOG.md、発表ネタをDocs/PRESENTATION.mdへ移し、数式はAGENTS.md §4に一本化。
CLAUDE.mdは解決済みの差分の経緯を削り「守るべき約束」と「未決事項」だけ残す。AGENTS.mdは未閉じのmermaid・C++/Watchの陳腐化を修正し、
dotnet buildの手順(メモリにしか無かった)を§6へ明記。節番号(§3/§4.1/§4.2/§5)はコードが参照するため維持。
検証: ドキュメントのみ(コード変更なし)。引用した識別子の実在をgrepで確認

### 2026-09-18 (5) — 端末から .vrm を取り込むUI(ファイルピッカー + ブリッジ)

前エントリの土台の上に、**端末単体でアバターを差し替えられる**導線を載せた。
ホーム右上メニュー → **アバター**。

- **`AvatarLibraryView.swift` 新規**: ファイルアプリから `.vrm` を選び、
  **セキュリティスコープを開いて** `Documents/Avatars/` へコピーしてから
  **絶対パス**をUnityへ渡す。ピッカーが返すURLはスコープ付きで、
  そのまま渡してもUnity側からは読めない
- **ブリッジ3コマンド**: `ImportVrmAvatar` / `SelectVrmAvatar` / `RequestVrmAvatars`、
  返信2イベント: `VrmImportResult` / `VrmAvatarList`
- **断った理由を必ず返す**: VRChat向けアバターは三角形数の上限に掛かることが多いので、
  「失敗しました」では利用者が直しようがない。実測値つきの説明をそのまま画面へ出す
- **UniVRM未導入のビルドでも無言で失敗しない**: 「UniVRM が未導入のビルドです。
  アバターの読み込みにはUniVRMを含めた再ビルドが必要です」と名指しする。
  **取り込み機能は後付けできない**(インストール済みのアプリへ足せない)
- `VrmAvatarCatalog` が同梱(StreamingAssets)と取り込み(persistentDataPath)の
  両方を走査するようになった。同名は取り込み側を優先

**E2Eで1件落ちて、シナリオの脆さが1つ見つかった**: 接地判定
`ground: soles meet the floor within ±5cm` が +0.064m で落ちた。原因は自分のロジックではなく
**アニメーションの位相** — 走行中のアバターの足裏を1点で測るため、計測の瞬間が歩幅のどこに
当たるかで値が動く(実測 -0.036m 〜 +0.064m)。検証ブロックを接地判定の**後ろ**へ移して解消。
「前段にフレームを足すだけで合否が変わる」ことをHANDOVERへ記録した。
(最初はE2Eが置いた `CreatePrimitive` のコライダーが原因かと疑ったが、
`root` と `floor` が完全に一致していたため床の推定は正常と判断し、切り分け直した)

**検証**: フルコンパイル0エラー / ユニットテスト **329件 全PASS** /
**E2E 207項目 全PASS**(取り込み経路2件を追加) / `swiftc -parse` 全Swiftファイル通過。
Swiftは構文検査のみのため、ピッカーの実挙動はMac/実機での確認が必要。

### 2026-09-18 (4) — 差し替えアバター(VRM)の土台: 判定と入れ替え経路

「VRChatのアバターを伴走者にできるか」への回答。**VRChatのアバターはそのままでは使えない**
(`.vrca`は暗号化されVRChatから取り出せない / iOSは実行時のコード読み込みを許さないため
VRC SDKのコンポーネントやPoiyomi等のシェーダが失われる)。使えるのは**VRM** —
データのみでコードを含まず、ヒューマノイドリグを保証し、実行時に読み込める。
ユーザーへの案内は「VRChat連携」ではなく**「VRMで書き出して入れる」**になる。

今回入れたのは**同梱アバターの土台**まで。取り込みUIは第1期スコープ外。

- **`VrmAvatarPolicy.cs` 新規**(依存ゼロ・テスト12件): 受け入れ判定。
  **見た目のために計測を壊さない**のが目的 — 本アプリはアバターの裏で
  ARKit + GPS + 100Hz IMU + CSV書き出しを回しながら60fpsとM2P 20msを守る必要がある。
  リグ必須 / 三角形70,000 / マテリアル8 / スキンメッシュ4 を超えたら**理由を付けて断る**
- **`VrmAvatarLoader.cs` 新規**: 計測・判定・差し替え。**UniVRMに依存するのは
  `.vrm`のパースだけ**で、計測と差し替えは素のGameObjectに対して動く。
  おかげでパッケージ未導入の環境でも入れ替え経路そのものをE2Eで検証できる —
  一番壊れやすいのはVRMのパースではなく**差し替えた後の再配線**(Animator・IK・
  レンダラー参照・身長)のほうなので、そこを常時テストに掛ける
- **`VrmAvatarCatalog.cs` 新規**: `StreamingAssets/Avatars/*.vrm` の一覧
- **`AvatarModelSwitcher.RebindActiveModel()` を公開**: 差し替え後の再配線は既存経路を再利用し、
  同じ処理を二重に書かない
- **発光が無いモデルは拒否しない**が警告する。走行はできるが**§7.1のペース色が出ない**ため、
  黙って落とすと「色が変わらないのはバグだ」と誤解される

**上限の根拠**: 現在シーンで動いているアバターは **55,320三角形 / マテリアル2枚**(E2E実測)。
VRChat向けは7万〜20万三角形が珍しくないので、多くはポリゴン削減とマテリアル統合が要る。

**モデル本体は同梱していない** — ライセンス上、購入者本人が自分のモデルを置く。
手順・制約・ライセンスの注意は [Docs/VRM_AVATARS.md](Docs/VRM_AVATARS.md)。

**検証**: フルコンパイル0エラー / ユニットテスト **329件 全PASS**(受け入れ判定12件追加) /
**E2E 205項目 全PASS**(差し替え経路6件を追加。**拒否しても表示中のアバターに手を触れない**ことを含む)

### 2026-09-18 (3) — hsuyaminmyat625/AR_project との2回目の合体(位置情報許可・マップ・停止ボタン)

UI別リポジトリが5コミット進んでいたので取り込んだ。両リポジトリは**ディレクトリ構成が違う**
(相手はルート直下 `AR_Runner_UI/`、本リポジトリは `ios/AR_Runner_UI/`)ため、
前回同様に**履歴は合体・ファイルは精査して移植**する方針。

**取り込んだもの**:
- **`LocationPermissionMessage.swift` 新規**: 位置情報が拒否/制限のときに理由と設定導線を出す
- **HomeView**: 許可状態を監視し、拒否時にホームへ上記バナーを表示(開発者モードのメニューとは自動マージで両立)
- **maprouteview**: 相手側の全面改稿を採用(Unity依存が無いため丸ごと)。
  ハードコードされた大阪の固定ルートから、現在地ベースの実装になった
- **lockscreenview**: ロック画面に停止ボタン。**ただし `onEnd()` を直接呼ぶ実装は使わず**、
  通常の終了と同じ順序(`session.end()` → Unityへ EndSession → `pause()` → 画面遷移)へ繋いだ。
  そのまま繋ぐと記録が閉じずUnityが走り続ける
- **RunningSettingsView**: キーボードを開いたまま「次へ」を押すと入力値が捨てられる不具合の修正
  (`finishEditing()`)。**共有ストアへの反映はその後**に行う — 順序が逆だと確定前の値がUnityへ流れる
- **StatsView**: 「終了」と「戻る」の導線を分離

**取り込まなかったもの(理由つき)**:
- **`RunConfiguration.swift`**: 走行設定の共有は既に `RunSettings.shared` が担い、Unityへの
  引き渡しもそこを通る。**同じ3値の置き場を2つ作らない**
- **ContentView / CourseRunningView**: 相手側は前回移植時点の古い構成(旧HomeViewシグネチャ・
  Unity参照なしのモック走行画面)。必要な変更点だけを本リポジトリ側へ適用した
- **pbxproj**: 差分は相手個人の `DEVELOPMENT_TEAM` と `PRODUCT_BUNDLE_IDENTIFIER`、
  および本リポジトリに既にある位置情報の用途文のみ。**`UIApplicationSupportsMultipleScenes = YES`
  (ARグラスの外部ディスプレイ出力に必須)が消えないこと**を確認済み
- `.DS_Store` / `xcuserstate`: 個人のXcode状態。`.gitignore` 済み

**検証**: フルコンパイル0エラー / ユニットテスト **317件 全PASS** / **E2E 198項目 全PASS** /
`swiftc -parse` 全Swiftファイル通過。**Unity/C#側の変更は無し**(Swiftとpbxprojのみ)。
Swiftは構文検査のみのため、型検査と実機動作はMacでの確認が必要。

### 2026-09-18 (2) — グラスの画面を埋める: 移設しただけでは描画面が追従していなかった

Unityビューをグラス側ウィンドウへ移設する処理は、フレームを合わせて `addSubview` するだけだった。
**Unityのレンダリング面(CAMetalLayer)の大きさは「ビューのbounds × contentScaleFactor」で決まる**ため、
iPhone(@3xの縦長)のスケールを持ったままグラス(1920×1080 @1xの横長)へ載せると:

- 縦横比が合わず、引き伸ばし/上下の帯になる(=画面を埋めない)
- 描画面積が最大9倍になり、**60fpsとM2P 20msの予算を壊す**

- **移設先の画面スケールに合わせる**: `contentScaleFactor` と `layer.contentsScale` を
  子孫まで再帰的に揃える。Unityの内部型(`UnityView`)に依存しないので、
  レンダリング面が階層のどこにあっても効く
- **レイアウトを確定させて面を作り直させる**: `setNeedsLayout` + `layoutIfNeeded` を
  即時と次のランループの2回。端末回転時にUnity自身が面を作り直すのと同じ経路に乗せている
  (ウィンドウがキーになる前はboundsが未確定なことがあるため2回)
- **iPhoneへ戻すときも同じ処理**: 片側だけだと、戻した後にグラスの@1x横長のまま描かれて
  Retinaの1/3解像度でぼやける。`UnityContainerView` の回収経路にも入れた
- 移設・回収のたびに `[ExternalDisplay] attach: 描画面 1920x1080 (scale 1.0, アスペクト 1.778)`
  をログに出す

**埋まっているかを数字で確認できるようにした**: `GlassViewRig.ViewportAspect` と
`ViewportMatchesGlass` を追加し、開発者モードへ `glass.viewportAspect` /
`glass.fillsScreen` / `render.screenPx` として表示する。**実機では
`glass.fillsScreen = 一致(画面を埋めている)` になるのが正解**。
不一致でも横方向の画角は実物に合わせるので見え方は歪まないが、上下に帯が出る。

**検証**: フルコンパイル0エラー / ユニットテスト **317件 全PASS** /
**E2E 198項目 全PASS**(判定が機能することを2項目で確認。バッチモードの描画面は640×480なので
ログは期待どおり「不一致」と報告する) / `swiftc -parse` 通過。
**Swift側は構文検査のみで、描画面が実際に作り直されるかは実機でしか確認できない** —
グラス接続時のログと開発者モードの `glass.fillsScreen` が判定材料。

### 2026-09-18 — XREAL One実機の立ち上げ: 外部ディスプレイのシーンが生成されない設定だった

実機入手に合わせて配線経路を端から端まで追ったところ、**そのままではグラスに
「ミラーリング」しか出ない**状態だった。

**原因**: 外部ディスプレイ用のシーンは、アプリが**マルチシーンに対応している場合のみ**
iOSが生成する。ホストアプリは `INFOPLIST_KEY_UIApplicationSceneManifest_Generation = YES` で
マニフェストを自動生成していたが、`UIApplicationSupportsMultipleScenes` は未設定=false だった。
この状態では:

1. `ExternalSceneDelegate.willConnectTo` が一度も呼ばれない
2. → `ExternalDisplayManager.isGlassesConnected` が false のまま
3. → `ConnectXREAL` が飛ばない → `GlassViewRig` が起動しない(グラスの画角で描かれない)
4. → パススルーも切れない → **光学シースルーの現実にカメラ映像が重なって二重像になる**
5. → F-02のレディチェックのARグラス行も緑にならない

つまり「映ってはいるが、設計したものは何ひとつ効いていない」という、
最も気づきにくい壊れ方をする。`INFOPLIST_KEY_UIApplicationSupportsMultipleScenes = YES` を
Debug/Release 両方へ追加(XcodeのGeneral → Deployment Info → Supports multiple windows と同じ)。

**接続方法**: XREAL One は USB-C の DisplayPort Alt Mode で受けるため、
**iPhone 15以降ならハブ無しで直結できる**(グラスはiPhoneからバスパワー給電)。
ハブが必要なのは DP Alt Mode 非対応ホストか、使用中にiPhoneを充電したい場合。
**§10の「60分連続稼働・バッテリー30%以上」の計測は給電ありの方が条件を満たしやすい**。

**検証**: 設定変更のためコード検証は不要(コンパイル・E2Eに影響なし)。
**実機での確認が必要な項目**は FIELD_TEST_PLAN の事前準備へ追加した
(ミラーリングになっていないか / 開発者モードで `glass.output` と `glass.fit` を確認)。

### 2026-09-17 (3) — カルマンフィルタを時間単位へ / 残りの平滑化も移行 / CSVの時間軸を明示

前エントリでコーナーのフレークを直したが、**同じ経路のすぐ隣に同じ種類のバグが残っていた**。

#### 1. カルマンフィルタがフレーム数基準だった(§10の位置誤差に直撃)

`SpatialKalmanFilter` には `dt` がどこにも無く、予測 `x' = x + v`・プロセスノイズ `p += Q`・
速度追従のすべてが**フレーム数**の関数だった。30fpsと60fpsで平滑化の強さも予測量も変わり、
長いフレームの直後は「直前の16msの速度で1フレーム分だけ」予測する = 実時間に対して大幅な予測不足。
AGENTS.md §3 はこのフィルタに「ジッタが±5msを超えたら予測補間を優先する」役割を与えているが、
フレーム数基準のフィルタはその役に立たない。

**どれだけ効くか**: 1秒の定速走行のあと **330ms(実測された最大フレーム時間)** のフレームが
1回来るだけで、旧実装は真値から **0.879m** ずれた。§10の位置誤差要求は **1.0m以内**なので、
**長いフレーム1回で予算の88%を消費**していたことになる。時間単位化後は **0.0005m**。

- 予測とプロセスノイズは**実際の経過時間**でスケールする。ただし外挿は `MaxPredictionSeconds`
  (0.5秒)で頭打ち — 中断からの復帰で無意味に外挿しないため。
  **平滑化用の100ms上限をここへ流用してはいけない**(逆に予測不足で0.5mの遅れが出る。実測)
- 速度は「毎秒」で保持し、追従率だけ `FrameSmoothing` を通す
- **既定値は60fpsで旧実装と数値まで一致するよう換算**(Q・Wを60倍)。既存テスト全件が
  `dt = 1/60` で無改変のまま通ることで担保している
- 定速の定常状態では旧実装でもfps差は0.004mしか出ない(=退行検知にしかならない)。
  効果を示すのは上記の「長いフレーム」テスト — **テストが何を示さないか**も明記した

#### 2. 残りの平滑化4箇所も移行

`GroundSnap` の地形法線アラインメント2箇所と `SilentRouteRecoverer` の位置(k=3.0)・回転(k=5.0)。
**回転は200msで飽和**するため、実測328〜333msのフレームでは既に常時飽和していた。
(接地Yの平滑化は `SmoothDamp` と時間ベースのイージングで元から安全だった)

#### 3. CSVの時間軸を明示できるようにした

`timestamp` 列が **ネイティブのサンプル観測時刻**なのか **サンプル番号×10msの合成タイムライン**
なのかは、解析側が知らないと誤読する。列は§5.2の9列のままで、`RunTelemetryLogger.TimelineSource`
と経過秒・ドリフトを開発者モードへ出すようにした。合成タイムラインは `Time.deltaTime`
(スケール時間)で進むため、E2E(timeScale=3)では壁時計より先行する — 実測 logged 2.35s / wall 0.76s。
実機は timeScale=1 なので、そこでの差はヒッチによる繰り越し遅れだけを表す。

**E2Eの副産物**: HUDの首振り抑制テストが1回落ちた。原因は同じ「フレーム数への依存」で、
0.7秒のループがフレーム330msでは2回しか回らず抑制を観測し損ねていた。フレーム数の下限を
足して解消(3回連続で全PASSを確認済み)。

**検証**: フルコンパイル0エラー / ユニットテスト **317件 全PASS**(時間単位化5件追加) /
**E2E 196項目 全PASS**(4回連続) / §10 位置誤差は平均0.06m・最大0.60m・超過0.0%

### 2026-09-17 (2) — コーナーのフレークの原因: 長いフレームで追従が「瞬間移動」に化けていた

E2Eのコーナー追従テストが3〜4回に1回 `corner: no warp`(最大フレーム跳び **5.10m**)で落ちていた。
過去にも再発している長年のフレークで、これが守っているのは **F-04 曲線部接線維持** —
企画書§6の技術的成功基準①そのもの。原因を特定して直した。

**原因**: 位置追従は `Lerp(現在, 目標, Time.deltaTime * k)` で書かれていた。
Unityの `Lerp` は補間係数を [0,1] へ丸めるため、**1フレームが 1/k 秒を超えると係数が1に飽和し、
補間ではなく目標への瞬間移動になる**。k=2.5 で400ms、追い抜き中の k=4.0 では **250ms**。

**推測ではなく計測した**: 診断を仕込んで走らせたところ、走行中の最大 `Time.deltaTime` は
**328〜333ms**(閾値400msの2割手前)で、実際に **702ms(係数1.75)** のフレームで飽和していた。
E2Eは `timeScale=3` なので実時間では **133msのヒッチで十分**成立する。
**追い抜き中(k=4.0)は閾値250msなので、観測された330msのフレームでは既に常時飽和していた** —
コーナーより露出が大きい経路がもう一つあったことになる。

- **`FrameSmoothing.cs` 新規**(依存ゼロ・テスト可能): 平滑化に使う経過時間に上限
  (既定100ms = 10fps相当)を掛け、補間係数が1に達しないようにする。
  **通常のフレーム(100ms以下)では従来と完全に同一**。長いフレームではアバターが
  少し遅れるだけで、次フレーム以降で自然に追いつく — ワープより常に望ましい
- **`AvatarEngine` の位置追従と速度倍率**をこの係数へ移行。長いフレームは警告ログに残し、
  `LongFrameCount` / `MaxObservedDeltaSeconds` で実機でも観測できるようにした
- **コーナーテストに文脈を追加**: ワープ時の θ・dt・リード距離・進行方向の振れ・
  停止/待機/追い抜き/復帰の状態を1行で残す。次に落ちたときは推測しなくて済む

**同じ危険が残っている箇所**(今回は触っていない): `GroundSnap` の接地平滑2箇所と
`SilentRouteRecoverer` の位置・回転2箇所も `Time.deltaTime * k` 形式で、
それぞれ飽和するとY方向のポップ / ユーザー背後へのワープになる。**要対応**。

**検証**: フルコンパイル0エラー / ユニットテスト **312件 全PASS**(平滑化9件追加。
実測した330ms・702msをそのまま境界値にしてある) / **E2E 4回連続で194項目 全PASS**
(最大フレーム跳びは毎回0.18m)。ただしこの4回は長いフレーム自体が発生しなかったため、
**フレークの非再現であって修正の直接証明ではない** — 挙動を固定しているのはユニットテスト。

### 2026-09-17 — 開発者モード: 走行ログCSVの取り出しと実機状態の可視化

**第1期の成果物(技術限界データのCSV)が、端末から取り出せなかった。**
書き出し先は Unity の `persistentDataPath/RunLogs/` で、Swift側には `UIFileSharingEnabled` も
共有UIも無く(`ShareLink`/`UIActivityViewController`/`fileExporter` は1箇所も使われていなかった)、
**取り出す手段はMacのXcodeでコンテナをダウンロードすることだけ**だった。
トラックで走った直後にその場で確認・共有することができない状態。

- **`DevDiagnostics.cs` 新規**: 状態スナップショットと走行ログ一覧をJSONで組み立てる。
  `RequestDiagnostics` / `RequestLogFiles` の2コマンドで取得する
- **`DevModeView.swift` 新規**(ホーム右上メニュー → 開発者モード):
  - **走行ログCSVの一覧**(新しい順・日時とサイズ付き)。タップで共有シート →
    AirDrop・ファイルへ保存・メールなど、**Mac無しでその場から書き出せる**
  - **状態の可視化**: M2Pが実測か未計測か・IMUの供給元・CSVの欠落行数・GPS判定の状態
    (自動判定ON/OFF、初回測位の取得有無)・グラスの画角と光学適合レポート・
    屋外画像分類の供給元・§10の位置誤差と連続稼働・FSM・目標/実fps。1秒ごとに自動更新
- **数字を作らない**: スナップショットは未計測を `-1` のまま出す。この画面で嘘をつくと
  実機での判断を誤らせるため(M2Pの捏造を止めた経緯と同じ方針)

**検証**: フルコンパイル0エラー / ユニットテスト **303件 全PASS** /
**E2E 194項目 全PASS**(開発者モード6項目を追加。走行中のファイルが一覧に載ることまで確認) /
`swiftc -parse` 通過。**Swiftは構文検査のみ**(型検査・実機動作はMacでの確認が必要)。
新規Swiftファイルはプロジェクトが `PBXFileSystemSynchronizedRootGroup` のため
Xcodeへの手動追加は不要。

**E2Eの既知のフレーク**: 3回中1回、コーナー追従の `no warp`(最大フレーム跳び5.10m)と
それに続く視野判定が落ちた。残り2回は全PASS。コーナーのフレークは過去にも再発しており
(2026-09-02のエントリ参照)、今回の変更との因果は特定できていない。**要観察**。

### 2026-09-16 (4) — GPSロスト判定を仕様どおりONへ復帰(屋内で消える問題は恒久解決)

F-09/F-10 の自動判定は 2026-09-11 から **OFF** のままだった。理由は屋内検証で、
**屋内は水平精度が常に10m超**のためロスト条件が即成立し、走り出す前にアバターが消えて
視覚の確認ができなかったから。ただしこれは「トラック実証(§11.2 ③)の前に戻す」という
**戻し忘れたら2機能が丸ごと死んだまま当日を迎える**タイプの負債だった。

**原因の側を直して恒久解決した**: `GpsSignalMonitor.RequireInitialFixBeforeLost`(既定ON)を追加し、
**良好な初回測位を一度も得ていない間はロスト判定しない**ようにした。
§8.1 のロストは「掴んでいた信号が途絶/悪化する」ことで、**一度も掴めていないのは F-02 の
レディチェックが弾くべき別の状態**。屋内では精度が10m未満にならないのでロストは成立せず、
屋外では走り出して数秒で初回測位を得るため仕様どおり動く。

- **既定を `true` へ復帰**(`VerificationDefaultAutoLostHandling`)。F-09/F-10 がトラックで発動する
- **実行時スイッチを追加**: `SetGpsLostHandling {enabled}`(Swift `setGpsLostHandling(enabled:)`)。
  「掴んだ後に意図的に消えないでほしい」デモ用。**定数を書き換えて戻し忘れる運用を無くす**のが目的
- **E2Eで屋内の再現を固定**: 精度25mの測位だけを受け続けても `HasHadGoodFix` は立たず、
  FSMは Normal のまま = アバターは消えない。3mを一度受ければ以後は §8.1 どおりロスト判定する

**この変更でE2Eが1件落ちて、シナリオ側の前提が露見した**: F-09 を有効にした瞬間、
ノイズ走行ステップの後で測位の供給が止まるため **1.5秒後に「更新途絶=ロスト」が正しく成立**し、
以降のステップが慣性移動から始まって走行距離がゴールへ達し、セッションが早期終了していた
(以降の約60項目が丸ごとスキップされ、位置誤差も最大11.1mへ悪化)。E2Eは測位を必要な
ステップだけへ注入する作りなので、注入を止めるときは監視も「未受信」へ戻すよう修正した
(`GpsSignalMonitor` は未受信の間は一切介入しない — 従来から変わらない仕様)。

**検証**: フルコンパイル0エラー / ユニットテスト **303件 全PASS** /
**E2E 188項目 全PASS**(GPS自動判定7項目を追加) / `swiftc -parse` 通過

### 2026-09-16 (3) — M2PがSwiftへ届いていなかった: 報告経路を実測へ接続

**§10の20ms要求を評価するためのデータが、実機でも1件も取れない状態だった。**

2026-09-08 に「合成値を実測として送る」捏造は止めたが、その代わりに置かれた
`LatencyBenchmarkRunner.ProvidesRealMotionToPhoton` は `const bool = false` のままで、
`ARSessionManagerBridge` はそれを見て **常に -1 を送っていた**。その後 `SensorTimingBridge`
(ARKitフレームのセンサー時刻 → `CADisplayLink.targetTimestamp`)という実測経路が出来て
**F-11のCSVは実測で埋まるようになった**が、**Swiftへの報告経路だけが取り残されていた**。

見つかり方が問題だった: [Docs/FIELD_TEST_PLAN.md](Docs/FIELD_TEST_PLAN.md) の **T2 は
「走行中の`LatencyReport`(1Hz)をSwift側でログ」して p95 を出す計画**で、
つまり**計測当日にトラックで初めて「何も記録されていない」と気付く**ところだった。

- **報告元をCSVと同一化**: `ARSessionManagerBridge` は `SensorTimingBridge.TryGetLatencyMs` を
  直接読む。**CSVの `latency_m2p` と `LatencyReport` が同じ値**になり、
  「どちらで評価したのか」が後から判らなくなることが無い
- **区間統計を追加**: 1Hzの瞬時値ではサンプルの谷間で起きた超過を取りこぼすため、
  `maxMs` / `overBudgetRatio` / `sampleCount` を併せて送る(Swift側に`@Published`で公開)。
  JSONの追加キーなので既存の受け手は無改修で動く
- **T2の手順を実態へ**: 主計測を**100HzのCSV**からのp95算出に変更し、`LatencyReport` は
  走行中の目視確認と超過の記録に回した。1Hzの瞬時値サンプリングでp95を名乗るのは
  そもそも無理がある(100Hzの実測が既にあるのだから使う)
- **E2Eで両側を固定**: 「実測が無ければ -1 が流れる」「未計測は 20ms 予算を満たした扱いにならない」
  を検証。捏造値が再び紛れ込む余地を塞いだ

**残る前提**: 実測値そのものは **iOS実機でしか出ない**(エディタ・E2Eは -1)。
§10 の20ms達成を主張するには実機でCSVを取る必要がある — そこは変わっていない。

**検証**: フルコンパイル0エラー / ユニットテスト **303件 全PASS** /
**E2E 181項目 全PASS**(M2P報告経路3項目を追加) / `swiftc -parse` 通過

### 2026-09-16 (2) — 屋外路面の分類: ARCore Scene Semantics の受け口を用意(既定は休眠)

ARKitの面分類の語彙は屋内語(Floor / Wall / Ceiling / Table / …)で、**road が無い**。
そのため屋内の接地は分類で確実に決まるのに、**第1期が実際に走る屋外は法線と高さという
幾何だけ**で決めていた(直前のLiDAR面分類のコメントにもそう書いてある)。
ARCore Scene Semantics は Road / Sidewalk / Terrain を直接返すので、そこだけを埋める。
Geospatial APIと違い**推論は端末内で完結**するのでVPSのカバレッジに依存しない。

導入手順・実機確認項目は [Docs/ARCORE_SCENE_SEMANTICS.md](Docs/ARCORE_SCENE_SEMANTICS.md)。

- **`OutdoorSemanticClassifier.cs` 新規**: セマンティック画像を既定5Hzで引き、ワールド座標の点を
  ARカメラへ投影して画素のラベルを返す。**ARCoreに触れるのは `#if ARCORE_EXTENSIONS` の中の
  2メソッドだけ**で、パッケージ未導入の現在は完全に休眠する
- **`SurfaceSemanticMath` 拡張**: 屋外ラベル(Road / Sidewalk / Terrain / Building / Sky /
  Structure / Vehicle / Person / Tree / Water)を追加し、ARCoreのラベル値(0〜11)を**数値で**
  受ける変換を用意した。数値で受けるのは、パッケージ無しでもユニットテストできるようにするため
- **合成規則**: **3D面分類は画像分類に上書きされない**。メッシュの面分類はその三角形そのものの
  分類で、画像は2D投影からの推定にすぎない。画像が効くのは3D側がUnknown/Otherのときだけ —
  つまり「ARKitにroadが無い」その穴だけ。天井が画像でRoadと出ても天井のまま
- **安全側の既定**: 未知のラベル・低信頼度・画面外・カメラ後方・サンプル切れはすべて
  「分類しない」に落ち、接地判定は従来のまま。**水面は地面候補にしない**(ランナーを水へ
  誘導しないため)が足踏み停止もさせない(水たまりで走行が止まる)。空は地面でも障害物でもない
- **M2P予算(§10)**: 取得は5Hzに落とし、取得時に1度だけバイト配列へ写す。点の問い合わせは
  配列参照だけなので、60fpsの描画経路にML推論を載せない

**トラックで効かない可能性は織り込み済み**: ARCoreの定義ではROADは「車が走れる路面」、
TERRAINは「草・土・砂」で、タータントラックはどちらでもない。UNLABELEDに落ちる公算が大きいが、
その場合はUnknown扱いで従来の幾何判定へ戻るだけ(E2Eでその経路を固定した)。市街地・公園コース
では効くため、効果が無ければ定義シンボルを外したまま第2期まで寝かせればよい。

**検証**: フルコンパイル0エラー / ユニットテスト **303件 全PASS**(屋外分類で38件追加) /
**E2E 178項目 全PASS**(「休眠していること」と「休眠中は接地判定が変わらないこと」を8項目で固定)

### 2026-09-16 — XREAL One統合の基盤: グラスの画角・グラスの視点で描く

これまでグラス接続中も**描画はiPhoneのARKitカメラのまま**で、投影行列はiPhoneカメラの
内部パラメータ由来だった。XREAL Oneの画角(対角50° → 水平44.2°/垂直25.7°)とは別物なので、
3.0m前方に置いたアバターが**実寸の角度で見えていなかった**。併せて、胸マウントのARKitカメラの
姿勢をそのまま頭固定スクリーンへ出すと、胸の上下動・ロールで画面全体が揺れる(§4.1が禁じる酔いの原因)。

一次情報での調査結果と設計判断は [Docs/XREAL_ONE_INTEGRATION.md](Docs/XREAL_ONE_INTEGRATION.md) に集約。

- **`GlassViewRig.cs` 新規**: グラス接続で出力カメラを実行時生成し、グラスの画角で描く。
  ARKitカメラは**有効なまま**(トラッキングを止めない)`cullingMask = 0` にして描画だけ譲り、
  切断で元へ戻す。出力カメラはタグ無し = `Camera.main` を奪わないので既存の視野判定・診断は無傷。
  視点は眼高(1.55m)へ持ち上げ、向きは**§4.1の移動平均済み進行方向のヨーのみ**から作る
- **`GlassDisplayProfile.cs` / `GlassOpticsMath.cs` 新規**(依存ゼロ・テスト可能): 機種テーブルと光学計算。
  公称FoVが対角であることは「One Pro = 4mで171インチ」との一致で検算しテストに固定した
- **`HeadPoseMath.cs` 新規**: 描画カメラの向きをどこから取るかの判断を1か所に閉じた。
  **Anchorモードでは外部頭部姿勢を採用しない** — グラスのX1が自前の3DoFで頭回転を打ち消すため、
  Unity側でも適用すると二重補正になり、首を振るたび映像が逆へ流れる
- **ブリッジ拡張**: `ConnectXREAL` が表示メトリクス(`pixelWidth`/`pixelHeight`/`refreshHz`/`model`)を運ぶ。
  将来のグラス実姿勢用に `UpdateGlassPose` を追加(0.25秒途切れれば自動で進行方向ヨーへ戻る)。
  Swift側は `ExternalDisplayManager` が外部ディスプレイの実解像度・リフレッシュレートを拾って送る
- **HUDのセーフエリア**: バードバス光学系は四隅から欠けるため、グラス接続中は有効表示域を90%に絞る
  (`PeripheralHUDManager.ApplyEdgeInsetFraction`)。切断で全画面へ戻る

**判ったこと(要チーム判断)**: **F-03の「3.0m前方」とXREAL Oneの画角は両立しない**。
眼高1.55mから身長1.75mのアバターを3.0m前方に置くと垂直31.1°を占め、Oneの垂直画角25.7°に
全身が入らない(全身には**3.71m**必要。One Proでも3.16m)。俯角11.8°で中心に寄せても
**足元の接地点は3.38m先からしか見えない**ため、§7.2のオーラ(足元から放射)は事実上見えない。
現実装は「欠けを許容」。選択肢(先行距離の変更・アバター縮小・機材変更)は上記Docへ整理した。

**なぜiOSでグラスの頭部姿勢が取れないのか**(調査で確定): XREAL SDKはAndroid専用でiOS版が存在せず、
Air系がUSB-HIDで出しているIMUもiOSアプリからは触れない(公開APIが無くMFi/DriverKit対象外)。
回避策は無いため、第1期の空間トラッキングはARKit単独で確定。グラスは平面スクリーン1枚として扱う。

**検証**: フルコンパイル0エラー / ユニットテスト **249件 全PASS**(光学・プロファイル・姿勢ポリシーで33件追加) /
**E2E 169項目 全PASS**(グラス出力リグ20項目を追加。上の「全身が収まらない」も数値ごと固定) /
`swiftc -parse` 通過

### 2026-09-11 (6) — LiDARシーンメッシュと面分類を接地判定へ追加

従来の環境認識は `ARPlaneManager` の平面とRaycastの法線・高さだけで、床・天井・机が
同じ水平面に見える場面では誤判定しやすかった。`EnvironmentSceneScanner` を追加し、
LiDAR対応iPhoneではARKitの密なシーンメッシュと面分類(Floor / Wall / Ceiling / Table /
Seat / Door / Window)を取得する。スキャナは `ARVisionSystemsBootstrap` が既存XROriginの子へ
自動生成するため、シーンの手作業配線は不要。

- `GroundSnap` は分類済みFloorを優先し、Ceiling / Wall / Table / Seat等を床候補から除外する。
  ARKitにはRoad分類が無いため、Unknown / Otherは従来の法線・高さ判定へ残し、屋外路面を
  一律に捨てない
- 前方障害物の走査を、カメラの視線方向1本から、アバターと共通の走行方位へ投影する
  足元〜頭部のCapsuleCastへ変更。`HaltOnObstacles`を有効にした場合は分類済みの壁・家具も使う。
  第1期トラック検証の既定OFFは維持
- メッシュ更新時の分類配列は面数が同じ間再利用し、生成キューも1件に制限。分類・サブシステムの
  再試行は1秒間隔とし、60fps経路へ不要なGCと毎フレームのネイティブ呼び出しを入れない
- LiDAR/メッシュ非対応端末では既存の分類付きARPlaneと幾何判定へ自動フォールバックする

ローカルLLM/Ollamaはフレーム単位の環境認識経路には使用しない。カメラ画像からの推論は
ARKitの端末内幾何・面分類より遅く、20msのM2P予算と決定的な障害判定に適さないため。

**検証**: Unity 6000.3.17f1 コンパイル0エラー / ユニット **232件 全PASS** /
**E2E 150項目 全PASS** / Swift `swiftc -parse` 通過。隔離コピーからiOSを再エクスポートし、
DataをUnityFrameworkへ再リンク後、Xcode 26.4.1でiPhone 15 Pro Max向け署名ビルド成功
(`ARVisionSensorTiming.mm` / CoreMotion / QuartzCoreを含めてundefined symbolなし)。実機へ
インストール済み。端末ロック中のため、ARセッション開始後のメッシュ数・分類面数の確認は未完了。

### 2026-09-11 (5) — 実機で「アバターが不規則に飛び回る」: 進行方向が測位ノイズで振り回されていた

iPhone 15 Pro Max での報告。エディタでは再現しないので、**実機だけが持つ入力(手ブレ・測位ノイズ)を
E2Eでブリッジ経由で注入**して赤にした: 静止中に精度8mのGPSを1Hzで±4mずらして送り、
カメラに±2cmの白色ノイズを載せる → **アバターが重心から3.56m ずれ、0.66m/フレームで跳ぶ**。
可視性診断は「視野外 46°→63°→55° — 進行方向の推定ずれ」と報告 = 進行方向が揺れて
アバターがユーザーの周りを**3mの半径で振り回されていた**。

**原因(3つ・いずれも実機専用の経路)**
1. **GPS方位のゲートが緩い**(`RunnerTrackingState`): 連続する測位の差から方位を出す際の
   最小区間が固定0.75m。精度8mの測位は立ち止まっていても1秒ごとに数m「動く」のでこれを素通しし、
   無作為な方位が**65%の重み**で混ざっていた。さらに AR↔GPS のヨー対応を、ARの移動が無い時は
   **カメラの向き vs 無作為な方位**で初期化していたため、以降のGPS方位が全部ずれる
2. **ARの移動から方位を立てるしきい値が1.5秒で2cm**: 手ブレでも方位が毎フレーム変わる
   (`RunnerTrackingState` と `AvatarEngine` のローカル経路の両方)
3. **前日入れた先回り補正がアンカー速度基準だった**: アンカー(ユーザー+方位×3m)は方位が10°揺れると
   0.5m動く。その「速度」を先回りに使うと方位ノイズを最大3mまで**増幅**する

**対応**
- `HeadingGateMath`(純ロジック): GPS区間は**精度の2倍以上の長さ**があるときだけ方位に使う
  (参照点は進めないので、区間は十分な長さまで積み上がる=飢えない)。ヨー対応の初期化は
  ARの実移動があるときだけ。ARの移動による方位は**1.5秒で0.5m**(歩き出し)から
- 先回り補正は**ユーザー(カメラ)自身の速度の進行方向成分**で計算し、向きは進行方向に固定。
  0.3m/s 未満(立ち止まり・手ブレ域)では補正しない
- **実機専用だった C++ カルマン(`KalmanFilterNative.mm`)を廃止し、C# `SpatialKalmanFilter` を
  全環境で使う**。エディタは素通しだったため、実機だけが通る平滑経路がテストに一度も
  掛かっていなかった。同じアルゴリズムを移植し、収束・ノイズ減衰・非発散・リセットをユニットテストで縛る
  (段差では速度項により約18%行き過ぎる性質は旧実装どおりで、位置を飛ばす操作では Reset する)。
  `Plugins/iOS` の依存が1つ減り、`DllImport` も消えた

**結果(E2E実測)**: 静止中のずれ **3.56m → 0.03m**、フレーム間ジャンプ **0.66m → 0.04m**、
走行中のリード誤差 平均 0.01m。§10 位置誤差は 平均0.08m・**1.0m超過 0.0%**(前回1.1%)。

**E2Eの配置**: 静止フェーズは**カウントダウン中**(ペース採点は止まっているがアバターは同じ
方位推定で3m前方に置かれ続ける)、直進フェーズは走行開始直後。静止フェーズを走行開始後に置くと
目標ペースとの距離差が積み上がりシンクロ率の検証が成立しなくなるため。

**検証**: コンパイル0エラー / ユニット **216件** 全PASS(方位ゲート12件・カルマン8件を追加) /
**E2E 149項目 全PASS**(終了コード0・5項目追加。修正前は3項目FAIL)。
実機では「立ち止まって手を揺らしてもアバターが3m前方に留まる」ことを確認してほしい

### 2026-09-11 (4) — hsuyaminmyat625/AR_project(UI別リポジトリ)との合体

別リポジトリで進んでいたSwiftUIのUI作業を取り込んだ。履歴は無関係(フォークではない)のため
`--allow-unrelated-histories` のマージコミットで**履歴だけを合体**し、ファイルは選んで移植した。

**相手の成果を精査した結果**: 相手の13ファイルのうち、**独自の変更は `HomeView.swift`(9/11 全面改稿)と
`ContentView` の遷移追加だけ**。残り11ファイルは 2026-06-22 時点の元コード(本リポジトリが
7/9 に取り込んだものと完全一致)で、こちらが Unity 連携等で進めた分だけ差がある。
相手の `UnityBridge` は172行の旧スタブ、走行画面に Unity 参照なし。**これらは取り込まない**
(取り込むとUaaL配線が消える)。pbxproj の差分は相手個人の `DEVELOPMENT_TEAM` なので除外。

**移植したもの**: HomeView のデザイン(黒背景・カード・ライムのアクセント・
ハンバーガーメニュー・地図プレビュー・スライド開始)。本リポジトリ側で変えた点:
- 「前回の記録」は Unity のセッションストアから届く実履歴(`HistoryData`)で埋める。
  経路座標は未記録なので地図には提案ループが出る(相手の設計どおり)
- メニューの「スマホ設定」(該当画面なし)を「使い方」「安全上の注意」に置き換え。
  **ハンバーガーボタン(課題 #7)はこれで実装済み**
- 開始カードに ARグラス接続状態を1行追加(走る前に一番知りたい情報)
- 遷移は本リポジトリの `ContentView`(免責・オンボーディング永続化・履歴の戻り先)を維持。
  相手の「地図→ロック画面→結果」の流れは走行画面が無い前提なので採らない

**検証**: `swiftc -parse` 通過(型検査はCIのmacOSランナー)。Unity側の変更なし。
`Map(position:)` / `MapPolyline` は iOS 17+ API(本アプリは iOS 26)

### 2026-09-11 (3) — 【一時的】GPSロストによるアバター無効化(F-09/F-10)を検証のためOFF

屋内・歩行での可視性検証中、GPSロスト(§8.1: 精度10m以上 or 更新1.5秒途絶)が成立すると
仕様どおり 慣性移動→フェードアウト→スタンバイ(`SetActive(false)`) でアバターが消え、
壁・天井の検証と切り分けられない。**自動判定→FSM遷移だけ**をスイッチで止めた。

- `GpsSignalMonitor.AutoLostHandlingEnabled`(既定 `VerificationDefaultAutoLostHandling = false`)。
  OFFでも精度の供給・CSVのGPS列・`IsSignalLost` の評価は続く。止めるのはFSMを動かす部分のみ
- 起動時に `[GPS MONITOR] GPSロストの自動判定はOFF(検証用)` を警告ログで出す
- グラス切断→スタンバイ(§8.3)は明示操作なので残している
- **戻し方**: `GpsSignalMonitor.cs` の `VerificationDefaultAutoLostHandling` を `true` にする(1箇所)。
  E2Eの `verification: GPS-lost auto handling is OFF by default` が落ちるので戻し忘れに気づける —
  その時はこの項目を消す

⚠ **400mトラック実証(§11.2 ③)の前に必ず戻すこと。** F-09/F-10 はこの経路で発動する。

**検証**: コンパイル0エラー / **E2E 144項目 全PASS**(2項目追加: 既定OFFの記録 /
OFF時は精度25mでもFSMがNormalのまま=消えない)。自動判定の従来4項目はONにして従来どおり通過

### 2026-09-11 (2) — 「アバターがまだ消える」: 残る3経路を塞ぎ、以後は「なぜ消えたか」を端末が言うようにした

前回の修正(天井の断崖誤判定・平面遮蔽・壁停止)後も「非表示になる」との報告。
コードを再点検した結果、**壁や天井とは無関係に**屋内歩行で必ず消える経路が3つ残っていた。

**① 立ち止まり・ゆっくり歩くだけでGPSロスト扱いになっていた (Swift `LocationTracker`)**
`distanceFilter = 2`(2m動かないと測位が届かない)と、Unity側のロスト判定
「更新1.5秒途絶」(F-09 §8.1)の組み合わせで、**1.33m/s(4.8km/h)より遅い歩行や立ち止まり**で
必ず「途絶」になっていた。5秒後にフェードアウト→スタンバイで `SetActive(false)`。
屋内で壁を眺めながら歩く検証は、この条件を毎回満たす。
`kCLDistanceFilterNone` に変更 — CoreLocationは静止中でも約1Hzで返すので、途絶=本当の信号断だけになる。
※ 屋内で**水平精度が10m以上**に悪化してのロスト(§8.1のもう一方の条件)は仕様どおりで、
そのまま残している。この場合は端末画面に「GPS再取得中」の黄色バナーが出る。

**② 開始の瞬間、アバターが手ブレ由来のランダムな方向に置かれていた (`AvatarEngine`)**
`AlignStartHeadingToUserView` は「移動履歴があれば何もしない」条件で、その履歴は
待機中の手ブレ(1.5秒で2cm)でも立つ。結果、開始時のアバターはほぼ無作為な方向の3m先に現れ、
走者が立ち止まっている限り視線固定(F-08)でそこに留まる — 「開始したのに見えない」。
`StartHeadingPolicy`(純ロジック)で**直前1.5秒の実移動量が1m未満なら視線方向へ置く**に変更。
走りながら開始した場合は従来どおり移動方向を信じる。E2Eでは開始直後 **146°背後 → 0°正面**。

**③ 消えたときに「どの経路か」が分からなかった → 診断を追加**
非表示経路はコード上に7つある(FSMスタンバイ/フェード/実測フロア待ち/障害物停止/離隔待機/
視野外/平面遮蔽)。`AvatarVisibilityDiagnostics` が毎フレーム判定し、**変化した時だけ**
Xcodeログ `[VISIBILITY]` と端末画面の紫バナー「アバター非表示: <理由>」に出す。
判定は `AvatarVisibilityReason`(純ロジック)。優先順位は根本原因が先(GameObject無効 →
描画抑止 → GPS → 視野外 → 距離)。**以後の報告は「消えた」ではなくバナーの文言で**。

**E2E側の是正 (実バグではないが検証を成立させるために必要だった)**
エディタのリグはカメラがルートに対して約50°回っており、位置だけ動かすとカメラは
走行方向と無関係な向きで「走って」いた。視野に基づく検証が成立しないため、
`FaceRig`(カメラの水平前方を移動方向へ向ける)を導入し、`_cameraMover.forward` の
使用を全てカメラ基準に置き換えた。副産物として、コーナー試験の推定誤差が
**48° → 8°** に下がった(48°はこの癖で、推定器の遅れではなかった。
以前の許容60°はこの癖を吸収していたことになる)。

**検証**: コンパイル0エラー / ユニット **199件** 全PASS(可視性判定11件・開始方針8件を追加) /
`swiftc -parse` 21ファイル全通過 / **E2E 142項目 全PASS**(終了コード0・7項目追加:
開始直後の正面配置=修正前FAIL・GPSロスト各段階の理由・復帰後の可視)。
⚠ ①と③のSwift側・実機経路はWindowsで動作検証できない。実機では次を確認:
「立ち止まって数秒待ってもアバターが消えない」「開始直後に正面3mに出る」
「消えたら紫バナーの理由を読む」

### 2026-09-11 — 第1期ゴールに直結する穴を塞いだ: M2Pの実測 / 真の100Hz / §10の計測
### (おまけで最大の発見) 追従の定常遅れがF-03・§10を構造的に破っていた

第1期ゴールは「技術限界データの計測・蓄積」なので、**測れていないこと自体が最大のリスク**
だった。測定経路を作った結果、仕様違反がひとつ実測で見つかったので併せて直した。

**① Motion-to-Photon を実測できるようにした (§10: 20ms以内・最大許容30ms)**
これまで `latency_m2p` 列は**常に -1(未計測)**で、§11.2「CSV解析で20msを評価する」が
実行できない状態だった(合成値を書くのをやめた9/8の判断自体は正しい — 60fpsでは約16msが
全行に並び、測定ではなく構造によって合格してしまうため)。
- `Assets/Plugins/iOS/ARVisionSensorTiming.mm` を新設。`CADisplayLink.targetTimestamp`
  (提示予定時刻)を毎tick保持する
- `SensorTimingBridge` が **ARKitフレームのタイムスタンプ**(`ARCameraFrameEventArgs.timestampNs`
  = センサー時刻)との差を取る。**両者は `CACurrentMediaTime()` と同じ時間軸**なので直接引ける
  — この前提が本計測の土台で、別クロック(`Time.realtimeSinceStartup` 等)を混ぜると無意味になる
- 厳密なM2Pには光子の射出時刻が要りソフトだけでは取れない。ここで測るのは
  **センサー時刻 → 提示予定時刻**で、実用上のM2P近似として一般的な定義
- 算出は `MotionToPhotonMath`(純ロジック)。**負値・1秒超・NaNは棄却して -1 にする** —
  壊れたときに数字を捏造せず「測れていない」と言うのが不変条件
- 走行ごとの集計(`MotionToPhotonStats`)も持たせ、終了時に
  「平均/最大/20ms超過率/30ms超過率」をログへ1行残す。CSVを解析するまで分からない状態を避ける

**② CSVの100Hzを「行数だけ」から「中身も」100Hzにした (§5.2)**
従来は `Update`(60Hz)で不足行をまとめ書きしており、**同一フレーム内の行は同じ座標・同じIMU値の
複製**だった(タイムスタンプだけが10ms刻みで並ぶ)。`Input.gyro` を100Hzに設定しても、
読むのがUpdateである以上60Hz相当しか取れない。
- 上記プラグインで `CMMotionManager` を100Hzで回し、**コールバックでリングバッファへ貯める**。
  Unityは毎フレームまとめて引き取り、**1サンプル=1行**で書く
- タイムスタンプはサンプル自身の観測時刻になる(実機では10ms「前後」のゆらぎが出る。
  これは正常 — 固定10ms刻みに戻すと擬似サンプルへ逆戻りする)
- 実機以外ではネイティブが無いので従来の擬似100Hzにフォールバックする。
  供給元は `RunTelemetryLogger.ImuSource`(`native100hz` / `external` / `device` / `approximated`)で判別できる

**③ §10の残り2要件を実測できるようにした**
`NonFunctionalRequirementsMonitor` を新設(ブートストラップが自動生成)。
- **位置誤差1.0m**: 目標リード距離(3.0m)と実際の水平距離の差。外部基準を持たない単体アプリで
  §10を定量化できる唯一の量。障害物停止・離隔待機・サイレント復帰中は**意図的に**3.0mから
  外れるので除外する(混ぜると「位置精度」ではなく「演出の量」を測ることになる)
- **60分連続稼働でバッテリー30%以上**: 消費率から60分後を外挿する。ただし
  **2分未満の計測では「判定不能」と言う** — 短い区間の外挿は当たらないため。
  測れないものを達成扱いにしないことをE2Eでも縛った

**④ 発見: 追従の定常遅れが F-03「3.0m前方維持」と §10「位置誤差1.0m」を構造的に破っていた**
③の計測を入れた瞬間にE2Eが落ちた — **平均1.51m / 最大2.81m / 1.0m超過97.2%**。
原因は演出でもチューニング不足でもなく、指数平滑の数学そのもの:

```
p += (target − p) · dt · k   で target が速度 v で動くとき
定常状態:  v · dt = (target − p) · dt · k  ⇒  target − p = v / k
```

`k = 2.5`、走行速度 3.6m/s(≒4分37秒/km)なら遅れは **1.44m**(実測1.51mと一致)。
つまりアバターは3.0m前方ではなく**実質1.6m前方に居続けていた**。
フレームレートにも手ブレの大きさにも依存せず、**2.5m/s(9km/h)を超えると必ず§10違反**になる。

- 対処は `TrackingLagMath`(純ロジック)による**速度フィードフォワード**:
  遅れる量が分かっているのだから、その分だけ目標を先回りさせる。
  **平滑の強さ(k)は変えない**ので手ブレ除去性能は落ちず、定常成分だけが消える
- 先回りに使う速度は平滑してから使う。生の1フレーム差分は手ブレそのもので、
  それを先回り量にすると平滑で消したジッタを位置へ戻してしまう
- 残差は理論上 `v·dt` = **1フレームぶんの移動量**(3.6m/sで6cm)。予測を入れない限りの下限

**結果(E2E実測)**: 位置誤差 **平均1.51m → 0.05m** / **1.0m超過 97.2% → 1.1%**。
残る最大2.51mは、E2Eが意図的に作る不連続(カメラ4mテレポート・コーナー・GPS喪失慣性)によるもの。

**検証**: コンパイル0エラー / ユニット **176件** 全PASS(M2P・位置精度・連続稼働・定常遅れの
50件を追加。定常遅れは数値シミュレーションで「補正なし=v/k」「補正あり=1フレーム相当」を確認) /
**E2E 135項目 全PASS**(終了コード0・9項目追加)。
⚠ **`.mm` と実機経路はWindowsでビルド検証できない** — CIのmacOSランナー(`ios-build.yml`)、
または実機ビルドでのリンク確認が必要。C#側は「ネイティブ不在なら全て未計測/0件」で
正しく動くことをE2Eで縛ってある

### 2026-09-10 (3) — 「壁で消える」残り2原因の解消 / 走行中にアプリを終了しても記録を失わない

課題管理表の残り(要判断としていた分)を、根拠を明記したうえで既定値として入れた。
いずれも**1フィールドで元へ戻せる**ようにしてあるので、チームの判断で差し戻せる。

**検出平面によるアバターの遮蔽をやめた (「壁で消える」の残り原因)**
シーンのプレーンプレハブ `ARFeatheredOcclusionPlane` の材質 `OcclusionMaterial` は
`ColorMask 0` / `ZWrite On` = 「色は書かず深度だけ書く」。つまり**検出済みの壁・机の
向こう側にいるアバターは描画されない**。壁の手前3mに立った時点でアバターは壁の中/
向こう側に入るため、そこで消える。`ARPlaneOcclusionController` を新設し(ブートストラップが
自動生成)、平面の **Renderer だけ**を切り替える。**コライダーは残す** — 接地と断崖判定が
プレーンのコライダーを使うため、消すと床が取れなくなる。
第1期の既定はOFF(遮蔽しない): §7.7 の中央領域は「完全透過(アバターのみ)」であり、
伴走者が環境に隠れるのはペーシングという目的に反する。`OccludeAvatarBehindPlanes` で復帰可。

**前方の壁での足踏み停止(§4.2)を第1期の既定OFFにした (課題 #3 の第1期対応)**
室内では前方3m以内に必ず壁があり、停止するとユーザーが追い越してアバターが視界から消える
(2026-09-02 の記録にある主因そのもの)。第1期は陸上トラックで壁は単なる背景のため既定OFF。
**シーンには `haltOnObstacles` が保存されていない**(フィールド追加後にシーンを保存していない)
ため、C#既定値の変更がそのまま効く。`GroundSnap.HaltOnObstacles` で実行時に戻せる。
なお「障害物の回避(迂回)」は未実装のまま — 経路計画が要るので第1期のスコープ外。

**走行中にアプリを終了(スワイプ)しても記録が消えないようにした (課題 #4)**
記録は `FinishRun` でしか保存されておらず、走行中にアプリを殺すと**その走行はまるごと消えて**
いた。F-11のCSVも200行(≒2秒)毎のフラッシュなので末尾が失われていた。
- `SessionDataStore` に**中断スナップショット**を追加。背面移行のたびに現在値を
  `interrupted.json` へ上書きし、次回起動時に履歴(`run_*.json`)へ昇格させる。
  履歴一覧は `run_*.json` しか読まないので、**通常の背面移行では履歴を汚さない**。
  通常終了時は `FinishRun` がスナップショットを破棄するので昇格されない
- `RunTelemetryLogger` / `RunSessionController` に `OnApplicationPause(true)` を実装。
  iOSではスワイプ終了時に `OnDestroy`/`OnApplicationQuit` が呼ばれる保証が無い一方、
  **背面移行の Pause は必ず呼ばれる**ため、ここを保全点にした
- ※課題名「走行中のスワイプ終了の仕様変更」は「アプリのスワイプ終了」と「アプリ内の
  スワイプ操作で走行終了」の両方に読める。**データを失う方**(前者)を先に塞いだ。
  後者(終了ジェスチャの追加)が意図なら別途対応する

**デバイス接続画面を実態どおりにした (課題 #8)**
Apple Watch / AirPods の行は、タップから1秒後に「接続済み」と表示するだけの**見せかけ**
だった(接続処理は存在しない)。第1期のスコープ外(基本設計書 §1.2)であることを明示する
非対話の行に変更。ARグラスのみ実接続(USB-C外部ディスプレイ)を反映し、
「接続済み — このまま進めます」を出す。

**ハンバーガーボタン (課題 #7) は実装していない**
今回ホーム画面を入れたことで、そこから出す予定だった行き先(履歴/デバイス/使い方/安全)は
すべてホームに並んだ。**用途が重複するため要否をチームに確認したい** — 必要なら
どの画面のどこに何を出すかを決めてから入れる。

**検証**: コンパイル0エラー / ユニット **126件** 全PASS / **E2E 123項目 全PASS**(終了コード0)。
今回追加した11項目: 遮蔽の既定OFF / 実物の壁を置いて「既定では停止しない・§4.2をONにすれば
停止する・撤去で解除される」/ 中断スナップショットの保存・非汚染・昇格・距離の保持
(実測47mが復元された)。Swiftは `swiftc -parse` 21ファイル全通過

### 2026-09-10 (2) — ホーム画面の新設・オンボーディング再表示・免責の掲示 / 未使用パッケージの削除

課題管理表のうち「判断が要らない分」をまとめて処理した (#6 / #9 / #10 と付随の片付け)。

**ホームを起点にした (#10 / #9)**
これまでは「起動＝オンボーディング直行」の一本道で、結果画面の「終了」は**地図画面**へ
戻っていた。一度走り終えると最初に戻る手段が無く、今どこにいるのかも分からなくなる。
`HomeView` を新設し、走行フローの起点と終着点をここに統一した (走る / 履歴 / デバイス /
使い方 / 安全上の注意)。グラス接続状態はホームに常設 — 走る前に一番知りたい情報のため。

**オンボーディングを再表示できるようにした (#6)**
Swift側には `UserDefaults`/`@AppStorage` が**一つも無く**、進捗が何も永続化されていなかった。
`hasSeenOnboarding` / `hasAcceptedDisclaimer` を追加し、2回目以降の起動はホームへ直行、
チュートリアルはホームからいつでも読み返せる。判定は `ContentView.init` で行う —
`onAppear` で切り替えると2回目以降もオンボーディングが**一瞬見えてしまう**ため。

**免責・安全上の注意を追加**
`DisclaimerView` を新設。初回のみ同意を求め、以降はホームから閲覧できる。
⚠ **文言はドラフト**。AR越しに走る性質上、掲示内容はチーム(必要なら法務)の確認が必要。
差し替えは `notices` 配列だけで済むようにしてある。

**到達不能だったロック画面を生かした**
`LockScreenView` はどこからも遷移されない死にコードで、しかも解除先が結果画面 =
`session.end()` を呼ばずに走行を抜ける経路だった。走行画面に「画面をロック」を置き、
**画面遷移ではなくオーバーレイ**にした — 別画面へ遷移すると `UnityContainerView` が
ヒエラルキーから外れ、ARビューの貼り直しが起きる。走行は裏で継続させたい。
`AppScreen.lockScreen` は削除した。

**未使用パッケージの削除**
`com.unity.ai.inference`(Sentis) と `com.unity.ai.assistant` は参照コードがゼロだった。
manifest から削除 → 依存ごと **74 → 68 パッケージ**に減った
(2d.sprite / cloud.gltfast / dt.app-ui / nuget.newtonsoft-json が芋づるで外れる。
いずれも参照ゼロを確認済み)。起動時間 (#13) とビルドサイズに効く。

**iOS最小バージョンの不整合を解消**
Unity側 15.0 / Xcodeホスト 26.0 / 設計書「iOS 26+」とバラバラだった。
Player Settings を **26.0** に揃えた (実効値はホスト側の26.0なので挙動の変化は無い)。

**検証**: Swift `swiftc -parse` 21ファイル全通過 (型検査はCIのmacOSランナー) /
ユニット **126件** 全PASS / **E2E 112項目 全PASS**(パッケージ削除後に再実行・終了コード0)。
新規Swiftファイルは `PBXFileSystemSynchronizedRootGroup` 構成のため**自動でターゲットに入る**
(pbxproj の編集不要)

### 2026-09-10 — 壁・天井があるとアバターが消える件: 天井を「ユーザーの地面」にして断崖誤判定していた

課題管理表の「壁と天井があるとアバターが非表示になる」の調査。E2Eで**赤にできる再現**を先に作った
(床コライダー + ユーザー頭上だけの天井パッチ 4m四方 → `engine.IsHalted` が立つ = 足踏み停止)。

**原因 (実測で確定)**: 断崖判定 (`GroundSnap.IsObstacleDetected`) は「ユーザー真下の地面」と
「3m先の地面」の落差で判定するが、ユーザー真下は `Physics.Raycast` の**最初の1ヒット**を採っていた。
レイは頭上(カメラ+2m)から撃つので、天井コライダー(ARKitは天井も「水平・法線上向き」で
コライダー付きに返す。本シーンの平面プレハブ `ARFeatheredOcclusionPlane` は MeshCollider 付き・
検出モードは水平+垂直)が先にヒットし「ユーザーの地面 = 天井高」になる。3m先の天井が未検出なら
そこでは床が選ばれ、**天井 − 床 ≒ 2.5m ≥ 1.5m** が断崖として成立 → アバターが足踏み停止 →
ユーザーが追い越して視界から消える。9/7の天井修正は**接地(床の確定)**側だけで、断崖判定側の
レイには法線・高さ帯チェックが無かった。

**対応**: `CliffMath`(Unity非依存の純ロジック)を新設し、両レイの全ヒットから
「上向きの面 かつ カメラより `minCameraToFloorMeters` 以上下」のうち最も高い面を地面に選ぶ。
上限は設けない(3m先が本物の断崖なら深くてよい)。ユーザー真下が実測できなければ確定済みの床を使う。

**未解決 — 要チーム判断 (コードは触っていない)**
1. **壁で足踏み停止する仕様そのもの** (`haltOnObstacles`=既定ON、§4.2): 室内では前方3m以内の壁で
   必ず停止し、ユーザーが追い越して「消える」。第1期のトラック検証ではOFFが素直
2. **検出平面がアバターを遮蔽する**: 平面プレハブの材質 `OcclusionMaterial`(`ColorMask 0`/`ZWrite On`)は
   深度だけ書くため、検出済みの壁・机の**向こう側にいるアバターは描画されない**。壁の手前3mに
   立った時点でアバターは壁の中/向こう側 → 見えない。遮蔽を望まないなら平面プレハブを
   MeshCollider のみ(Renderer無し)のものに差し替える

**検証**: ユニット **126件** 全PASS(`CliffMathTests` 14件追加) / コンパイル0エラー /
**E2E 112項目 全PASS**(修正前は新規項目 `cliff: a ceiling above the user is not mistaken for a
cliff drop ahead` が FAIL、修正後 PASS・終了コード0)

### 2026-09-09 (3) — 初回起動が遅い件: 準備画面の追加と計測

**まず実装を確認した結果、素朴なローディング画面は動かないことが分かった。**
`UnityLauncher.launch()` は `bundle.load()` と `runEmbedded()` を**同期でメインスレッド上**で
実行し、これは走行画面の `onAppear` から呼ばれている。つまり:

- `isLoading = true` の直後に `launch()` を呼ぶと、SwiftUI が描画する隙が無く
  **ローディング画面は一度も表示されないまま**初期化が終わる
- 仮に表示できてもこの区間はメインスレッドが塞がっており、**アニメーションは動かない**。
  スピナーを置くと止まったまま回らず、「読み込み中」ではなく「ハングした」に見える

**対応**
- `UnityLauncher.prepare(then:)` を追加。`isPreparing` を publish してから
  `DispatchQueue.main.async` を挟み、**1フレーム描かせてから**初期化へ入る
- 走行画面に準備オーバーレイを追加。**スピナーは意図的に置かない**静止表示で、
  「AR環境を準備しています / 初回起動は数秒かかります」を出す。
  文言で初回である旨を伝えるので、**別途アラートを出す必要は無い**
- 起動時間を `bundle.load()` と `runEmbedded()` の内訳で計測してログへ出す。
  前者はiOSによる署名検証とページイン(アプリ側で減らす余地は小さい)、
  後者はIL2CPP初期化とシーンロード(シェーダのウォームアップ等で減らせる)。
  **どちらが支配的かで対処が変わるため、まず実測する**
- `UnityLauncher.prewarm()` を追加(走行設定画面から呼ぶ配線済み)。ただし
  **既定OFF** — `runEmbedded` がUnityのウィンドウを前面に出す構成ではちらつく
  可能性があり、実機未検証のため。有効化は `prewarmEnabled = true` の1行

**検証**: Swiftのため `swiftc -parse` はWindowsで実行できず、CIのmacOSランナーで担保。
Unity側の変更なし

### 2026-09-09 (2) — 天井・壁の棄却を「実物を置いて」検証するようにした

天井修正 (2026-09-07) のE2Eは、**肝心の分岐を一度も実行していなかった**。
エディタのシーンにはコライダーもARプレーンも無いため、候補が1つも無い状態で
「暫定床が維持される」ことしか見ておらず、既存の
`ground: no wall/ceiling was mistaken for a measured floor` も
`!HasMeasuredFloor` が自明に真になるだけだった。
**複数候補からどちらを床に選ぶか**という選択そのものが未検証だった。

- E2E中に**実際の床・天井・壁のコライダーを生成**して選択を試す4項目を追加。
  天井は法線を上向きにして置く — ARKitが床も天井も「水平・法線上向き」で返す条件を
  再現し、法線チェックだけでは弾けない状況を作る
- 結果: 天井 2.23m を無視して床 -0.27m を選択。壁も床と誤認しない
- 後片付けの順序も是正した。`Destroy` はフレーム末に効くため、先に `ResetFloor` を
  呼ぶと**まだ生きているコライダーを掴み直してラッチが残り**、後続検証が落ちる。
  コライダーの消滅を待ってから確定をやり直す(これ自体も1項目として検証)

**検証**: フルコンパイル0エラー / **E2E 109項目 全PASS** (`fail=0`・終了コード0)

### 2026-09-09 — 接地誤差 (§10) を実測できるようにした / 「浮遊感」の原因切り分け

タスク「アバターの浮遊感の対処」は「アバターが浮遊している」(天井誤認・修正済み)とは
別問題のため、推測せず実測できるようにした。

- `AvatarEngine.FootOffsetMeters` を追加 — ルート原点から**足裏**までの高さ。
  `GroundSnap` が床に合わせるのは原点なので、原点が足裏に無ければ床の推定が完璧でも
  足は浮く/沈む
- E2Eに **§10の接地誤差(上下5cm以内)そのものを測る項目**を追加。
  足裏の実位置と確定床の差を見る

**測り方を1度間違えたので記録しておく**: 最初は `SkinnedMeshRenderer.localBounds` を
ルート空間へ変換して足裏を求めたが、**`localBounds` はルートボーン空間の値であり
`renderer.transform` 空間ではない**。高さ(max−min)は平行移動の誤差が相殺されるので
正しく出る(既存の身長計測が正しかったのはこのため)が、絶対位置はずれる。
ワールドAABBで裏取りしたところ **0.796m 食い違った**ため、
ヒューマノイドの足ボーン(+くるぶし→足裏の補正)から求める方式へ変更した。

**結果**: 接地誤差は **-0.015〜-0.024m** で §10 の ±5cm 以内。
つまり**接地そのものは正常で、「浮遊感」はピボット位置では説明できない**。
残る有力候補は `FakeShadowRenderer` — 影がアバターのルートに剛体で親子付けされており、
床に固定されず**アバターと一緒に上下する**。接地の知覚は「影が地面に貼り付いていること」
から来るため、これは高さが数値上正しくても浮いて見える。

**検証**: フルコンパイル0エラー / **E2E 104項目 全PASS** (`fail=0`・終了コード0)

### 2026-09-08 (3) — `latency_m2p` が測っていないものを測っていると主張しないようにした

**発見**: F-11のCSVに100Hzで書かれる `latency_m2p` は、M2Pの実測を一切含んでいなかった。
`LatencyBenchmarkRunner` の4段はすべて合成:

| 段 | 実体 | 実際のコスト |
|---|---|---|
| ①IMU取得 | `userCamera.position` に `Random.Range` でノイズを足す | 数μs |
| ②カルマン | コメントは「~4ms相当」だが実体は**3回ループ**の浮動小数演算 | 数μs |
| ③フレーム生成 | 「`AvatarEngine.Update` は再実行しない」と明記。代数演算のみ | 数μs |
| ④送出 | `Time.deltaTime` の代用を `min(x, 16.0)` で**クランプ** | ~16ms |

合計は実質 `min(フレーム時間, 16.0)` の定数。**決定的なのは④のクランプで、
この指標は構造的に大きな違反を報告できない** — 実際のM2Pが45msでもCSVは約16msと書く。
§10の要求は20ms以内、§11.2 は「CSV解析で20msを評価する」としているので、
**測定ではなく構造によって合格する**状態だった。

コード自体のコメントは正直(`Simulate` / `would be` / `closest proxy available`)で、
足場が差し替えられないまま残っていたのが実態。問題は上の層 — 列名・HANDOVER・評価計画が
これを実測として扱っていた。

**対応**
- ④のクランプを撤去。上限があると異常が見えない
- `LatencyBenchmarkRunner.ProvidesRealMotionToPhoton`(現状 false)を追加。
  false の間は **CSVにも Swift にも `-1`(未計測)を書く**。フレーム時間での穴埋めを廃止
- `AverageTotalMs` → `AverageSyntheticTotalMs` へ改名。呼び出し側が名前で誤解しないように
- 列名 `latency_m2p` は基本設計書 §5.2 の規定なので**変更していない**。
  値を `-1` にすれば「無い」と伝わり、実測経路ができれば同じ列がそのまま埋まる
- `ARSessionManagerBridge` が合成値を「実測M2P」としてSwiftへ送っていたのを停止。
  フォールバック専用だった `_smoothedFrameMs` は死にコードになったため削除
- **Swift側の未リンク時フォールバックも是正**: 同期率78〜96%、M2P 14〜19msという
  「要求を満たしているように見える」乱数を返していた(UaaLガイド§6が warning していた当の罠が
  そのまま残っていた)。`-1` に変更し、HUDは数値ではなくダッシュを出す
- `HANDOVER.md` §4「計測基盤あり・実測は実機要」→「**未計測**」へ訂正し、
  §5に実測経路の作り方(ARKitフレーム時刻 + `CADisplayLink.targetTimestamp`)を追記

**検証**: フルコンパイル0エラー / 実機ビルド構成でも0エラー /
**E2E 103項目 全PASS** — CSVの9列目が全行 `-1` であることを検証する項目を追加(300行確認)。
Swiftは `swiftc -parse` がWindowsで動かないため未検証、CIのmacOSランナーで担保する

### 2026-09-08 (2) — コードベース精査の低優先分の後片付け

- **`ProjectSettings/ShaderGraphSettings 2〜5.asset` を削除**。4つとも正準版と内容が同一
  (差は改行コードのみ)で、Unityが読むのは `ShaderGraphSettings.asset` だけ。
  参照していたのは生成キャッシュ(`Library/PlayerDataCache/`)のみ。
  インポート衝突でUnityが作る番号付きコピーで、放置すると増え続ける
- **`PovRunnerDemoController` を `#if UNITY_EDITOR` で囲った**。
  「エディタ専用」と明記されているのに実行時アセンブリに置かれており、
  256行が iOS の実機ビルドへそのまま同梱されていた。Play Mode で AddComponent する
  都合上エディタアセンブリへは移せないため、条件コンパイルで落とす
- **`AvatarEngine.UpdatePurifiedHeading` の見出しコメントを実態へ修正**。
  「Feature #6 — GPS-only」は合体前の実装の説明で、現在の一次情報は
  `RunnerTrackingState` の**融合済み**方位 (GPS 0.65 : AR移動 0.35)。
  あわせて、融合側でも Gaze lock の不変条件が保たれる理由を明記した

**検証**: フルコンパイル0エラー / **実機ビルド構成(`UNITY_EDITOR` 未定義)でも0エラー**
— こちらでしか `#if UNITY_EDITOR` の掛け違いは検出できない。従来のコンパイル検証は
エディタ構成なので、ガードを追加しても参照切れに気づけなかった /
E2E **102項目 全PASS** (`fail=0`・終了コード0)

### 2026-09-08 — エクスポート鮮度のCI検査と、合体で陳腐化したドキュメントの是正

**CIが「古いエクスポートに対して緑になる」穴を塞いだ**

このジョブが検証しているのは「Swift/pbxproj が、あるUnity成果物とリンクできるか」。
だがタグは常に最新のReleaseを拾うだけなので、**Unity側のC#を変更してから再エクスポートを
公開し忘れると、古いフレームワークに対して緑になる**。実機で「直したはずの不具合が
直っていない」となる典型経路がこれで、実際に本リポジトリでも2世代前のエクスポートに対して
CIが緑を出し続けていた。

- `Resolve export tag` にエクスポート鮮度の検査を追加。タグのコミットと `HEAD` の間で
  `Assets/` `ProjectSettings/` `Packages/` に差分があれば警告し、未反映のファイルを列挙する
- **失敗にはしない** — Swiftだけの変更なら古いエクスポートでもリンク検証は有効。
  ただし「何に対して緑なのか」は必ず見えるようにする
- 浅いclone(depth=1)のままでも判定できるよう、比較対象のコミットだけを
  `git fetch --no-tags --depth=1` で取り寄せる。`git diff` は2つのツリーさえあれば
  計算できるので、履歴全体(約1.3GB)を引く `fetch-depth: 0` は不要

**合体で事実と食い違ったドキュメントの是正**

- `Docs/BUILD_ON_BORROWED_MAC.md` 手順3 — **UnityFramework の Embed & Sign は不要になった**
  (`AR_Runner_UI.xcodeproj` にリンク設定と Embed Frameworks フェーズが commit 済み)。
  残る手作業だった `Data` の Target Membership も `tools/relink-unity-export.sh` に置換。
  「直したはずの不具合が実機で直っていない」を失敗表へ追加
- `Docs/UNITY_AS_A_LIBRARY.md` / `.ja.md` §9 — 「CIでは `canImport(UnityFramework)` が
  false なので未検証」という記述は**もう事実ではない**。ビルドログでリンク行に
  `-framework UnityFramework` が立っていることを確認済みなので、記述を実態へ合わせ、
  あわせてエクスポート鮮度検査の知見を追記した
- `tools/relink-unity-export.sh` の完了メッセージから、不要になった Embed & Sign の案内を削除

**再エクスポートを公開**: `unity-export-d924b889`(天井修正・CSVロガー・合体分すべてを含む)。
公開前に `preloadedAssets` が空になる既知の罠が**再発したので復元済み**。
`relink-unity-export.sh` も適用済みなので、展開後のXcode手作業は不要

### 2026-09-07 (3) — 天井を床と誤認する不具合の修正 (F-05)

**実機で報告された症状**: 室内でアバターが浮遊し、視界から消える。壁でも同様。

**原因**: ARKitの `ARPlaneAnchor.alignment` は `.horizontal` / `.vertical` しか区別せず、
**床と天井はどちらも「水平」で法線が上向きに揃えて返る**。上下の区別は
`classification`(.floor / .ceiling / .table)にしか無い。
そのため既存の法線チェック(`Dot(normal, up) >= 0.7`)は天井を通してしまい、
その後の「上向きの面のうち**最も高いもの**を床にする」ロジックで
**室内では天井が必ず勝つ**。アバターは天井高へ跳ね上がり視界から消えていた。
壁も、平面メッシュの縁を拾うと同じ経路で高い候補になりうる。

**対応 — 幾何的事実を制約として課す**
- `GroundFloorTracker.IsPlausibleFloorCandidate` を追加(Unity非依存の純ロジック)。
  床候補は**カメラから 0.5m〜3.0m 下**にあること。プラットフォームの分類に
  依存しないので、ARKitの仕様変更にも影響されない
- `GroundSnap` の**3経路すべて**(コライダー / `PlaneWithinPolygon` /
  `PlaneWithinInfinity`)にこの高さ帯を適用。特に無限延長は、天井を床一面に
  広げてしまうため適用が必須だった
- 高さ帯は `minCameraToFloorMeters` / `maxCameraToFloorMeters` で実機調整可能

**対応 — 天井を掴んでしまった状態からの自己回復**
- `GroundFloorTracker.InvalidateIfAboveCamera` を追加。ラッチは本来解除しない設計
  だが、天井を掴むとアバターは再起動するまで戻らない。
  **「床がカメラより上」という物理的にありえない条件だけ**を解除トリガーにした。
  端末を頭上へ掲げても床は下のままなので誤発火しない(机の高さでは解除しない —
  曖昧な条件で解除するとラッチの意味が消える)

**検証**: フルコンパイル0エラー / ユニット**113件**全PASS(天井・机・段差・階下・
自己回復の11件を追加) / **E2E 102項目 全PASS**(`fail=0`・終了コード0)。
E2Eには「床は常にカメラより下」「カメラが床より下へ来たら破棄して掴み直す」の
3項目を追加。比較対象を XR Origin の root ではなく**実カメラ**にしている —
rig内でカメラには高さオフセット(実測0.93m)があり、rootで測ると判定がずれる

### 2026-09-07 (2) — エクスポート後の再リンクを自動化

`ios/UnityExport/` はエクスポートのたびに丸ごと作り直される生成物のため、
Xcode上で手作業した設定は毎回消える。中でも `Data` フォルダの Target Membership は
既定で **Unity-iPhone**(Unity単体アプリのターゲット)に付いており、UaaLでは
**UnityFramework** へ付け替えないとホストアプリのリンクが undefined symbols で落ちる。
毎回クリックし直す運用は忘れやすく、症状(リンクエラー)からは原因が分かりにくい。

- [`tools/relink-unity-export.sh`](tools/relink-unity-export.sh) を追加。
  pbxproj上で `Data` を UnityFramework の Resources フェーズへ移す
- UUIDはハードコードせず**ターゲット名から解決**する。同名のPBXGroupが同じコメントを
  持つため、`isa = PBXNativeTarget` を確認するまで確定しない
- **冪等**: 両フェーズから一旦外してから付け直すので、何度実行しても結果は同じ

なお、もう一方の手作業だった **UnityFramework の Embed & Sign** は、
kyainna との合体で pbxproj にcommit済みとなったため不要になった(2026-09-05 のエントリ)。
残る手作業はこのスクリプトが処理する Target Membership のみ。

**検証**: 現行エクスポートに対して実行し、`Data in Resources` が Unity-iPhone の
Resources フェーズから UnityFramework のフェーズへ1件だけ移動することを差分で確認 /
2回目の実行が無変更(冪等)であることを確認

### 2026-09-07 — CSVロガーの書き込み経路を是正(コードベース精査の中優先分)

**問題**: `Flush()` が200行ごとに `File.AppendAllText` を呼んでいた。これは毎回
**open → write → close** を行い、さらに `_buffer.ToString()` で24KB前後の一時文字列を
確保する。60分連続稼働(§10)では約1,800回の開閉と数十MBのGCになり、
M2P 20ms(§10)のフレーム予算を脅かす。メインスレッドで走る点も含めて割に合わない。

**さらに悪かった点**: 書き込みに失敗しても `catch` してログを出すだけで
**バッファを捨てていた**。PoCの成果物であるCSVが黙って欠ける状態だった。

**対応**
- 走行中は `StreamWriter` を開いたままにし、`Flush()` では `StringBuilder` を
  直接 `Write` して `Flush()` するだけにした。**耐久性は従来と同じ**
  (200行ごとにOSへ確実に渡すため、強制終了時の損失範囲は変わらない)
- 書き出せなかった行数を `DroppedRowCount` として保持し、終了ログで必ず報告する。
  0以外ならそのCSVは不完全であると分かる
- `StopLogging` / `ResetSession` / `OnDestroy` でハンドルを確実に閉じる
- 検証時の生成物 `e2e.log` / `export.log` を `.gitignore` へ追加

**検証**: フルコンパイル0エラー / **E2E 99項目 全PASS**(`fail=0`・終了コード0)

### 2026-09-06 — 合体で混入したローカル署名設定の除去と再発防止

コードベース精査で検出。`f67c4886` に `tools/prepare-free-signing.sh` の
**実行結果がそのままコミットされていた**。引数にはドキュメントの例文
`com.yourname.pacesetter` がそのまま使われていた。

**何が壊れていたか**(いずれも `d515120b` の値へ復元済み)

| 設定 | 混入後 | 復元 |
|---|---|---|
| `PRODUCT_BUNDLE_IDENTIFIER` | `com.yourname.pacesetter` | `com.pacesetterUI` |
| `DEVELOPMENT_TEAM`(プロジェクト) | `""` | `2A8ULHF589` |
| HealthKit entitlement | 削除済み | 復元 |

**なぜ重大か**: Bundle IDが変わるとiOSは別アプリとして扱う。それまでの実機ビルドが
`Documents/RunLogs/` に貯めた **CSVログ(PoCの成果物)へ新しいアプリからアクセスできない**。
加えてHealthKitのentitlementが無いため、`HeartRateMonitor` /
`HealthKitWorkoutSaver` のコードが残ったまま**黙って機能しない**状態になっていた。
entitlementsファイル内の復旧手順コメント(`git checkout -- ios/AR_Runner_UI`)も、
コミットされた時点で「削除済みの版を復元する」誤った案内に変わっていた。

**再発防止**(事故の直接原因は「ドキュメントの例をそのまま貼れたこと」)

1. `prepare-free-signing.sh` が `yourname` / `example` / `<>` / 既定値 `com.pacesetterUI` を
   **プレースホルダとして拒否**する
2. 同スクリプトが、対象ファイルに未コミット変更(staged含む)があれば**多重実行を拒否**する
   — 重ねて実行すると元の値が失われ `git checkout` で戻せなくなるため
3. 完了時に「**コミットしないこと**」を枠付きで警告し、戻すコマンドを提示する
4. **CIに混入検知を追加**。Bundle IDのプレースホルダ・空の`DEVELOPMENT_TEAM`・
   HealthKit欠落のいずれかで、高価なビルドの前に数秒で落ちる
5. `Docs/BUILD_ON_BORROWED_MAC.md` の例を `com.<あなたのID>.pacesetter` へ変更し、
   コミット禁止とCSVログを失う理由を明記

**検証**: 復元後の署名設定が `d515120b` と完全一致することを差分で確認 /
UnityFrameworkのリンク設定(合体の成果)が無傷であることを確認 /
新ガードを事故当時の状態に対して実行し3項目すべて検知することを確認 /
スクリプトの3つの拒否経路を実行確認。C#変更なしのためE2Eは再実行していない。

### 2026-09-05 — kyainna/AR-pace-setter-unity との合体

分岐点 `d515120b` から並行開発されていた2本の履歴をマージ。共通の祖先を持つため
`--allow-unrelated-histories` は不要で、衝突は5ファイルのみだった。

**取り込んだもの(kyainna側)**
- POVランナー追跡基盤(`RunnerTrackingState` / `RunnerTrackingMath` / `PaceSynchronicityMath`)。
  GPS方位とARKitのVisual-Inertial移動を1.5秒窓で融合し、シンクロ率を
  「アバターの3m先行」から切り離して目標ペース対実測で算出する
- ARゴールライン・ゴール演出(`GoalLineController` / `GoalLineMath`)
- `Tools → AR Pacesetter → POV Demo` の自動60m走デモ(`PovRunnerDemoMenu`)
- 開始演出の音源と`3 → 2 → 1 → START!`の同期
- **`AR_Runner_UI.xcodeproj` への UnityFramework リンクのcommit化**。
  これまでXcodeで毎回手作業していた Embed & Sign が不要になる

**衝突の解消方針**
- `ARVisionSystemsBootstrap` / `ARSessionManagerBridge` / `ARVision.UnitTests.csproj` — 双方とも追加のみ。両方採用
- `E2EScenarioBehaviour` — 相手が前倒しした開始カウントダウン検証と、
  こちらの実測身長チェックを併存させ、**重複したカウントダウン検証1件のみ削除**
- `README.md` — 双方が `(3)` から独立採番したため `2026-09-02 (4)` が衝突。
  相手側を `(4-b)` へ改番して時系列順に統合

**検証**: フルコンパイル0エラー(Assembly-CSharp 53本 + Editor 7本) /
ユニット**102件**全PASS(GoalLineMath・PaceSynchronicityMath・RunnerTrackingMath の22件が加わった) /
**E2E 99項目 全PASS**(pass=99 fail=0、終了コード0)。
Swiftの `swiftc -parse` はWindowsでは実行できないため未検証 — CIのmacOSランナーで担保する

### 2026-09-04 — UaaLワークスペーススキームの復旧

- `ios/ARRunner.xcworkspace` に共有の `AR_Runner_UI` スキームを配置。SwiftUIホストと `UnityFramework` を同一スキームでビルド・実機起動できるようにした

### 2026-09-04 — POVランナー追跡基盤・自動デモ

- ユーザーの3Dモデルは描画せず、`RunnerTrackingState`へXR Camera位置、CoreLocation距離/速度/精度、GPS方位、心拍を集約
- GPS緯度経度の進行方向をARワールドへ較正し、ARKitのVisual-Inertial移動と1.5秒窓で融合。`AvatarEngine`は融合済み方位を一次情報として使用
- シンクロ率を意図的な「アバター3m先行距離」から切り離し、目標ペース対実測ペースと累積距離偏差(10mで0%)で算出
- CoreLocationの新規fix/速度有効性を明示し、キャッシュ再送・精度20m超のfix・GPS未取得時の設定ペースが実測として扱われる問題を修正
- `StartSession`は走行を即時加算せず、`3 → 2 → 1 → START!`完了を正式な計測開始境界に変更。カウント中の移動をGPS距離ベースラインから除外し、時計・シンクロ率・CSV・VFXもSTART後に開始
- `Tools → AR Pacesetter → POV Demo → Start Automatic 60m Run`で、ユーザーモデル無しの60m走行を自動再現可能
- 自動デモの`StartSession` JSON生成で末尾の数値書式が文字列`F2`になるUnityランタイム互換問題を修正し、Play開始直後でも設定パネルを再生成せず確実にカウントダウンへ進むよう改善
- 現在のXREAL連携は外部ディスプレイ出力まで。XREAL固有head-pose/IMU入力は未統合であり、現段階の追跡姿勢はiPhone ARKit/XR Camera由来
- 検証: Unity C#コンパイル0エラー、純C#ロジック15チェック、Swift全ファイル構文解析、Play Mode E2E **86/86 PASS**

### 2026-09-04 — スタート演出の視認性・音源更新

- 提供されたレース開始音源へ差し替え、`3 → 2 → 1 → START!`を音と同じ1秒間隔へ同期
- カウント文字へフィット制御、影、アクセントリング、ポップアニメーションを追加し、短い開始演出中は常にユーザー正面へ表示
- 移動方位が未確定の開始時だけカメラ正面を初期アンカーに使い、アバターが背後へ出る問題を修正。移動開始後は従来どおり1.5秒の移動ベクトルのみで方位更新
- ゴールゲートへ出現アニメーション、シアンの輪郭・ポールキャップ、色変化する紙吹雪を追加し、暗いAR背景でも判別しやすく改善

### 2026-09-03 — ゴール演出（ゲームスタイル）

- 参考画像に合わせ、上下の黒白チェック柄と円柱ポールを持つフィニッシュゲートへ変更
- ゴール時にワールド空間の「CONGRATULATIONS!」バウンス表示と紙吹雪VFXを再生
- 提供された2種類のMP3をResourcesから読み込み、ゴールごとにランダム再生（読込失敗時は従来音へフォールバック）
- TMP文字の実寸をゲート幅へ正規化し、祝い文字が視界全体を覆う問題を修正。エディタ用に「残り5m」再現メニューも追加

### 2026-09-02 (8) — アバターが実物より大きい問題の修正(実測ベースの身長スケール)

実機で「アバターが実寸より大きい」報告への対応。**計測して確認できた**:
モデルは175cm指定でも実際には **1.88m** で描画されていた(約7%大)。

- 原因: `localScale = 指定cm / 175` という固定倍率で、
  **「モデルはスケール1のとき正確に175cmである」という未検証の前提**に依存していた。
  Swiftは常に175cmを送るのでスケールは常に1.0となり、モデルの素の大きさがそのまま出る。
  FBXの単位やインポート設定(`useFileScale`)次第でずれるが、誰も気づけない構造だった
- 対応: `AvatarScale.cs` 新規(Unity非依存の純ロジック)。**実測した素の身長から必要な倍率を
  逆算**する。モデルを差し替えてもインポート設定が変わっても指定身長どおりに表示される
- **スケールはモデル側のTransformへ適用**する。ルートの`localScale`は
  `AvatarVFXController`が起動/消滅演出で動かしており、身長を混ぜると取り合いになる
- **計測はポーズと親スケールに非依存**: ワールドの`Renderer.bounds`ではなく
  オーサリング値の`localBounds`をモデル空間へ変換して測る。
  ワールドboundsは走行ポーズで縮み、かつVFXの起動演出(0.15→1.0)を含むため、
  最初の実装はそれを打ち消す方向に誤補正していた(E2Eが検出)

**検証**: フルコンパイル0エラー / ユニット**80件**(AvatarScale 11件を追加) /
**E2E 87項目 全PASS**。実機と同じモデルで公称身長が1.75mになることを確認し、
再適用しても1.75mのまま(冪等)であることも確認

### 2026-09-02 (7) — 検出済み平面の「延長」で検出範囲外でも接地を維持

実機で「LiDARが検出した床の範囲から出るとアバターが消える」報告への対応。

- 原因: ARレイキャストが `TrackableType.PlaneWithinPolygon` のみを使っており、
  **検出済み平面のポリゴン内**でしか地面を拾えなかった。歩いた範囲の外へ出ると
  実測が途切れる(LiDAR/平面検出は歩いた場所しか地面を作らない)
- 対応: `PlaneWithinInfinity` によるフォールバックを追加。**検出済み平面を境界の外まで
  延長**して判定する = ソフト的に床を伸ばす。実測が完全に無くなっても
  `GroundFloorTracker` が確定床を保持するので、二段構えで接地が途切れない
- **机などを誤って床にしない工夫**: 延長時に「最も高い面」を採ると机の平面が無限に
  延長されてフロア全体が机の高さになる。確定済みの床に**最も近い**候補を選び、
  `extendedFloorToleranceMeters`(既定0.5m)を超える面は「床の続き」ではないとみなす
- **障害物停止のON/OFFを追加**(`haltOnObstacles`、既定ON): 陸上トラックのように
  壁が単なる背景の環境ではOFFにすると、前方の壁で足踏み停止せず素直に走り続ける。
  接地判定には影響しない

**E2Eのテスト不備も修正**: 追加した検証でカメラを1フレームで25m瞬間移動させており、
アンカー補間が追随できずに後続のコーナー判定の初期状態まで壊していた
(コーナーのフレーク再発)。実走と同じく連続的に前進させる形へ修正

**検証**: フルコンパイル0エラー / **E2E 85項目 全PASS**
(検出範囲外を歩いても床が -1.20 のまま保持され、アバターが前方2.8mに留まることを確認)

### 2026-09-02 (6) — 胸マウント運用への対応(光学シースルー対応・想定保持高)

第1期は「iPhoneを胸にマウント + グラスは表示のみ」で進める方針が確定したことによる対応。
XREALのSDKはAndroid専用でiOSからは頭部姿勢を取得できないため、空間トラッキングは
引き続きiPhoneのARKitが担う。したがって**端末は世界を見ている必要があり**、
ポケット運用は不可(公式ドキュメントで確認済み)。

- **想定保持高を1.2mへ**(`GroundSnap.assumedCameraHeightMeters`)。従来の1.5mは手持ち・目線高
  想定で、胸マウントだと実測フロアを掴むまでの数秒間アバターが約30cm沈んで見えていた。
  ARプレーンを掴めば実測値が優先されるため、効くのは走行開始直後のみ
- **`ARPassthroughController.cs` 新規**: 光学シースルーのグラスへ出す間はカメラ映像を描かない。
  現実の上に「現実の動画」を重ねると二重像になり全体が濁るため、背景は黒(=グラスでは透過)。
  `ConnectXREAL` で無効化し `DisconnectXREAL` で復帰する。**カメラのトラッキング自体は
  常時動作**(消すのは表示だけ)。iPhone表示中はビデオシースルーのため有効のまま

**検証**: フルコンパイル0エラー / **E2E 83項目 全PASS**
(パススルー4項目を追加。暫定床が -1.200 になることをログで確認)

### 2026-09-02 (5) — 壁でアバターが消える不具合の修正(F-05 / §4.2)

実機(屋内)で「垂直な壁の近くでアバターが消える」報告への対応。原因は3つ:

1. **前方に地面が「見つからない」ことを断崖と誤判定していた**(主因)
   ARKitの平面検出はまばらで、平坦な床でも3m先が未検出のことが普通にある。
   それを断崖として停止させていたため、屋内では未検出域のたびにアバターが足踏みを始め、
   ユーザーが追い越して視界から消えていた。**断崖は実測された落差でのみ判定**するよう変更
2. **壁を床と誤認して跳ね上がる経路があった**
   ARKitは垂直平面もコライダー付きで生成するため、真下へのレイが壁を拾うと
   「最も高い地面」として採用され、アバターが壁の高さへ飛んでいた。
   **上向きの面(法線·up ≥ 0.7)のみを地面として採用**するよう変更。ARプレーン側も同様
3. **床のコライダーが障害物と誤判定され得た**
   高さ1.5m以上という条件だけで判定していたため、大きな水平面も障害物になり得た。
   **ほぼ垂直な面のみ**を壁とみなす。開始位置がコライダー内部で法線が零になるケースも除外

**併せて**: 停止解除時にペーシングのアンカーを取り直すようにした。停止中はアンカーが
更新されないため、置き去りにされたアバターが古い位置から復帰して視界に戻るのが遅かった

**検証**: フルコンパイル0エラー / **E2E 79項目 全PASS**
(停止中にユーザーが4m追い越す状況を作り、解除後にアバターが前方2.8mへ復帰することを追加検証)

### 2026-09-02 (4) — HUDの所有者を表示面で切り替える(発表用にSwiftUIを前面へ)

- HUDの所有者を**表示面ひとつで決める**方式にした。二重描画は依然として起こさない:
  - **iPhone表示中** = SwiftUI側のHUD(手に持って正面から見る画面に適した意匠。発表向け)
  - **グラス出力中** = UnityのF-07 HUD(周辺視野レイアウトはグラス用の設計)
- Unity側は `StartSession` に追加した `hideUnityHud` で切り替える。**開始時に確定させる**ため
  一瞬の二重表示が起きない。未送信(既定)ならUnityが描くので、エディタ・E2Eは従来どおり
- Swift側は `ExternalDisplayManager.isGlassesConnected` を基準に所有者を決める。
  グラス出力中は前コミットの操作面(経過時間の大表示+全幅の終了ボタン)を継続

**検証**: フルコンパイル0エラー / Swift構文PASS / **E2E 77項目 全PASS**
(所有権の3項目を追加: 未送信時はUnityが所有 / 非表示に切り替わる / 復帰する)
### 2026-09-02 (4-b) — ARゴールライン (kyainnaブランチで並行開発)

- 目標距離の残り25mで、白×シアンのチェック柄ゴールラインとゲートをAR空間へ表示
- 純化済み進行方向と正規距離から終点を推定し、残り8mでワールド座標へ固定して視線揺れを抑制
- ゴール到達時は2.5秒間表示を残し、自動終了・再走行・手動終了と同期
- Prefabやシーン配線は不要（`GoalLineController`をBootstrapが実行時生成）

### 2026-09-02 (3) — 二重HUDの解消とiPhoneの操作面化(監査M1)

**二重HUDの解消**

- SwiftUI側とUnity側(F-07)が**同じ統計を二重に描画**していた。グラス未接続時は
  UnityのARビューがiPhoneに表示されるため、Unity製HUDとSwiftUI製HUDが同一画面に重なる
- 実際にUnityが描画している間は統計をUnity側HUDに一本化し、SwiftUI側は出さない。
  UnityFramework未リンク(シミュレータ/UI単体開発)のときだけ従来どおりSwiftUIが担当する

**グラス出力中のiPhoneを操作面へ**

- 走行中の端末は腕・ポケットにあり読めないため、統計を並べても意味がない。
  グラス出力中は「経過時間の大表示 + 全幅の終了ボタン(高さ88pt)」に切り替える
- 従来の終了ボタンは右上の42ptの丸で、走行中にグラスを着けたまま押すのは現実的でなかった。
  グラス未接続時は従来のレイアウトのまま

**検証**: Swift構文PASS / 波括弧の対応確認。C#は未変更のため
E2E 74項目・ユニット70件は直前の結果(全PASS)がそのまま有効。

### 2026-09-02 (2) — F-07 周辺視野レイアウトの是正 と 開始カウントダウンのAR表示

**F-07 レイアウトがシーン上で設計書と一致していなかった**

実配置を調べたところ、必須3項目がいずれも規定のゾーンに無かった:

| 要素 | 実際の配置 | F-07の規定 |
|---|---|---|
| `Text_Time` | 右上 | 左上 |
| `Text_Distance` | **左下** | 左上 |
| `Text_Pace` | **右下** | 右上 |
| Sync / Fatigue / Grade / Pitch | 右下に4段積み | 表示しない |
| `Text_Notif` | 右下(`Text_Pitch`と**同座標で重なり**) | — |

- 補助表示5件(心拍・ピッチ・シンクロ率・疲労・グレード)を非表示にし、中央を空けた。
  **値の算出自体は継続**する(アバターのバイタル警告とリザルト集計が依存しているため)。
  これらはリザルト画面に元から出ている
- 残る3項目を規定ゾーンへ再配置。スプリット通知は重なりを避けて上部中央へ退避
  (下部はF-10の警告専用ゾーンのため使わない)
- **シーンを書き換えず実行時に適用**。`peripheralModeOnly` をOFFにすれば元の配置に戻り、
  デバッグ時は全項目を見られる

**開始カウントダウンのAR表示(新規 `CountdownDisplay.cs`)**

- 音のカウントダウン(`RunAudioEngine.PlayStartSignal` — 0.6秒間隔のビープ3回+GO)は
  既にあったが視覚表示が無かった。**ワールド空間の実体テキスト**(TextMeshPro 3D)として
  ユーザー前方2.2mに出す。HUDオーバーレイではないため、グラス越しに
  「その場に浮かんでいる」ように見える
- 位置はカウント開始時に固定し向きだけ追従(頭に完全追従させると空間に置かれた感じが失われる)。
  音と同じ0.6秒刻みで 3→2→1→GO。実行時生成でアセット・シーン配線とも不要。再走行にも対応

**併せて修正: 装飾が初期化を道連れにしていた不具合**

- 前コミットで追加した安全警告ラベルの生成中、`ApplyOutline` が TMP 内部の
  `SetOutlineThickness` で `NullReferenceException` を投げ、**`Start()` が中断**していた。
  結果、F-07レイアウト適用と `visualsEngine` の自動解決が丸ごと実行されていなかった
- アウトラインは装飾であり初期化を止めてはならないため try/catch で握り、
  併せて重要な初期化を装飾より前に並べ替えた(多重防御)
- **E2Eが検出**: レイアウト系4項目がFAILし、ログのスタックトレースから原因を特定した

**検証**: フルコンパイル0エラー / ユニット70件 / **E2E 74項目 全PASS・未処理例外0**

### 2026-09-02 — F-07 現在ペース表示 と F-10 安全警告(実機初走行のフィードバック反映)

初めて実機で走行できたことで判明した、**HUDが走行中のフィードバックになっていない**
問題への対応。実機では屋内テスト中にGPSロストでアバターが消えたが、
理由が何も表示されず不安だけが残る状態だった。

**F-07 右上「現在ペース」(遅れ=赤 / 維持=緑)**

- HUDは `Target 5:00/km` と**目標ペース(=自分で設定した定数)**を出しており、
  走っている間ずっと何のフィードバックにもなっていなかった。設計書F-07が求めるのは
  **現在**ペースと、その色分け(遅れ=赤・維持=緑)
- `PaceHudDisplay.cs` 新規(Unity非依存の純ロジック): 速度→ペース換算・遅延判定
  (目標比5%超の遅れで赤)・`M'SS"/km` 整形。ユニットテスト18件で境界と
  桁上がり(4'60"にならないこと)を検証
- ペース源は**実測優先**: Swiftが`UpdateMetrics`で送っていた`paceKmH`は
  ブリッジで**破棄されていた**ため受け取って公開し(5秒で失効)、
  無い場合はUnity側のカメラ移動量を時定数3秒で平滑化した速度へフォールバック
- 停止中・実測なしは赤にせず中立色で `--'--"/km`

**F-10 HUD下部の安全警告**

- 設計書の文言そのまま「GPS信号を探索中：安全のため減速してください」を
  **赤字でHUD下部へ表示**。従来は完全に未実装で、アバターが理由も分からず消えていた
- 表示は**GPSロスト中かつ走行中のみ**。F-07の「下部=警告時のみ」に従い平常時は空
- 実行時生成(シーン配線不要)。**首振り抑制のフェードとバッテリー点滅の色変更からは
  意図的に除外** — 安全上の警告が横を向いた瞬間に薄くなったり黄色くなっては困るため

**検証**: フルコンパイル0エラー / ユニット**70件**(PaceHudDisplay 18件を追加) /
**E2E 67項目 全PASS**。E2Eは書式の変化だけでなく、走行中に実ペース値が出ること・
目標維持中に緑判定になること・ロスト中に警告が出て復帰で消えることまで検証している

### 2026-09-01 — コードベース監査の指摘対応(C1/C2/H2〜H6/M3)

**C1 実機クラッシュの修正(最優先)**

- `HealthKitWorkoutSaver` は毎回の`SessionEnded`で**書き込み**許可を要求するが、
  `NSHealthUpdateUsageDescription` がビルド設定に存在しなかった。iOSはこのキー無しで
  share許可を要求したプロセスを**強制終了する**ため、**走行を終えるたびに結果表示の直前で落ちていた**。
  両ビルド構成へキーを追加(entitlementとコードは元から正しい)

**C2 GPSロスト判定が実機で成立しない問題の修正**

- Swiftの1Hzタイマーが `LocationTracker` の**キャッシュ済みfixを毎秒再送**しており、Unity側の
  `ReportGpsUpdate` が呼ばれるたびに更新時刻をリセットしていた。このため設計書§8.1の
  **「1.5秒途絶」判定が原理的に成立しない**状態だった。実際にGPSが切れると`didUpdateLocations`が
  止まり精度値も最後の良好値のまま固まるので、10m判定も発火しない = **F-09/F-10が実機で完全に不動作**
- `LocationTracker.latestFixDate`(CoreLocationの発行時刻)を追加し、**前回送信と異なるfixのときだけ**
  測位3値を添付するよう変更。同一fixのときは`gpsAccuracy`を送らない(=無効)ため、Unityは
  更新時刻を進めず、実際の途絶を正しく検知できる

**M3 バックグラウンドでUnityへの供給が途切れる問題**

- メトリクス送出を`LocationTracker.onNewFix`からも駆動。画面ロックでタイマーが止まっても
  CoreLocationは動き続けるため、Unityへの供給とCSVのGPS列が途切れない

**H2〜H4 捏造データの排除**

- **心拍**: 未取得時の `Int.random(in: 138...152)` / `(138...148)` を全廃。実測が無ければ0=不明として
  送り、HUDは "--" を表示する(従来は仮の心拍がUnityのバイタル警告判定にも流れていた)
- **距離**: GPS未取得時の推定(`paceKmH/3600`)を**表示専用**に分離。Unityへ送るのは実測のみとし、
  ゴール判定とHealthKitへ推定値が混入しないようにした。推定表示中はHUDに「推定」を出す
- **経過時間**: タイマーの発火回数を数える方式(`elapsedSeconds += 1`)から**壁時計基準**へ変更。
  バックグラウンドやタイマー合体で過少カウントし、Unity側(`_runStartUtc`)と食い違っていた

**H5 F-11 CSVのIMU列を実測化**

- iOSの`Input.gyro`はCoreMotionが実体なので、`Input.gyro.userAcceleration`を**100Hzで直接取得**し
  m/s²へ換算して`imu_accel_x/y/z`へ供給。UnitySendMessageで毎秒100件のJSONを流す必要がなく、
  Swift側の配線も不要。優先順位は Swift供給 > 端末IMU > カメラ速度差分の近似で、
  供給元は`RunTelemetryLogger.ImuSource`から判別できる

**H6 アバターが接地せず浮き上がる不具合の修正**

- 実測フロア(コライダー/ARプレーン)が無い間、`GetCurrentGroundLevel`が
  `userCamera.position.y - 1.5f` を**毎フレーム再計算**していたため、「床」が頭・端末の上下動に
  追従してアバターが一緒に浮き上がっていた(走行開始前から発生)
- `GroundFloorTracker.cs` 新規(Unity非依存の純ロジック): 床を**1回だけ確定して保持**し、実測が
  来ればそちらを優先、実測が途切れても直前の床を維持する。ユニットテスト12件で
  「カメラが動いても床が追従しない」ことを含めて検証
- 併せて床の由来(`Measured`/`Provisional`)をログ出力。実測フロアを掴むまで描画を抑止する
  `hideUntilMeasuredFloor` も追加(既定OFF — エディタ/E2Eには実測フロアが無いため)

**E2Eのフレーク修正**

- コーナー追従シナリオが`Time.deltaTime`(timeScale=3で増幅)をそのまま角度前進に使っており、
  フレームヒッチ時にカメラが円弧を数mテレポートしていた。実走では起こらない入力でアンカー補間が
  追随できず、**同一コードでPASS/FAILが揺れていた**(min lead 1.4m ⇔ 0.1m)。1歩相当(50ms)に制限

**C3 iOSエクスポートが失敗し続けていた問題(追加検出)**

- `Build → Export iOS` を実行したところ **`Microphone class is used but Microphone Usage Description is
  empty in Player Settings.` で失敗**していた。`RunAudioEngine`が環境適応音響でマイクを使うため、
  Unity側Player Settingsの使用目的文が必須(Swiftアプリの`INFOPLIST_KEY_*`とは別物)。
  Microphone/Location/Bluetooth の3件を設定し、**エクスポート成功を確認**
  (`ios/UnityExport/Unity-iPhone.xcodeproj` 生成)。`ios/UnityExport/`が空だった原因はこれ
- **失敗が検知できなかった原因も修正**: エクスポート失敗時に`Debug.LogError`だけを出していたため
  `-quit`が**終了コード0**を返しており、CIもシェルも失敗に気づけなかった。バッチモードでは
  `EditorApplication.Exit(1)`を返すよう変更
- 残るC3のMac作業(UnityFrameworkのEmbed & Sign / DataフォルダのTarget Membership)は未実施

**ビルド手順の訂正(README §5)**

- ②の初回手順に **`Data` フォルダの Target Membership 変更が抜けていた**(SWIFT_INTEGRATION.md ②-3 には
  記載済み)。抜けたままだとリンクが通らないため追記
- ①の前提条件(Unityバージョン・iOS Build Supportモジュール・**Player Settingsの使用目的文**・
  `preloadedAssets`の確認)を明記。従来READMEには前提が一切書かれておらず、実際にこれが原因で
  エクスポートが失敗し続けていた
- ②に**Macの所有は必須でない**旨を追記(公開リポジトリのためGitHub ActionsのmacOSランナーが無料。
  Windowsで①→CIで`xcodebuild`のみ、が最短)
- ②未実施時に「動いているように見えるがUnityに繋がっていない」状態になることを警告として明記
- ※E2Eの「終了コード 0=全PASS / 1=FAILあり」の記載は**実測で正しいことを確認**(失敗時 exit=1)

**検証**: フルコンパイル0エラー / ユニット**52件**(GroundFloorTracker 12件を追加) /
Swift構文PASS / **E2E 60項目を3回連続で全PASS**(コーナー判定は3回とも min 1.4m・max 1.8m で一致し、
フレーク解消を確認)。C3(UnityFrameworkのEmbed & Sign)はMac作業のため未実施 — 完了するまで
Swift側は`#if canImport(UnityFramework)`の偽実装で動作する点に注意

### 2026-08-31 — ドキュメント同期: 未配線コンポーネントの記録＋ビルド/デプロイ手順の更新

- **UI配線の棚卸しで、`SafetyAndSystemController` が実行時に一度も生成されないことを確認**（scene/prefab/asset のどこにもGUID `ee3904c3…` が無く、`ARVisionSystemsBootstrap` の `Ensure<>` にも `AddComponent` 呼び出しにも不在）。
  TTC赤フラッシュ+警告音+振動・最小HUDパネル・低バッテリー退避が動作せず、`UnityBridge.swift` が購読する `LowBattery` イベントも唯一の送出元がここなので発火し得ない
- HANDOVER.md が本機能の検証を「エディタ(Tキー)」と記載していたが**事実と異なる**ため「未配線 — 実行時に存在しない」へ訂正。README のショートカット表からもTキーを無効表記へ、スクリプト一覧・TTC数式節にも注記
- 有効化を保留した理由を HANDOVER.md §5 / CLAUDE.md §差分8 に明記: (a) 障害物の検知ソースが無い（シーンにコライダーが1つも無く、地図/LiDAR連携も未接続） (b) **非検出時にTTCを`ttcScanRange`(8m)で計算する誤り**があり、前方に何も無くても閉速度 5.33m/s(19.2km/h) 超で警告が成立しループ警告音と振動が鳴り続ける。第1期スコープ(F-01〜F-11)外のため、この2点を解消し実機検証できるまで意図的に休眠のままとする
**ビルド/デプロイ手順の追従**（実装に対して古くなっていた箇所を修正）

- **ブリッジ契約の欠落を補完**（SWIFT_INTEGRATION.md / README §5）: §8.3で追加した `ResumeSession`・`DisconnectXREAL` の2コマンドが契約表に未記載だった（実装7種に対し表は5種）。`UpdateMetrics` も §8.1 で追加した `gpsLatitude`/`gpsLongitude`/`gpsAccuracy` が未記載だったため追記（`gpsAccuracy > 0` が有効サンプルの目印である点も明記）
- **`LowBattery` イベントの実態を明記**: 送出元が未配線のため現在発火しないことを両ドキュメントに記載（Swift側の購読は将来の有効化に備え残置）
- **F-11 CSVの取り出し手順を新設**（SWIFT_INTEGRATION.md ④）: PoCの成果物でありながら**実機からの回収方法がどこにも書かれていなかった**。出力先が `persistentDataPath/RunLogs/`（iOSではアプリコンテナの`Documents/`）であること、Xcode → Devices and Simulators → Download Container での取り出し手順、`Docs/field-tests/` への格納までを明文化。あわせて `UIFileSharingEnabled` + `LSSupportsOpeningDocumentsInPlace` を足せばMac無しで「ファイル」アプリから共有できる点を推奨事項として記載（未適用・要チーム判断）
- **Unityバージョンをビルド手順に明記**: `6000.3.17f1`（ProjectVersion.txt・CIイメージと一致必須）とiOS Build Supportモジュール要件、エクスポート対象シーンのフォールバック仕様を追記
- CSVの `imu_accel_*` 列が実機でもエディタ近似値である（CoreMotion配線が未実装）ことを取り出し手順の注意書きに明記

- **コード変更なし**（ドキュメントのみ）。検証: ユニット40件 / フルコンパイル0エラー / E2E 55項目、いずれも変更前と同一で全PASS

### 2026-07-14 — 音声警告＆優先度制御（企画書4.3）

- `VoiceAlertSpeaker.swift` 新規: 「赤信号」「交差点」のみを音声警告対象とし、AVSpeechSynthesizer（ja-JP）で発話。**重複時はTTCが短い警告が発話中でも割込**（企画書4.3の優先度制御）。信号は長め振動を併用
- Unity→Swiftの`VoiceAlert`イベント追加（`SwiftMessageSender.SendVoiceAlert`）。エディタ検証: `ARSessionManager`コンテキストメニュー「Simulate Voice Alert」（赤信号TTC2.5s→交差点TTC1.2s割込の優先度テスト）
- 検知ソース（地図データ連携）は未接続 — HANDOVER未完了事項に記載。E2E 37項目全PASSで回帰確認

### 2026-07-20 (4) — ARグラス切断時の緊急処理（§8.3）

- **切断**: `DisconnectXREAL` → スタンバイ移行でアバターを消去。**走行セッションは終了させない**ため、F-11のCSVログ書き出しはバックグラウンドで継続（§8.3の「ログ書き出し等はBG継続」）
- **Swift**: `ExternalDisplayManager`が外部ディスプレイ切断を検知して送信。走行画面は準備画面（デバイス接続）へ自動で戻る（接続実績がある場合のみ反応するので未接続環境では誤発火しない）
- **再接続**: ランナーの安全のため**即座にはアバターを出現させない**。準備画面からの再スタート操作で`ResumeSession`が飛び、スタンバイ中の表示だけ復帰（新規セッションは開始せず記録は継続）
- 併せて`GameStateController`のNormal遷移でアバターを再表示するよう修正（Standbyからの復帰経路が無かった）
- 検証: Swift構文PASS + フルコンパイル0エラー + E2E 55項目（切断→Standby／ログ継続／再接続だけでは非復帰／ResumeSessionで復帰の4項目を追加）、全PASS

### 2026-07-20 (3) — ペーシング・オーラエフェクト（§7.2）

- **`AvatarAuraEffect.cs` 新規**: 目標より**5.0m以上遅れる**と、アバターの足元からランナー側へ**光のラインを地面に放射**。遅れが大きいほど**密度**（3→7本）と**流速**（3→9m/s）が上がり12mで最大 — 「前方を向いたまま周辺視野の光の流れで遅れ具合を掴む」という§7.2の意図をそのまま実装
- 実行時生成のLineRenderer（ワールド空間・アバター非親）でアセット不要。走行中のみ点灯し、準備画面・終了後は自動消灯
- 発動判定は `AuraFeedback.cs`（Unity非依存の純クラス）へ抽出しユニットテスト8件で閾値・強度カーブ・0除算ガードを検証
- 検証: ユニット40件 + フルコンパイル0エラー + E2E 51項目（オンペース時に**誤発火しない**ことを追加）、全PASS

### 2026-07-20 (2) — モーション閾値のkm/h基準化（§7.3）＋ **ロコモーション不動作の修正**

- 閾値を設計書§7.3のkm/h基準へ換算: Idle=0 / Walk=0.0278（0.1km/h）/ Run=1.3889（5.0km/h）/ Sprint=4.1667（15km/h）m/s。歩行は`PlaybackSpeed`（既定1.0）で再生速度を同期（§7.3）
- **既存バグを発見・修正（F-06が無効化されていた）**:
  1. `new BlendTree()` を `AssetDatabase.AddObjectToAsset` で登録しておらず、保存時に破棄 → Locomotionの`m_Motion`が空（fileID:0）で **Idle/Walk/Runブレンドが一度も再生されていなかった**
  2. `useAutomaticThresholds`（既定ON）が閾値を[0,1]へ均等再配置していた → 明示閾値が効かない
  生成後の.controllerを実検査して両方を確認・修正（BlendTree 1件・閾値0/0.0278/1.3889/4.1667・GUID維持）
- E2Eに「走行中PlaybackSpeed>0（ロコモーション凍結検知）」を追加。50項目全PASS

### 2026-07-20 — F-09 GPSロスト自動判定（§8.1）＋ CSVログのGPS配線

- **`GpsSignalMonitor.cs` 新規**: 設計書§8.1の異常検知条件を実装 — 位置情報の更新が**1.5秒以上途絶**、または**水平精度誤差10m以上**でGPSロストと判定しFSMを自動で慣性移動へ遷移。精度5m以内の新鮮なサンプルで通常追従へ自動復帰
- **実測サンプル未受信時は完全に非介入**（エディタ単体走行・E2Eの既存G/R/Aキー検証は従来どおり）
- Swift配線: `LocationTracker`が生サンプル（精度不良も含む）を保持し、`UpdateMetrics`に`gpsLatitude`/`gpsLongitude`/`gpsAccuracy`を追加。これによりF-11 CSVログのGPS列（§5.2）も実データで埋まるようになった
- 検証: Swift構文PASS + フルコンパイル0エラー + E2E 49項目（良好3m→非ロスト／12m→ロスト遷移／3m→復帰の4項目を追加）、全PASS

### 2026-07-19 — アバター ペースシンクロ・カラー（基本設計書§7.1）

- 設計書§7.1のペースシンクロ色へ移行（旧シアン/琥珀/深青 → 緑/橙→赤/青）:
  - **ジャスト**（目標リード±1.5m以内）= 緑（安定）
  - **遅延**（アバターが前方へ離隔）= 橙→赤 グラデ（離れるほど赤）
  - **超過**（ユーザーが追い抜き）= 青（過速）
- 判定は進行方向への**符号付きリード距離**（`AvatarEngine.CurrentHeading`との内積）。バイタル警告（深青・第1期スコープ外）は優先オーバーライドとして温存
- 判定ロジックは `AvatarPaceColor.cs`（Unity非依存の純クラス）へ抽出しユニットテスト9件で境界を精密検証。MonoBehaviourは色合成のみ担当
- 検証: ユニット32件 + フルコンパイル0エラー + E2E 45項目（走行中の緑判定を追加）、全PASS

### 2026-07-17 — F-11 100Hz テレメトリCSVログ（基本設計書§5.2・PoCの核）

- **`RunTelemetryLogger.cs` 新規**: 走行中のセンサー生データと描画遅延を**100HzでローカルCSVへ出力**。`<persistentDataPath>/RunLogs/Log_YYYYMMDD_HHMMSS.csv`、列は§5.2準拠の9列（timestamp/gps_latitude/gps_longitude/imu_accel_x,y,z/avatar_pos_x,z/latency_m2p）。設計書が「実証実験の技術限界データ蓄積＝ソラド社への技術資産譲渡の基盤」と位置づける最優先機能
- 実機ではSwift(CoreLocation/CoreMotion)から`SetGpsCoordinates`/`SetImuAcceleration`で供給（ブリッジ配線は次回）。エディタではIMUをカメラ速度差分で近似
- **実CSVを検査して不具合を検出・修正**: 1フレームで複数行を書く際に書込時刻を使っており**タイムスタンプが重複**（100Hzサンプルとして§11.2のCSV遅延解析が不成立）→ サンプル時刻採番（開始epoch＋連番×10ms）へ修正。10ms刻み単調増加をE2Eで回帰防止
- E2E 44項目全PASS（ログ開始・ヘッダー準拠・行数・タイムスタンプ間隔の4項目を追加）

### 2026-07-14 (2) — 純ロジック抽出＆ユニットテスト導入

- **`PaceMath.cs` 新規**（Unity非依存の静的クラス）: ペース解析（`TryParsePace`）とゴースト区間ペース算出（`SampleGhostPace`）をMonoBehaviourから抽出。`PaceCalibrationController`/`GhostPaceDriver`は薄いラッパーとして委譲、`PaceSample`も独立ファイル化
- **`Tests/UnitTests/` 新規**: NUnitで純ロジックを`dotnet test`検証（**23ケース・26ms・Unity DLL参照ゼロ**）。E2E（数分・Unityバッチ）を補完し境界値を秒速で網羅、CI(Linux)でもそのまま動く
- 検証: ユニット23件+フルコンパイル0エラー+E2E 40項目、すべてPASS。AGENTS.md検証ワークフローに追記

### 2026-07-10 (9) — 60fps設定・透過率50%・ルート同期ギャップの記録

- **60fps明示設定**（要件定義6.1）: iOSのUnityは既定30fpsのため、`Application.targetFrameRate=60`+vSync無効をBootstrapで設定（未設定だと実機M2Pが実質倍増）。E2Eで自動判定
- **透過率50%**（企画書4.1）: アバター基準透過率を`GameStateController.AvatarBaseAlpha`に一元化し起動時から適用。GPS復帰時のアルファ復元も1.0→0.5に修正（マテリアルが透過モードであることが視覚反映の前提）
- HANDOVER: MapRouteViewのルートがUnity逸脱判定へ未接続である統合ギャップを未完了事項に明記
- E2E 37項目全PASS

### 2026-07-10 (8) — フェイクシャドウ・ドラムロール入力

- **フェイクシャドウ**（企画書4.1 コア・レンダリング）: `FakeShadowRenderer.cs` — アバター足元の半透明放射状ブロブ影（テクスチャ実行時生成）。子要素として接地・傾斜・消滅スケール・Standby非表示に自動追従。E2E 36項目で検証
- **ドラムロール入力**（要件定義5.1）: RunningSettingsViewにホイールピッカー（4.0〜16.0km/h・0.5刻み、分'秒"/km併記）を追加し、±ボタン・直接入力と双方向同期 — ハイブリッド入力3方式が完成

### 2026-07-10 (7) — プロシージャルジェスチャー(Mixamo不要で手招き・お辞儀・サインが動く)

- `ProceduralGestureDriver.cs` 新規: ヒューマノイドボーンをLateUpdateでワールド空間回転し、**手招き**（右腕上げ+前腕1.6Hz振り）/**落ち着けサイン**（手のひら前+ゆっくり上下）/**お辞儀**（背骨+頭の前傾→復帰）を実モーションとして再生。Mixamoアセット不要、専用モーション導入後もフォールバックとして共存可
- E2Eを35項目へ拡張: 3ジェスチャーの再生を自動判定（全PASS）

### 2026-07-10 (6) — ジェスチャーAnimatorステート実装(手招き・挨拶・落ち着けサイン)

- `Beckon`（離隔待機の手招き）/`Goodbye`（終了挨拶）/`CalmDownSign`（バイタル警告ハンドサイン）のトリガーがコントローラ側に存在せず**視覚的に無反応**だった問題を解消 — ジェネレータを10パラメータ・8ステートへ拡張し、コントローラを再生成（GUID維持でシーン参照無傷）
- 各ステートのモーションはIdleのプレースホルダー。Mixamoの Waving / Bow / Hand Raising 系への差し替えポイントを`AvatarStateTransitions.md`に明記
- E2E 32項目全PASSで回帰確認

### 2026-07-10 (5) — iOSビルドブロッカー解消: カルマン実体・HealthKit書き込み

- **C++カルマンフィルタのネイティブ実体**を追加(`Assets/Plugins/iOS/KalmanFilterNative.mm`) — `AvatarEngine`の`DllImport("__Internal")`が要求するシンボルで、**これが無いとiOSビルドはリンクエラーで失敗**する必須部品。3軸スカラーKF(Q=0.05/R=0.8)+線形トレンド外挿(lteWeight)
- **HealthKit書き込みを実装**(`HealthKitWorkoutSaver.swift`) — SessionEnded受信時にHKWorkout(ランニング・距離・カロリー)を保存。権限拒否/シミュレータでは静かにスキップ(JSON一次記録はUnity側で完了済み)。`SessionDataStore`のTODOスタブを解消

### 2026-07-10 (4) — ARグラス出力(SDK不要)・E2E 32項目・CI・実地テスト計画

- **ARグラスへの外部ディスプレイ出力**: XREAL OneはUSB-C外部ディスプレイとして振る舞うため、`ExternalDisplayManager.swift`(UIWindowScene)でNRSDKなしに「グラスにARビュー・iPhoneに操作パネル」を実現。接続検知はデバイス接続画面とUnityのReadyチェックに自動反映
- **E2Eを32項目へ拡張**(全PASS): 追い抜きリアクション(高速ユーザー→反応→通常復帰)/HUD自動抑制(首振り→フェード→復帰)を追加。コーナー先行距離の下限をアンカーラグの実態(定常≒1.5m)に合わせ0.7mへ調整
- **CIスキャフォールド**: `.github/workflows/e2e.yml`(手動トリガー)。`UNITY_LICENSE`シークレット設定でヘッドレスE2EがActions上で実行可能
- **実地テスト計画書**: [`Docs/FIELD_TEST_PLAN.md`](Docs/FIELD_TEST_PLAN.md) — 企画書§6成功基準の実地計測手順(T1〜T9)・記録テンプレ・中断基準

### 2026-07-10 (3) — E2Eを28項目へ拡張・ルート復帰の不在を検出/修正

- E2Eに4シナリオ追加: **バイタル警告**（HR195→深青）/**障害物停止・再開**/**ルート逸脱→サイレント復帰+ログ**/**離隔待機**（壁停止中にユーザーが10m離れる→手招き→7mで再開）— 28項目全PASS
- **検出**: `SilentRouteRecoverer`がシーン未配置で逸脱復帰機能が実行時に丸ごと不在だった → Bootstrapがアバターへ自動装着+参照自動解決
- 検証用API追加: `GroundSnap.SimulateObstacle` / `SilentRouteRecoverer.SimulateDeviation`（C/Dキーと同一経路）
- 知見: 通常追従はユーザー+3mアンカーのため、10m離隔は「アバター停止中にユーザーが離れる」場合に発生（E2Eシナリオも実運用形に）

### 2026-07-10 (2) — コーナー追従E2E・引き継ぎドキュメント

- **コーナー追従テスト**（企画書§6 成功基準①）: 400mトラック曲線部（半径36.5m）を1/4周するシナリオをE2Eに追加。結果: 先行距離1.0〜2.4mで安定・ワープなし（最大0.13m/フレーム）・**接線方位誤差6°** — 20項目全PASS
- [`HANDOVER.md`](HANDOVER.md) 新規: 企画書要件→実装→検証状態の対応表、成功基準の達成状況、未完了事項（要件定義9.3のDoD「GitHubでのドキュメント整備」に対応）

### 2026-07-10 — E2E自動検証の導入・実測距離の鮮度フォールバック

- **E2Eシナリオランナー**（`E2EScenarioRunner` / `E2EScenarioBehaviour`）: 開始→走行→ゴール自動終了→記録保存→ゴースト再走→GPS喪失/復帰→履歴取得を Play Mode で自動実行・判定。バッチモード対応（終了コードでCI組込可）。**初回実行で17項目中15PASS、検出した2件を修正して全PASS**
- 修正1（実バグ）: Swift報告距離が途絶えた場合、古い値が記録・ゴーストタイムラインに固まる問題 → 5秒の鮮度チェックでUnity計測へ自動フォールバック
- 修正2（検証側）: Reaccumulation遷移が精度ゲートをリセットする仕様への追従

### 2026-07-09 (6) — GPS復帰演出・HUD高コントラスト・バックグラウンド走行

- **GPS復帰の実粒子演出**（要件定義6.2）: Reaccumulation時に光の粒子集積（1.5秒）を実際に再生（従来はログのみ）→ 頷きで復帰確認
- **HUD 1pxアウトライン**（企画書§2 アダプティブ表示）: 全HUDテキストに黒アウトラインで高コントラスト確保
- **スプリット通知の拡大演出**（企画書§2 ダイナミック・フィードバック）: 0.7→1.15→1.0倍のオーバーシュート
- **バックグラウンド走行**: `UIBackgroundModes: location`（部分Info.plistマージ）+ LocationTrackerの背景更新で画面ロック中も距離計測継続

### 2026-07-09 (5) — ゴースト機能（企画書§3）

- 走行中に5秒毎の距離サンプル（`paceTimeline`）をセッションへ記録
- 履歴画面の「この記録と競走（ゴースト）」→ 過去の自分の速度プロファイルでアバターが走る（`GhostPaceDriver.cs`）
- 旧データ（タイムライン無し）は平均ペースで代替、走行画面は「ゴースト競走中」表示
- エディタ検証: `ARSessionManager` コンテキストメニュー「Simulate Ghost Run」

### 2026-07-09 (4) — VFX演出（企画書4.1）

- **起動時の粒子集積**: 球殻から粒子が中心へ収束しつつアバターがスケールイン
- **終了時の挨拶と消滅**: `Goodbye`トリガー（お辞儀/手振り）→1.5秒後に粒子拡散とともに消滅。再走行で自動復元
- **接地サイバーパルス**: 足音（`RunAudioEngine.FootstepOccurred`）に同期して地面にシアンの拡張リング
- すべて実行時生成（`AvatarVFXController.cs`、Bootstrapがアバターへ自動装着）

### 2026-07-09 (3) — 自律アクション・実測センサー・再走行対応

- **離隔待機**（企画書4.1）: ユーザーが10m以上遅れるとアバターが座標固定＋対面＋`Beckon`（手招き）、7mまで戻ると走行再開（`AvatarEngine`）
- **HUD自動抑制**（企画書2）: 首を素早く振る（横を向く）とHUDを自動フェード、正面復帰で戻る（`PeripheralHUDManager`）
- **TTC警告時のスマホ振動**（企画書3 マルチモーダル通知）
- **実測センサー**: CoreLocation距離/速度（`LocationTracker.swift`）・HealthKit心拍（`HeartRateMonitor.swift`）・実測M2Pレイテンシ（`LatencyBenchmarkRunner`連続計測）。未取得時は自動フォールバック
- **再走行対応**: 走行→終了→再走行を同一起動内でサポート（全コンポーネントに`ResetSession`）
- **履歴の実データ化**: `RequestHistory`/`HistoryData`でUnityのJSON DB→Swift HistoryViewへ
- **目標距離ゴール判定**: 到達でUnityから自動終了→SwiftはGOAL演出→統計へ
- 権限整備: カメラ/位置情報/モーション/Bluetooth/ヘルスケアのINFOPLIST_KEY＋HealthKit entitlements

### 2026-07-09 (2) — モノレポ化（SwiftUIアプリを ios/ に統合）

- [kyainna/AR-runner](https://github.com/kyainna/AR-runner) のSwiftUIアプリを `ios/AR_Runner_UI/` に取り込み
- `ios/ARRunner.xcworkspace` 新設 — AR_Runner_UI と Unityエクスポート産物を1ワークスペースで管理
- `UnityLauncher.swift` 新規 — UnityFramework起動（runEmbedded）+ SwiftUI用 `UnityContainerView`
- `UnityBridge.swift` を本番配線版に置き換え（`Docs/Swift/` は廃止しアプリ内へ移動）
- Unityメニュー **Build → Export iOS (ios/UnityExport)** 追加（`Assets/Editor/IOSBuildExporter.cs`）
- `.gitignore` に `ios/UnityExport/`（生成物）・xcuserdata を追加

### 2026-07-09 — 資料ベース機能実装・接地バグ修正・Swift連携

**企画書・要件定義書ベースの新機能**（詳細は各スクリプト参照）

| 機能 | 実装 |
|---|---|
| サウンドシステム（足音・心拍連動呼吸音・カウントダウン/ゴール音・45dB環境適応音響） | `RunAudioEngine.cs`（全クリップ実行時手続き生成・アセット不要） |
| バイタル警告（心拍185BPM以上で深青＋CalmDownSignトリガー） | `AvatarVisualsAndActions.cs` |
| 走行終了フロー・リザルト（Perfect〜Try Again 4段階＋S〜D＋アバターコメント生成） | `RunSessionController.cs`（HOLD TO FINISH 1.5秒長押し） |
| セーフティ・ロギング（急停止・速度超過・逸脱地点） | `SafetyEventLogger.cs` |
| デュアル・データ保存（アプリ内JSON DB＋HealthKit同期キュー） | `SessionDataStore.cs` |
| Readyチェック（4デバイス4色インジケーター・出走ゲート） | `ReadyCheckController.cs` |
| オンボーディング（身長・体重・性別）＋ハイブリッド入力（±5秒ボタン）＋ガードレイヤー・スリープ制御 | `PaceCalibrationController.cs` / `UserProfile.cs` |
| バッテリー10%以下のHUD黄色点滅 | `PeripheralHUDManager.cs` |

**接地バグ修正（アバターが地面の上を正しく走れない問題）**

原因は3つの配線ミスの複合:
1. シーンに孤立した2つ目のAvatarEngine（カメラ参照null）が存在し、GroundSnapがそれを参照 → 削除・再接続
2. Animator参照がコンテナ上の無効化されたAnimatorを指し、表示中のY Bot（子の有効Animator）に`Speed`が届かずIdleのまま滑走 → `AvatarRigLocator.cs`で「有効・アクティブ・コントローラ付き」Animatorを優先解決
3. AvatarModelSwitcherのモデル参照が2つともUIアイコンを誤指定 → 無効参照を検出し実モデルを自動配線

あわせて接地レイキャストにトリガーコライダー無視を追加、`IsSessionEnded`フラグ新設（GroundSnapの`IsHalted`毎フレーム上書きと終了停止の競合を解消）。

