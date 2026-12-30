using System;
using System.Collections.Generic;
using System.Globalization;

namespace SolDisplay.App
{
    /// <summary>20-language UI localization for the Windows PC program, including Arabic RTL.</summary>
    public static class WinStrings
    {
        public static readonly KeyValuePair<string, string>[] Languages =
        {
            new KeyValuePair<string, string>("ko", "한국어"),
            new KeyValuePair<string, string>("en", "English"),
            new KeyValuePair<string, string>("ja", "日本語"),
            new KeyValuePair<string, string>("zh-Hans", "简体中文"),
            new KeyValuePair<string, string>("zh-Hant", "繁體中文"),
            new KeyValuePair<string, string>("de", "Deutsch"),
            new KeyValuePair<string, string>("fr", "Français"),
            new KeyValuePair<string, string>("es", "Español"),
            new KeyValuePair<string, string>("it", "Italiano"),
            new KeyValuePair<string, string>("pt", "Português"),
            new KeyValuePair<string, string>("nl", "Nederlands"),
            new KeyValuePair<string, string>("pl", "Polski"),
            new KeyValuePair<string, string>("ru", "Русский"),
            new KeyValuePair<string, string>("vi", "Tiếng Việt"),
            new KeyValuePair<string, string>("th", "ไทย"),
            new KeyValuePair<string, string>("id", "Bahasa Indonesia"),
            new KeyValuePair<string, string>("ms", "Bahasa Melayu"),
            new KeyValuePair<string, string>("hi", "हिन्दी"),
            new KeyValuePair<string, string>("ar", "العربية"),
            new KeyValuePair<string, string>("tr", "Türkçe"),
        };

        private static readonly Dictionary<string, Dictionary<string, string>> Tables = Build();

        public static string DetectSystemLanguage()
        {
            var c = CultureInfo.CurrentUICulture;
            string name = c.Name;
            if (name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase)) return "zh-Hant";
            if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return "zh-Hans";
            string two = c.TwoLetterISOLanguageName.ToLowerInvariant();
            return Tables.ContainsKey(two) ? two : "en";
        }

        public static bool IsRtl(string lang) { return lang == "ar"; }

        public static string Get(string lang, string key)
        {
            Dictionary<string, string> t;
            string v;
            if (lang != null && Tables.TryGetValue(lang, out t) && t.TryGetValue(key, out v)) return v;
            if (Tables["en"].TryGetValue(key, out v)) return v;
            return key;
        }

