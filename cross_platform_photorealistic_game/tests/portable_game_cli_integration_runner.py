import argparse
import re
import subprocess
import tempfile
from pathlib import Path
parser=argparse.ArgumentParser()
parser.add_argument('--cli',type=Path,required=True)
args=parser.parse_args()
with tempfile.TemporaryDirectory(prefix='gamecore-cli-test-') as d:
    save=Path(d)/'state.save'
    before=Path(d)/'before.svg'
    collected=Path(d)/'collected.svg'
    moved=Path(d)/'moved.svg'
    restored=Path(d)/'restored.svg'
    before_iso=Path(d)/'before-iso.svg'
    collected_iso=Path(d)/'collected-iso.svg'
    moved_iso=Path(d)/'moved-iso.svg'
    restored_iso=Path(d)/'restored-iso.svg'
    bad=Path(d)/'corrupted.save'
    bad.write_bytes(b'bad save content')
    # First confirm interaction cannot happen before reaching the artifact,
    # then exercise movement, jump, save, restore and state rollback.
    script='\n'.join(['status',f'render {before}',f'render_iso {before_iso}','interact','move 1 0 70','jump','move 1 0 80',
                      'move 1 .35 240','move 1 0 140','interact',f'render {collected}',f'render_iso {collected_iso}',
                      f'save {save}','move -1 0 35',f'load {bad}',f'render {moved}',f'render_iso {moved_iso}',f'load {save}',f'render {restored}',f'render_iso {restored_iso}',
                      'move nan 0 3','quit'])+'\n'
    result=subprocess.run([str(args.cli)],input=script,text=True,capture_output=True,timeout=12,check=True)
    text=result.stdout
    assert 'WORKSHOP_CLI_READY' in text and 'WORKSHOP_CLI_EXIT' in text
    assert 'INTERACT_OUT_OF_RANGE_OR_ALREADY_COLLECTED' in text
    assert text.count('RENDER_OK')==4
    assert text.count('RENDER_ISO_OK')==4
    assert 'JUMP_OK' in text and 'INTERACT_OK' in text and 'SAVE_OK' in text and 'LOAD_OK' in text
    assert 'ERROR move expects finite' in text
    assert 'LOAD_FAIL' in text
    assert save.is_file() and save.stat().st_size>100
    assert not Path(str(save)+'.gamecore-writing').exists()
    from xml.etree import ElementTree
    for svg in (before,collected,moved,restored):
        root=ElementTree.parse(svg).getroot()
        assert root.tag.endswith('svg')
        assert root.attrib['viewBox']=='0 0 820 440'
        assert any(n.attrib.get('id')=='player' for n in root.iter())
    assert before.read_bytes()!=collected.read_bytes()
    assert collected.read_bytes()!=moved.read_bytes()
    assert collected.read_bytes()==restored.read_bytes(), 'Rendered restored world must match saved state'
    assert b'Artifact available' in before.read_bytes()
    assert b'Artifact collected' in collected.read_bytes()
    for svg in (before_iso,collected_iso,moved_iso,restored_iso):
        root=ElementTree.parse(svg).getroot()
        assert root.tag.endswith('svg') and root.attrib['viewBox']=='0 0 1200 560'
        assert any(n.attrib.get('id')=='player' for n in root.iter())
        polygons=[n for n in root.iter() if n.tag.endswith('polygon')]
        assert len(polygons)==100, f'Expected ground plus three faces for 33 cuboids, got {len(polygons)}'
        for polygon in polygons:
            for pair in polygon.attrib['points'].split():
                x,y=map(float,pair.split(','))
                assert 0<=x<=1200 and 0<=y<=560, f'Isometric point outside viewport: {x},{y}'
    assert before_iso.read_bytes()!=collected_iso.read_bytes()
    assert collected_iso.read_bytes()!=moved_iso.read_bytes()
    assert collected_iso.read_bytes()==restored_iso.read_bytes(), 'Isometric render must restore exactly'
    assert b'Artifact available' in before_iso.read_bytes()
    assert b'Artifact collected' in collected_iso.read_bytes()

    states=[(int(t),float(x),float(y),float(z),int(a)) for t,x,y,z,a in
            re.findall(r'STATE tick=(\d+) x=([-\d.]+) y=([-\d.]+) z=([-\d.]+) grounded=\d artifact=(\d)',text)]
    assert len(states)>=10
    saved=next(state for state in states if state[0]==531 and state[4]==1)
    changed=next(state for state in states if state[0]==566)
    loaded=states[-1]
    assert abs(saved[1]-changed[1])>.01
    assert abs(saved[1]-loaded[1])<.001 and saved[4]==loaded[4]==1
    print('PORTABLE_GAME_CLI_INTEGRATION_PASS movement/jump/artifact/save/restore/top-down+isometric live SVG frames')
