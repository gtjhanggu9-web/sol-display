# Sol Display — Project Handover & Technical Reference

## 새 계정 인수인계 (2027-01-01 08시, 이 절만 읽고 시작)

이전 기록은 아래에 그대로 있다. 서로 다르면 이 절이 맞다.

### 000. 최신 상태 (2027-01-01 20시) — 아래 전부보다 이 절이 맞음

- 앱 소스 `8eb4130`. Android는 1.0.0 (2)가 출시 중이고 그대로임.
- **iOS 빌드 5**(`8eb4130`)를 2027-01-01 20시 35분쯤 구독 3종과 함께 App Store 심사에 제출함(심사 대기 중, 승인 후 자동 출시). 다시 제출하지 않음. 암호화 신고는 표준 암호화, 프랑스 배포 안 함.
- 고친 것: iPhone에서 첫 화면이 오면 바로 종료되던 결함(`5f2829b`, `VideoPlugin.swift`), iPhone에서 제목 끝 글자가 잘리던 문제와 고정된 "25% 할인" 문구(`8eb4130`). 이제 할인율은 스토어 가격으로 계산하고, 가격을 모르면 표시하지 않음. 출시된 Android 2에는 고정 문구가 남아 있어 다음 업데이트 때 함께 바뀜.
- iPhone XS(빌드 4) ↔ Windows에서 통과: 자동 검색, 번호 대조 승인, 독립 확장 화면, 직접 터치, PC가 허용하기 전 입력 차단, 연결 끊기와 재연결, 백그라운드에서 복귀, 무료 제한, QR 스캔 화면 열기.
- **확인하지 못함:** 카메라로 QR을 실제로 읽는 단계, 여러 기기 동시 연결, 실제 구매.
- iPhone XS에서 빌드 5 확인: 구독 화면 제목과 할인율, Apple 코드 입력 창, 독립 확장 화면 연결과 종료.
- 남은 것: 심사 결과 확인.

**iPhone XS를 이 PC(서브컴)에서 조작하는 방법** (세 앱 공통, 무료)
- USB로 연결됐고 "신뢰"와 개발자 모드가 켜져 있음. 도구는 pymobiledevice3와 WebDriverAgent(번들 ID `com.solstudio.wda.xctrunner`, OwlNook Buildkite의 `IOS_TOOLS=wda` 단계가 서명).
- 실행기가 `http://127.0.0.1:8100`에서 화면 목록, 누르기, 캡처를 제공함. 스크립트는 작업 세션의 임시 폴더에 있어 없어질 수 있으므로 필요하면 다시 만들 것.
- PC에서 "Device is not connected"가 나오면 iPhone이 꽂힌 USB 포트만 다시 시작하면 됨. iPhone 재부팅은 필요 없음.
- iPhone XS는 사용자의 개인 기기임. 세 앱 외에는 건드리지 않음.

### 00. 최신 상태 (2027-01-01 14시) — 아래 전부보다 이 절이 맞음

- 앱 소스 `74d6d4f`, 1.0.0+2. **Play 프로덕션 AAB 2가 승인되어 2027-01-01에 177개 국가/지역에 출시됨(공개 스토어 페이지 확인).** SHA-256 `6CAF21CF7D99ED76D3E7B1B6740FB965C89F50D47E56E613C18EC737D20353E5`.
- **iOS 빌드 3** 서명·업로드 통과, 암호화 신고(표준 암호화, 프랑스 배포 안 함) 입력, App Store 버전 1.0.0에 연결함. 프랑스와 중국 본토 제외. **심사 미제출.**
- Windows 설치 프로그램 1.0.2 공개, 이 PC에 설치함.
- 노트9: Wi-Fi 직접 연결(번호 대조), 독립 확장 화면, 광고 표시 조건 통과. **확인하지 못함:** 휴대폰 카메라로 QR을 찍는 단계, iPhone XS 전체.
- iPhone XS: 이 PC(서브컴)에 Apple Mobile Device Support를 설치했고 USB로 한 번 응답했지만(iOS 18.7.13), 페어링 기록이 없어 iPhone 화면의 "이 컴퓨터를 신뢰" 확인과 암호 입력이 필요함. 기록은 본컴에만 있음. 12:31 이후로는 USB 데이터 연결도 응답하지 않음(오래 잠긴 상태로 추정). 그래서 iPhone XS 검증은 하나도 하지 못함.
- 남은 것: TestFlight로 iPhone XS 확인 → App Store 심사 제출(구독 3종 포함).

### 0. 최신 상태 (2027-01-01 10시) — 아래와 다르면 이 절이 맞음

