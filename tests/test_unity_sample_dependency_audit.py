"""Unity HPR sample copy dependency graph stays self-contained.

Offline static serialized GUID test; not a Unity Editor AssetDatabase import.
"""
import hashlib,io,sys,tarfile,tempfile,unittest
from pathlib import Path
QA=Path(__file__).resolve().parents[1]/"unity/tools/release/gameplay_suite/qa"
sys.path.insert(0,str(QA))
import unity_sample_dependency_audit as audit

class SampleDependencyAudit(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory(prefix="hpr_sample_guids_")
        self.addCleanup(self.tmp.cleanup)
        self.archive=Path(self.tmp.name)/"test.unitypackage"
        self.root='Assets/HPRGameplaySuite'
        self.guids={"root":"f"*32,"ability":"a"*32,"effect":"b"*32,"script":"c"*32,"material":"d"*32}
    def make(self,external=False,unknown=False,include_sample=True, editor_script=False, legacy=False):
        r=self.root;g=self.guids;rows=[(g['root'],r,None),
            (g['script'],r+'/Modules/com.hpr.abilities/'+('Editor' if editor_script else 'Runtime')+'/AbilityData.cs','namespace HPR{}'),
            (g['material'],r+'/Demo/Steel.mat','Material: 1')]
        if include_sample:
            referenced = 'e'*32 if unknown else g['material'] if external else g['effect']
            rows += [(g['ability'],r+'/Samples/Heal.asset','Data: {guid: '+g['script']+'}\nEffects: [{guid: '+referenced+'}]'),
                     (g['effect'],r+'/Samples/HealEffect.asset','Data: {guid: '+g['script']+'}')]
        with tarfile.open(self.archive,'w:gz') as tar:
            for guid,name,body in rows:
                streams=(('pathname',name.encode()),('asset.meta',('guid: '+guid+'\n').encode()))
                if body is not None:streams+=(('asset',body.encode()),)
                for suffix,payload in streams:
                    item=tarfile.TarInfo(('./' if legacy else '')+guid+'/'+suffix);item.size=len(payload);tar.addfile(item,io.BytesIO(payload))
        return hashlib.sha256(self.archive.read_bytes()).hexdigest()
    def test_valid_sample_and_script_only_references(self):
        sha=self.make();r=audit.inspect(self.archive,sha)
        self.assertEqual('PASS',r['status']);self.assertEqual(2,r['sample_assets'])
        self.assertEqual(3,r['resolved_sample_guid_references'])
    def test_vendor_material_coupling_rejected(self):
        self.assertEqual('FAIL',audit.inspect(self.archive,self.make(external=True))['status'])
    def test_unmapped_guid_rejected(self):
        self.assertEqual('FAIL',audit.inspect(self.archive,self.make(unknown=True))['status'])
    def test_no_sample_assets_is_not_a_valid_sample_copy_product(self):
        self.assertEqual('FAIL',audit.inspect(self.archive,self.make(include_sample=False))['status'])
    def test_editor_script_is_not_a_supported_runtime_dependency(self):
        r=audit.inspect(self.archive,self.make(editor_script=True))
        self.assertEqual('FAIL',r['status'])
        self.assertTrue(any('outside supported copy graph' in x for x in r['issues']))
    def test_legacy_prefix_uses_canonical_archive_reader(self):
        r=audit.inspect(self.archive,self.make(legacy=True))
        self.assertEqual('PASS',r['status'])
        self.assertEqual(3,r['resolved_sample_guid_references'])
    def test_bad_archive_sha_rejected_before_graph_scan(self):
        self.make()
        with self.assertRaises(ValueError):audit.inspect(self.archive,'0'*64)
    def test_current_reviewed_package_has_ten_self_contained_scriptableobjects(self):
        p=Path('/data/var/marketplace-account-setup/hpr-unity-copy-race-reviewed-private-archive-20261102/internal-not-tested-in-unity.unitypackage')
        if not p.is_file():self.skipTest('Private candidate not mounted')
        result=audit.inspect(p,'1140e9bf5c7a9848003ce0ccd8168c298ced2bf957194364f9f08b3f52974f5e')
        self.assertEqual('PASS',result['status'])
        self.assertEqual(10,result['sample_assets'])
        self.assertEqual(13,result['resolved_sample_guid_references'])
        self.assertFalse(result['issues'])
        self.assertFalse(result['actual_unity_editor_dependency_scan'])

if __name__=='__main__':unittest.main()
