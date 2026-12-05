#!/usr/bin/env bash
# Original archive pre-import tool: native author/export/independent buyer.
# Only operates in new, explicitly scoped private disposable Unity projects.
set -euo pipefail
version=${1:?Installed Unity Editor version required}
label=${2:?New unique QA label required}
[[ "$version" = 2022.3.22f1 || "$version" = 6000.6.8f1 ]] || exit 2
[[ "$label" =~ ^[a-zA-Z0-9-]+$ ]] || exit 2
root=$(cd "$(dirname "$0")/.." && pwd)
unity=/data/apps/Unity/Hub/Editor/${version}/Editor/Unity
[[ -x "$unity" ]] || exit 3
base=/data/var/marketplace-account-setup/unity-20261121-wave52/native-${version//./-}-$label
[[ ! -e "$base" ]] || { echo 'Refusing replay of existing native QA project' >&2;exit 4; }
mkdir -- "$base"
archive="$base/hpr-unitypackage-archive-preflight-candidate.unitypackage"
legacy=/data/var/marketplace-account-setup/unity-20261121-afternoon/native-2022-3-22f1-cleanmeta1/hpr-package-boundary-candidate.unitypackage
updated=/data/var/marketplace-account-setup/unity-20261121-afternoon/native-2022-3-22f1-upgrade-final1/hpr-package-boundary-candidate.unitypackage
negative=/data/var/marketplace-account-setup/unity-20261121-wave50/negative-archive-fixtures
moved=/data/var/marketplace-account-setup/unity-20261121-wave52/real-moved-guid-fixture/moved-path-same-guid.unitypackage
case_archive=/data/var/marketplace-account-setup/unity-20261121-wave52/real-case-only-path-fixture/case-only-path-distinct-guid.unitypackage
[[ -s "$legacy" && -s "$updated" && -s "$negative/guid_changed.unitypackage" && -s "$moved" && -s "$case_archive" ]] || exit 5
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/run/user/1000}
export DBUS_SESSION_BUS_ADDRESS=${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/1000/bus}
export HPR_ARCHIVE_PREFLIGHT_OLD="$legacy"
export HPR_ARCHIVE_PREFLIGHT_NEW="$updated"
export HPR_ARCHIVE_PREFLIGHT_BAD_META="$negative/bad_meta.unitypackage"
export HPR_ARCHIVE_PREFLIGHT_CHANGED_GUID="$negative/guid_changed.unitypackage"
export HPR_ARCHIVE_PREFLIGHT_UNSAFE_PATH="$negative/path_traversal.unitypackage"
export HPR_ARCHIVE_PREFLIGHT_TRUNCATED="$negative/truncated.unitypackage"
export HPR_ARCHIVE_PREFLIGHT_SYMLINK="$negative/symlink.unitypackage"
export HPR_COEXISTENCE_MOVED_ARCHIVE="$moved"
export HPR_COEXISTENCE_CASE_ARCHIVE="$case_archive"
run(){
  phase=$1;shift
  echo "UNITY_ARCHIVE_NATIVE $version $phase"
  timeout 500 "$unity" -batchmode -nographics -quit "$@" -logFile "$base/$phase.unity.log" > "$base/$phase.stdout" 2>&1 || {
    echo "Unity native QA step failed: $phase" >&2
    grep -E -C 1 'error CS|Exception|HPR_ARCHIVE_QA_FAIL|executeMethod' "$base/$phase.unity.log" | tail -55 >&2 || :
    exit 6
  }
}
stage_qa(){
  project=$1
  mkdir -p "$project/Assets/Editor"
  cp -- "$root/qa/HprArchivePreflightNativeQa.cs" "$project/Assets/Editor/"
}
author="$base/author-project"
buyer="$base/fresh-independent-buyer-project"
run author-create -createProject "$author"
cp -a "$root/Assets/HPRArchivePreflight" "$author/Assets/"
cp -a "$root/Assets/HPRArchivePreflight.meta" "$author/Assets/"
stage_qa "$author"
cp -- "$root/qa/HprArchivePreflightExporter.cs" "$author/Assets/Editor/"
export HPR_ARCHIVE_PREFLIGHT_QA_OUT="$base/author-qa-evidence"
run author-native-qa -projectPath "$author" -executeMethod HprArchivePreflightNativeQa.Run
grep -q 'HPR_ARCHIVE_PREFLIGHT_NATIVE_PASS' "$base/author-native-qa.unity.log"
export HPR_ARCHIVE_PREFLIGHT_EXPORT="$archive"
run author-real-export -projectPath "$author" -executeMethod HprArchivePreflightExporter.Run
grep -q 'HPR_ARCHIVE_PREFLIGHT_REAL_EXPORT_PASS' "$base/author-real-export.unity.log"
python3 "$root/qa/verify_archive.py" --archive "$archive" > "$base/verified-buyer-archive.json"
# Private native reference fixture is staged only after the vendor export.
# The complete and omitted archives are genuine Unity exports, never buyer payload.
export HPR_ARCHIVE_DEP_NATIVE_EVIDENCE="$base/native-dependency-fixture"
cp -- "$root/qa/HprArchiveDependencyFixture.cs" "$author/Assets/"
cp -- "$root/qa/HprArchiveDependencyNativeQa.cs" "$author/Assets/Editor/"
run author-dependency-prepare -projectPath "$author" -executeMethod HprArchiveDependencyNativeQa.PrepareAuthor
grep -q 'HPR_ARCHIVE_DEP_NATIVE_AUTHOR_PREPARED' "$base/author-dependency-prepare.unity.log"
run author-dependency-preview -projectPath "$author" -executeMethod HprArchiveDependencyNativeQa.PreviewAuthor
grep -q 'HPR_ARCHIVE_DEP_NATIVE_AUTHOR_PREVIEW_PASS' "$base/author-dependency-preview.unity.log"
run buyer-create -createProject "$buyer"
run buyer-real-import -projectPath "$buyer" -importPackage "$archive"
stage_qa "$buyer"
export HPR_ARCHIVE_PREFLIGHT_QA_OUT="$base/buyer-qa-evidence"
run buyer-native-qa -projectPath "$buyer" -executeMethod HprArchivePreflightNativeQa.Run
grep -q 'HPR_ARCHIVE_PREFLIGHT_NATIVE_PASS' "$base/buyer-native-qa.unity.log"
# Import the genuinely incomplete archive before staging the typed test.
# The fixture script is supplied by the archive, not copied with a different GUID.
run buyer-dependency-omitted-import -projectPath "$buyer" -importPackage "$HPR_ARCHIVE_DEP_NATIVE_EVIDENCE/omitted.unitypackage"
cp -- "$root/qa/HprArchiveDependencyNativeQa.cs" "$buyer/Assets/Editor/"
run buyer-dependency-omitted-audit -projectPath "$buyer" -executeMethod HprArchiveDependencyNativeQa.AuditBuyerOmitted
grep -q 'HPR_ARCHIVE_DEP_NATIVE_BUYER_OMITTED_PASS' "$base/buyer-dependency-omitted-audit.unity.log"
run buyer-dependency-complete-import -projectPath "$buyer" -importPackage "$HPR_ARCHIVE_DEP_NATIVE_EVIDENCE/full.unitypackage"
run buyer-dependency-restored-audit -projectPath "$buyer" -executeMethod HprArchiveDependencyNativeQa.AuditBuyerRestored
grep -q 'HPR_ARCHIVE_DEP_NATIVE_BUYER_RESTORED_PASS' "$base/buyer-dependency-restored-audit.unity.log"
python3 - "$base" <<'PY'
from pathlib import Path
import json,sys
p=Path(sys.argv[1]);author=(p/'author-qa-evidence/native-receipt.txt').read_text()
buyer=(p/'buyer-qa-evidence/native-receipt.txt').read_text()
assert author==buyer and all(x.endswith('=PASS') or x.startswith('unity_version=') for x in author.splitlines())
assert json.loads((p/'verified-buyer-archive.json').read_text())['result']=='PASS'
d=p/'native-dependency-fixture'
for name,expected in {
 'author-preview-pass.txt':'author_native_archive_and_saved_reference_review=PASS',
 'buyer-omitted-pass.txt':'independent_buyer_omitted_archive_reference_missing=PASS',
 'buyer-restored-pass.txt':'independent_buyer_complete_archive_reference_resolves=PASS'
}.items():assert (d/name).read_text().strip()==expected
for name in ('complete-review','omitted-review','saved-reference-review'):
    assert json.loads((d/('author-'+name+'.json')).read_text())==json.loads((d/('buyer-'+name+'.json')).read_text())
print(json.dumps({'result':'PASS','unity_version':author.split('unity_version=')[-1].strip(),
    'first_party_archive_install':'PASS','strict_comparison_and_negative_cases':'PASS',
    'native_checks':len(author.splitlines())-1,
    'real_native_dependency_fixture_and_buyer_resolution':'PASS',
    'buyer_archive_bytes':(p/'hpr-unitypackage-archive-preflight-candidate.unitypackage').stat().st_size}))
PY