- 앱 코드의 마지막 커밋은 `fbbb7b3`. 좁은 화면의 긴 글자 줄바꿈(`8f5a96e`), 프로모션 코드 여러 개 인식(`9bf8af4`), 코드 입력 때 최신 설정 읽기(`778904d`), 적용 안내 문구(`fbbb7b3`). 테스트 41개 통과, 2개 건너뜀. GitHub iOS CI는 `8f5a96e`에서 통과.
- **Android AAB 1.0.0 (1)**: SHA-256 `2197CBBC8D0FD98097F56BB85269B7F7159E7DCAF62363AEF4794BC3B3FF19FC`. Play 내부 테스트에 출시했고(테스터 미지정) 프로덕션 초안에도 넣음. 이전 빌드는 모두 대체됨.
- 노트9(무선 adb 터널): 이 빌드로 독립 확장 모니터 1920x1080, 터치, 재연결 통과. 평균 약 24fps. 심사용 코드 적용과 해제도 확인.
- **Play: 20개 언어 등록정보, 앱 콘텐츠, 구독 3종(20개 언어, 활성), 국가(중국 본토 제외)까지 끝났고 사전 검사도 통과. 심사는 아직 제출하지 않음.** 게시 개요의 "검토를 위해 변경사항 31개 제출"만 남음. 관리형 게시 꺼짐.
- 심사용 코드는 Play 로그인 세부정보에 넣음. 원문은 `%USERPROFILE%\.soldisplay-keys\play_review_code.dpapi`에만 있음. Remote Config는 해시만 가짐(쉼표로 여러 개 가능).
- AdMob 유럽 동의 메시지를 Android와 iOS 앱에 게시함. "동의하지 않음" 버튼 포함.
- 남은 것: 직접 Wi-Fi, 자동 검색, QR 스캔, 여러 기기 시험(Windows 프로그램 설치 때 사용자의 관리자 허용 필요) → Play 제출. 암호화 신고에 대한 사용자 답 → `RELEASE=1` 빌드 → iPhone XS 확인 → App Store 제출. App Store 국가는 중국 본토를 뺀 174개로 저장함.

### 1. 작업 폴더
- 실제 경로: `C:\Users\user\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc\scratch-workspaces\ddcebc45-c09c-4a9c-8e4e-954c1c1b108a\3b6dd86b-308f-4789-bdcc-2e649b612afa\scratch-2026-12-30-71f875`
- `S:`는 이 폴더의 별칭이다. 재부팅 등으로 사라지면 PowerShell에서 다시 만든다.
  `subst S: "C:\Users\user\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc\scratch-workspaces\ddcebc45-c09c-4a9c-8e4e-954c1c1b108a\3b6dd86b-308f-4789-bdcc-2e649b612afa\scratch-2026-12-30-71f875"`
- `V:`는 OwlNook 폴더다. 건드리지 않는다.
- 저장소: `https://github.com/gtjhanggu9-web/sol-display` (공개). 작업 브랜치 `release/v1.0.0-finalize`, 사이트는 `gh-pages`. 앱 소스의 마지막 변경 커밋은 `a7b488b`이고 그 뒤는 문서만 바뀌었다.
- `release/**`에 푸시하면 GitHub iOS CI가 돈다. 문서만 바꿀 때는 커밋 제목에 `[skip ci]`를 넣는다.

### 2. Android 빌드
- **유효한 AAB:** `S:\mobile\build\app\outputs\bundle\release\app-release.aab`, 1.0.0(1), 소스 `a7b488b`, SHA-256 `D5CA82C1EF32DC8E83E09AF30070AC6F7A72415FAE67E18DB3AB2FA7E108E038`
- 같은 소스의 APK: `S:\mobile\build\app\outputs\flutter-apk\app-release.apk`, SHA-256 `7541178B6413AEB34D03199F95E3448CCF61F4CE160A683C91B70070FC152C06`
- 확인함: 업로드 키 서명(이전 AAB와 동일), targetSdk 36, AAB의 실제 AdMob 앱·오프닝·배너 ID, `dart analyze` 0건, `flutter test` 41 통과·2 건너뜀. **노트9에서는 아직 실행하지 않았다.**
- **제출 금지:** 07:08 빌드(`D1B9CD1D…`)와 그 이전 빌드 전부. 07:08 빌드는 동의 확인 전에 광고를 요청할 수 있는 결함이 있다. 03:40 빌드는 `mobile\build\app\outputs\previous-20270101-0340`에 보관만 한다.
- 다시 빌드할 때(1~3분, 다른 앱의 Gradle 빌드와 겹치지 않게):
  1. `$env:ADMOB_ANDROID_APP_ID='ca-app-pub-7525790958318354~5691914871'`
  2. `S:\tools\build_signed_android.ps1 '--dart-define=ADMOB_ANDROID_APP_OPEN=ca-app-pub-7525790958318354/2142863743' '--dart-define=ADMOB_ANDROID_BANNER=ca-app-pub-7525790958318354/8475447152'`
  - 출력을 PowerShell의 `*>`로 돌리면 Flutter 경고가 오류로 처리돼 멈춘다. `cmd /c "powershell -File ... > log 2>&1"`을 쓴다.

