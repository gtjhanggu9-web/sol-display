"""Renders the store promo images with headless Microsoft Edge.

render_store.py [--ios] [lang ...]: 20 languages x 6 Google Play images, or with --ios 20 x 10 App Store images.
Needs build/ui (UiRender.exe <dir> <lang>) or, for --ios, build/ui-ios (UiRender.exe <dir> <lang> ios).
"""
import concurrent.futures
import pathlib
import shutil
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
STORE = ROOT / "store"
PROMO = STORE / "promo.html"

LANGUAGES = [
    "ko", "en", "ja", "zh_CN", "zh_TW", "de", "fr", "es", "it", "pt",
    "nl", "pl", "ru", "vi", "th", "id", "ms", "hi", "ar", "tr",
]

def find_browser():
    for c in [
        r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
        r"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
        r"C:\Program Files\Google\Chrome\Application\chrome.exe",
        r"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
    ]:
        if pathlib.Path(c).exists():
            return c
    return shutil.which("msedge") or shutil.which("chrome")

IOS = ROOT / "build" / "store-ios"


def jobs(lang, ios):
    if ios:
        for folder, w, h in (("iphone-6.7", 1290, 2796), ("ipad-13", 2048, 2732)):
            for n in range(1, 6):
                yield IOS / folder / lang / f"{n}.png", w, h, f"?n={n}&lang={lang}&w={w}&h={h}&ui=ui-ios"
    else:
        for n in range(1, 7):
            w, h = (1024, 500) if n == 6 else (1080, 1920)
            yield STORE / lang / f"{n}.png", w, h, f"?n={n}&lang={lang}"


def render_lang(browser, base_url, lang, ios):
    with tempfile.TemporaryDirectory(prefix=f"sol-edge-{lang}-") as profile:
        for out_path, w, h, query in jobs(lang, ios):
            out_path.parent.mkdir(parents=True, exist_ok=True)
            cmd = [
                browser,
                "--headless=new",
                "--disable-gpu",
                "--no-first-run",
                "--disable-extensions",
                "--disable-background-networking",
                "--hide-scrollbars",
                "--force-device-scale-factor=1",
                f"--user-data-dir={profile}",
                f"--window-size={w},{h}",
                f"--screenshot={out_path}",
                f"{base_url}{query}",
            ]
            for attempt in range(2):
                try:
                    subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=45)
                    break
                except subprocess.TimeoutExpired:
                    if attempt == 1:
                        raise
    return lang

def main():
    browser = find_browser()
    if not browser:
        raise SystemExit("No headless Edge/Chrome browser found")
    ios = "--ios" in sys.argv
    langs = [a for a in sys.argv[1:] if a != "--ios"] or LANGUAGES
    each = 10 if ios else 6
    base_url = PROMO.as_uri()
    done = 0
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        futs = [pool.submit(render_lang, browser, base_url, lang, ios) for lang in langs]
        for fut in concurrent.futures.as_completed(futs):
            lang = fut.result()
            done += each
            print(f"rendered {lang} ({done}/{len(langs) * each})", flush=True)
    print(f"DONE {done} store images")

if __name__ == "__main__":
    main()
