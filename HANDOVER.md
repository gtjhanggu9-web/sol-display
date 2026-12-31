# Sol Display — Project Handover & Technical Reference

## 2026-12-31 출시 검증 상태

- 기준 커밋은 `eff1431`이다. 기존 미커밋 변경을 보존했다. Firebase Android 클라이언트 설정은 `sol-display` / `com.solstudio.sol_display`와 일치하며 작업 트리에만 유지한다.
- Windows 10 22H2 x64에서 공식 v24.12.24 패키지(드라이버 버전 `11.30.4.434`)가 표준 SetupAPI로 설치되고 PnP 오류 없이 별도 화면을 생성했다. INF·CAT·DLL은 공식 ZIP과 해시가 일치했다. CAT·DLL Authenticode 서명은 SignPath Foundation으로 검증됐다. 기존 드라이버 저장소 패키지는 유지했다.
- `build\ExtendStreamTest.exe 8 --virtual`와 `build\ExtendStreamTest.exe 8 --virtual --free` 통과. Intel VGA 없이 독립 소스, 창 이동, 720p↔1080p 전환, H.264 키프레임·순서, 분리와 물리 화면 배치를 확인했다. NVIDIA MFT로 1080p 50.9fps, 720p 26.6fps였다. 제어 메시지의 로컬 TLS 왕복은 각각 14.14ms, 14.03ms였다. 모바일 영상 지연과 60fps는 미검증이다.
- Windows 앱은 승인된 세션에 확장 경로를 연결하고 마지막 세션 종료 시 분리한다. 일반 PC 경로는 Sol Display가 등록한 가상 장치를 식별한다. 화면이 없으면 앱은 연결 오류를 반환한다. 실제 휴대폰으로 이 경로와 QR·Wi-Fi·입력·회전·재연결을 검증해야 한다.
- 노트9 `SM-N960N`, Android 10을 ADB로 확인했다. 이후 나타났다 사라지는 USB 전송 상태로 라이브 테스트가 완료되지 않았다. iPhone은 Windows USB에서 표시됐으나 iPhone XS 모델 확인과 앱 테스트는 미완료다. 두 기기의 공용 잠금은 테스트 실행에만 사용한다.
- Android 보유 빌드 `1.0.0+1` AAB의 기존 업로드 서명을 확인했다. 운영 광고 ID와 Firebase 운영 설정을 확인한 뒤 새 AAB가 필요하다. Buildkite SOL STUDIO에는 확인 당시 `Mac check`만 있었고 Sol Display IPA는 없다.
- 공개 GitHub 저장소는 존재하나 브랜치, Pages, 공개 릴리스가 확인되지 않았다. Play Console 검색과 App Store Connect 기존 목록에서는 Sol Display가 확인되지 않았다. 앱 식별자와 운영 등록 현황을 확인한 뒤 심사 제출한다.
- Apple 심사 가이드 3.1.1은 자체 잠금 해제로 앱 기능을 제공하는 것을 허용하지 않는다. Remote Config의 클라이언트 파라미터는 사용자에게 읽힐 수 있다. 프로모션의 iOS 배포 방식과 권한 검증은 출시 전에 해결해야 한다. 초기 강제 업데이트 기본값은 `false`다.

## 1. Project Identity (Preserved)
- **App Name:** Sol Display
- **Android Package:** `com.solstudio.sol_display`
- **iOS Bundle ID:** `com.solstudio.solDisplay`
- **Version:** `1.0.0+1`
- **Developer:** Sol Studio
- **Cost:** ₩0 (100% free tools, MIT/Apache dependencies, Firebase Spark tier, GitHub Releases/Pages)

## 1.5 Free vs. Premium & Unified Subscription Policy (SolDisplay)
- **Free Features (Always Free):**
  - Real Windows independent extended monitor (`MttVDD v24.12.24` / `ForcedDisplay`)
  - Up to **720p · 30FPS** wireless streaming
  - Wi-Fi connection, Auto PC Discovery, One-Time QR Code Pairing, Auto-Reconnect
  - Basic Direct Touch control, Windows PC program & installer (always free), TLS 1.2 security
- **Premium Features:**
  - **1080p+** high resolution & **60FPS+** streaming
  - Advanced picture quality presets (Balanced, Sharp)
  - Trackpad mode, Mobile keyboard & PC shortcuts
  - Multi-device simultaneous connections
  - All mobile ads removed (App Open & Banner; interstitial/rewarded strictly excluded)
- **Unified Subscription Plans (Android & iOS, identical Premium benefits):**
  - 1 Week: ₩1,900 (`sol_display_premium_7d`)
  - 1 Month: ₩3,900 (`sol_display_premium_1m`)
  - 1 Year: ₩35,000 (`sol_display_premium_1y` — ~25% discount vs 12 × ₩3,900)
- **Remote Promo Code (Firebase Spark Free Tier — Zero Secrets in Code/APK/AAB/IPA/Git):**
  - Run `python tools/hash_promo.py` locally on an admin machine (prompts hidden stdin) to generate a 32-byte random `promo_salt` and 100,000-iteration PBKDF2-HMAC-SHA256 `promo_code_hash`.
  - Set `promo_enabled=true`, `promo_salt`, `promo_code_hash`, `promo_iterations=100000`, `promo_revoked_before=0` in Firebase Console → Remote Config.
  - Toggle `promo_enabled=false` (or bump `promo_revoked_before`) anytime in Firebase Console to remotely deactivate promo access.

