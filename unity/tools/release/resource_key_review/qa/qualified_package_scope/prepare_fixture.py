from pathlib import Path
import sys,json,uuid
p=Path(sys.argv[1]);assert p.is_dir() and (p/'Assets').is_dir() and (p/'Packages').is_dir()
def meta(f):
    m=Path(str(f)+'.meta')
    assert not m.exists()
    guid=uuid.uuid5(uuid.NAMESPACE_URL,'hpr-private-package-fixture-20261212/'+f.relative_to(p).as_posix()).hex
    if f.is_dir():body='folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    else:body='TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    m.write_text('fileFormatVersion: 2\nguid: '+guid+'\n'+body)
for suffix,data in [('a',{'Resources/HPRResourcePackageQA/Unique.txt':'package-a unique','Resources/HPRResourcePackageQA/ToMove.txt':'package-a movable','Editor/Resources/HPRResourcePackageQA/EditorOnly.txt':'editor only'}),('b',{'Resources/HPRResourcePackageQA/Shared.txt':'package-b shared'})]:
    name='com.hpr.resourcekey.fixture.'+suffix;root=p/'Packages'/name;root.mkdir()
    (root/'package.json').write_text(json.dumps({'name':name,'version':'1.0.0','displayName':'HPR private package fixture '+suffix,'unity':'2022.3','description':'Original isolated package resource QA only.'},indent=2)+'\n')
    for n,value in data.items():
        f=root/n;f.parent.mkdir(parents=True,exist_ok=True);f.write_text(value+'\n')
    for f in sorted(root.rglob('*')):meta(f)
root=p/'Assets/HprPrivatePackageResourceQA';f=root/'Resources/HPRResourcePackageQA/AssetKey.txt';f.parent.mkdir(parents=True);f.write_text('project asset\n')
for f in [root,*sorted(root.rglob('*'))]:meta(f)
