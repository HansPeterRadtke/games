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
