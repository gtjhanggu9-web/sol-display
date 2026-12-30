"""Fails when secrets are found in the working tree, git history or given archives,
or when a Dart dependency has a known vulnerability (OSV, free).

Usage: python tools/security_scan.py [file.apk file.aab file.exe backup.zip ...]
Matches are reported by location and rule only; the values are never printed.
"""
import json
import pathlib
import re
import subprocess
import sys
import urllib.request
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
RULES = {
    "private key": rb"-----BEGIN (?:[A-Z]+ )?PRIVATE KEY-----\s*[A-Za-z0-9+/=]{20}",
    "service account": rb'"type"\s*:\s*"service_account"',
    "GitHub token": rb"\b(?:gh[pousr]_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9_]{60,})",
    "AWS key": rb"\bAKIA[0-9A-Z]{16}\b",
    "Google OAuth secret": rb"\bGOCSPX-[A-Za-z0-9_-]{20,}",
    "Google refresh token": rb"\b1//0[A-Za-z0-9_-]{40,}",
    "Slack token": rb"\bxox[baprs]-[A-Za-z0-9-]{20,}",
    "keystore password": rb"(?i)\b(?:storePassword|keyPassword)\s*=\s*[^\s$\"']{4,}",
}
COMPILED = {n: re.compile(p) for n, p in RULES.items()}
BAD_NAMES = re.compile(r"(?i)(\.(jks|keystore|p12|pfx|p8|pem|mobileprovision)|(^|/)(key\.properties|\.env[^/]*|service[-_]?account[^/]*\.json))$")


def git(*args, binary=False):
    out = subprocess.run(["git", "-C", str(ROOT), *args], check=True, capture_output=True).stdout
    return out if binary else out.decode("utf-8", "replace")


def scan(where, name, data, hits):
    if BAD_NAMES.search(name.replace("\\", "/")):
        hits.append(f"{where}:{name}: credential file")
    for rule, pattern in COMPILED.items():
        if pattern.search(data):
            hits.append(f"{where}:{name}: {rule}")


def scan_history(hits):
    seen = 0
    for line in git("rev-list", "--objects", "--all").splitlines():
        oid, _, name = line.partition(" ")
        if name and git("cat-file", "-t", oid).strip() == "blob":
            scan("history", name, git("cat-file", "blob", oid, binary=True), hits)
            seen += 1
    return seen


def scan_archive(path, hits):
    if zipfile.is_zipfile(path):
        with zipfile.ZipFile(path) as z:
            for entry in z.infolist():
                scan(path.name, entry.filename, z.read(entry), hits)
    else:
        scan("file", path.name, path.read_bytes(), hits)


def vulnerabilities():
    lock = (ROOT / "mobile" / "pubspec.lock").read_text("utf-8")
    packages = re.findall(r"^  (\w+):\n(?:    .*\n)*?    source: hosted\n    version: \"([^\"]+)\"", lock, re.M)
    if not packages:
        raise SystemExit("No packages parsed from pubspec.lock")
    body = {"queries": [{"package": {"name": n, "ecosystem": "Pub"}, "version": v} for n, v in packages]}
    request = urllib.request.Request("https://api.osv.dev/v1/querybatch", json.dumps(body).encode(),
                                     {"Content-Type": "application/json"})
    with urllib.request.urlopen(request, timeout=30) as r:
        results = json.load(r)["results"]
    found = [f"{n} {v}: {x['id']}" for (n, v), res in zip(packages, results) for x in res.get("vulns", [])]
    return len(packages), found


def main():
    hits = []
    files = git("ls-files", "-co", "--exclude-standard", "-z").split("\0")[:-1]
    for name in files:
        path = ROOT / name
        if path.is_file():
            scan("tree", name, path.read_bytes(), hits)
    blobs = scan_history(hits)
    for a in sys.argv[1:]:
        scan_archive(pathlib.Path(a), hits)
    count, vulns = vulnerabilities()
    print(f"files {len(files)}, history blobs {blobs}, archives {len(sys.argv) - 1}, packages {count}")
    for h in hits:
        print("SECRET", h)
    for v in vulns:
        print("VULNERABLE", v)
    print("PASS" if not hits and not vulns else "FAIL")
    return 1 if hits or vulns else 0


if __name__ == "__main__":
    sys.exit(main())