### 3. Google Play (앱 ID `4972729816296552282`, 패키지 `com.solstudio.sol_display`)
개발자 계정 주소: `https://play.google.com/console/u/0/developers/9053743634689200503/app/4972729816296552282/app-dashboard`

끝난 것:
- 앱 생성(기본 언어 ko-KR, 앱, 무료). 개발자 프로그램 정책과 미국 수출법 선언에 동의함.
- 기본 스토어 등록정보 글 20개 언어를 임시보관함에 저장. 가져온 19개 언어는 원본과 글자까지 같은지 확인함.
- 한국어 이미지 전부(아이콘, 그래픽, 휴대전화 5장), 튀르키예어 그래픽 이미지.

남은 것:
- 튀르키예어 휴대전화 스크린샷 5장, 나머지 18개 언어의 그래픽과 스크린샷. 언어별 이름을 붙인 파일이 `S:\mobile\build\play-images\<Play 언어 코드>_1~5.png`, `_feature.png`에 있다(원본 `store/<언어>/1~6.png`). 튀르키예어 1, 2, 3, 5번은 애셋 라이브러리에 이미 올라가 있다.
  - 방법: 언어를 고르고, 해당 칸의 "애셋 라이브러리 열기"를 누른 뒤 그 버튼이 비활성으로 바뀐 것을 확인하고, 패널의 "업로드"로 한 장씩 올린다. 올린 파일은 그 칸에 자동으로 붙는다. 버튼이 화면 밖이면 클릭이 먹지 않아 파일이 라이브러리에만 들어간다(튀르키예어가 이렇게 실패했다). 스크립트로 `scrollIntoView` 후 클릭하면 된다.
- 등록정보의 "다음" 단계, 스토어 설정(카테고리 도구, 연락처, 웹사이트).
- 구독 3종, 앱 콘텐츠(처리방침, 광고, 앱 액세스, 콘텐츠 등급, 타겟층, 데이터 보안, 광고 ID 등), 국가, AAB 업로드, 제출. 값은 `store/play-registration.md`와 `store/subscriptions.json`에 있다.

### 4. App Store (앱 ID `6854802761`, 번들 `com.solstudio.solDisplay`)
- 끝난 것: 버전 1.0.0, 20개 언어 정보, 이미지 200장, 구독 3종, 연령 등급, 가격, 개인정보 항목, 심사 안내문, 심사 연락처, 승인 후 자동 출시. 상태는 제출 준비 중.
- 남은 것: 서명 빌드 업로드, 빌드 선택, iPhone XS 확인, 제출.

**사용자 결정 대기: 암호화 수출 신고.** 앱은 화면 전송에 iOS 내장이 아닌 표준 암호화(Dart TLS)를 쓰는데 `Info.plist`의 `ITSAppUsesNonExemptEncryption`은 `false`다. Apple 안내상 프랑스에 배포할 때만 프랑스 신고 서류가 필요하다. 선택지는 (1) 프랑스를 빼고 진행(추천), (2) 프랑스 서류를 준비한 뒤 제출, (3) 보류. **답이 있기 전에는 `RELEASE=1` 빌드를 돌리지 않는다.** 이 값도, 콘솔의 암호화 질문도 사용자 답 없이 바꾸거나 답하지 않는다.

### 5. iOS 빌드 (Buildkite)
- 파이프라인 `https://buildkite.com/sol-studio/sol-display-ios`, 브랜치 `release/v1.0.0-finalize`, 환경변수 `RELEASE=1`. 스크립트는 `.buildkite/ios.sh`.
- `RELEASE=1`은 서명한 뒤 **항상 App Store Connect에 업로드한다.** 업로드 없이 서명만 하는 방식은 없고, 그 IPA는 iPhone에 직접 설치할 수 없다. iPhone XS 확인은 업로드 후 TestFlight가 필요하다.
- **미해결: GitHub iOS CI(macOS)가 `a7b488b`에서 테스트 1개 실패로 멈췄다**(40 통과, 1 실패, 2 건너뜀). 같은 커밋이 이 Windows PC에서는 41개 모두 통과했다. 어떤 테스트인지는 로그인해야 보이는 실행 로그에서 확인해야 하며 원인은 아직 모른다. iOS 컴파일 단계까지 가지 못했다. 최근 확인한 이전 실행 5건은 macOS 장비를 배정받지 못해 시작도 못 했으므로, 이번 수정 때문인지 원래 있던 문제인지 구분되지 않는다. `RELEASE=1` 전에 해결한다. 로그: `https://github.com/gtjhanggu9-web/sol-display/actions`
- 서명 빌드는 아직 한 번도 시작하지 않았다. 서명과 업로드가 되는지 미확인이다. 무료 사용량을 먼저 확인하고 초과 결제는 하지 않는다.

