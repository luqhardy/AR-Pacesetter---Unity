import Foundation
import Combine
#if canImport(UnityFramework)
import UnityFramework
#endif

// MARK: - Unity Bridge
// Handles bidirectional communication between Swift UI and Unity AR engine.
//
// ★ AR Pacesetter (Unity) 連携済み完成版 ★
// このファイルで AR_Runner_UI/UnityBridge.swift を置き換えてください。
//
// Unity側の対応コンポーネント (すべて起動時に自動生成されます):
//   - GameObject "ARSessionManager" + ARSessionManagerBridge.cs
//       OnSwiftCommand: StartSession / UpdateMetrics / EndSession
//   - GameObject "DeviceManager" + DeviceManagerBridge.cs
//       OnSwiftCommand: ConnectXREAL
//   - Unity → Swift: Plugins/iOS/UnitySwiftBridge.mm が
//       NSNotification "UnityToSwiftMessage" (userInfo["json"]) を発行

final class UnityBridge: NSObject, ObservableObject {

    static let shared = UnityBridge()

    // MARK: Published State (Swift ← Unity)
    @Published var avatarSyncRate: Int = 0       // 0–100%
    @Published var avatarState: AvatarState = .idle
    @Published var gpsStatus: GPSStatus = .searching
    /// GPSロストのうち「START の時点でGPSが無く、HUDだけで始めた」もの(HudOnlyStart)。
    /// アバターはまだ一度も出ていないので、バナーを「慣性走行中」にしない
    @Published var gpsAwaitingFirstFix = false
    /// アバターが見えていない理由(Unity AvatarVisibilityDiagnostics)。見えていれば nil。
    /// 実機で「消えた」を「どの経路で消えたか」に変えるための診断表示
    @Published var avatarHiddenReason: String? = nil
    /// アバターが見えなかった区間の履歴(新しい順)。走行中は本人がバナーを読めないので、
    /// 走行後に開発者モードで「いつ・何秒・なぜ」を確かめる。アプリを再起動しても残す
    @Published private(set) var visibilityLog = AvatarVisibilityLog()
    private static let visibilityLogKey = "avatarVisibilityLog"
    @Published var motionToPhotonMs: Double = 0  // latency monitor (-1 = 未計測)
    /// 区間のM2P最大値(ms)。1Hzの瞬時値では拾えない超過を捉えるため Unity から併せて届く
    @Published var motionToPhotonMaxMs: Double = -1
    /// 20ms予算(§10)を超えたサンプルの割合(0〜1)。-1 は未計測
    @Published var motionToPhotonOverBudgetRatio: Double = -1
    /// これまでに実測できたM2Pサンプル数
    @Published var motionToPhotonSampleCount: Int = 0
    /// EndSession後にUnityから届く。走行開始で nil に戻す(前回の結果を今回のものとして出さない)
    @Published var lastResult: SessionResult?
    /// 結果画面(S7)の「保存に失敗しました」→ 再試行の応答を待っているか(連打で二重に頼まない)
    @Published private(set) var isRetryingSave = false
    /// RequestHistory応答(新しい順)。最後に受け取ったものは端末にも保存し、
    /// Unity が起動する前(アプリ起動直後のホーム・履歴画面)でも出せるようにする
    @Published private(set) var history: [HistoryEntry] = []
    /// 履歴を一度でも受け取ったか(保存分を含む)。false の間の空は「記録が無い」ではなく「まだ読めていない」
    @Published private(set) var historyLoaded = false
    @Published var lowBatteryMode = false        // Unity側が低バッテリー退避したら true

    // MARK: 開発者モード (Unityからのスナップショット)
    /// `RequestDiagnostics` の応答。表示順を保つため配列で保持する
    @Published var diagnostics: [DiagnosticRow] = []
    /// `RequestLogFiles` の応答。F-11走行ログCSVの一覧(新しい順)
    @Published var logFiles: [LogFile] = []
    /// 走行ログの保存ディレクトリ(Unityの persistentDataPath 配下)
    @Published var logDirectory: String = ""

    // MARK: 差し替えアバター (VRM)
    /// 選べるアバターの一覧(同梱 + 取り込み)
    @Published var vrmAvatars: [VrmAvatar] = []
    /// 現在適用中のアバター名。既定モデルのままなら空
    @Published var currentVrmAvatar: String = ""
    /// 直近の取り込み/選択の結果。UIはこれを見て成否と理由を出す
    @Published var lastVrmResult: VrmImportResult?
    /// アバターの選択をグラス(Unity)へ反映できたか(タスク表 S9 異常系「送信失敗時のトーストと再送信」)
    @Published private(set) var avatarDelivery: SettingDeliveryState = .idle
    /// 反映を待っている選択・取り込み(再送信で同じものを送る)。command は SelectVrmAvatar / ImportVrmAvatar
    private var pendingAvatarCommand: (command: String, path: String)?
    /// アバターの一覧(VrmAvatarList)を一度でも受け取ったか。false の間の空は「無い」ではなく「まだ読めていない」
    /// (Unity は走行画面で初めて起動する)
    @Published private(set) var vrmAvatarsLoaded = false
    /// 応答を待つ間だけ Unity を動かしているか(応答・時間切れで止め直す)
    private var resumedForAvatarDelivery = false
    private var avatarDeliveryTimeout: DispatchWorkItem?

    // MARK: 展示ブースの体験モード (Kobe Calling)
    /// 体験モードの進行(Unity BoothDemoController の BoothDemoProgress)
    @Published var boothDemoProgress: BoothDemoProgress?
    /// 直近の体験モードの終了(BoothDemoEnded)。スタッフ画面が成否と理由を出す
    @Published var lastBoothDemoEnd: BoothDemoEnd?

    // MARK: Types
    enum AvatarState: String {
        case idle = "Idle"
        case run  = "Run"
        case slow = "Slow"
        case fast = "Fast"
        case goal = "Goal"
        case lost = "Lost"   // GPS lost fade-out
    }

    enum GPSStatus {
        case searching, active, lost, recovered
    }

    struct SessionResult {
        let grade: String        // S / A / B / C / D
        let rank: String         // PERFECT / GREAT / GOOD / TRY AGAIN
        let averageSync: Double  // %
        let distanceKm: Double
        let elapsedSeconds: Double
        let calories: Double     // Unity側でオンボーディング体重から算出
        /// 履歴への保存に成功したか。false なら結果画面で知らせる(容量不足等。次の走行の開始時に Unity が復元を試みる)
        let saved: Bool
        /// §4.3 の疲労度(累積指数)。2026-10-19 より前の Unity エクスポートは送らない(nil)
        var fatigue: Double? = nil
    }

    struct VrmAvatar: Identifiable {
        let id = UUID()
        let name: String
        let path: String
    }