## 2. Virtual Display Driver (`IndirectKmd` Error 31 / `0xC0000182`) Root Cause & Fix
- **Exact Root Cause (Verified via Windows 10 22H2 / Build 19045 + `VirtualDrivers/Virtual-Display-Driver` Issue #486 WinDbg analysis):**
  - The previously installed driver (`oem24.inf`, `MttVDD` v26.12.3.103) declares `DriverVer = 12/03/2026,26.12.3.103`.
  - During adapter initialization (`dxgkrnl!DpiFdoValidateKmdAndPnpVersionMatch`), Windows 10 compares the INF major version against Microsoft's `IndirectKmd.sys` (`10.0.19041.4522`, vendor ID `0x1414`).
  - `IsKnownMismatchedVersionedDriver` rejects any Microsoft-vendor indirect display INF with major version `>= 21`, generating `LiveKernelEvent 0x193` and failing with `0xC0000182` (`STATUS_DEVICE_CONFIGURATION_ERROR` / Device Manager Code 31).
- **Free, signed driver verified on this Windows 10 host:**
  - Bundled official **Virtual-Display-Driver `v24.12.24`** (`S:\windows\driver\x64\`, MIT License, valid **SignPath Foundation / GlobalSign** code signature).
  - `DriverVer = 12/24/2024,11.30.4.434` was verified on Windows 10 22H2. Windows 11 still needs a clean-machine functional test.
  - `DriverSetup.cs` binds the official package via SetupAPI and checks PnP status and display activation. It leaves previously staged packages in the DriverStore during installation and rolls back its new device on failure.
  - Preserves the zero-driver `ForcedDisplay` (analog/VGA) fallback on PCs with a forcible output.
- **Note on UAC Verification on This Sub-PC:** Installing `v24.12.24` into the Windows DriverStore requires clicking Yes on a standard Windows UAC elevation prompt (`DriverSetup.exe install windows\driver\x64`). No UAC bypass was attempted.

## 3. Build & Test Commands
### Windows Host, DriverSetup & Installer (`SolDisplaySetup.exe`)
```powershell
cd S:\windows
.\build.ps1
..\build\SecurityTests.exe
..\build\DiscoveryTest.exe
..\build\EngineBench.exe
..\build\StreamTest.exe
..\build\ExtendStreamTest.exe 5
..\build\ExtendStreamTest.exe 8 --virtual
..\build\ExtendStreamTest.exe 8 --virtual --free
```
### Mobile App (Flutter Android & iOS)
```powershell
cd S:\mobile
flutter pub get
flutter analyze
flutter test
flutter build apk --debug
# Production release build with real AdMob IDs (never commit keys/IDs into Git):
# flutter build appbundle --release -PadmobAppId=ca-app-pub-XXXX~YYYY `
#   --dart-define=ADMOB_ANDROID_APP_OPEN=ca-app-pub-XXXX/AAAA `
#   --dart-define=ADMOB_ANDROID_BANNER=ca-app-pub-XXXX/BBBB
```
### Store Promo Images (20 Languages × 6 = 120 PNGs)
```powershell
python S:\tools\render_store.py
```
### Security, Secret & OSV Dependency Scan
```powershell
python S:\tools\security_scan.py S:\build\SolDisplay.exe S:\build\SolDisplaySetup.exe
```

## 4. Directory Map
- `S:\windows\src\Engine\` — DXGI Desktop Duplication + fast unrolled BGRA→NV12 + GDI fallback + Media Foundation H.264 encoder (Hardware MFT discovery with probe & automatic software fallback) + `DisplayTopology` + `ForcedDisplay` + `DisplayModes`
- `S:\windows\src\Net\` — `SecureServer` (TLS 1.2, cert pinning, commit-reveal 6-digit code, 1-time HMAC QR ticket, rate limiting), `Trust` (DPAPI), `DiscoveryResponder`, `QrCode` (pure C# ISO/IEC 18004)
- `S:\windows\src\App\` — WPF host UI (`MainWindow.xaml`, `Program.cs`, `WinStrings.cs` 20 languages + Arabic RTL)
- `S:\windows\src\DriverSetup\` — `DriverSetup.cs` (SignPath MttVDD v24.12.24 install/verify/purge/status)
- `S:\windows\src\Installer\` — `Installer.cs` → `S:\build\SolDisplaySetup.exe` (branded standalone installer/uninstaller)
- `S:\windows\driver\x64\` — SignPath-signed `MttVDD v24.12.24` (MIT) + `vdd_settings.xml` + MIT license
- `S:\mobile\lib\` — Flutter app (20 languages + Arabic RTL, QR scanner, auto-discovery, auto-reconnect, touch/trackpad/keyboard/shortcuts, resolution/quality selector, Firebase Remote Config force update disabled by default, AdMob App Open + Banner + UMP GDPR, Subscriptions 7d ₩1,900 / 1m ₩3,900)
- `S:\mobile\android\` — Android hardware `MediaCodec` `VideoPlugin.kt`
- `S:\mobile\ios\` — iOS hardware `VideoToolbox` `VideoPlugin.swift` + `AppDelegate.swift` + `Info.plist`
- `S:\firebase\` — Spark-tier `firebase.json` + `remoteconfig.template.json` (`force_update_enabled: false`)
- `S:\site\` — 20-language GitHub Pages download site (`index.html`, `privacy.html`, `terms.html`, `support.html`)
- `S:\store\<lang>\1.png..6.png` — 20 languages × 6 localized store promo images
- `S:\.github\workflows\` — Free GitHub Actions CI for iOS macOS build & Windows release artifacts