### 6. AdMob
- Android: 위 2번의 ID. iOS: 앱 `ca-app-pub-7525790958318354~4150079988`, 오프닝 `/2840278419`, 배너 `/2762112164`.
- 남은 것: 유럽 동의 메시지를 Android와 iOS 앱에 게시하고 개인정보 옵션(동의 변경)을 켠다. 앱은 동의 확인이 끝난 뒤에만 광고를 요청하며, 필요한 지역에서만 설정에 "광고 개인정보 설정"이 나온다. 실제 동의 창은 메시지를 게시한 뒤 실기기에서 확인한다.

### 7. 공용 잠금과 순서
- `%TEMP%`의 `sol-browser-lock.lock`, `sol-device-lock-note9.lock`, `sol-device-lock-iphone-xs.lock`. 내용은 `owner=SolDisplay-Claude`와 `acquired=<ISO 시각>`. 파일이 없을 때만 새로 만들고(CreateNew), 자기 것만 지운다. 다른 세션의 잠금은 지우지 않는다.
- 실기기 순서는 Solpick → OwlNook → SolDisplay. 인수인계 시점에 SolDisplay가 잡은 잠금은 없다.
- 콘솔 작업은 사용자가 로그인해 둔 Chrome에 DevTools MCP로 연결한다(포트 9222, `--autoConnect`). 새 연결마다 사용자가 Chrome에서 **허용**을 눌러야 한다. 기본 도구는 60초에 요청이 끊긴다. 도구를 임시 폴더에 복사해 `config/browser-options.js`의 `BROWSER_CONNECTION_TIMEOUT_MS`와 `daemon/client.js`의 `SEND_COMMAND_TIMEOUT`을 30분으로 늘리고, 요청은 **하나만** 보낸 뒤 연결을 유지해 재사용한다. 허용을 대신 누르지 않는다.