    /// 取り込み結果。**断られた理由を必ず持つ** — VRChat向けアバターは三角形数の
    /// 上限に掛かることが多く、「失敗しました」だけでは利用者が直しようがない。
    struct VrmImportResult {
        let accepted: Bool
        let name: String
        /// 実測値つきの説明(三角形数・マテリアル数・身長など)
        let report: String
        /// 断った理由。成功時は空
        let reason: String
    }

    /// 展示ブースの体験モード。立ったまま(台本)/ 数歩あるく(ARKitの移動で追従)
    enum BoothDemoMode: String, CaseIterable, Identifiable {
        case standing, walking
        var id: String { rawValue }
    }

    /// 体験モードの区間。`beat` は "Endless"(立ったまま・totalSeconds=0)/ "Walking"(歩行)。
    /// Unity は区間が変わったときだけ送るので、経過は受信時刻から補間する
    struct BoothDemoProgress {
        let mode: String
        let beat: String
        let elapsedSeconds: Double
        let totalSeconds: Double
        let receivedAt: Date

        /// 受信時刻からの補間込みの経過秒(区間の途中でもバーが進むように)。
        /// totalSeconds が0以下は終わりなし(立ったまま)なので頭打ちにしない
        func elapsed(at now: Date) -> Double {
            let t = elapsedSeconds + max(0, now.timeIntervalSince(receivedAt))
            return totalSeconds > 0 ? min(totalSeconds, t) : t
        }
    }

    /// 体験モードの終了。completed=false はスタッフの中断(reason "stopped")か開始失敗
    struct BoothDemoEnd {
        let mode: String
        let completed: Bool
        let reason: String
        var wasStoppedByStaff: Bool { !completed && reason == "stopped" }
    }

    struct DiagnosticRow: Identifiable {
        let id = UUID()
        let key: String
        let value: String
    }

    /// F-11走行ログCSVの1件。`url` は共有シートへそのまま渡せる
    struct LogFile: Identifiable {
        let id = UUID()
        let name: String
        let path: String
        let bytes: Int
        let modifiedIso: String

        var url: URL { URL(fileURLWithPath: path) }

        var sizeLabel: String {
            ByteCountFormatter.string(fromByteCount: Int64(bytes), countStyle: .file)
        }

        /// "09/17 14:23" 形式(ファイル名の日時と突き合わせやすい形)
        var modifiedLabel: String {
            let parser = ISO8601DateFormatter()
            parser.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
            let date = parser.date(from: modifiedIso)
                ?? ISO8601DateFormatter().date(from: modifiedIso)
            guard let date else { return modifiedIso }
            let out = DateFormatter()
            out.dateFormat = "MM/dd HH:mm"
            return out.string(from: date)
        }
    }

    /// 走行履歴の1件(経路つき)。読み取りと表示用の値は AppLogic/RunHistory.swift(テスト対象)
    typealias HistoryEntry = RunHistoryEntry

    // MARK: Unity起動前のコマンド
    /// Unityの受信ブリッジ("ARSessionManager" / "DeviceManager")が揃ったか。
    /// Unityが `UnityReady` を送ってくるまでは false。
    ///
    /// Unityは走行画面で初めて起動する(`UnityLauncher.prepare()` は起動を次のRunLoopへ遅らせる)。
    /// 一方 `StartSession` はその直後、`ConnectXREAL` はグラスを挿した時点(ホーム画面など)で
    /// 送られるため、**受け手のGameObjectがまだ無く、以前は届かずに消えていた** —
    /// 初回の走行が始まらない、グラスへ出してもパススルー映像が消えず画角プロファイルも
    /// 切り替わらない、の原因になる。届くまで溜めて、`UnityReady` で順に送る。
    private(set) var isUnityReady = false
    private var pendingCommands: [(object: String, method: String, command: String, json: String)] = []
    private let maxPendingCommands = 32

    // MARK: Init
    private override init() {
        super.init()

        if let data = UserDefaults.standard.data(forKey: Self.visibilityLogKey),
           let saved = try? JSONDecoder().decode(AvatarVisibilityLog.self, from: data) {
            visibilityLog = saved
        }

        if let url = Self.historyCacheURL,
           let data = try? Data(contentsOf: url),
           let cached = try? JSONDecoder().decode(RunHistoryCache.self, from: data) {
            history = cached.entries
            historyLoaded = true
        }

        // Unity → Swift: UnitySwiftBridge.mm からの通知を購読
        NotificationCenter.default.addObserver(
            forName: Notification.Name("UnityToSwiftMessage"),
            object: nil,
            queue: .main
        ) { [weak self] note in
            if let json = note.userInfo?["json"] as? String {
                self?.onUnityMessage(json)
            }
        }
    }

    // MARK: Swift → Unity Commands

    /// Start the AR running session with pace settings.
    /// ghostDateIso を渡すと過去セッションと競走するゴーストモードになる。
    /// - Parameter hideUnityHud: UnityのHUDを隠してSwiftUI側に描かせるか。
    ///   ARビューがiPhoneに出ている間はSwiftUIのHUDを使う(手に持って正面から見る
    ///   画面に適した意匠)。グラス出力中はUnityのF-07 HUDが担当する。
    func startSession(targetPaceKmH: Double, distanceKm: Double, ghostDateIso: String? = nil,
                      hideUnityHud: Bool = false, routeLatLon: [Double]? = nil, selfPaced: Bool = false,
                      lapLengthMeters: Double? = nil, hudOnlyWithoutGps: Bool = false) {
        // 前回の走行の結果を消す。残すと、今回の SessionEnded が届かなかったときに
        // 結果画面が前回の数字を今回のものとして出す
        lastResult = nil
        var payload: [String: Any] = [
            "command": "StartSession",
            "targetPaceKmH": targetPaceKmH,
            "distanceKm": distanceKm,
            "avatarHeightCm": 175,
            "forwardOffsetM": 3.0,
            "hideUnityHud": hideUnityHud
        ]
        if let ghost = ghostDateIso, !ghost.isEmpty {
            payload["mode"] = "ghost"
            payload["ghostDateIso"] = ghost
        }
        // アバターが目標ペースで自分で走る(AvatarPacing・既定は「走者+3m」)
        if selfPaced {
            payload["selfPaced"] = true
        }
        // 選んだレーンの1周。周のチェックポイントに使う(TrackRoutes)
        if let lapLengthMeters {
            payload["lapLengthM"] = lapLengthMeters
        }
        // START の時点でGPSが使えなければHUDだけで始める(HudOnlyStart・既定はアバターを出す)
        if hudOnlyWithoutGps {
            payload["hudOnlyWithoutGps"] = true
        }
        // 選んだルート(S8)。外れたらアバターが案内する(サイレントルート復帰 — RouteGuidance)
        if let route = routeLatLon, route.count >= 4 {
            payload["routeLatLon"] = route
        }
        // iPhone の画面のカメラ映像(開発者モード・既定ON)。Unity は設定を覚えないので走行のたびに送る
        setPhonePassthrough(enabled: PhonePassthroughSetting.read(.standard))
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand", payload: payload)
    }

