"""Writes store/ios-metadata.json (App Store name, subtitle, keywords and description in 20 languages).

Descriptions reuse store/descriptions without the Android phone used as a test example, because
App Store metadata must not mention other mobile platforms, and add the terms and privacy links
that Apple requires for subscriptions.
"""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parent.parent
SITE = "https://gtjhanggu9-web.github.io/sol-display/"

# our code: (App Store locale, subtitle <= 30, keywords <= 100, auto-renewal note, terms, privacy)
IOS = {
    "ko": ("ko", "Windows 독립 확장 모니터", "듀얼모니터,보조모니터,확장디스플레이,서브모니터,무선,와이파이,원격,터치패드,키보드,노트북,화면,세컨드",
           "구독은 기간이 끝나기 24시간 전까지 해지하지 않으면 자동으로 갱신되며, App Store 계정 설정에서 관리할 수 있습니다.", "이용약관", "개인정보처리방침"),
    "en": ("en-US", "Second screen for Windows", "dual,second,wireless,wifi,touch,trackpad,keyboard,secondary,laptop,desktop,remote,portable",
           "Subscriptions renew automatically unless cancelled at least 24 hours before the period ends. Manage them in your App Store account settings.", "Terms of Use", "Privacy Policy"),
    "ja": ("ja", "Windowsの独立した拡張画面", "デュアルモニター,サブディスプレイ,セカンドスクリーン,拡張ディスプレイ,ワイヤレス,無線,タッチパッド,キーボード,ノートパソコン,画面",
           "期間終了の24時間前までに解約しない限り、サブスクリプションは自動更新されます。App Storeのアカウント設定で管理できます。", "利用規約", "プライバシーポリシー"),
    "zh_CN": ("zh-Hans", "Windows 独立扩展显示器", "双屏,第二屏幕,显示器,无线,投屏,触控板,键盘,笔记本,远程,分屏,显示屏,台式机",
              "除非在到期前至少 24 小时取消，否则订阅将自动续订。您可以在 App Store 账户设置中管理订阅。", "使用条款", "隐私政策"),
    "zh_TW": ("zh-Hant", "Windows 獨立延伸顯示器", "雙螢幕,第二螢幕,顯示器,無線,投影,觸控板,鍵盤,筆電,遠端,分割畫面,桌機",
              "除非在到期前至少 24 小時取消，否則訂閱會自動續訂。您可以在 App Store 帳號設定中管理訂閱。", "使用條款", "隱私權政策"),
    "de": ("de-DE", "Zweiter Bildschirm für Windows", "dual,erweitert,display,wlan,kabellos,trackpad,tastatur,laptop,desktop,extern,touch,remote",
           "Abos verlängern sich automatisch, wenn sie nicht mindestens 24 Stunden vor Ablauf gekündigt werden. Verwaltung in den App Store-Kontoeinstellungen.", "Nutzungsbedingungen", "Datenschutz"),
    "fr": ("fr-FR", "Deuxième moniteur Windows", "double,étendu,affichage,sans fil,wifi,pavé tactile,clavier,portable,bureau,externe,tactile",
           "Les abonnements se renouvellent automatiquement sauf annulation au moins 24 heures avant l’échéance. Gérez-les dans les réglages de votre compte App Store.", "Conditions d’utilisation", "Confidentialité"),
    "es": ("es-ES", "Segunda pantalla para Windows", "dual,pantalla,inalámbrico,wifi,panel táctil,teclado,portátil,escritorio,externo,remoto,pc",
           "Las suscripciones se renuevan automáticamente salvo que se cancelen al menos 24 horas antes de que termine el periodo. Gestiónalas en los ajustes de tu cuenta del App Store.", "Términos de uso", "Privacidad"),
    "it": ("it", "Secondo schermo per Windows", "doppio,display,wireless,wifi,trackpad,tastiera,portatile,desktop,esterno,touch,remoto",
           "Gli abbonamenti si rinnovano automaticamente se non annullati almeno 24 ore prima della scadenza. Gestiscili nelle impostazioni dell’account App Store.", "Condizioni d’uso", "Privacy"),
    "pt": ("pt-BR", "Segunda tela para Windows", "dual,display,sem fio,wifi,touchpad,teclado,notebook,desktop,externo,toque,remoto,pc",
           "As assinaturas são renovadas automaticamente, a menos que sejam canceladas pelo menos 24 horas antes do fim do período. Gerencie-as nos ajustes da conta da App Store.", "Termos de uso", "Privacidade"),
    "nl": ("nl-NL", "Extra scherm voor Windows", "dubbel,display,draadloos,wifi,trackpad,toetsenbord,laptop,desktop,extern,touch,uitbreiden",
           "Abonnementen worden automatisch verlengd, tenzij je ze minstens 24 uur voor het einde opzegt. Beheer ze in je App Store-accountinstellingen.", "Gebruiksvoorwaarden", "Privacybeleid"),
    "pl": ("pl", "Dodatkowy ekran dla Windows", "podwójny,wyświetlacz,bezprzewodowy,wifi,gładzik,klawiatura,laptop,pulpit,zewnętrzny,dotyk",
           "Subskrypcje odnawiają się automatycznie, jeśli nie zostaną anulowane co najmniej 24 godziny przed końcem okresu. Zarządzaj nimi w ustawieniach konta App Store.", "Warunki użytkowania", "Prywatność"),
    "ru": ("ru", "Дополнительный экран Windows", "дисплей,беспроводной,wifi,тачпад,клавиатура,ноутбук,внешний,двойной,удаленный,рабочий стол",
           "Подписка продлевается автоматически, если не отменить её минимум за 24 часа до окончания периода. Управление — в настройках учётной записи App Store.", "Условия использования", "Конфиденциальность"),
    "vi": ("vi", "Màn hình thứ hai cho Windows", "mở rộng,không dây,wifi,bàn di chuột,bàn phím,laptop,máy tính,kép,cảm ứng,từ xa",
           "Gói đăng ký tự động gia hạn trừ khi bạn hủy ít nhất 24 giờ trước khi hết hạn. Quản lý trong cài đặt tài khoản App Store.", "Điều khoản sử dụng", "Quyền riêng tư"),
    "th": ("th", "จอที่สองสำหรับ Windows", "จอเสริม,จอคู่,ไร้สาย,wifi,แทร็กแพด,คีย์บอร์ด,โน้ตบุ๊ก,คอมพิวเตอร์,หน้าจอ,รีโมต",
           "การสมัครจะต่ออายุอัตโนมัติ เว้นแต่จะยกเลิกอย่างน้อย 24 ชั่วโมงก่อนสิ้นสุดรอบ จัดการได้ในการตั้งค่าบัญชี App Store", "ข้อกำหนดการใช้งาน", "นโยบายความเป็นส่วนตัว"),
    "id": ("id", "Layar kedua untuk Windows", "ganda,display,nirkabel,wifi,trackpad,keyboard,laptop,desktop,eksternal,sentuh,jarak jauh",
           "Langganan diperpanjang otomatis kecuali dibatalkan minimal 24 jam sebelum periode berakhir. Kelola di pengaturan akun App Store.", "Ketentuan Penggunaan", "Kebijakan Privasi"),
    "ms": ("ms", "Skrin kedua untuk Windows", "dwi,paparan,wayarles,wifi,pad jejak,papan kekunci,komputer riba,desktop,luaran,sentuh",
           "Langganan diperbaharui secara automatik melainkan dibatalkan sekurang-kurangnya 24 jam sebelum tempoh tamat. Urus dalam tetapan akaun App Store.", "Terma Penggunaan", "Dasar Privasi"),
    "hi": ("hi", "Windows के लिए दूसरी स्क्रीन", "डुअल,डिस्प्ले,वायरलेस,wifi,ट्रैकपैड,कीबोर्ड,लैपटॉप,डेस्कटॉप,एक्सटर्नल,टच",
           "अवधि समाप्त होने से कम से कम 24 घंटे पहले रद्द न करने पर सदस्यता अपने-आप नवीनीकृत होती है। इसे App Store खाता सेटिंग में प्रबंधित करें।", "उपयोग की शर्तें", "गोपनीयता नीति"),
    "ar": ("ar-SA", "شاشة إضافية لنظام Windows", "مزدوجة,عرض,لاسلكي,wifi,لوحة لمس,لوحة مفاتيح,لابتوب,سطح المكتب,خارجية,لمس",
           "تتجدد الاشتراكات تلقائيًا ما لم تُلغَ قبل 24 ساعة على الأقل من نهاية المدة. يمكنك إدارتها من إعدادات حساب App Store.", "شروط الاستخدام", "سياسة الخصوصية"),
    "tr": ("tr", "Windows için ek monitör", "çift,ekran,kablosuz,wifi,dokunmatik,klavye,dizüstü,masaüstü,harici,uzaktan,genişletme",
           "Abonelikler, süre bitiminden en az 24 saat önce iptal edilmezse otomatik yenilenir. App Store hesap ayarlarından yönetebilirsiniz.", "Kullanım Koşulları", "Gizlilik Politikası"),
}