### 8. 비밀값 위치 (값은 어디에도 적지 않는다)
- Android 업로드 키: `%USERPROFILE%\.soldisplay-keys\`의 `upload.jks`, `upload.password.dpapi`. 비밀번호는 이 Windows 계정에서만 풀린다. 빌드 스크립트가 알아서 읽는다.
- iOS: Buildkite 클러스터 비밀값 `SOLDISPLAY_IOS`. 등록이 끝났으니 다시 등록하지 않는다.

### 9. 사용자가 승인한 것과 금지한 것
- 승인(2027-01-01, 총괄 대화): 프로젝트 폴더 접근, PC 조작, 빌드, 실기기 검증, 스토어 등록, 심사 제출, Play 앱 생성 관련 동의, 닿아에 등록된 Apple 심사 연락처 재사용.
- 금지: 유료 결제, Firebase Blaze, Codemagic, PC 재부팅과 로그아웃, 보안 우회, Buildkite 초과 결제, 닿아·꿀벌라이더·자체 지도 등 다른 프로젝트 변경. 전면·보상형 광고.
- 작업 중 지킨 제한: Chrome과 ADB 서버를 재시작하지 않는다. 다른 앱의 빌드, 프로세스, 잠금을 끝내지 않는다. 승인 범위를 넘는 새 약관은 먼저 알린다.
- 구독 가격: 1주 1,900원 / 1개월 3,900원 / 1년 35,000원. 광고는 앱 오프닝과 배너만. 첫 출시는 강제 업데이트를 끈다. 실제로 측정한 성능만 홍보한다. 필수 검증에 실패한 빌드는 제출하지 않는다.

### 10. 남은 검증
- 노트9: `a7b488b` 빌드 실행, 자동 검색, 직접 Wi-Fi 연결, QR 카메라 스캔, 독립 확장 모니터, 터치패드, 키보드, 광고 동의 창.
- iPhone XS: 위 항목 전체와 iOS PC 검색 방식. 여러 기기 동시 연결은 양쪽 모두 미검증.
- 직접 Wi-Fi와 자동 검색은 이 PC에 Windows 프로그램 1.0.1이 필요하다. 설치 중 관리자 창이 뜨면 사용자가 눌러야 한다.
- 앱 문구 번역은 원어민 검수를 받지 않았다.

### 11. 다음 순서
1. 사용자에게 암호화 신고 선택을 받는다. GitHub iOS CI에서 실패한 테스트(5번)를 확인하고 고친다.
2. 브라우저 잠금이 비면 Play 이미지 → 스토어 설정 → 구독 3종 → 앱 콘텐츠 → AdMob 유럽 메시지.
3. 노트9 차례가 오면 유효한 빌드를 확인하고, 통과하면 AAB를 올려 제출한다.
4. 암호화 답이 오면 `RELEASE=1` 빌드 → TestFlight로 iPhone XS 확인 → 제출.
5. `HANDOVER.md`를 갱신하고 `python S:\tools\backup_drive.py`로 Drive에 ZIP을 만든다. 같은 날짜의 ZIP은 덮어쓰므로 먼저 `previous-<날짜>-<시각>` 폴더로 옮긴다.

## 2027-01-01 07시 갱신 (이전 기록)

- **제출 대상 AAB: 07:08 빌드 (노트9 확인 전)**, 커밋 `cd76f7c`, SHA-256 `D1B9CD1D7F8082EE06E861B0A9F4C7345E12C3DBCE62F8D7C22525B267F16A93`. APK `B4E0D9AC2A9D6CBC81DAC490608A98B0F00C3A47269CD3EAD589B783E047FE32`. 업로드 키 서명, 1.0.0(1), targetSdk 36, 실제 광고 ID 확인. 03:40 빌드는 `mobile/build/app/outputs/previous-20270101-0340`에 보관했다.
- 앱 문구 번역 완료: 20개 언어 154개 키. 원본은 `tools/generate_l10n.py`(ko, en, 기존 번역)와 `tools/l10n_more.py`(추가 번역, 같은 키는 이쪽이 우선)이며 `mobile/lib/strings.dart`는 생성물이다. 원어민 검수는 받지 않았다.
- 프리미엄 화면 문구가 18개 언어에서 "광고 제거 구독"으로 남아 있던 것을 실제 프리미엄 내용으로 고쳤다.
- 320dp·412dp 폭에서 전 언어의 넘침을 확인하는 테스트를 추가했다. 단어 잘림은 ko, ja, zh, th를 빼고 확인한다. `dart analyze` 0건, `flutter test` 40 통과·2 건너뜀.
- Android 광고 ID: 앱 `ca-app-pub-7525790958318354~5691914871`(환경변수 `ADMOB_ANDROID_APP_ID`), 오프닝 `/2142863743`, 배너 `/8475447152`(`--dart-define=ADMOB_ANDROID_APP_OPEN`, `ADMOB_ANDROID_BANNER`). `tools/build_signed_android.ps1`에 넘겨 빌드한다.
- 남은 일: iOS 서명 빌드(Buildkite `RELEASE=1`), App Store 심사 연락처, Play 앱 생성과 등록, AdMob 유럽 동의 메시지, 노트9·iPhone XS 확인, 양쪽 제출. 암호화 수출 관련 질문은 사용자 확인 없이 답하지 않는다.

## 2027-01-01 04시 갱신

- **제출 대상 AAB: 03:40 빌드**, SHA-256 `F1AC100DB8A0104228D4C882DC2CBD77537681C879F26C0BA20B486E00B194E2` (서명, 실제 광고 ID 확인). 01:58 빌드와의 차이는 iOS PC 검색 방식뿐이다. 노트9에는 01:58 빌드로 검증했다.
- **App Store Connect** 앱 `6854802761`, 버전 1.0.0, 승인 후 자동 출시. 20개 언어 정보(`store/ios-metadata.json`), 이미지 200장, 구독 3종(그룹 `22790852`, 175개국 가격, `store/subscriptions.json`), 연령 등급, 무료 가격, 개인정보 항목, 심사 안내문 등록 완료. 남은 것: 빌드 업로드, 심사 연락처, 제출.
- App Store용 문구와 이미지에는 다른 모바일 플랫폼(Galaxy, Android) 이름을 넣지 않는다. 반려 사유다.
- Apple 번들 ID `com.solstudio.solDisplay` 등록(팀 9NFJ9FW2N8).
- **AdMob iOS**: 앱 `ca-app-pub-7525790958318354~4150079988`, 오프닝 `/2840278419`, 배너 `/2762112164` (기존 항목 재사용).
- **Buildkite** 파이프라인 `sol-studio/sol-display-ios`. 환경변수 `RELEASE=1`로 직접 빌드하면 서명 후 업로드한다. 클러스터 비밀값 `SOLDISPLAY_IOS` 하나가 필요하고, `tools/copy_ios_secret.ps1`이 값을 클립보드에 넣는다.
- **Play Console**: 앱이 아직 없다. 앱 만들기에는 개발자 프로그램 정책과 미국 수출법 동의가 필요해 사용자 확인을 기다린다.
- iOS는 Apple 허가 없이 UDP 브로드캐스트를 막으므로, iPhone에서는 같은 /24 대역 주소에 하나씩 물어 PC를 찾는다(`discovery.dart`). 실기기 확인은 아직이다.
- 스토어 이미지는 언어별 실제 PC 창으로 다시 만들었다. `UiRender.exe <폴더> <언어> [ios]` 후 `render_store.py [--ios]`.
- GitHub Actions iOS 실패는 macOS 장비를 배정받지 못한 것이며 코드 문제가 아니다.

## 2027-01-01 02시 갱신

- **제출 대상 AAB: 01:58 빌드** (`mobile/build/app/outputs/bundle/release/app-release.aab`, SHA-256 `EB82285BD373066B38CF44F929558D728A1417FBEEB2961C9E63429DD92832A7`). 이전 AAB는 제출하지 않는다.
- **Windows 설치 프로그램 1.0.1 게시** (`windows-v1.0.1`, SHA-256 `c0d6aa2658bf72491d537c33f828e1f856cee04033d63d737b7abc1225ff7939`, 사이트 반영). 1.0.0은 SignPath 게시자를 신뢰한 적 없는 PC에서 드라이버 설치가 0xE0000242로 실패한다. 개발 PC는 이미 신뢰 등록돼 있어 드러나지 않았다. 1.0.1은 Windows 표준 게시자 확인 창을 띄운다.
- 설치 프로그램에 Sol Display 전용 방화벽 규칙(TCP 47820, UDP 47821, 로컬 서브넷 한정) 선택 항목을 추가했고 제거할 때 지운다. 방화벽 자체는 끄지 않는다.
- `windows-installer-check.yml`: 깨끗한 Windows Server 2022(20348)·2025(26100)에서 설치, 드라이버, 방화벽, 독립 확장 모니터, 1080p 전송(소프트웨어 인코더 57.6 / 43.9fps), 제거까지 통과. 게시자 신뢰는 CI에서 미리 등록했으므로 확인 창을 사람이 누르는 단계는 미검증.
- 앱 결함 수정: 만료된 구독이 끝나지 않던 문제, 복원할 구매가 없으면 버튼이 멈추던 문제, 해상도 목록에 1080p·720p가 안 나오던 문제. `flutter test` 37 통과·2 건너뜀.
- 문구: "60fps+"를 "1080p, 최대 60fps 설정(실제 속도는 기기와 Wi-Fi에 따라 다름)"으로 바꾸고 20개 언어 스토어 설명을 번역했다. 제목은 30자 이내.
- 노트9 + 실제 PC 프로그램(무선 ADB 역방향 경로): 1080p 30~42fps, 표시 지연 13~155ms. 승인 창·숫자 대조, 터치패드 이동·클릭·우클릭, 키보드 입력, Ctrl+A·F5·백스페이스, 해상도 변경, 승인 철회와 재페어링 통과. `MaxInFlight` 6은 약 44fps지만 지연이 늘어 3을 유지한다.
- 프리미엄 실기기 측정은 `mobile/tool/premium_check.dart` 진입점으로 만든 별도 APK를 쓴다. 스토어 빌드에는 들어가지 않는다.
- 남은 미검증: 직접 Wi-Fi 연결·자동 검색·QR 카메라 스캔(이 PC에 1.0.1 설치 시 관리자 승인 필요), 다중 기기, iPhone XS.
- 앱 안의 구독·오류 문구는 15개 언어에서 약 절반이 아직 영어다.
- 콘솔 작업은 Chrome DevTools MCP(포트 9222, 사용자가 허용)로 한다. 브라우저 잠금은 Solpick 세션이 사용 중.

## 2026-12-31 출시 검증 상태

- 기준 커밋 `eff1431` 및 GPT Codex 미커밋 변경 전체를 보존하고, 최신 검증·수익화 준수 변경을 커밋 `ac06ebc`로 `https://github.com/gtjhanggu9-web/sol-display` (`main`, `gh-pages`, 태그 `v1.0.0`)에 푸시했다.
- **GitHub Pages 공식 사이트 공개 및 검증 완료 (모두 HTTP 200)**:
  - 메인 다운로드 페이지: `https://gtjhanggu9-web.github.io/sol-display/` (라이브 SHA-256 `8720164298129f5ab31c7fe8542fe24b5cf7effeaa641a15b5f274912cd19861` 일치 확인)
  - 개인정보처리방침: `https://gtjhanggu9-web.github.io/sol-display/privacy.html`
  - 이용약관: `https://gtjhanggu9-web.github.io/sol-display/terms.html`
  - 고객지원: `https://gtjhanggu9-web.github.io/sol-display/support.html`