    /// Update real-time runner metrics so Unity can adjust avatar behavior.
    /// gpsAccuracy > 0 のときUnity側が有効な測位サンプルとして扱い、
    /// GPSロスト自動判定(§8.1)と走行ログCSVのGPS列(§5.2)に使用する。
    func updateRunnerMetrics(paceKmH: Double, heartRate: Int, distanceKm: Double,
                             gpsLatitude: Double = 0, gpsLongitude: Double = 0,
                             gpsAccuracy: Double = -1,
                             locationSampleFresh: Bool = false,
                             speedSampleValid: Bool = false) {
        var payload: [String: Any] = [
            "command": "UpdateMetrics",
            "paceKmH": paceKmH,
            "heartRate": heartRate,
            "distanceKm": distanceKm,
            "locationSampleFresh": locationSampleFresh,
            "speedSampleValid": speedSampleValid
        ]
        if gpsAccuracy >= 0 {
            payload["gpsLatitude"] = gpsLatitude
            payload["gpsLongitude"] = gpsLongitude
            payload["gpsAccuracy"] = gpsAccuracy
        }
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand", payload: payload)
    }

    /// End the session and request result data from Unity.
    func endSession() {
#if DEBUG
        print("[ResultDebug] EndSession を送信します")
#endif
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "EndSession"])
    }

    /// Connect XREAL glasses (triggers Unity AR initialization).
    ///
    /// 表示メトリクスを一緒に渡す。Unityはこれで「グラスの画角で描く」プロファイルを選ぶ —
    /// iPhoneカメラの内部パラメータのまま出すと、3.0m前方のアバターが実寸の角度で見えない。
    ///
    /// - Note: 画角も機種名もグラスからは取得できない(XREALのSDKはAndroid専用で、
    ///   USB-HIDもiOSアプリからは触れない)。iOSが知っているのは解像度とリフレッシュレートだけ。
    ///   1920×1080 は One / One Pro / Air2 で共通のためUnity側は XREAL One を既定に落とす。
    /// - Parameter phoneDisplayOnly: 外部画面が無いときの手動接続。Unity は描画を iPhone のままにする
    func connect(model: String? = nil, pixelWidth: Int = 0, pixelHeight: Int = 0, refreshHz: Double = 0,
                 phoneDisplayOnly: Bool = false) {
        var payload: [String: Any] = ["command": "ConnectXREAL"]
        if phoneDisplayOnly { payload["phoneDisplayOnly"] = true }
        if let model, !model.isEmpty { payload["model"] = model }
        if pixelWidth > 0 { payload["pixelWidth"] = pixelWidth }
        if pixelHeight > 0 { payload["pixelHeight"] = pixelHeight }
        if refreshHz > 0 { payload["refreshHz"] = refreshHz }

        // グラスの背景のカメラ映像(開発者モード・既定ON)。接続より先に届くよう、その直前に送る
        setGlassPassthrough(enabled: GlassPassthroughSetting.read(.standard))
        // 頭の向きの元(開発者モード・既定は iPhone)も同じく接続のたびに送る
        setHeadYawSource(HeadYawSourceSetting.read(.standard))
        // 頭に付けた iPhone の縦横(AR設定・既定は縦)も接続のたびに送る — カメラ映像の向きに効く
        setPhoneMountOrientation(PhoneMountSetting.read(.standard))
        sendToUnity(object: "DeviceManager", method: "OnSwiftCommand", payload: payload)
    }

    /// AR設定: 頭に付けた iPhone の縦横(既定は縦)。Unity はグラスの背景のカメラ映像をこれに合わせて回す。
    /// 接続中なら Unity はすぐ切り替え、未接続なら次の接続で使う
    func setPhoneMountOrientation(_ mount: PhoneMountSetting) {
        sendToUnity(object: "DeviceManager", method: "OnSwiftCommand",
                    payload: ["command": "SetPhoneMountOrientation", "orientation": mount.rawValue])
    }

    /// 開発者モード: ARグラスの背景に iPhone のカメラ映像を出すか(既定ON)。
    /// 接続中なら Unity はすぐ切り替え、未接続なら次の接続で使う
    func setGlassPassthrough(enabled: Bool) {
        sendToUnity(object: "DeviceManager", method: "OnSwiftCommand",
                    payload: ["command": "SetGlassPassthrough", "enabled": enabled])
    }

    /// 開発者モード: ARグラスの描画のヨー(頭の向き)を iPhone とグラスのIMUのどちらから取るか(既定は iPhone)。
    /// グラスのIMUを選んでも、ヨーが届いていなければ Unity は iPhone のまま描く
    func setHeadYawSource(_ source: HeadYawSourceSetting) {
        sendToUnity(object: "DeviceManager", method: "OnSwiftCommand",
                    payload: ["command": "SetHeadYawSource", "source": source.rawValue])
    }

    /// 開発者モード: iPhone の画面にカメラ映像を出すか(既定ON)。
    /// iPhone に描いている間はすぐ切り替わり、グラスへ出している間は iPhone へ戻ったときに使われる
    func setPhonePassthrough(enabled: Bool) {
        sendToUnity(object: "DeviceManager", method: "OnSwiftCommand",
                    payload: ["command": "SetPhonePassthrough", "enabled": enabled])
    }

    /// グラス実機の頭部姿勢をUnityへ渡す(度)。
    ///
    /// - Important: 現状 iOS には供給元が無い。将来グラス側の姿勢が取れるようになったときの
    ///   受け口として契約だけ通してある。供給が途切れればUnity側は自動で
    ///   §4.1 の移動平均済み進行方向へ落ちるため、欠測しても破綻しない。
    ///   グラスの画面モードが Anchor のときはグラス自身が頭回転を打ち消すため、
    ///   この値を送っても Unity 側は採用しない(二重補正の回避)。
    func updateGlassPose(yaw: Double, pitch: Double, roll: Double, timestamp: Double) {
        sendToUnity(object: "DeviceManager", method: "OnSwiftCommand",
                    payload: ["command": "UpdateGlassPose",
                              "yaw": yaw, "pitch": pitch, "roll": roll, "timestamp": timestamp])
    }

    /// 履歴への保存をやり直す(タスク表 S7「保存に失敗しました」→ 再試行)。
    /// 走行後の Unity は止めてあるので、応答(SessionSaveRetried)までの間だけ動かす。
    /// 応答が来なければ諦めて止め直す — 控えは Unity に残り、次に Unity が起動したときに復元される
    func retrySessionSave() {
        guard lastResult?.saved == false, !isRetryingSave else { return }
        isRetryingSave = true
        UnityLauncher.shared.resume()
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "RetrySaveSession"])
        DispatchQueue.main.asyncAfter(deadline: .now() + 5) { [weak self] in
            guard let self, self.isRetryingSave else { return }
            self.isRetryingSave = false
            UnityLauncher.shared.pause()
        }
    }

    /// AirPods の頭のヨー(度・基準は任意・右が正)を Unity へ渡す
    /// (タスク表 ARグラス「首を振り向けた時に想定する場所を走る」)。
    /// Unity が進行方向との差を首振りとしてグラスの描画の向きへ足す。途切れれば進行方向だけに戻る
    func updateHeadYaw(degrees: Double) {
        sendToUnity(object: "DeviceManager", method: "OnSwiftCommand",
                    payload: ["command": "UpdateHeadYaw", "yaw": degrees])
    }

    /// ARグラス切断 (§8.3): Unityをスタンバイへ移行させアバターを消去する。
    /// 走行セッションは終了させないため、CSVログ書き出しは継続する。
    func disconnectGlass() {
        sendToUnity(object: "DeviceManager", method: "OnSwiftCommand",
                    payload: ["command": "DisconnectXREAL"])
    }

    /// 準備画面からの再スタート (§8.3): スタンバイ中の走行表示を復帰させる。
    /// 新規セッションは開始しない(記録は継続)。
    func resumeSession() {
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "ResumeSession"])
    }

    /// F-09/F-10(GPSロストでアバターを退避)の自動判定を実行時に切り替える。
    ///
    /// 既定はON(基本設計書どおり)。屋内デモで「掴んだ後に消えないでほしい」場面のための
    /// 明示的なスイッチ。定数を書き換える運用は戻し忘れを生むため、実行時に切れるようにしてある。
    /// なお「一度も良好な測位を得ていない間はロスト判定しない」はUnity側の既定動作なので、
    /// 屋内で走り出す前にアバターが消えることは、この設定に関わらず起きない。
    func setGpsLostHandling(enabled: Bool) {
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "SetGpsLostHandling", "enabled": enabled])
    }

    /// 開発者モード: 現在の状態スナップショットを要求する(Diagnostics イベントで返る)。
    func requestDiagnostics() {
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "RequestDiagnostics"])
    }

    /// 開発者モード: F-11走行ログCSVの一覧を要求する(LogFiles イベントで返る)。
    ///
    /// CSVはUnityの persistentDataPath 配下にあり、これまでアプリからは存在すら見えなかった。
    /// 第1期の成果物そのものなので、一覧とパスを受け取って共有シートで書き出せるようにする。
    func requestLogFiles() {
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "RequestLogFiles"])
    }

    /// 取り込んだ .vrm を適用する。`path` はアプリのサンドボックス内の**絶対パス**。
    ///
    /// Swift側でファイルをサンドボックスへコピーしてから呼ぶこと — ドキュメントピッカーが
    /// 返すURLはセキュリティスコープ付きで、Unity側からはそのままでは読めない。
    func importVrmAvatar(path: String) {
        // 選択と同じく応答を待つ(届かなければ再送信できる)。Unity 未起動なら次の走行で取り込む
        pendingAvatarCommand = ("ImportVrmAvatar", path)
        deliverPendingAvatar()
    }

    /// 一覧から既存のアバターを選び直す。
    func selectVrmAvatar(path: String) {
        pendingAvatarCommand = ("SelectVrmAvatar", path)
        deliverPendingAvatar()
    }

    /// 「再送信」: 反映できなかった選択をもう一度送る
    func retryAvatarSelection() {
        deliverPendingAvatar()
    }

    /// 選択を送り、応答(VrmImportResult)を待つ。走行の後で止めてある Unity は応答までの間だけ動かす。
    /// 一度も起動していなければ送れないので溜め(`.queued`)、次に走り始めたときに反映する
    private func deliverPendingAvatar() {
        guard let pending = pendingAvatarCommand else { return }
        let launched = UnityLauncher.shared.hasLaunchedOnce
        if !resumedForAvatarDelivery,
           SettingDeliveryState.needsTemporaryResume(unityLaunched: launched, unityReady: isUnityReady,
                                                     sessionActive: ARSessionManager.shared.isSessionActive) {
            UnityLauncher.shared.resume()
            resumedForAvatarDelivery = true
        }
        avatarDelivery = SettingDeliveryState.onSend(unityLaunched: launched, unityReady: isUnityReady)
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": pending.command, "path": pending.path])

        avatarDeliveryTimeout?.cancel()
        guard avatarDelivery == .sending else { return }
        let timeout = DispatchWorkItem { [weak self] in
            guard let self, self.avatarDelivery == .sending else { return }
            self.avatarDelivery = .failed
            self.endAvatarDelivery()
        }
        avatarDeliveryTimeout = timeout
        DispatchQueue.main.asyncAfter(deadline: .now() + SettingDeliveryState.responseTimeoutSeconds, execute: timeout)
    }

    /// 応答が来た・諦めた。応答のために動かした Unity は止め直す(走行が始まっていたら止めない)
    private func endAvatarDelivery() {
        avatarDeliveryTimeout?.cancel()
        avatarDeliveryTimeout = nil
        if resumedForAvatarDelivery {
            resumedForAvatarDelivery = false
            if !ARSessionManager.shared.isSessionActive { UnityLauncher.shared.pause() }
        }
    }

    /// 選べるアバターの一覧を要求する(VrmAvatarList イベントで返る)。
    func requestVrmAvatars() {
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "RequestVrmAvatars"])
    }

    /// 展示ブースの体験モードを開始する。実行中に送ると Unity 側で中断してやり直す。
    ///
    /// 体験モードの走行は履歴・CSV・`SessionEnded`(=HealthKit保存)を残さない。
    /// 走行用の `ARSessionManager`(CoreLocation/HealthKit)は使わない — 送っても
    /// デモ中の `UpdateMetrics` は Unity が無視する。
    /// - Parameter targetPaceKmH: 0 ならモードの既定(立ったまま 12 / 歩行 6 km/h)
    func startBoothDemo(mode: BoothDemoMode, targetPaceKmH: Double = 0) {
        boothDemoProgress = nil
        lastBoothDemoEnd = nil
        var payload: [String: Any] = ["command": "StartBoothDemo", "mode": mode.rawValue]
        if targetPaceKmH > 0 { payload["targetPaceKmH"] = targetPaceKmH }
        setPhonePassthrough(enabled: PhonePassthroughSetting.read(.standard))
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand", payload: payload)
    }

    /// 体験モードを中断する。Unity は `BoothDemoEnded`(completed=false, reason "stopped")を返す。
    func stopBoothDemo() {
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "StopBoothDemo"])
    }

    /// Request past run history from Unity's session store (HistoryData event).
    func requestHistory() {
        sendToUnity(object: "ARSessionManager", method: "OnSwiftCommand",
                    payload: ["command": "RequestHistory"])
    }

    // MARK: Unity → Swift Callbacks

    @objc func onUnityMessage(_ jsonString: String) {
#if DEBUG
        Self.debugLogIncomingUnityMessage(jsonString)
#endif
        guard
            let data = jsonString.data(using: .utf8),
            let dict = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
            let event = dict["event"] as? String
        else { return }

        DispatchQueue.main.async { [weak self] in
            guard let self else { return }
            switch event {
            case "UnityReady":
                self.flushPendingCommands()
            case "SyncRateUpdated":
                self.avatarSyncRate = dict["value"] as? Int ?? 0
            case "AvatarStateChanged":
                if let s = dict["state"] as? String, let state = AvatarState(rawValue: s) {
                    self.avatarState = state
                }
            case "GPSLost":
                self.gpsStatus = .lost
                self.gpsAwaitingFirstFix = HudOnlyStart.isAwaitingFirstFix(gpsLostEvent: dict)
            case "GPSRecovered":
                self.gpsStatus = .recovered
                self.gpsAwaitingFirstFix = false
            case "AvatarVisibility":
                // Unityが判定した「アバターが見えない経路」。見えていれば nil
                let visible = dict["visible"] as? Bool ?? true
                let reason = dict["reason"] as? String ?? "不明"
                self.avatarHiddenReason = visible ? nil : reason
                if self.visibilityLog.record(visible: visible, reason: reason, at: Date()) {
                    self.saveVisibilityLog()
                }
            case "LatencyReport":
                // ms が -1 なら未計測。maxMs 等は実測サンプルがある時だけ載る(省略時は据え置き)
                self.motionToPhotonMs = dict["ms"] as? Double ?? 0
                if let maxMs = dict["maxMs"] as? Double { self.motionToPhotonMaxMs = maxMs }
                if let ratio = dict["overBudgetRatio"] as? Double { self.motionToPhotonOverBudgetRatio = ratio }
                if let count = dict["sampleCount"] as? Int { self.motionToPhotonSampleCount = count }
            case "VrmAvatarList":
                self.vrmAvatarsLoaded = true
                self.currentVrmAvatar = dict["current"] as? String ?? ""
                let list = dict["avatars"] as? [[String: Any]] ?? []
                self.vrmAvatars = list.map {
                    VrmAvatar(name: $0["name"] as? String ?? "",
                              path: $0["path"] as? String ?? "")
                }
            case "VrmImportResult":
                // 選択が届いた(成否は下の結果で出す)。取り込みの応答でも同じ — 待っていた選択は済んだ扱い
                if self.avatarDelivery != .idle {
                    self.avatarDelivery = .idle
                    self.pendingAvatarCommand = nil
                    self.endAvatarDelivery()
                }
                let accepted = dict["accepted"] as? Bool ?? false
                self.lastVrmResult = VrmImportResult(
                    accepted: accepted,
                    name: dict["name"] as? String ?? "",
                    report: dict["report"] as? String ?? "",
                    reason: dict["reason"] as? String ?? ""
                )
                if accepted {
                    self.currentVrmAvatar = dict["name"] as? String ?? ""
                    self.requestVrmAvatars()   // 一覧の「使用中」表示を更新する
                }
            case "Diagnostics":
                let rows = dict["rows"] as? [[String: Any]] ?? []
                self.diagnostics = rows.map {
                    DiagnosticRow(key: $0["key"] as? String ?? "",
                                  value: $0["value"] as? String ?? "")
                }
            case "LogFiles":
                self.logDirectory = dict["directory"] as? String ?? ""
                let files = dict["files"] as? [[String: Any]] ?? []
                self.logFiles = files.map {
                    LogFile(name: $0["name"] as? String ?? "",
                            path: $0["path"] as? String ?? "",
                            bytes: $0["bytes"] as? Int ?? 0,
                            modifiedIso: $0["modifiedIso"] as? String ?? "")
                }
            case "SessionEnded":
#if DEBUG
                Self.debugLogSessionEndedFields(dict)
#endif
                let result = SessionResult(
                    grade: dict["grade"] as? String ?? "D",
                    rank: dict["rank"] as? String ?? "TRY AGAIN",
                    averageSync: dict["averageSync"] as? Double ?? 0,
                    distanceKm: dict["distanceKm"] as? Double ?? 0,
                    elapsedSeconds: dict["elapsedSeconds"] as? Double ?? 0,
                    calories: dict["calories"] as? Double ?? 0,
                    // 2026-10-14 より前の Unity エクスポートは送らない — 誤って失敗と出さない
                    saved: dict["saved"] as? Bool ?? true,
                    fatigue: (dict["fatigue"] as? NSNumber)?.doubleValue
                )
                self.lastResult = result
#if DEBUG
                print("[ResultDebug] lastResult に入れました")
#endif

                // デュアル・データ保存(企画書§4): HealthKitへワークアウト書き込み
                HealthKitWorkoutSaver.shared.saveWorkout(
                    distanceKm: result.distanceKm,
                    elapsedSeconds: result.elapsedSeconds,
                    calories: result.calories
                )
            case "SessionSaveRetried":
                // 再試行の結果。成功なら結果画面の「保存に失敗しました」を消す
                guard self.isRetryingSave else { break }
                self.isRetryingSave = false
                UnityLauncher.shared.pause()
                if dict["saved"] as? Bool == true, let r = self.lastResult {
                    self.lastResult = SessionResult(grade: r.grade, rank: r.rank, averageSync: r.averageSync,
                                                    distanceKm: r.distanceKm, elapsedSeconds: r.elapsedSeconds,
                                                    calories: r.calories, saved: true, fatigue: r.fatigue)
                }
            case "BoothDemoProgress":
                self.boothDemoProgress = BoothDemoProgress(
                    mode: dict["mode"] as? String ?? "",
                    beat: dict["beat"] as? String ?? "",
                    elapsedSeconds: (dict["elapsedSeconds"] as? NSNumber)?.doubleValue ?? 0,
                    totalSeconds: (dict["totalSeconds"] as? NSNumber)?.doubleValue ?? 0,
                    receivedAt: Date()
                )
            case "BoothDemoEnded":
                // SessionEnded と違い HealthKit へは保存しない(来場者の体験は記録ではない)
                self.lastBoothDemoEnd = BoothDemoEnd(
                    mode: dict["mode"] as? String ?? "",
                    completed: dict["completed"] as? Bool ?? false,
                    reason: dict["reason"] as? String ?? ""
                )
            case "LowBattery":
                self.lowBatteryMode = true
            case "VoiceAlert":
                // 企画書4.3: 赤信号・交差点の音声警告(TTC短い方を優先)
                VoiceAlertSpeaker.shared.speak(
                    kind: dict["kind"] as? String ?? "",
                    ttcSeconds: dict["ttc"] as? Double ?? .infinity
                )
            case "HistoryData":
                if let sessions = dict["sessions"] as? [[String: Any]] {
                    self.history = RunHistoryEntry.parse(sessions: sessions)
                    self.historyLoaded = true
                    self.saveHistoryCache()
                }
            default:
                break
            }
        }
    }

    /// 開発者モードの「履歴を消去」
    func clearVisibilityLog() {
        visibilityLog.clear()
        saveVisibilityLog()
    }

    private func saveVisibilityLog() {
        if let data = try? JSONEncoder().encode(visibilityLog) {
            UserDefaults.standard.set(data, forKey: Self.visibilityLogKey)
        }
    }

    /// 履歴の保存先。経路つきで最大20件(約100KB)あるので UserDefaults ではなくファイルに置く。
    /// 正本は Unity のセッション保存なので、OS に消されても次の受信で戻る(Caches で十分)
    private static var historyCacheURL: URL? {
        FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask).first?
            .appendingPathComponent("RunHistory.json")
    }

    private func saveHistoryCache() {
        guard let url = Self.historyCacheURL,
              let data = try? JSONEncoder().encode(RunHistoryCache(entries: history, receivedAt: Date()))
        else { return }
        try? data.write(to: url, options: .atomic)
    }

    // MARK: Private

    private func sendToUnity(object: String, method: String, payload: [String: Any]) {
        guard let data = try? JSONSerialization.data(withJSONObject: payload),
              let json = String(data: data, encoding: .utf8) else { return }

#if canImport(UnityFramework)
        // Production: Unity as a Library
        guard isUnityReady else {
            enqueueUntilReady(object: object, method: method,
                              command: payload["command"] as? String ?? "", json: json)
            return
        }
        UnityFramework.getInstance()?.sendMessageToGO(
            withName: object, functionName: method, message: json)
#else
        // Development / simulator fallback (UnityFramework not linked)
        // 頭の向き(30Hz)はログを埋めるので出さない
        if payload["command"] as? String == "UpdateHeadYaw" { return }
        print("[UnityBridge → Unity] \(object).\(method)(\(json))")
        simulateUnityResponse(event: payload["command"] as? String ?? "")
#endif
    }

    /// Unity起動前のコマンドを溜める。
    /// - 測位・頭部姿勢の連続ストリーム(UpdateMetrics / UpdateGlassPose / UpdateHeadYaw)は溜めない。
    ///   古い測位をまとめて流すと、Unity側はそれを「今届いた新鮮な測位」として扱ってしまう
    /// - グラスの接続/切断は状態なので最新の1件だけ残す
    /// - グラスのカメラ映像の設定も状態なので最新の1件だけ
    /// - 履歴の要求も1件で足りる(ホーム・ルート選択・履歴画面が開くたびに要求し、応答は経路つきで約100KB)
    private func enqueueUntilReady(object: String, method: String, command: String, json: String) {
        switch command {
        case "UpdateMetrics", "UpdateGlassPose", "UpdateHeadYaw":
            return
        case "ConnectXREAL", "DisconnectXREAL":
            pendingCommands.removeAll { $0.command == "ConnectXREAL" || $0.command == "DisconnectXREAL" }
        case "RequestHistory":
            pendingCommands.removeAll { $0.command == "RequestHistory" }
        case "SetGlassPassthrough", "SetPhonePassthrough", "SetHeadYawSource", "SetPhoneMountOrientation":
            pendingCommands.removeAll { $0.command == command }
        default:
            break
        }
        if pendingCommands.count >= maxPendingCommands {
            print("[UnityBridge] Unity起動待ちのコマンドが上限(\(maxPendingCommands))に達したため古いものを捨てます")
            pendingCommands.removeFirst()
        }
        pendingCommands.append((object, method, command, json))
    }

    /// Unity起動後の保険。`UnityReady` を送らない古いUnityエクスポートでビルドされた場合でも、
    /// 溜めたコマンドが永久に送られない(=走行が始まらない)ことにはしない。
    /// `UnityLauncher.launch()` が起動完了後に呼ぶ。
    func flushIfReadySignalMissing() {
        guard !isUnityReady else { return }
        print("[UnityBridge] UnityReady が届かないまま起動から時間が経過 — 古いエクスポートの可能性。溜めたコマンドを送ります")
        flushPendingCommands()
    }

    /// `UnityReady` 受信時: 溜めたコマンドを送った順に流し、以後は直接送る。
    private func flushPendingCommands() {
        isUnityReady = true
#if canImport(UnityFramework)
        let queued = pendingCommands
        pendingCommands.removeAll()
        if !queued.isEmpty {
            print("[UnityBridge] Unity準備完了 — 起動待ちのコマンド \(queued.count) 件を送信")
        }
        for c in queued {
            UnityFramework.getInstance()?.sendMessageToGO(
                withName: c.object, functionName: c.method, message: c.json)
        }
#endif
    }

    /// Simulate Unity responses during development (inactive in production builds)
    private func simulateUnityResponse(event: String) {
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { [weak self] in
            guard let self else { return }
            switch event {
            case "StartSession":
                self.avatarState = .run
                self.gpsStatus = .active
            case "UpdateMetrics":
                // **もっともらしい値を返さないこと。**
                // 以前はここで同期率78〜96%、M2P 14〜19msという乱数を返していた。
                // どちらも「要求を満たしているように見える」範囲に収まるため、
                // UnityFramework が未リンクなことに気づかないまま、
                // 画面の数字を実測として読んでしまう。
                // -1 は「値が無い」の意味で、UI側は未計測として扱う
                self.avatarSyncRate = -1
                self.motionToPhotonMs = -1
            case "EndSession":
                self.avatarState = .goal
            case "StopBoothDemo":
                // 未リンク時は進行(BoothDemoProgress)を作らない — 偽の進行は実機の動作と
                // 見分けがつかない。中断の応答だけ返して画面を待機へ戻せるようにする
                self.lastBoothDemoEnd = BoothDemoEnd(mode: "", completed: false, reason: "stopped")
            case "ConnectXREAL":
                self.gpsStatus = .searching
            case "RequestHistory":
                // シミュレータ用のダミー履歴(実機ではUnityのJSON DBから届く)。
                // 端末への保存はしない — 実データと混ざらないように
                self.historyLoaded = true
                self.history = [
                    HistoryEntry(dateIso: "2026-07-08T07:12:00", distanceKm: 5.0,
                                 elapsedSeconds: 1610, averageSync: 91.2, grade: "S"),
                    HistoryEntry(dateIso: "2026-07-05T18:40:00", distanceKm: 3.2,
                                 elapsedSeconds: 1064, averageSync: 83.5, grade: "A"),
                    HistoryEntry(dateIso: "2026-07-01T06:55:00", distanceKm: 2.1,
                                 elapsedSeconds: 705, averageSync: 76.8, grade: "B"),
                ]
            default: break
            }
        }
    }

