"""Writes store/subscriptions.json: names and descriptions of the three subscriptions in 20 languages."""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parent.parent
# our code: (1 week, 1 month, 1 year, description). App Store limits: name 30, description 45.
T = {
    "ko": ("프리미엄 1주", "프리미엄 1개월", "프리미엄 1년", "1080p, 최대 60fps 설정, 여러 기기, 광고 제거"),
    "en": ("Premium 1 Week", "Premium 1 Month", "Premium 1 Year", "1080p, up to 60 fps, multi-device, no ads"),
    "ja": ("プレミアム 1週間", "プレミアム 1か月", "プレミアム 1年", "1080p、最大60fps設定、複数端末、広告なし"),
    "zh_CN": ("高级版 1 周", "高级版 1 个月", "高级版 1 年", "1080p、最高 60fps 设置、多设备、无广告"),
    "zh_TW": ("進階版 1 週", "進階版 1 個月", "進階版 1 年", "1080p、最高 60fps 設定、多裝置、無廣告"),
    "de": ("Premium 1 Woche", "Premium 1 Monat", "Premium 1 Jahr", "1080p, bis 60 fps, mehr Geräte, werbefrei"),
    "fr": ("Premium 1 semaine", "Premium 1 mois", "Premium 1 an", "1080p, 60 fps max, multi-appareils, sans pub"),
    "es": ("Premium 1 semana", "Premium 1 mes", "Premium 1 año", "1080p, hasta 60 fps, multidispositivo"),
    "it": ("Premium 1 settimana", "Premium 1 mese", "Premium 1 anno", "1080p, fino a 60 fps, più dispositivi"),
    "pt": ("Premium 1 semana", "Premium 1 mês", "Premium 1 ano", "1080p, até 60 fps, vários aparelhos"),
    "nl": ("Premium 1 week", "Premium 1 maand", "Premium 1 jaar", "1080p, tot 60 fps, meer apparaten, geen ads"),
    "pl": ("Premium 1 tydzień", "Premium 1 miesiąc", "Premium 1 rok", "1080p, do 60 fps, wiele urządzeń, bez reklam"),
    "ru": ("Премиум на 1 неделю", "Премиум на 1 месяц", "Премиум на 1 год", "1080p, до 60 fps, без рекламы"),
    "vi": ("Premium 1 tuần", "Premium 1 tháng", "Premium 1 năm", "1080p, tối đa 60 fps, không quảng cáo"),
    "th": ("พรีเมียม 1 สัปดาห์", "พรีเมียม 1 เดือน", "พรีเมียม 1 ปี", "1080p สูงสุด 60 fps ไม่มีโฆษณา"),
    "id": ("Premium 1 Minggu", "Premium 1 Bulan", "Premium 1 Tahun", "1080p, hingga 60 fps, tanpa iklan"),
    "ms": ("Premium 1 Minggu", "Premium 1 Bulan", "Premium 1 Tahun", "1080p, sehingga 60 fps, tanpa iklan"),
    "hi": ("प्रीमियम 1 सप्ताह", "प्रीमियम 1 महीना", "प्रीमियम 1 वर्ष", "1080p, अधिकतम 60 fps, विज्ञापन नहीं"),
    "ar": ("بريميوم أسبوع واحد", "بريميوم شهر واحد", "بريميوم سنة واحدة", "دقة 1080p، حتى 60 إطارًا، دون إعلانات"),
    "tr": ("Premium 1 Hafta", "Premium 1 Ay", "Premium 1 Yıl", "1080p, 60 fps'ye kadar, reklamsız"),
}
ids = json.loads((ROOT / "store" / "ios-metadata.json").read_text(encoding="utf-8"))
locale = {v["code"]: k for k, v in ids.items()}
for code, row in T.items():
    assert all(len(x) <= 30 for x in row[:3]) and len(row[3]) <= 45, (code, [len(x) for x in row])
plans = [("sol_display_premium_7d", "ONE_WEEK", 1900), ("sol_display_premium_1m", "ONE_MONTH", 3900), ("sol_display_premium_1y", "ONE_YEAR", 35000)]
out = {
    "group": "Sol Display Premium",
    "plans": [
        {"id": pid, "period": period, "krw": krw,
         "names": {code: {"apple": locale[code], "name": row[i], "description": row[3]} for code, row in T.items()}}
        for i, (pid, period, krw) in enumerate(plans)
    ],
}
(ROOT / "store" / "subscriptions.json").write_text(json.dumps(out, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
print("Wrote", len(plans), "plans in", len(T), "languages")