- **Windows 독립 확장 모니터·인코더·설치 프로그램 검증 완료**:
  - 공식 `MttVDD v24.12.24` (`DriverVer 11.30.4.434`, MIT, SignPath Foundation Authenticode 서명 Valid)로 Windows 10 22H2 x64에서 PnP 오류 없이 독립 확장 모니터 동작 확인.
  - `SecurityTests.exe` (28/28 PASS), `DiscoveryTest.exe` (6/6 PASS), `StreamTest.exe` (1920x1080 52.2fps PASS).
  - 하드웨어 인코더 `EngineBench.exe`: `NVIDIA H.264 Encoder MFT (hw=True)` 1920x1080 avg 4.10ms (p50 3.70, p95 5.59, buffered 0) PASS.
  - 소프트웨어 대체 인코더 `EngineBench.exe --software`: `Microsoft H264 Software (hw=False)` 1920x1080 avg 7.58ms (p50 6.82, p95 11.66, buffered 0) PASS.
  - `ExtendStreamTest.exe 6 --virtual` (1080p 43.5fps, CPU 6%, 루프백 제어 RTT 8.14ms) 및 `--virtual --free` (720p 27.5fps, CPU 7%, RTT 7.76ms) 모두 통과, 720p↔1080p 전환·창 이동·분리 후 물리 모니터 배치 원복 검증.
  - `SolDisplaySetup.exe` (SHA-256: `8720164298129f5ab31c7fe8542fe24b5cf7effeaa641a15b5f274912cd19861`) 설치·제거 검증 통과 (`--silent --no-driver --no-desktop` 설치 → 파일/시작메뉴 바로가기/Uninstall 레지스트리 등록 확인 → `--uninstall --silent --keep-driver` 제거 → 디렉터리·바로가기·레지스트리 삭제 및 기존 가상 드라이버 유지 확인).
