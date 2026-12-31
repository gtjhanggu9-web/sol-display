#!/usr/bin/env bash
# Builds, signs and uploads the iOS app on a Buildkite hosted macOS agent.
# Needs one Buildkite secret, SOLDISPLAY_IOS: JSON with team_id, key_id, issuer_id, p8_b64, google_plist_b64
# (tools/copy_ios_secret.ps1 puts it on the clipboard). Nothing secret is printed or kept in Git.
set -euo pipefail
umask 077

mode=${1:-}
case "$mode" in check|release) ;; *) echo 'Usage: ios.sh check|release' >&2; exit 2 ;; esac

root=$(pwd)
temp=$(mktemp -d)
keychain=''
old_keychains=()
cleanup() {
  if [[ -n "$keychain" ]]; then
    security delete-keychain "$keychain" || true
    if [[ ${#old_keychains[@]} -gt 0 ]]; then security list-keychains -d user -s "${old_keychains[@]}" || true; fi
  fi
  rm -f "$root/mobile/ios/Runner/GoogleService-Info.plist"
  rm -rf -- "$temp"
}
trap cleanup EXIT

git clone --quiet --depth 1 --branch 3.50.4 https://github.com/flutter/flutter.git "$temp/flutter"
export PATH="$temp/flutter/bin:$PATH"
flutter --version
xcodebuild -version
cd mobile
flutter pub get

if [[ "$mode" == check ]]; then
  flutter analyze --no-pub
  flutter test --no-pub
  flutter build ios --release --no-codesign --no-pub
  exit 0
fi

buildkite-agent secret get SOLDISPLAY_IOS > "$temp/secret.json"
read -r team key_id issuer_id < <(python3 - "$temp" <<'PY'
import base64, json, pathlib, plistlib, re, sys
folder = pathlib.Path(sys.argv[1])
s = json.loads((folder / "secret.json").read_text())
team, key, issuer = (s[k].strip() for k in ("team_id", "key_id", "issuer_id"))
if not re.fullmatch(r"[A-Z0-9]{10}", team) or not re.fullmatch(r"[A-Z0-9]{10}", key) or not re.fullmatch(r"[0-9a-f-]{36}", issuer):
    sys.exit("SOLDISPLAY_IOS has an invalid team, key or issuer ID")
(folder / f"AuthKey_{key}.p8").write_bytes(base64.b64decode(s["p8_b64"]))
google = base64.b64decode(s["google_plist_b64"])
if plistlib.loads(google)["BUNDLE_ID"] != "com.solstudio.solDisplay":
    sys.exit("GoogleService-Info.plist belongs to another app")
pathlib.Path("ios/Runner/GoogleService-Info.plist").write_bytes(google)
with (folder / "ExportOptions.plist").open("wb") as f:
    plistlib.dump({"method": "app-store-connect", "destination": "export", "teamID": team, "signingStyle": "automatic"}, f)
print(team, key, issuer)
PY
)

/usr/libexec/PlistBuddy -c "Set :GADApplicationIdentifier ${ADMOB_IOS_APP_ID:?}" ios/Runner/Info.plist

keychain="$temp/build.keychain-db"
while IFS= read -r k; do old_keychains+=("$k"); done < <(security list-keychains -d user | sed -n 's/^[[:space:]]*"\(.*\)"$/\1/p')
pass=$(openssl rand -hex 24)
security create-keychain -p "$pass" "$keychain"
security set-keychain-settings -lut 3600 "$keychain"
security unlock-keychain -p "$pass" "$keychain"
security list-keychains -d user -s "$keychain" ${old_keychains[@]+"${old_keychains[@]}"}
security default-keychain -s "$keychain"
unset pass

flutter build ios --release --no-codesign --no-pub --build-name=1.0.0 --build-number="${BUILDKITE_BUILD_NUMBER:?}" \
  --dart-define=ADMOB_IOS_APP_OPEN="${ADMOB_IOS_APP_OPEN:?}" --dart-define=ADMOB_IOS_BANNER="${ADMOB_IOS_BANNER:?}"

# The archive is unsigned; the export signs it with Apple's cloud-managed distribution certificate.
xcodebuild -quiet -workspace ios/Runner.xcworkspace -scheme Runner -configuration Release \
  -destination 'generic/platform=iOS' -archivePath "$temp/Runner.xcarchive" \
  DEVELOPMENT_TEAM="$team" CODE_SIGNING_ALLOWED=NO archive
# Google's static frameworks become stubs that an unsigned archive leaves without a signature of ours, and
# App Store Connect then rejects them (90035). Ad-hoc signing everything makes the export re-sign all of it.
for item in "$temp/Runner.xcarchive/Products/Applications/Runner.app"/Frameworks/*.{framework,dylib} \
  "$temp/Runner.xcarchive/Products/Applications/Runner.app"; do
  if [[ -e "$item" ]]; then codesign --force --sign - "$item"; fi
done

mkdir -p build/ios/ipa
xcodebuild -exportArchive -archivePath "$temp/Runner.xcarchive" -exportPath build/ios/ipa \
  -exportOptionsPlist "$temp/ExportOptions.plist" -allowProvisioningUpdates \
  -authenticationKeyPath "$temp/AuthKey_$key_id.p8" -authenticationKeyID "$key_id" -authenticationKeyIssuerID "$issuer_id"

ipa=(build/ios/ipa/*.ipa)
[[ ${#ipa[@]} -eq 1 && -f "${ipa[0]}" ]]
unzip -q "${ipa[0]}" -d "$temp/out"
app="$temp/out/Payload/Runner.app"
codesign --verify --deep --strict "$app"
for item in "$temp/out/Payload/Runner.app"/Frameworks/*.{framework,dylib} "$temp/out/Payload/Runner.app"; do
  [[ -e "$item" ]] || continue
  signature=$(codesign -dvv "$item" 2>&1)
  if ! grep -q "^TeamIdentifier=$team$" <<< "$signature" || ! grep -q '^Authority=Apple Distribution' <<< "$signature"; then
    echo "Not signed for distribution: $(basename "$item")" >&2; echo "$signature" >&2; exit 1
  fi
done
[[ $(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$app/Info.plist") == com.solstudio.solDisplay ]]
[[ $(/usr/libexec/PlistBuddy -c 'Print :GADApplicationIdentifier' "$app/Info.plist") == "$ADMOB_IOS_APP_ID" ]]
[[ -f "$app/GoogleService-Info.plist" ]]
API_PRIVATE_KEYS_DIR="$temp" xcrun altool --upload-app -f "${ipa[0]}" -t ios --apiKey "$key_id" --apiIssuer "$issuer_id"
