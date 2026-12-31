"""Generates localized Google Play and App Store descriptions for all 20 languages."""
import pathlib

from store_descriptions_i18n import build

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "store" / "descriptions"
OUT.mkdir(parents=True, exist_ok=True)

DATA = {
    "ko": (
        "Sol Display — PC 확장 보조 모니터",
        "휴대폰·태블릿을 Windows PC의 독립 확장 모니터로 연결하세요.",
        """휴대폰이나 태블릿을 Windows PC 옆에 세워 두고 실제 독립 확장 모니터로 사용하세요.
Sol Display는 별도의 유료 서버 없이 내 Wi-Fi 안에서 TLS 1.2 암호화로 직접 연결합니다.

[무료로 제공되는 핵심 기능]
• 실제 Windows 독립 확장 모니터 (화면 복제와 별개)
• 최대 720p · 30FPS 무선 전송
• 동일 Wi-Fi 자동 PC 검색 및 1회용 QR 코드 빠른 연결
• 연결 끊김 시 자동 재연결
• 기본 터치 조작 (클릭, 우클릭, 드래그, 두 손가락 스크롤)
• 무료 Windows PC 프로그램 및 설치 프로그램
• TLS 1.2 인증서 고정 및 PC 승인 보안

[프리미엄 혜택 (1주 1,900원 · 1개월 3,900원 · 1년 35,000원)]
• 1080p 고해상도 및 최대 60FPS 화면 설정
• 고급 화질 설정 (균형 · 선명하게)
• 가상 터치패드 모드
• 모바일 키보드 입력 및 PC 단축키 (Ctrl, Alt, Win, F4 등)
• 여러 모바일 기기 동시 연결
• 모든 모바일 광고 제거 (앱 오프닝·배너)

* 60FPS는 설정 가능한 최댓값이며 실제 속도와 지연시간은 PC, 모바일 기기, Wi-Fi 환경에 따라 달라집니다. 시험 예: Galaxy Note9, 1080p에서 약 30~42FPS.
* 모든 구독 기간(1주·1개월·1년)은 동일한 프리미엄 혜택을 제공합니다.
* 연간 구독은 월간 구독 대비 약 25% 할인됩니다.
* Windows PC 프로그램은 공식 다운로드 페이지에서 무료로 설치할 수 있습니다."""
    ),
    "en": (
        "Sol Display — PC Extended Monitor",
        "Turn your phone or tablet into a true Windows extended monitor over Wi-Fi.",
        """Place your smartphone or tablet next to your Windows PC and use it as a real independent extended monitor.
Sol Display connects directly over your local Wi-Fi with pinned TLS 1.2 encryption — no paid relay servers required.

[Free Features]
• True Windows independent extended monitor (not just mirroring)
• Up to 720p · 30FPS wireless streaming
• Auto PC discovery on the same Wi-Fi & instant one-time QR pairing
• Automatic reconnection after network drops
• Direct touch control (tap, hold right-click, drag, two-finger scroll)
• Free Windows 10/11 PC host program & installer
• End-to-end TLS 1.2 encryption with explicit PC approval

[Premium Plans (1 Week / 1 Month / 1 Year — Save ~25% Yearly)]
• 1080p resolution and up to 60 FPS streaming settings
• Advanced quality presets (Balanced & Sharp)
• Virtual trackpad mode
• Mobile keyboard typing & PC shortcut keys
• Multi-device simultaneous connections
• Removes all mobile ads (App Open & Banner)

* 60 FPS is the highest setting; actual speed and latency depend on your PC, mobile device, and Wi-Fi. Test example: about 30-42 FPS at 1080p on a Galaxy Note9.
* All subscription durations unlock the exact same Premium features.
* Download the free Windows host program from the official Sol Display website."""
    ),
}

EXTRA_SHORT = {
    "ja": ("Sol Display — PC拡張サブモニター", "スマホ・タブレットをWindows PCの独立した拡張モニターに。"),
    "zh_CN": ("Sol Display — 电脑扩展副屏", "将手机或平板变成 Windows 电脑的独立扩展显示器。"),
    "zh_TW": ("Sol Display — 電腦延伸副螢幕", "將手機或平板化作 Windows 電腦的獨立延伸顯示器。"),
    "de": ("Sol Display — PC Zweitmonitor", "Smartphone oder Tablet als echter erweiterter Windows-Monitor."),
    "fr": ("Sol Display — Second écran PC", "Transformez votre téléphone ou tablette en écran étendu Windows."),
    "es": ("Sol Display — Monitor extendido PC", "Usa tu teléfono o tablet como monitor extendido de Windows."),
    "it": ("Sol Display — Secondo monitor PC", "Trasforma telefono o tablet in un monitor esteso per Windows."),
    "pt": ("Sol Display — Monitor estendido PC", "Use seu celular ou tablet como monitor estendido do Windows."),
    "nl": ("Sol Display — Tweede pc-monitor", "Gebruik je telefoon of tablet als uitgebreid Windows-scherm."),
    "pl": ("Sol Display — Drugi monitor PC", "Użyj telefonu lub tabletu jako rozszerzonego monitora Windows."),
    "ru": ("Sol Display — Второй монитор ПК", "Смартфон или планшет как расширенный монитор Windows."),
    "vi": ("Sol Display — Màn hình phụ PC", "Biến điện thoại hoặc máy tính bảng thành màn hình mở rộng Windows."),
    "th": ("Sol Display — จอขยายสำหรับพีซี", "เปลี่ยนมือถือหรือแท็บเล็ตเป็นจอขยายอิสระสำหรับ Windows"),
    "id": ("Sol Display — Monitor Ekstensi PC", "Jadikan ponsel atau tablet sebagai monitor ekstensi Windows."),
    "ms": ("Sol Display — Monitor Lanjutan PC", "Jadikan telefon atau tablet sebagai monitor lanjutan Windows."),
    "hi": ("Sol Display — PC विस्तारित मॉनिटर", "फ़ोन या टैबलेट को Windows PC का दूसरा विस्तारित मॉनिटर बनाएँ।"),
    "ar": ("Sol Display — شاشة ثانية للكمبيوتر", "حوّل هاتفك أو جهازك اللوحي إلى شاشة ممتدة مستقلة لنظام Windows."),
    "tr": ("Sol Display — PC Genişletilmiş Ekran", "Telefonunuzu veya tabletinizi Windows için ikinci monitör yapın."),
}

ALL_LANGS = ["ko", "en", *EXTRA_SHORT.keys()]
for code in ALL_LANGS:
    if code in DATA:
        title, short, full = DATA[code]
    else:
        title, short = EXTRA_SHORT[code]
        full = build(code)
    # Store limits: Google 30/80/4000, App Store 30/-/4000 characters.
    assert len(title) <= 50 and len(short) <= 80 and len(full) <= 4000, code
    (OUT / f"{code}.txt").write_text(
        f"TITLE:\n{title}\n\nSHORT DESCRIPTION:\n{short}\n\nFULL DESCRIPTION:\n{full}\n",
        encoding="utf-8",
    )

print(f"Generated {len(ALL_LANGS)} localized store descriptions in {OUT}")