        private static Dictionary<string, Dictionary<string, string>> Build()
        {
            var all = new Dictionary<string, Dictionary<string, string>>();
            all["ko"] = Map(
                "addr_label", "휴대폰 앱에 입력할 주소",
                "copy", "주소 복사",
                "copied", "주소를 복사했습니다",
                "qr_show", "QR 코드로 연결",
                "qr_hide", "QR 코드 닫기",
                "qr_refresh", "새 QR 코드",
                "qr_hint", "휴대폰 Sol Display 앱에서 이 QR 코드를 스캔하세요 ({0}초 남음)",
                "left_note", "휴대폰과 PC를 같은 Wi-Fi에 연결하면 앱에서 이 PC를 자동으로 찾습니다. 새 기기는 여기에서 허용해야만 연결됩니다.",
                "no_net", "네트워크 연결 없음",
                "waiting", "연결 대기 중",
                "streaming", "기기 {0}대에 화면 전송 중",
                "port_busy", "포트 {0}을 다른 프로그램이 사용 중입니다",
                "sec_display", "휴대폰으로 보낼 화면",
                "role_ext", "확장 화면",
                "role_dup", "화면 복제",
                "btn_ext_add", "확장 화면 추가",
                "btn_ext_rem", "확장 화면 제거",
                "btn_drv_install", "가상 모니터 드라이버 설치",
                "btn_drv_remove", "가상 드라이버 제거",
                "note_ext_active", "확장 화면으로 창을 옮기면 휴대폰에 나타납니다. 바꾼 화면은 다음 연결부터 적용됩니다.",
                "note_ext_ready", "가상 모니터 드라이버를 설치하거나 확장 화면을 추가하면 휴대폰을 독립된 두 번째 모니터로 사용할 수 있습니다.",
                "note_ext_none", "현재 확장 화면이 없어 화면 복제만 가능합니다. 가상 모니터 드라이버를 설치하면 일반 PC에서도 독립 확장 모니터를 사용할 수 있습니다.",
                "res_label", "확장 화면 해상도",
                "sec_devices", "승인한 기기",
                "no_devices", "아직 승인한 기기가 없습니다. 휴대폰 앱에서 QR 코드를 스캔하거나 이 PC를 선택해 주세요.",
                "allow_input", "입력 허용",
                "revoke", "승인 철회",
                "live", "화면 전송 중",
                "expires", "승인 만료 {0}",
                "sec_settings", "설정",
                "autostart", "Windows를 시작할 때 자동 실행",
                "lang_label", "언어",
                "diag_label", "상태 및 진단",
                "diag_drv_ok", "가상 모니터 드라이버: 정상 작동 ({0})",
                "diag_drv_no", "가상 모니터 드라이버: 미설치 (SignPath 정식 서명 MIT 드라이버 지원)",
                "tray_open", "열기",
                "tray_exit", "종료",
                "already_running", "Sol Display가 이미 실행 중입니다. 작업 표시줄 알림 영역에서 열 수 있습니다.",
                "app_title", "Sol Display 연결 승인",
                "app_q", "이 기기에서 PC 화면을 보도록 허용할까요?",
                "app_code_help", "휴대폰에 표시된 숫자와 같을 때만 허용해 주세요. 다르면 거부해야 합니다.",
                "app_qr_help", "QR 코드로 요청된 연결입니다. 본인의 기기가 맞으면 허용을 눌러 주세요.",
                "app_allow_input", "마우스와 키보드 입력도 허용",
                "deny", "거부",
                "allow", "허용"
            );
            all["en"] = Map(
                "addr_label", "Address for the mobile app",
                "copy", "Copy address",
                "copied", "Address copied",
                "qr_show", "Connect with QR",
                "qr_hide", "Hide QR code",
                "qr_refresh", "Refresh QR",
                "qr_hint", "Scan with Sol Display on your phone ({0}s left)",
                "left_note", "When your phone and PC share the same Wi-Fi, the app finds this PC automatically. New devices must be approved here.",
                "no_net", "No network",
                "waiting", "Waiting for connection",
                "streaming", "Streaming to {0} device(s)",
                "port_busy", "Port {0} is already in use",
                "sec_display", "Display to send",
                "role_ext", "Extended",
                "role_dup", "Mirror",
                "btn_ext_add", "Add extended display",
                "btn_ext_rem", "Remove extended display",
                "btn_drv_install", "Install virtual display driver",
                "btn_drv_remove", "Remove virtual driver",
                "note_ext_active", "Drag windows onto the extended display to show them on your phone. Changes apply on next connection.",
                "note_ext_ready", "Add an extended display or install the signed virtual display driver to use your phone as a true second monitor.",
                "note_ext_none", "Only mirroring is active right now. Install the signed virtual display driver to create an independent extended monitor.",
                "res_label", "Extended display resolution",
                "sec_devices", "Approved devices",
                "no_devices", "No approved devices yet. Scan the QR code or select this PC in the mobile app.",
                "allow_input", "Allow input",
                "revoke", "Revoke",
                "live", "Streaming",
                "expires", "Expires {0}",
                "sec_settings", "Settings",
                "autostart", "Start automatically with Windows",
                "lang_label", "Language",
                "diag_label", "Status & diagnostics",
                "diag_drv_ok", "Virtual display driver: Active ({0})",
                "diag_drv_no", "Virtual display driver: Not installed (SignPath-signed MIT driver included)",
                "tray_open", "Open",
                "tray_exit", "Exit",
                "already_running", "Sol Display is already running in the notification area.",
                "app_title", "Sol Display Connection Approval",
                "app_q", "Allow this device to view your PC screen?",
                "app_code_help", "Choose Allow only if the number matches your phone. Otherwise choose Deny.",
                "app_qr_help", "This connection was requested by QR scan. Choose Allow if this is your device.",
                "app_allow_input", "Also allow mouse and keyboard input",
                "deny", "Deny",
                "allow", "Allow"
            );
            all["ja"] = Map(
                "addr_label", "スマホアプリに入力するアドレス", "copy", "アドレスをコピー", "copied", "コピーしました",
                "qr_show", "QRコードで接続", "qr_hide", "QRコードを閉じる", "qr_refresh", "QRを更新",
                "qr_hint", "Sol Displayアプリでスキャンしてください（残り{0}秒）",
                "left_note", "同じWi-Fiに接続すると自動でPCが見つかります。新しい端末はここで許可が必要です。",
                "no_net", "ネットワーク未接続", "waiting", "接続待機中", "streaming", "{0}台に画面を送信中",
                "port_busy", "ポート{0}は使用中です", "sec_display", "送信する画面", "role_ext", "拡張画面", "role_dup", "ミラー",
                "btn_ext_add", "拡張画面を追加", "btn_ext_rem", "拡張画面を削除", "btn_drv_install", "仮想ディスプレイをインストール",
                "btn_drv_remove", "仮想ドライバーを削除",
                "note_ext_active", "拡張画面にウィンドウを移動するとスマホに表示されます。",
                "note_ext_ready", "仮想ディスプレイまたは拡張画面を追加して独立したサブモニターとして使えます。",
                "note_ext_none", "現在はミラーリングのみ有効です。仮想ドライバーをインストールすると拡張画面が使えます。",
                "res_label", "拡張画面の解像度", "sec_devices", "承認済みの端末",
                "no_devices", "承認済みの端末はありません。アプリからQRコードをスキャンするかこのPCを選択してください。",
                "allow_input", "入力を許可", "revoke", "取り消す", "live", "送信中", "expires", "期限 {0}",
                "sec_settings", "設定", "autostart", "Windows起動時に自動実行", "lang_label", "言語",
                "diag_label", "状態と診断", "diag_drv_ok", "仮想ディスプレイ: 有効 ({0})", "diag_drv_no", "仮想ディスプレイ: 未インストール",
                "tray_open", "開く", "tray_exit", "終了", "already_running", "Sol Displayはすでに実行中です。",
                "app_title", "Sol Display 接続承認", "app_q", "この端末にPC画面の表示を許可しますか？",
                "app_code_help", "スマホと同じ番号のときのみ許可してください。", "app_qr_help", "QRコードからの接続要求です。",
                "app_allow_input", "マウスとキーボードの操作も許可", "deny", "拒否", "allow", "許可"
            );
            all["zh-Hans"] = Map(
                "addr_label", "手机应用连接地址", "copy", "复制地址", "copied", "已复制地址",
                "qr_show", "二维码连接", "qr_hide", "隐藏二维码", "qr_refresh", "刷新二维码",
                "qr_hint", "使用手机 Sol Display 扫描二维码（剩余 {0} 秒）",
                "left_note", "手机和电脑在同一 Wi-Fi 下会自动发现此电脑。新设备需在此批准。",
                "no_net", "无网络连接", "waiting", "等待连接", "streaming", "正在向 {0} 台设备投屏",
                "port_busy", "端口 {0} 已被占用", "sec_display", "要发送的屏幕", "role_ext", "扩展屏幕", "role_dup", "镜像",
                "btn_ext_add", "添加扩展屏", "btn_ext_rem", "移除扩展屏", "btn_drv_install", "安装虚拟显示器驱动",
                "btn_drv_remove", "卸载虚拟驱动",
                "note_ext_active", "将窗口拖到扩展屏即可在手机上显示。",
                "note_ext_ready", "安装虚拟显示器驱动或添加扩展屏，将手机作为独立副屏使用。",
                "note_ext_none", "当前仅支持镜像。安装官方签名虚拟显示器驱动即可启用独立扩展屏。",
                "res_label", "扩展屏分辨率", "sec_devices", "已批准的设备",
                "no_devices", "暂无已批准设备。请在手机应用中扫描二维码或选择此电脑。",
                "allow_input", "允许输入", "revoke", "撤销", "live", "传输中", "expires", "有效期至 {0}",
                "sec_settings", "设置", "autostart", "随 Windows 自动启动", "lang_label", "语言",
                "diag_label", "状态与诊断", "diag_drv_ok", "虚拟显示器驱动：正常 ({0})", "diag_drv_no", "虚拟显示器驱动：未安装",
                "tray_open", "打开", "tray_exit", "退出", "already_running", "Sol Display 已在系统托盘运行。",
                "app_title", "Sol Display 连接批准", "app_q", "允许此设备查看您的电脑屏幕吗？",
                "app_code_help", "仅当数字与手机一致时点击允许。", "app_qr_help", "此连接由二维码扫描发起。",
                "app_allow_input", "同时允许鼠标和键盘控制", "deny", "拒绝", "allow", "允许"
            );
            all["zh-Hant"] = Map(
                "addr_label", "手機應用程式連線位址", "copy", "複製位址", "copied", "已複製位址",
                "qr_show", "QR 碼連線", "qr_hide", "隱藏 QR 碼", "qr_refresh", "重新整理 QR 碼",
                "qr_hint", "使用手機 Sol Display 掃描此 QR 碼（剩餘 {0} 秒）",
                "left_note", "手機與電腦在同一 Wi-Fi 下會自動找到此電腦。新裝置須在此核准。",
                "no_net", "無網路連線", "waiting", "等待連線", "streaming", "正在傳送畫面至 {0} 台裝置",
                "port_busy", "連接埠 {0} 已被使用", "sec_display", "要傳送的螢幕", "role_ext", "延伸螢幕", "role_dup", "鏡像",
                "btn_ext_add", "新增延伸螢幕", "btn_ext_rem", "移除延伸螢幕", "btn_drv_install", "安裝虛擬顯示器驅動程式",
                "btn_drv_remove", "移除虛擬驅動程式",
                "note_ext_active", "將視窗拖曳至延伸螢幕即可在手機上顯示。",
                "note_ext_ready", "安裝虛擬顯示器驅動程式或新增延伸螢幕，將手機當作獨立副螢幕。",
                "note_ext_none", "目前僅能使用鏡像。安裝已簽署的虛擬顯示器驅動程式即可啟用延伸螢幕。",
                "res_label", "延伸螢幕解析度", "sec_devices", "已核准的裝置",
                "no_devices", "尚未有核准的裝置。請在手機應用程式中掃描 QR 碼或選擇此電腦。",
                "allow_input", "允許輸入", "revoke", "撤銷", "live", "傳送中", "expires", "到期日 {0}",
                "sec_settings", "設定", "autostart", "開機時自動啟動", "lang_label", "語言",
                "diag_label", "狀態與診斷", "diag_drv_ok", "虛擬顯示器驅動程式：已啟用 ({0})", "diag_drv_no", "虛擬顯示器驅動程式：未安裝",
                "tray_open", "開啟", "tray_exit", "結束", "already_running", "Sol Display 已在系統匣中執行。",
                "app_title", "Sol Display 連線核准", "app_q", "要允許此裝置檢視電腦畫面嗎？",
                "app_code_help", "僅當數字與手機相同時才按允許。", "app_qr_help", "此連線透過 QR 碼掃描發起。",
                "app_allow_input", "同時允許滑鼠與鍵盤輸入", "deny", "拒絕", "allow", "允許"
            );
            all["de"] = Map(
                "addr_label", "Adresse für die App", "copy", "Adresse kopieren", "copied", "Kopiert",
                "qr_show", "Per QR verbinden", "qr_hide", "QR ausblenden", "qr_refresh", "Neuer QR",
                "qr_hint", "In Sol Display scannen ({0}s übrig)", "left_note", "Im selben WLAN findet die App diesen PC automatisch.",
                "no_net", "Kein Netzwerk", "waiting", "Warte auf Verbindung", "streaming", "Übertragung an {0} Gerät(e)",
                "port_busy", "Port {0} ist belegt", "sec_display", "Bildschirm auswählen", "role_ext", "Erweitert", "role_dup", "Spiegeln",
                "btn_ext_add", "Erweiterten Monitor hinzufügen", "btn_ext_rem", "Erweiterten Monitor entfernen",
                "btn_drv_install", "Virtuellen Display-Treiber installieren", "btn_drv_remove", "Treiber entfernen",
                "note_ext_active", "Ziehen Sie Fenster auf den erweiterten Bildschirm.", "note_ext_ready", "Installieren Sie den virtuellen Display-Treiber für einen echten Zweitmonitor.",
                "note_ext_none", "Derzeit ist nur Spiegeln aktiv.", "res_label", "Auflösung", "sec_devices", "Zugelassene Geräte",
                "no_devices", "Noch keine Geräte zugelassen.", "allow_input", "Eingabe erlauben", "revoke", "Entfernen",
                "live", "Aktiv", "expires", "Läuft ab {0}", "sec_settings", "Einstellungen",
                "autostart", "Mit Windows starten", "lang_label", "Sprache", "diag_label", "Status & Diagnose",
                "diag_drv_ok", "Virtueller Treiber: Aktiv ({0})", "diag_drv_no", "Virtueller Treiber: Nicht installiert",
                "tray_open", "Öffnen", "tray_exit", "Beenden", "already_running", "Sol Display läuft bereits.",
                "app_title", "Sol Display Verbindung", "app_q", "Diesem Gerät Zugriff auf den Bildschirm erlauben?",
                "app_code_help", "Nur erlauben, wenn der Code übereinstimmt.", "app_qr_help", "Per QR-Code angefordert.",
                "app_allow_input", "Maus- und Tastatureingabe erlauben", "deny", "Ablehnen", "allow", "Erlauben"
            );
            all["fr"] = Map(
                "addr_label", "Adresse pour l'application", "copy", "Copier l'adresse", "copied", "Adresse copiée",
                "qr_show", "Connexion par QR", "qr_hide", "Masquer le QR", "qr_refresh", "Nouveau QR",
                "qr_hint", "Scannez dans Sol Display ({0}s)", "left_note", "Sur le même Wi-Fi, l'application trouve automatiquement ce PC.",
                "no_net", "Aucun réseau", "waiting", "En attente de connexion", "streaming", "Diffusion vers {0} appareil(s)",
                "port_busy", "Le port {0} est occupé", "sec_display", "Écran à partager", "role_ext", "Étendu", "role_dup", "Dupliqué",
                "btn_ext_add", "Ajouter un écran étendu", "btn_ext_rem", "Supprimer l'écran étendu",
                "btn_drv_install", "Installer le pilote d'affichage virtuel", "btn_drv_remove", "Supprimer le pilote",
                "note_ext_active", "Déplacez vos fenêtres vers l'écran étendu.", "note_ext_ready", "Installez le pilote virtuel signé pour un vrai second écran.",
                "note_ext_none", "Seule la duplication est active actuellement.", "res_label", "Résolution", "sec_devices", "Appareils approuvés",
                "no_devices", "Aucun appareil approuvé.", "allow_input", "Autoriser l'entrée", "revoke", "Révoquer",
                "live", "En cours", "expires", "Expire le {0}", "sec_settings", "Paramètres",
                "autostart", "Lancer au démarrage de Windows", "lang_label", "Langue", "diag_label", "État et diagnostic",
                "diag_drv_ok", "Pilote virtuel : Actif ({0})", "diag_drv_no", "Pilote virtuel : Non installé",
                "tray_open", "Ouvrir", "tray_exit", "Quitter", "already_running", "Sol Display est déjà ouvert.",
                "app_title", "Approbation Sol Display", "app_q", "Autoriser cet appareil à voir votre écran ?",
                "app_code_help", "Autorisez uniquement si les chiffres correspondent.", "app_qr_help", "Connexion demandée par QR.",
                "app_allow_input", "Autoriser aussi la souris et le clavier", "deny", "Refuser", "allow", "Autoriser"
            );
            all["es"] = Map(
                "addr_label", "Dirección para la app", "copy", "Copiar dirección", "copied", "Copiada",
                "qr_show", "Conectar con QR", "qr_hide", "Ocultar QR", "qr_refresh", "Nuevo QR",
                "qr_hint", "Escanea desde Sol Display ({0}s)", "left_note", "En el mismo Wi-Fi, la app encuentra este PC automáticamente.",
                "no_net", "Sin red", "waiting", "Esperando conexión", "streaming", "Transmitiendo a {0} dispositivo(s)",
                "port_busy", "El puerto {0} está en uso", "sec_display", "Pantalla para enviar", "role_ext", "Extendida", "role_dup", "Duplicar",
                "btn_ext_add", "Añadir pantalla extendida", "btn_ext_rem", "Quitar pantalla extendida",
                "btn_drv_install", "Instalar controlador virtual", "btn_drv_remove", "Quitar controlador",
                "note_ext_active", "Arrastra ventanas a la pantalla extendida.", "note_ext_ready", "Instala el controlador virtual firmado para usar un segundo monitor real.",
                "note_ext_none", "Solo está activo el modo duplicar.", "res_label", "Resolución", "sec_devices", "Dispositivos aprobados",
                "no_devices", "Aún no hay dispositivos aprobados.", "allow_input", "Permitir entrada", "revoke", "Revocar",
                "live", "Transmitiendo", "expires", "Caduca {0}", "sec_settings", "Ajustes",
                "autostart", "Iniciar con Windows", "lang_label", "Idioma", "diag_label", "Estado y diagnóstico",
                "diag_drv_ok", "Controlador virtual: Activo ({0})", "diag_drv_no", "Controlador virtual: No instalado",
                "tray_open", "Abrir", "tray_exit", "Salir", "already_running", "Sol Display ya se está ejecutando.",
                "app_title", "Aprobar conexión Sol Display", "app_q", "¿Permitir que este dispositivo vea tu pantalla?",
                "app_code_help", "Permite solo si los números coinciden.", "app_qr_help", "Solicitado por código QR.",
                "app_allow_input", "Permitir también ratón y teclado", "deny", "Rechazar", "allow", "Permitir"
            );
            all["it"] = Map(
                "addr_label", "Indirizzo per l'app", "copy", "Copia indirizzo", "copied", "Copiato",
                "qr_show", "Connetti con QR", "qr_hide", "Nascondi QR", "qr_refresh", "Nuovo QR",
                "qr_hint", "Scansiona con Sol Display ({0}s)", "left_note", "Sullo stesso Wi-Fi, l'app trova questo PC automaticamente.",
                "no_net", "Nessuna rete", "waiting", "In attesa di connessione", "streaming", "Trasmissione a {0} dispositivo/i",
                "port_busy", "Porta {0} occupata", "sec_display", "Schermo da inviare", "role_ext", "Esteso", "role_dup", "Duplica",
                "btn_ext_add", "Aggiungi schermo esteso", "btn_ext_rem", "Rimuovi schermo esteso",
                "btn_drv_install", "Installa driver virtuale", "btn_drv_remove", "Rimuovi driver",
                "note_ext_active", "Trascina le finestre sullo schermo esteso.", "note_ext_ready", "Installa il driver virtuale firmato per un secondo monitor reale.",
                "note_ext_none", "Al momento è attiva solo la duplicazione.", "res_label", "Risoluzione", "sec_devices", "Dispositivi approvati",
                "no_devices", "Nessun dispositivo approvato.", "allow_input", "Consenti input", "revoke", "Revoca",
                "live", "In trasmissione", "expires", "Scade {0}", "sec_settings", "Impostazioni",
                "autostart", "Avvia con Windows", "lang_label", "Lingua", "diag_label", "Stato e diagnostica",
                "diag_drv_ok", "Driver virtuale: Attivo ({0})", "diag_drv_no", "Driver virtuale: Non installato",
                "tray_open", "Apri", "tray_exit", "Esci", "already_running", "Sol Display è già in esecuzione.",
                "app_title", "Approvazione Sol Display", "app_q", "Consentire a questo dispositivo di vedere lo schermo?",
                "app_code_help", "Consenti solo se il codice corrisponde.", "app_qr_help", "Richiesto tramite QR.",
                "app_allow_input", "Consenti anche mouse e tastiera", "deny", "Rifiuta", "allow", "Consenti"
            );
            all["pt"] = Map(
                "addr_label", "Endereço para o app", "copy", "Copiar endereço", "copied", "Copiado",
                "qr_show", "Conectar com QR", "qr_hide", "Ocultar QR", "qr_refresh", "Novo QR",
                "qr_hint", "Escaneie no Sol Display ({0}s)", "left_note", "No mesmo Wi-Fi, o app encontra este PC automaticamente.",
                "no_net", "Sem rede", "waiting", "Aguardando conexão", "streaming", "Transmitindo para {0} dispositivo(s)",
                "port_busy", "Porta {0} em uso", "sec_display", "Tela para enviar", "role_ext", "Estendida", "role_dup", "Espelhar",
                "btn_ext_add", "Adicionar tela estendida", "btn_ext_rem", "Remover tela estendida",
                "btn_drv_install", "Instalar driver virtual", "btn_drv_remove", "Remover driver",
                "note_ext_active", "Arraste janelas para a tela estendida.", "note_ext_ready", "Instale o driver virtual assinado para um segundo monitor real.",
                "note_ext_none", "Apenas espelhamento ativo no momento.", "res_label", "Resolução", "sec_devices", "Dispositivos aprovados",
                "no_devices", "Nenhum dispositivo aprovado.", "allow_input", "Permitir entrada", "revoke", "Revogar",
                "live", "Transmitindo", "expires", "Expira em {0}", "sec_settings", "Configurações",
                "autostart", "Iniciar com o Windows", "lang_label", "Idioma", "diag_label", "Status e diagnóstico",
                "diag_drv_ok", "Driver virtual: Ativo ({0})", "diag_drv_no", "Driver virtual: Não instalado",
                "tray_open", "Abrir", "tray_exit", "Sair", "already_running", "O Sol Display já está em execução.",
                "app_title", "Aprovação Sol Display", "app_q", "Permitir que este dispositivo veja sua tela?",
                "app_code_help", "Permita somente se os números forem iguais.", "app_qr_help", "Solicitado por QR.",
                "app_allow_input", "Permitir também mouse e teclado", "deny", "Recusar", "allow", "Permitir"
            );
            all["nl"] = Map(
                "addr_label", "Adres voor de app", "copy", "Adres kopiëren", "copied", "Gekopieerd",
                "qr_show", "Verbinden met QR", "qr_hide", "QR verbergen", "qr_refresh", "Nieuwe QR",
                "qr_hint", "Scan met Sol Display ({0}s)", "left_note", "Op hetzelfde Wi-Fi-netwerk vindt de app deze pc automatisch.",
                "no_net", "Geen netwerk", "waiting", "Wachten op verbinding", "streaming", "Streamen naar {0} apparaat(en)",
                "port_busy", "Poort {0} is bezet", "sec_display", "Scherm om te delen", "role_ext", "Uitgebreid", "role_dup", "Spiegelen",
                "btn_ext_add", "Uitgebreid scherm toevoegen", "btn_ext_rem", "Uitgebreid scherm verwijderen",
                "btn_drv_install", "Virtuele displaydriver installeren", "btn_drv_remove", "Driver verwijderen",
                "note_ext_active", "Sleep vensters naar het uitgebreide scherm.", "note_ext_ready", "Installeer de ondertekende virtuele driver voor een echt tweede scherm.",
                "note_ext_none", "Alleen spiegelen is actief.", "res_label", "Resolutie", "sec_devices", "Goedgekeurde apparaten",
                "no_devices", "Nog geen apparaten goedgekeurd.", "allow_input", "Invoer toestaan", "revoke", "Intrekken",
                "live", "Bezig met streamen", "expires", "Verloopt {0}", "sec_settings", "Instellingen",
                "autostart", "Starten met Windows", "lang_label", "Taal", "diag_label", "Status en diagnose",
                "diag_drv_ok", "Virtuele driver: Actief ({0})", "diag_drv_no", "Virtuele driver: Niet geïnstalleerd",
                "tray_open", "Openen", "tray_exit", "Afsluiten", "already_running", "Sol Display is al actief.",
                "app_title", "Sol Display goedkeuring", "app_q", "Dit apparaat toegang geven tot uw scherm?",
                "app_code_help", "Sta alleen toe als het nummer overeenkomt.", "app_qr_help", "Aangevraagd via QR-code.",
                "app_allow_input", "Ook muis en toetsenbord toestaan", "deny", "Weigeren", "allow", "Toestaan"
            );
            all["pl"] = Map(
                "addr_label", "Adres dla aplikacji", "copy", "Kopiuj adres", "copied", "Skopiowano",
                "qr_show", "Połącz przez QR", "qr_hide", "Ukryj QR", "qr_refresh", "Odśwież QR",
                "qr_hint", "Zeskanuj w Sol Display ({0}s)", "left_note", "W tej samej sieci Wi-Fi aplikacja automatycznie znajdzie ten komputer.",
                "no_net", "Brak sieci", "waiting", "Oczekiwanie na połączenie", "streaming", "Przesyłanie do {0} urządzeń",
                "port_busy", "Port {0} jest zajęty", "sec_display", "Ekran do udostępnienia", "role_ext", "Rozszerzony", "role_dup", "Klon",
                "btn_ext_add", "Dodaj ekran rozszerzony", "btn_ext_rem", "Usuń ekran rozszerzony",
                "btn_drv_install", "Zainstaluj sterownik wirtualny", "btn_drv_remove", "Usuń sterownik",
                "note_ext_active", "Przeciągnij okna na ekran rozszerzony.", "note_ext_ready", "Zainstaluj podpisany sterownik wirtualny dla drugiego monitora.",
                "note_ext_none", "Obecnie aktywne jest tylko klonowanie.", "res_label", "Rozdzielczość", "sec_devices", "Zatwierdzone urządzenia",
                "no_devices", "Brak zatwierdzonych urządzeń.", "allow_input", "Zezwól na sterowanie", "revoke", "Cofnij",
                "live", "Przesyłanie", "expires", "Wygasa {0}", "sec_settings", "Ustawienia",
                "autostart", "Uruchamiaj z Windows", "lang_label", "Język", "diag_label", "Status i diagnostyka",
                "diag_drv_ok", "Sterownik wirtualny: Aktywny ({0})", "diag_drv_no", "Sterownik wirtualny: Niezainstalowany",
                "tray_open", "Otwórz", "tray_exit", "Zamknij", "already_running", "Sol Display jest już uruchomiony.",
                "app_title", "Zatwierdzenie Sol Display", "app_q", "Zezwolić temu urządzeniu na podgląd ekranu?",
                "app_code_help", "Zezwól tylko, jeśli kod jest taki sam.", "app_qr_help", "Żądanie przez kod QR.",
                "app_allow_input", "Zezwól także na mysz i klawiaturę", "deny", "Odrzuć", "allow", "Zezwól"
            );
            all["ru"] = Map(
                "addr_label", "Адрес для мобильного приложения", "copy", "Копировать адрес", "copied", "Скопировано",
                "qr_show", "Подключить по QR", "qr_hide", "Скрыть QR", "qr_refresh", "Обновить QR",
                "qr_hint", "Отсканируйте в Sol Display ({0} с)", "left_note", "В одной сети Wi-Fi приложение найдёт этот ПК автоматически.",
                "no_net", "Нет сети", "waiting", "Ожидание подключения", "streaming", "Трансляция на {0} устр.",
                "port_busy", "Порт {0} занят", "sec_display", "Экран для трансляции", "role_ext", "Расширенный", "role_dup", "Дублирование",
                "btn_ext_add", "Добавить доп. экран", "btn_ext_rem", "Удалить доп. экран",
                "btn_drv_install", "Установить виртуальный драйвер", "btn_drv_remove", "Удалить драйвер",
                "note_ext_active", "Перетащите окна на расширенный экран.", "note_ext_ready", "Установите подписанный виртуальный драйвер для второго монитора.",
                "note_ext_none", "Сейчас доступно только дублирование.", "res_label", "Разрешение", "sec_devices", "Одобренные устройства",
                "no_devices", "Нет одобренных устройств.", "allow_input", "Разрешить ввод", "revoke", "Отозвать",
                "live", "Идёт трансляция", "expires", "До {0}", "sec_settings", "Настройки",
                "autostart", "Запускать с Windows", "lang_label", "Язык", "diag_label", "Статус и диагностика",
                "diag_drv_ok", "Виртуальный драйвер: Активен ({0})", "diag_drv_no", "Виртуальный драйвер: Не установлен",
                "tray_open", "Открыть", "tray_exit", "Выход", "already_running", "Sol Display уже запущен.",
                "app_title", "Подтверждение Sol Display", "app_q", "Разрешить этому устройству просмотр экрана?",
                "app_code_help", "Нажмите «Разрешить», только если код совпадает.", "app_qr_help", "Запрос по QR-коду.",
                "app_allow_input", "Также разрешить мышь и клавиатуру", "deny", "Отклонить", "allow", "Разрешить"
            );
            all["vi"] = Map(
                "addr_label", "Địa chỉ cho ứng dụng di động", "copy", "Sao chép địa chỉ", "copied", "Đã sao chép",
                "qr_show", "Kết nối bằng QR", "qr_hide", "Ẩn mã QR", "qr_refresh", "Làm mới QR",
                "qr_hint", "Quét bằng Sol Display trên điện thoại (còn {0}s)", "left_note", "Khi cùng Wi-Fi, ứng dụng sẽ tự động tìm thấy PC này.",
                "no_net", "Không có mạng", "waiting", "Đang chờ kết nối", "streaming", "Đang truyền tới {0} thiết bị",
                "port_busy", "Cổng {0} đang được dùng", "sec_display", "Màn hình để gửi", "role_ext", "Mở rộng", "role_dup", "Phản chiếu",
                "btn_ext_add", "Thêm màn hình mở rộng", "btn_ext_rem", "Gỡ màn hình mở rộng",
                "btn_drv_install", "Cài trình điều khiển màn hình ảo", "btn_drv_remove", "Gỡ trình điều khiển ảo",
                "note_ext_active", "Kéo cửa sổ sang màn hình mở rộng để hiển thị trên điện thoại.", "note_ext_ready", "Cài driver ảo đã ký để dùng điện thoại như màn hình phụ độc lập.",
                "note_ext_none", "Hiện chỉ hỗ trợ phản chiếu.", "res_label", "Độ phân giải", "sec_devices", "Thiết bị đã duyệt",
                "no_devices", "Chưa có thiết bị nào được duyệt.", "allow_input", "Cho phép điều khiển", "revoke", "Thu hồi",
                "live", "Đang truyền", "expires", "Hết hạn {0}", "sec_settings", "Cài đặt",
                "autostart", "Tự khởi động cùng Windows", "lang_label", "Ngôn ngữ", "diag_label", "Trạng thái & chẩn đoán",
                "diag_drv_ok", "Driver ảo: Đang hoạt động ({0})", "diag_drv_no", "Driver ảo: Chưa cài đặt",
                "tray_open", "Mở", "tray_exit", "Thoát", "already_running", "Sol Display đang chạy.",
                "app_title", "Phê duyệt Sol Display", "app_q", "Cho phép thiết bị này xem màn hình PC?",
                "app_code_help", "Chỉ cho phép nếu mã khớp với điện thoại.", "app_qr_help", "Kết nối qua mã QR.",
                "app_allow_input", "Cho phép cả chuột và bàn phím", "deny", "Từ chối", "allow", "Cho phép"
            );
            all["th"] = Map(
                "addr_label", "ที่อยู่สำหรับแอปมือถือ", "copy", "คัดลอกที่อยู่", "copied", "คัดลอกแล้ว",
                "qr_show", "เชื่อมต่อด้วย QR", "qr_hide", "ซ่อน QR", "qr_refresh", "สร้าง QR ใหม่",
                "qr_hint", "สแกนด้วยแอป Sol Display ({0} วินาที)", "left_note", "เมื่ออยู่บน Wi-Fi เดียวกัน แอปจะพบพีซีนี้โดยอัตโนมัติ",
                "no_net", "ไม่มีเครือข่าย", "waiting", "รอการเชื่อมต่อ", "streaming", "กำลังส่งภาพไปยัง {0} อุปกรณ์",
                "port_busy", "พอร์ต {0} ถูกใช้งานอยู่", "sec_display", "หน้าจอที่จะส่ง", "role_ext", "จอขยาย", "role_dup", "สะท้อนจอ",
                "btn_ext_add", "เพิ่มจอขยาย", "btn_ext_rem", "ลบจอขยาย",
                "btn_drv_install", "ติดตั้งไดรเวอร์จอเสมือน", "btn_drv_remove", "ลบไดรเวอร์เสมือน",
                "note_ext_active", "ลากหน้าต่างไปยังจอขยายเพื่อแสดงบนมือถือ", "note_ext_ready", "ติดตั้งไดรเวอร์จอเสมือนเพื่อใช้มือถือเป็นจอที่สอง",
                "note_ext_none", "ขณะนี้ใช้งานได้เฉพาะการสะท้อนจอ", "res_label", "ความละเอียด", "sec_devices", "อุปกรณ์ที่อนุมัติ",
                "no_devices", "ยังไม่มีอุปกรณ์ที่อนุมัติ", "allow_input", "อนุญาตการควบคุม", "revoke", "เพิกถอน",
                "live", "กำลังส่งภาพ", "expires", "หมดอายุ {0}", "sec_settings", "การตั้งค่า",
                "autostart", "เปิดอัตโนมัติพร้อม Windows", "lang_label", "ภาษา", "diag_label", "สถานะและการวินิจฉัย",
                "diag_drv_ok", "ไดรเวอร์เสมือน: ทำงานปกติ ({0})", "diag_drv_no", "ไดรเวอร์เสมือน: ยังไม่ได้ติดตั้ง",
                "tray_open", "เปิด", "tray_exit", "ออก", "already_running", "Sol Display กำลังทำงานอยู่แล้ว",
                "app_title", "อนุมัติการเชื่อมต่อ Sol Display", "app_q", "อนุญาตให้อุปกรณ์นี้ดูหน้าจอพีซีหรือไม่?",
                "app_code_help", "กดอนุญาตเมื่อรหัสตรงกับมือถือเท่านั้น", "app_qr_help", "คำขอเชื่อมต่อผ่าน QR",
                "app_allow_input", "อนุญาตเมาส์และคีย์บอร์ดด้วย", "deny", "ปฏิเสธ", "allow", "อนุญาต"
            );
            all["id"] = Map(
                "addr_label", "Alamat untuk aplikasi ponsel", "copy", "Salin alamat", "copied", "Disalin",
                "qr_show", "Hubungkan dengan QR", "qr_hide", "Sembunyikan QR", "qr_refresh", "Segarkan QR",
                "qr_hint", "Pindai dengan Sol Display ({0} dtk)", "left_note", "Pada Wi-Fi yang sama, aplikasi menemukan PC ini otomatis.",
                "no_net", "Tidak ada jaringan", "waiting", "Menunggu koneksi", "streaming", "Mengirim ke {0} perangkat",
                "port_busy", "Port {0} sedang dipakai", "sec_display", "Layar untuk dikirim", "role_ext", "Diperluas", "role_dup", "Cermin",
                "btn_ext_add", "Tambah layar perluasan", "btn_ext_rem", "Hapus layar perluasan",
                "btn_drv_install", "Pasang driver layar virtual", "btn_drv_remove", "Hapus driver virtual",
                "note_ext_active", "Seret jendela ke layar perluasan.", "note_ext_ready", "Pasang driver layar virtual bertanda tangan untuk monitor kedua.",
                "note_ext_none", "Saat ini hanya mode cermin yang aktif.", "res_label", "Resolusi", "sec_devices", "Perangkat disetujui",
                "no_devices", "Belum ada perangkat disetujui.", "allow_input", "Izinkan kontrol", "revoke", "Cabut",
                "live", "Streaming", "expires", "Berakhir {0}", "sec_settings", "Pengaturan",
                "autostart", "Mulai otomatis dengan Windows", "lang_label", "Bahasa", "diag_label", "Status & diagnostik",
                "diag_drv_ok", "Driver virtual: Aktif ({0})", "diag_drv_no", "Driver virtual: Belum terpasang",
                "tray_open", "Buka", "tray_exit", "Keluar", "already_running", "Sol Display sudah berjalan.",
                "app_title", "Persetujuan Sol Display", "app_q", "Izinkan perangkat ini melihat layar PC?",
                "app_code_help", "Izinkan hanya jika angka sama dengan ponsel.", "app_qr_help", "Diminta melalui kode QR.",
                "app_allow_input", "Izinkan juga mouse dan keyboard", "deny", "Tolak", "allow", "Izinkan"
            );
            all["ms"] = Map(
                "addr_label", "Alamat untuk aplikasi telefon", "copy", "Salin alamat", "copied", "Disalin",
                "qr_show", "Sambung dengan QR", "qr_hide", "Sembunyikan QR", "qr_refresh", "Muat semula QR",
                "qr_hint", "Imbas dengan Sol Display ({0}s)", "left_note", "Pada Wi-Fi yang sama, aplikasi mencari PC ini secara automatik.",
                "no_net", "Tiada rangkaian", "waiting", "Menunggu sambungan", "streaming", "Menstrim ke {0} peranti",
                "port_busy", "Port {0} sedang digunakan", "sec_display", "Skrin untuk dihantar", "role_ext", "Lanjutan", "role_dup", "Cermin",
                "btn_ext_add", "Tambah skrin lanjutan", "btn_ext_rem", "Buang skrin lanjutan",
                "btn_drv_install", "Pasang pemacu paparan maya", "btn_drv_remove", "Buang pemacu maya",
                "note_ext_active", "Seret tetingkap ke skrin lanjutan.", "note_ext_ready", "Pasang pemacu paparan maya untuk monitor kedua sebenar.",
                "note_ext_none", "Hanya cermin aktif sekarang.", "res_label", "Resolusi", "sec_devices", "Peranti diluluskan",
                "no_devices", "Tiada peranti diluluskan lagi.", "allow_input", "Benarkan input", "revoke", "Batalkan",
                "live", "Menstrim", "expires", "Tamat {0}", "sec_settings", "Tetapan",
                "autostart", "Mula automatik bersama Windows", "lang_label", "Bahasa", "diag_label", "Status & diagnostik",
                "diag_drv_ok", "Pemacu maya: Aktif ({0})", "diag_drv_no", "Pemacu maya: Belum dipasang",
                "tray_open", "Buka", "tray_exit", "Keluar", "already_running", "Sol Display sudah berjalan.",
                "app_title", "Kelulusan Sol Display", "app_q", "Benarkan peranti ini melihat skrin PC?",
                "app_code_help", "Benarkan hanya jika nombor sepadan.", "app_qr_help", "Diminta melalui kod QR.",
                "app_allow_input", "Benarkan juga tetikus dan papan kekunci", "deny", "Tolak", "allow", "Benarkan"
            );
            all["hi"] = Map(
                "addr_label", "मोबाइल ऐप के लिए पता", "copy", "पता कॉपी करें", "copied", "कॉपी किया गया",
                "qr_show", "QR से कनेक्ट करें", "qr_hide", "QR छिपाएँ", "qr_refresh", "नया QR",
                "qr_hint", "Sol Display ऐप से स्कैन करें ({0} सेकंड)", "left_note", "एक ही Wi-Fi पर ऐप इस PC को अपने आप खोज लेता है।",
                "no_net", "नेटवर्क नहीं है", "waiting", "कनेक्शन की प्रतीक्षा", "streaming", "{0} डिवाइस पर स्ट्रीम हो रहा है",
                "port_busy", "पोर्ट {0} व्यस्त है", "sec_display", "भेजने के लिए स्क्रीन", "role_ext", "विस्तारित", "role_dup", "मिरर",
                "btn_ext_add", "विस्तारित स्क्रीन जोड़ें", "btn_ext_rem", "विस्तारित स्क्रीन हटाएँ",
                "btn_drv_install", "वर्चुअल डिस्प्ले ड्राइवर इंस्टॉल करें", "btn_drv_remove", "ड्राइवर हटाएँ",
                "note_ext_active", "विंडो को विस्तारित स्क्रीन पर खींचें।", "note_ext_ready", "दूसरे मॉनिटर के लिए हस्ताक्षरित वर्चुअल ड्राइवर इंस्टॉल करें।",
                "note_ext_none", "अभी केवल मिरर मोड सक्रिय है।", "res_label", "रिज़ॉल्यूशन", "sec_devices", "स्वीकृत डिवाइस",
                "no_devices", "अभी कोई स्वीकृत डिवाइस नहीं है।", "allow_input", "इनपुट अनुमति", "revoke", "रद्द करें",
                "live", "स्ट्रीमिंग", "expires", "समाप्ति {0}", "sec_settings", "सेटिंग्स",
                "autostart", "Windows के साथ अपने आप शुरू करें", "lang_label", "भाषा", "diag_label", "स्थिति और निदान",
                "diag_drv_ok", "वर्चुअल ड्राइवर: सक्रिय ({0})", "diag_drv_no", "वर्चुअल ड्राइवर: इंस्टॉल नहीं",
                "tray_open", "खोलें", "tray_exit", "बंद करें", "already_running", "Sol Display पहले से चल रहा है।",
                "app_title", "Sol Display कनेक्शन स्वीकृति", "app_q", "क्या इस डिवाइस को PC स्क्रीन देखने की अनुमति दें?",
                "app_code_help", "केवल तभी अनुमति दें जब नंबर फोन से मेल खाए।", "app_qr_help", "QR स्कैन द्वारा अनुरोधित।",
                "app_allow_input", "माउस और कीबोर्ड इनपुट की भी अनुमति दें", "deny", "अस्वीकार", "allow", "अनुमति दें"
            );
            all["ar"] = Map(
                "addr_label", "العنوان لتطبيق الهاتف", "copy", "نسخ العنوان", "copied", "تم النسخ",
                "qr_show", "الاتصال برمز QR", "qr_hide", "إخفاء رمز QR", "qr_refresh", "تحديث QR",
                "qr_hint", "امسح الرمز عبر Sol Display (متبقي {0} ث)", "left_note", "على نفس شبكة Wi-Fi، يكتشف التطبيق هذا الكمبيوتر تلقائياً.",
                "no_net", "لا توجد شبكة", "waiting", "بانتظار الاتصال", "streaming", "جاري البث إلى {0} جهاز",
                "port_busy", "المنفذ {0} قيد الاستخدام", "sec_display", "الشاشة المراد عرضها", "role_ext", "شاشة ممتدة", "role_dup", "تكرار",
                "btn_ext_add", "إضافة شاشة ممتدة", "btn_ext_rem", "إزالة الشاشة الممتدة",
                "btn_drv_install", "تثبيت برنامج العرض الافتراضي", "btn_drv_remove", "إزالة البرنامج الافتراضي",
                "note_ext_active", "اسحب النوافذ إلى الشاشة الممتدة لتظهر على هاتفك.", "note_ext_ready", "ثبّت برنامج العرض الافتراضي الموقع لاستخدام هاتفك كشاشة ثانية مستقلة.",
                "note_ext_none", "وضع التكرار فقط نشط حالياً.", "res_label", "الدقة", "sec_devices", "الأجهزة المعتمدة",
                "no_devices", "لا توجد أجهزة معتمدة بعد.", "allow_input", "السماح بالتحكم", "revoke", "إلغاء",
                "live", "جاري البث", "expires", "ينتهي في {0}", "sec_settings", "الإعدادات",
                "autostart", "التشغيل تلقائياً مع Windows", "lang_label", "اللغة", "diag_label", "الحالة والتشخيص",
                "diag_drv_ok", "برنامج العرض الافتراضي: نشط ({0})", "diag_drv_no", "برنامج العرض الافتراضي: غير مثبت",
                "tray_open", "فتح", "tray_exit", "خروج", "already_running", "تطبيق Sol Display يعمل بالفعل.",
                "app_title", "موافقة اتصال Sol Display", "app_q", "هل تسمح لهذا الجهاز بعرض شاشة الكمبيوتر؟",
                "app_code_help", "اضغط سماح فقط إذا تطابق الرقم مع هاتفك.", "app_qr_help", "طلب اتصال عبر رمز QR.",
                "app_allow_input", "السماح أيضاً بالماوس ولوحة المفاتيح", "deny", "رفض", "allow", "سماح"
            );
            all["tr"] = Map(
                "addr_label", "Mobil uygulama adresi", "copy", "Adresi kopyala", "copied", "Kopyalandı",
                "qr_show", "QR ile bağlan", "qr_hide", "QR'yi gizle", "qr_refresh", "QR yenile",
                "qr_hint", "Sol Display uygulamasıyla tarayın ({0} sn)", "left_note", "Aynı Wi-Fi ağında uygulama bu PC'yi otomatik bulur.",
                "no_net", "Ağ yok", "waiting", "Bağlantı bekleniyor", "streaming", "{0} cihaza yayın yapılıyor",
                "port_busy", "Bağlantı noktası {0} kullanımda", "sec_display", "Gönderilecek ekran", "role_ext", "Genişletilmiş", "role_dup", "Yansıt",
                "btn_ext_add", "Genişletilmiş ekran ekle", "btn_ext_rem", "Genişletilmiş ekranı kaldır",
                "btn_drv_install", "Sanal ekran sürücüsünü kur", "btn_drv_remove", "Sanal sürücüyü kaldır",
                "note_ext_active", "Pencereleri genişletilmiş ekrana sürükleyin.", "note_ext_ready", "Gerçek ikinci monitör için imzalı sanal ekran sürücüsünü kurun.",
                "note_ext_none", "Şu anda yalnızca yansıtma etkin.", "res_label", "Çözünürlük", "sec_devices", "Onaylı cihazlar",
                "no_devices", "Henüz onaylı cihaz yok.", "allow_input", "Girişe izin ver", "revoke", "İptal et",
                "live", "Yayınlanıyor", "expires", "Bitiş {0}", "sec_settings", "Ayarlar",
                "autostart", "Windows ile otomatik başlat", "lang_label", "Dil", "diag_label", "Durum ve tanılama",
                "diag_drv_ok", "Sanal sürücü: Etkin ({0})", "diag_drv_no", "Sanal sürücü: Kurulu değil",
                "tray_open", "Aç", "tray_exit", "Çıkış", "already_running", "Sol Display zaten çalışıyor.",
                "app_title", "Sol Display Bağlantı Onayı", "app_q", "Bu cihazın PC ekranınızı görmesine izin verilsin mi?",
                "app_code_help", "Yalnızca telefonunuzdaki numara eşleşiyorsa İzin Ver'e tıklayın.", "app_qr_help", "QR kod ile istendi.",
                "app_allow_input", "Fare ve klavye girişine de izin ver", "deny", "Reddet", "allow", "İzin ver"
            );
            return all;
        }

        private static Dictionary<string, string> Map(params string[] kv)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
            return d;
        }
    }
}