#if DEBUG
    /// 通知が届いたことと、読めなければその理由だけ出す。本処理の guard はそのまま。
    private static func debugLogIncomingUnityMessage(_ jsonString: String) {
        guard let data = jsonString.data(using: .utf8) else {
            print("[ResultDebug] 受信を捨てます reason=UTF-8にできない raw=\(debugRawPrefix(jsonString))")
            return
        }
        guard let dict = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
            print("[ResultDebug] 受信を捨てます reason=JSONとして読めない raw=\(debugRawPrefix(jsonString))")
            return
        }
        guard let event = dict["event"] as? String else {
            print("[ResultDebug] 受信を捨てます reason=eventが文字列でない raw=\(debugRawPrefix(jsonString))")
            return
        }
        print("[ResultDebug] 受信 event=\(event)")
        if event == "SessionEnded" {
            print("[ResultDebug] SessionEnded raw=\(jsonString)")
        }
    }

    private static func debugRawPrefix(_ jsonString: String) -> String {
        let limit = 120
        if jsonString.count <= limit { return jsonString }
        return String(jsonString.prefix(limit)) + "…"
    }

    /// SessionEnded の各項目が、既存の as? で取れるかを出す。代入はしない。
    private static func debugLogSessionEndedFields(_ dict: [String: Any]) {
        func line(_ key: String, castOK: Bool) {
            let value = dict[key]
            let typeName = value.map { String(describing: type(of: $0)) } ?? "nil"
            let shown = value.map { String(describing: $0) } ?? "nil"
            print("[ResultDebug] \(key) type=\(typeName) castOK=\(castOK) value=\(shown)")
        }
        line("grade", castOK: dict["grade"] as? String != nil)
        line("rank", castOK: dict["rank"] as? String != nil)
        line("averageSync", castOK: dict["averageSync"] as? Double != nil)
        line("distanceKm", castOK: dict["distanceKm"] as? Double != nil)
        line("elapsedSeconds", castOK: dict["elapsedSeconds"] as? Double != nil)
        line("calories", castOK: dict["calories"] as? Double != nil)
        line("saved", castOK: dict["saved"] as? Bool != nil)
    }