def without_test_example(text):
    lines = text.split("\n")
    for i, line in enumerate(lines):
        if "Note9" not in line:
            continue
        head = line[: line.index("Note9")]
        cut = max(head.rfind(m) + len(m.rstrip()) if m in head else -1 for m in (". ", "。", "। "))
        if cut < 0:
            cut = head.index("ตัวอย่าง")  # Thai has no full stop.
        lines[i] = line[:cut].rstrip()
    return "\n".join(lines)


out = {}
for code, (locale, subtitle, keywords, renewal, terms, privacy) in IOS.items():
    raw = (ROOT / "store" / "descriptions" / f"{code}.txt").read_text(encoding="utf-8")
    name = raw.split("TITLE:\n")[1].split("\n")[0]
    body = without_test_example(raw.split("FULL DESCRIPTION:\n")[1].strip())
    text = f"{body}\n* {renewal}\n\n{terms}: {SITE}terms.html\n{privacy}: {SITE}privacy.html"
    assert len(name) <= 30 and len(subtitle) <= 30 and len(keywords) <= 100 and len(text) <= 4000, (
        code, len(name), len(subtitle), len(keywords), len(text))
    for word in ("Note9", "Galaxy", "Android", "Google"):
        assert word not in text, (code, word)
    out[locale] = {"code": code, "name": name, "subtitle": subtitle, "keywords": keywords, "description": text}

(ROOT / "store" / "ios-metadata.json").write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
print(f"Wrote {len(out)} App Store languages")
