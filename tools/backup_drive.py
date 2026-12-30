"""Creates a clean, verified ZIP backup of Sol Display in Google Drive, excluding caches and secrets."""
import hashlib
import pathlib
import sys
import zipfile
from datetime import datetime

ROOT = pathlib.Path(__file__).resolve().parent.parent
DRIVE_DIR = pathlib.Path(r"G:\내 드라이브\앱별_최신_프로젝트_ZIP_백업\SolDisplay")
DATE_TAG = datetime.now().strftime("%Y%m%d")
OUT_ZIP = DRIVE_DIR / f"SolDisplay_{DATE_TAG}_v1.0.0.zip"

EXCLUDE_DIRS = {
    ".git",
    ".dart_tool",
    ".gradle",
    "build",
    "Pods",
    "bin",
    "obj",
    "__pycache__",
    ".idea",
    "ephemeral",
    ".symlinks",
}
EXCLUDE_EXTS = {".jks", ".keystore", ".p12", ".pfx", ".p8", ".pem", ".mobileprovision", ".dpapi", ".apk", ".aab"}
EXCLUDE_NAMES = {"key.properties", ".env", "local.properties"}

# Include key non-secret deliverable artifacts inside a clean dist/ folder in the ZIP
EXTRA_FILES = [
    (ROOT / "build" / "SolDisplay.exe", "dist/windows/SolDisplay.exe"),
    (ROOT / "build" / "DriverSetup.exe", "dist/windows/DriverSetup.exe"),
    (ROOT / "build" / "SolDisplaySetup.exe", "dist/windows/SolDisplaySetup.exe"),
    (ROOT / "build" / "SolDisplaySetup.exe.sha256", "dist/windows/SolDisplaySetup.exe.sha256"),
    (ROOT / "build" / "shots" / "ko-dark-phone-subscription.png", "store/review/subscription-ko.png"),
]

def should_skip(rel: pathlib.Path) -> bool:
    for part in rel.parts:
        if part in EXCLUDE_DIRS:
            return True
    if rel.suffix.lower() in EXCLUDE_EXTS:
        return True
    if rel.name.lower() in EXCLUDE_NAMES:
        return True
    return False

def main():
    DRIVE_DIR.mkdir(parents=True, exist_ok=True)
    count = 0
    with zipfile.ZipFile(OUT_ZIP, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as zf:
        for p in sorted(ROOT.rglob("*")):
            if not p.is_file():
                continue
            rel = p.relative_to(ROOT)
            if should_skip(rel):
                continue
            zf.write(p, rel.as_posix())
            count += 1
        for src, arc in EXTRA_FILES:
            if src.is_file():
                zf.write(src, arc)
                count += 1

    # Verify ZIP integrity and compute SHA-256
    with zipfile.ZipFile(OUT_ZIP, "r") as zf:
        bad = zf.testzip()
        if bad is not None:
            raise SystemExit(f"CORRUPT ZIP ENTRY: {bad}")
        entries = len(zf.infolist())

    h = hashlib.sha256()
    with open(OUT_ZIP, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    digest = h.hexdigest()
    (DRIVE_DIR / f"{OUT_ZIP.name}.sha256").write_text(f"{digest}  {OUT_ZIP.name}\n", encoding="ascii")
    print(f"BACKUP OK: {OUT_ZIP}")
    print(f"ENTRIES: {entries}, SIZE: {OUT_ZIP.stat().st_size:,} bytes, SHA256: {digest}")

if __name__ == "__main__":
    main()