#endif
}

// MARK: - AR Session Manager (coordinates Unity + sensors)
final class ARSessionManager: ObservableObject {
    static let shared = ARSessionManager()
    private let bridge = UnityBridge.shared

    @Published var isSessionActive = false

    /// 画面表示用の距離(km)。GPS未取得の間は設定ペースからの推定で連続性を保つ。
    /// **推定値はUnityのゴール判定やHealthKitへは渡さない**(H3)
    @Published var currentDistance: Double = 0

    /// 実測(CoreLocation)のみの距離(km)。Unityへ送るのはこちら
    @Published var measuredDistanceKm: Double = 0

    /// currentDistance に推定分が含まれているか(HUDの「推定」表示用)
    @Published var isDistanceEstimated = false

    @Published var elapsedSeconds: Int = 0

    /// 目標ペースのアバターとの差(計算部品 PaceGap)。View はまだ購読しない。
    /// 走行開始で nil に戻し、終了後も次の開始までは最後の値を残す。
    @Published private(set) var paceGap: PaceGapSnapshot?

    private var timer: Timer?

    /// 経過時間の基準となる実時刻。タイマーの発火回数を数えると
    /// バックグラウンド・タイマー合体で過少カウントになるため壁時計で測る(H4)
    private var startDate: Date?