- **모바일 수익화·Firebase·테스트 검증 완료**:
  - **iOS 정책 준수 완료**: `SubscriptionService` (`allowRemotePromo = !Platform.isIOS`) 및 `SubscriptionScreen`에서 iOS 자체 프로모션 입력·해제 기능을 완전히 제거하고 Apple 공식 구독 + `InAppPurchaseStoreKitPlatformAddition.presentCodeRedemptionSheet()` 공식 오퍼 코드 시트만 사용하도록 수정.
  - **Android Firebase 연동 수정**: `mobile/android/settings.gradle.kts` 및 `app/build.gradle.kts`에 `com.google.gms.google-services` 4.4.2 플러그인 조건부 적용 추가 (`google-services.json` → `values.xml` 생성 및 `assembleDebug` 성공 확인).
  - **모바일 검증**: `flutter analyze` (0 issues), `flutter test` (34/34 PASS, iOS/Android 프로모션 분리 테스트 포함), 20개 언어 스토어 설명에 기기·네트워크 환경 의존 안내 반영, Google Play 120장(1080×1920/1024×500) + App Store 200장(`build/store-ios/` 1290×2796 및 2048×2732) 준비 완료.
  - **보안 스캔**: `security_scan.py` (318 파일, 373 히스토리 블롭, 2 아카이브, 100 패키지) PASS, 프로모션 원문 노출 0건.
- **Google Drive 백업 갱신 완료**: `G:\내 드라이브\앱별_최신_프로젝트_ZIP_백업\SolDisplay\SolDisplay_20261231_v1.0.0.zip` (334 entries, 30,617,708 bytes, SHA-256 `9fc4d3400c8f19ffa11301f574fedd5aaca417210fa0fc098e9320dcfd34953b`, 무결성 PASS).
- **대기·잔여 작업**:
  - 공용 브라우저 잠금(`%TEMP%\sol-browser-lock.lock`)이 `OwlNook-Antigravity`에 의해 점유 중(13:31:27~)이므로 해제 즉시 단일 탭으로 GitHub Releases(`v1.0.0` + `SolDisplaySetup.exe`), Firebase Console(Spark/iOS 앱/Remote Config 프로모션 해시), AdMob 운영 ID, Buildkite SOL STUDIO iOS 서명 IPA, Google Play Console & App Store Connect 구독 3종·20개 언어·심사 제출 진행.
  - 실기기: 노트9(`2884C179883F7ECE`)는 Windows PnP `OK`이나 `adb devices` 목록에 미표시(ADB 재시작 금지 준수). iPhone XS(`0000802000150DDC1E30003A`)는 USB 연결 `OK`이며 Buildkite 서명 IPA 확보 후 실기기 검증 예정.

