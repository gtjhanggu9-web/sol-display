"""Renders all 20 languages x 6 store promo images (120 PNGs) in parallel using headless Microsoft Edge."""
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

def render_lang(browser, base_url, lang):
    out_dir = STORE / lang
    out_dir.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=f"sol-edge-{lang}-") as profile:
        for n in range(1, 7):
            w, h = (1024, 500) if n == 6 else (1080, 1920)
            out_path = out_dir / f"{n}.png"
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
                f"{base_url}?n={n}&lang={lang}",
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
    langs = sys.argv[1:] if len(sys.argv) > 1 else LANGUAGES
    base_url = PROMO.as_uri()
    done = 0
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        futs = [pool.submit(render_lang, browser, base_url, lang) for lang in langs]
        for fut in concurrent.futures.as_completed(futs):
            lang = fut.result()
            done += 6
            print(f"rendered {lang} ({done}/{len(langs)*6})", flush=True)
    print(f"DONE {done} store images")

if __name__ == "__main__":
    main()