    /// 最後にUnityへ送った測位サンプルの時刻。同じfixを再送しないための番兵(C2)
    private var lastSentFixDate: Date?

    /// 設定ペース(推定距離の算出に使う)
    private var configuredPaceKmH: Double = 0

    /// この走行で選んだレーンの1周(m)。レーン以外は nil(グラス切断からの再スタートでも保つ)
    private(set) var lapLengthMeters: Double?

    /// 速度のならし(PaceMetrics)。走行開始で作り直す
    private var speedSmoother = SpeedSmoother()

    /// ゴースト競走中は差の計算をしない
    private var isGhostRun = false

    /// 最後に latestFixAcceptedForMetrics == true だった GPS の時刻。
    /// PaceGap の実測距離に使う鮮度判定用(Unity の locationSampleFresh とは別)
    private var lastAcceptedFixDateForPaceGap: Date?

    /// PaceGap に実測距離を載せてよい、受理済み GPS からの最大経過秒
    private let paceGapFixMaxAgeSeconds: TimeInterval = 5

    #if DEBUG
    /// DEBUG ログの間引き用
    private var lastPaceGapLogDate: Date?
    private let paceGapLogIntervalSeconds: TimeInterval = 3
    #endif

    func start(paceKmH: Double, distanceKm: Double, ghostDateIso: String? = nil,
               hideUnityHud: Bool = false, routeLatLon: [Double]? = nil, selfPaced: Bool = false,
               lapLengthMeters: Double? = nil, hudOnlyWithoutGps: Bool = false) {
        isSessionActive = true
        self.lapLengthMeters = lapLengthMeters
        startDate = Date()
        elapsedSeconds = 0
        currentDistance = 0
        measuredDistanceKm = 0
        isDistanceEstimated = false
        lastSentFixDate = nil
        configuredPaceKmH = paceKmH
        paceGap = nil
        speedSmoother = SpeedSmoother()
        isGhostRun = (ghostDateIso?.isEmpty == false)
        lastAcceptedFixDateForPaceGap = nil
        #if DEBUG
        lastPaceGapLogDate = nil
        #endif

        // 実測センサー起動: CoreLocation(距離/速度) + HealthKit(心拍・Watch経由)
        LocationTracker.shared.start()
        HeartRateMonitor.shared.start()
        // 開発者モードで「頭の向き: グラスのIMU」を選んでいれば、準備画面で押し忘れていても読み始める
        let headYawSource = HeadYawSourceSetting.read(.standard)
        if headYawSource.startsGlassImuWithRun, !XrealImuReceiver.shared.isForRun {
            XrealImuReceiver.shared.startForRun()
        }
        bridge.setHeadYawSource(headYawSource)
        // §10(連続稼働60分・電池30%以上)の確認用に、開始時の電池・発熱を残す
        PowerMonitor.shared.runStarted()
        // 途中でアプリが落ちたら、次の起動のホームで「前回の記録」を「-」にする(タスク表 S3)
        RunInterruption.markStarted(in: .standard)

        bridge.startSession(targetPaceKmH: paceKmH, distanceKm: distanceKm,
                            ghostDateIso: ghostDateIso, hideUnityHud: hideUnityHud,
                            routeLatLon: routeLatLon, selfPaced: selfPaced,
                            lapLengthMeters: lapLengthMeters, hudOnlyWithoutGps: hudOnlyWithoutGps)

        // 実測が届くたびに送る — 画面ロック中もCoreLocationは動き続けるため、
        // タイマーが止まってもUnityへの供給が途切れない(M3)
        LocationTracker.shared.onNewFix = { [weak self] in
            self?.pumpMetrics(estimateWhenNoGps: false)
        }

        // タイマーはHUD更新と、GPSが無い環境での推定距離の前進を担当する
        timer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in
            self?.pumpMetrics(estimateWhenNoGps: true)
        }
    }

    /// Unityへメトリクスを1回送る。
    /// - Parameter estimateWhenNoGps: GPS未取得時に表示用距離を推定で前進させるか
    ///   (タイマー駆動のときだけ true。実測駆動では二重に進めない)
    private func pumpMetrics(estimateWhenNoGps: Bool) {
        guard isSessionActive else { return }
        let tracker = LocationTracker.shared

        // 経過時間は壁時計から算出(タイマーの発火回数に依存しない — H4)
        if let start = startDate {
            elapsedSeconds = max(0, Int(Date().timeIntervalSince(start)))
        }

        // 距離: 実測と表示用を分離する(H3)
        measuredDistanceKm = tracker.totalDistanceKm
        if measuredDistanceKm > 0.001 {
            currentDistance = measuredDistanceKm
            isDistanceEstimated = false
        } else if estimateWhenNoGps {
            // 表示の連続性のためだけの推定。Unityへは送らない
            currentDistance += configuredPaceKmH / 3600
            isDistanceEstimated = true
        }

        // ペース: GPS実測だけをUnityへ送る。設定ペースは「目標」であって実測ではない。
        // GPS未取得時に設定値を送ると、静止中でもSync 100%と誤判定される。
        let gpsSpeed = tracker.currentSpeedKmH
        let speedIsMeasured = tracker.hasValidSpeedMeasurement
        let measuredPace = speedIsMeasured ? gpsSpeed : 0

        // 心拍: HealthKit実測(Watch装着時)のみ。未取得は0=不明として送る(H2)
        let bpm = HeartRateMonitor.shared.latestBpm

        // 測位サンプルは「前回送ったfixと違う」ときだけ添付する。
        // 同じfixを毎秒再送すると、Unity側の更新途絶タイマーが永久にリセットされ
        // F-09のロスト判定(1.5秒途絶)が成立しなくなる(C2)
        let fixDate = tracker.latestFixDate
        let isNewFix = fixDate != nil && fixDate != lastSentFixDate

        if isNewFix {
            lastSentFixDate = fixDate
            let acceptedForMetrics = tracker.latestFixAcceptedForMetrics
            bridge.updateRunnerMetrics(
                paceKmH: acceptedForMetrics ? measuredPace : 0,
                heartRate: bpm,
                distanceKm: measuredDistanceKm,
                gpsLatitude: tracker.latestLatitude,
                gpsLongitude: tracker.latestLongitude,
                gpsAccuracy: tracker.latestAccuracyMeters,
                locationSampleFresh: acceptedForMetrics,
                speedSampleValid: acceptedForMetrics && speedIsMeasured
            )
        } else {
            // 測位は添付せず、実測ペースも0(不明)にする。キャッシュ距離は画面の
            // 連続性用に送るが locationSampleFresh=false のためUnityの鮮度は更新しない。
            bridge.updateRunnerMetrics(
                paceKmH: 0,
                heartRate: bpm,
                distanceKm: measuredDistanceKm
            )
        }

        // --- PaceGap / SpeedSmoother(追加。Unity 送信・距離推定には影響させない) ---
        if isNewFix {
            if tracker.latestFixAcceptedForMetrics, let fixDate {
                lastAcceptedFixDateForPaceGap = fixDate
            }
            // LocationTracker は km/h しか出さないため m/s に戻す。無効時は -1 を渡し smoother 側で捨てる
            let speedMs = tracker.hasValidSpeedMeasurement
                ? tracker.currentSpeedKmH / 3.6
                : -1
            speedSmoother.add(
                speedMetersPerSecond: speedMs,
                at: tracker.latestFixDate ?? Date()
            )
        }
        updatePaceGapSnapshot()
    }

    /// PaceGap.snapshot を計算して `paceGap` に載せる。ゴースト中は nil。
    private func updatePaceGapSnapshot() {
        if isGhostRun {
            paceGap = nil
            return
        }

        let now = Date()
        let elapsed: Double
        if let start = startDate {
            elapsed = max(0, now.timeIntervalSince(start))
        } else {
            elapsed = Double(elapsedSeconds)
        }

        let runnerMeters: Double?
        if !isDistanceEstimated,
           let acceptedAt = lastAcceptedFixDateForPaceGap,
           now.timeIntervalSince(acceptedAt) <= paceGapFixMaxAgeSeconds {
            runnerMeters = measuredDistanceKm * 1000
        } else {
            runnerMeters = nil
        }

        let snapshot = PaceGap.snapshot(
            targetPaceKmH: configuredPaceKmH,
            elapsedSeconds: elapsed,
            runnerDistanceMeters: runnerMeters,
            smoothedSpeedKmH: speedSmoother.smoothedSpeedKmH(at: now)
        )
        paceGap = snapshot

        #if DEBUG
        let shouldLog: Bool
        if let last = lastPaceGapLogDate {
            shouldLog = now.timeIntervalSince(last) >= paceGapLogIntervalSeconds
        } else {
            shouldLog = true
        }
        if shouldLog {
            lastPaceGapLogDate = now
            let runnerText = snapshot.runnerDistanceMeters.map { String(format: "%.1f", $0) } ?? "nil"
            let gapM = snapshot.gapMeters.map { String(format: "%.1f", $0) } ?? "nil"
            let gapS = snapshot.gapSeconds.map { String(format: "%.1f", $0) } ?? "nil"
            let speed = snapshot.smoothedSpeedKmH.map { String(format: "%.1f", $0) } ?? "nil"
            print(String(
                format: "[PaceGap] t=%.1fs avatar=%.1fm runner=%@ gapM=%@ gapS=%@ speed=%@ reliable=%@",
                snapshot.elapsedSeconds,
                snapshot.avatarDistanceMeters,
                runnerText, gapM, gapS, speed,
                snapshot.isReliable ? "true" : "false"
            ))
        }
        #endif
    }

    func end() {
        endLocally()
        bridge.endSession()
    }

    /// Unity側が先に終了した場合(目標距離到達の自動ゴール)用。
    /// EndSessionを再送せずローカルのタイマー/状態のみ停止する。
    func endLocally() {
        timer?.invalidate()
        timer = nil
        startDate = nil
        isSessionActive = false
        LocationTracker.shared.onNewFix = nil
        LocationTracker.shared.stop()
        HeartRateMonitor.shared.stop()
        PowerMonitor.shared.runEnded()
        // AirPods の頭の向きは走行のためだけに使う(準備画面で「接続」を押したときから終了まで)
        HeadphoneHeadTracker.shared.stop()
        // グラスのIMU(頭のヨー・CSV の加速度)も同じ — 走行のためだけに使う
        XrealImuReceiver.shared.stop()
        RunInterruption.markEnded(in: .standard)
    }
}