### 2026-12-31 21시 Claude 인수 후 갱신 (브랜치 `release/v1.0.0-finalize`, 위 내용보다 우선)
- `S:`는 재부팅으로 사라진 `subst` 매핑이라 같은 폴더로 복원했다.
- **23시 갱신 — 제출 대상은 22:49 AAB** (`mobile/build/app/outputs/bundle/release/app-release.aab`, SHA-256 `37C186E9...D3E`, 커밋 `75115a7`). 노트9(Android 10) 운영 빌드 검증 통과: 실행, 페어링, 독립 확장 화면, 창 이동, 터치 좌표, 가로·세로 회전, 끊김 후 자동 재연결 약 0.15초, 저장된 PC 재접속, 무료 플랜 키보드 잠금, 종료 후 가상 모니터 정리.
- 노트9 실측(무료 720p, 무선 ADB 역방향 경로): 안정 구간 약 25fps, 회전·화면 캡처 중 14~22fps, 앱 표시 지연 15~218ms(왕복 제어 신호이며 화면 지연이 아님).
- 첫 페어링 후 홈에 PC가 안 보이던 결함 수정, 회귀 테스트 추가. `flutter test` 35개 통과·2개 건너뜀, analyze 0건.
- GitHub Actions iOS 무서명 빌드 성공(커밋 `75115a7`).
- **제출 전 필수:** 프리미엄 1080p/60fps는 모바일 실기기에서 미검증. `StreamSession`은 60fps가 상한이라 앱·스토어의 "60fps+" 문구는 사실과 다르다. 테스트 구독으로 실측한 뒤 문구를 실제 범위에 맞춘다.
- 미검증: PC 앱 화면에서의 QR·자동 검색·승인 창과 직접 Wi-Fi 연결(이 PC는 공용 네트워크 방화벽이 켜져 있고 허용 규칙이 없음), 터치패드·키보드·단축키 실기기 동작, 다중 기기, iPhone XS.
- **22시 갱신: 14:21 AAB/APK는 노트9에서 시작 즉시 종료되므로 절대 제출하지 않는다.** R8이 `WorkDatabase_Impl` 생성자를 제거한 것이 원인이고, `mobile/android/app/proguard-rules.pro`로 고쳤다(커밋 `663d557`). 22:16~22:17에 다시 만든 AAB/APK는 서명·실제 광고 ID를 확인했고, 노트9 실행 확인은 아직이다.
- 가상 모니터 재부팅 수정은 22:00 실제 재부팅 후 꺼진 상태로 확인됐다.
- iOS: `GoogleService-Info.plist`가 앱에 담기지 않던 결함을 빌드 단계로 고쳤다(커밋 `513590e`). macOS 빌드 확인은 아직이다.
- 노트9는 무선 ADB `192.168.54.152:5555`. 잠금 우선순위 Solpick → OwlNook → SolDisplay.
- Android 운영 서명 AAB/APK(14:21~14:23 생성) 확인: `CN=Sol Display` 업로드 키 서명, 1.0.0(1), targetSdk 36, 실제 AdMob 앱 ID·단위 ID 적용, 테스트 광고 ID 없음.
- 결함 수정: 가상 모니터 분리가 Windows에 저장되지 않아 재부팅 후 보이지 않는 모니터가 다시 켜졌다. `DisplayTopology.Detach`가 배치를 저장하고, `DisplayModes.TryApply`는 임시 변경만 사용한다. 실제 재부팅 시험은 하지 않았고 Windows 저장 배치 조회로 확인했다.
- 새 빌드 검증: SecurityTests 28/28, DiscoveryTest 6/6, ExtendStreamTest 1080p 54.8fps·720p 27.3fps(PC 루프백), NVIDIA·소프트웨어 인코더, 설치·실행·제거, security_scan 통과.
- 새 설치 프로그램 SHA-256: `d7ebff1c4dae3a247dd948c62b56e766dd767557f507575e349b1938ac883291`. 이전 `8720...`은 공개된 적이 없으므로 사용하지 않는다.
- GitHub 릴리스는 인수 시점에 0건이라 사이트 다운로드가 404였다. `publish-installer.yml`이 `windows-v1.0.0`으로 한 번만 게시한다.
- iOS GitHub Actions 실패는 코드가 아니라 macOS 러너를 배정받지 못한 것이다(job not acquired).
- 막힌 항목: Chrome 확장 프로그램 미연결(콘솔·Buildkite 확인 불가), iPhone 서명 IPA 없음.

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
  - **1080p** and a frame-rate setting up to **60 FPS** (30-42 FPS measured on Galaxy Note9)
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
