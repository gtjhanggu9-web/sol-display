# Sol Display — Project Handover & Technical Reference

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
- **Verified Free, Signed, Redistributable Fix:**
  - Bundled official **Virtual-Display-Driver `v24.12.24`** (`S:\windows\driver\x64\`, MIT License, valid **SignPath Foundation / GlobalSign** code signature).
  - `DriverVer = 12/24/2024,11.30.4.434` (major version `11 < 21` — passes Windows 10 22H2 & Windows 11 `IndirectKmd` validation without test-signing mode or disabling Secure Boot).
  - `S:\windows\src\DriverSetup\DriverSetup.cs` automatically purges incompatible `DriverVer >= 21` `MttVDD` packages from DriverStore via `pnputil`, installs `v24.12.24` via standard Windows `SetupAPI`, checks `CM_Get_DevNode_Status` for zero PnP errors, AND verifies an actual independent display (`EnumDisplayDevicesW`) appeared.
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
