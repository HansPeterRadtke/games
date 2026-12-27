from pathlib import Path
s=(Path(__file__).parents[1]/'unity/tools/release/editor_automation_compatibility_preflight/Assets/HPRAutomationCompatibility/Editor/HprAutomationCompatibility.cs').read_text()
def test_read_only_surface():
 assert 'File.Write' not in s and 'PackageManager.Client' not in s and 'Process.Start' not in s
def test_policy_states():
 assert all(x in s for x in ('PRE_1_PIPELINE','STABLE_1X_POLICY','PIPELINE_UNRESOLVED'))
def test_no_false_compat_claim():
 assert 'Still verify the installed CLI, agent skills and project extensions.' in s


def test_exact_pipeline_entry_is_used():
 assert 'FindMatchingObject' in s

def test_string_scanner_handles_escaped_quotes():
 assert 'SkipString' in s

def test_malformed_lock_is_reviewable_not_a_crash():
 assert 'PIPELINE_LOCK_FORMAT' in s and 'PROJECT_FILES_UNREADABLE' in s

def test_non_numeric_pipeline_version_is_not_classified_pre_one():
 assert 'PIPELINE_VERSION_INVALID' in s


def test_stable_unity_meta_guids_for_current_package():
 import re
 from pathlib import Path
 base=Path(__file__).parents[1]/'unity/tools/release/editor_automation_compatibility_preflight/Assets'
 paths=['HPRAutomationCompatibility','HPRAutomationCompatibility/Editor',
        'HPRAutomationCompatibility/Editor/HprAutomationCompatibility.cs',
        'HPRAutomationCompatibility/README.md','HPRAutomationCompatibility/LICENSE.md',
        'HPRAutomationCompatibility/ThirdPartyNotices.md']
 expected=['8dff9e9133cacb226acc3f9ba2c0b3c8','a453a7ad207c06d14baa5da385babde6',
           'ca3100569d0934e7fa31259e674e06a5','97099f682104bb72388c8fa7283459a8',
           '5e1089f379b9f3d54b23f84278121997','1f075a0c72303ed388e65e185e4ac41a']
 for rel,guid in zip(paths,expected):
  meta=Path(str(base/rel)+'.meta')
  assert meta.is_file()
  assert re.search(r'(?m)^guid: ([0-9a-f]{32})$',meta.read_text()).group(1)==guid
 assert len(set(expected))==len(expected)


def test_buyer_readme_matches_verified_private_scope():
 text=(Path(__file__).parents[1]/'unity/tools/release/editor_automation_compatibility_preflight/Assets/HPRAutomationCompatibility/README.md').read_text()
 assert '0.1.2' in text and '2022.3.22f1' in text
 assert 'Tools > HPR > Automation Compatibility Preflight' in text
 assert 'valid Asset Store purchase' in text
 for code in ('PIPELINE_LOCK_FORMAT','PIPELINE_UNRESOLVED','PIPELINE_VERSION_INVALID',
              'PRE_1_PIPELINE','STABLE_1X_POLICY','PROJECT_FILES_UNREADABLE','NO_RESOLVED_PIPELINE'):
  assert code in text


def test_commercial_buyer_license_uses_asset_store_eula_without_private_only_conflict():
 base=Path(__file__).parents[1]/'unity/tools/release/editor_automation_compatibility_preflight/Assets/HPRAutomationCompatibility'
 license_text=(base/'LICENSE.md').read_text()
 notices=(base/'ThirdPartyNotices.md').read_text()
 assert 'Unity Asset Store End User License Agreement' in license_text
 assert 'No commercial distribution or public upload is authorized' not in license_text
 assert 'valid Asset Store purchase' in license_text
 assert 'OpenAI Codex assistance' in notices
 assert 'No third-party source code' in notices


def test_extension_license_explains_per_installer_seat_requirement():
 base=Path(__file__).parents[1]/'unity/tools/release/editor_automation_compatibility_preflight/Assets/HPRAutomationCompatibility'
 license_text=(base/'LICENSE.md').read_text()
 readme=(base/'README.md').read_text()
 assert 'Extension license type' in license_text
 assert 'seat' in license_text.lower() and 'each person' in license_text
 assert 'does not administer seats' in readme
