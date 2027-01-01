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
    bad=Path(d)/'corrupted.save'
    bad.write_bytes(b'bad save content')
    # First confirm interaction cannot happen before reaching the artifact,
    # then exercise movement, jump, save, restore and state rollback.
    script='\n'.join(['status',f'render {before}','interact','move 1 0 70','jump','move 1 0 80',
                      'move 1 .35 240','move 1 0 140','interact',f'render {collected}',
                      f'save {save}','move -1 0 35',f'load {bad}',f'render {moved}',f'load {save}',f'render {restored}',
                      'move nan 0 3','quit'])+'\n'
    result=subprocess.run([str(args.cli)],input=script,text=True,capture_output=True,timeout=12,check=True)
    text=result.stdout
    assert 'WORKSHOP_CLI_READY' in text and 'WORKSHOP_CLI_EXIT' in text
    assert 'INTERACT_OUT_OF_RANGE_OR_ALREADY_COLLECTED' in text
    assert text.count('RENDER_OK')==4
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

    states=[(int(t),float(x),float(y),float(z),int(a)) for t,x,y,z,a in
            re.findall(r'STATE tick=(\d+) x=([-\d.]+) y=([-\d.]+) z=([-\d.]+) grounded=\d artifact=(\d)',text)]
    assert len(states)>=10
    saved=states[-6]
    changed=states[-4]
    loaded=states[-2]
    assert abs(saved[1]-changed[1])>.01
    assert abs(saved[1]-loaded[1])<.001 and saved[4]==loaded[4]==1
    print('PORTABLE_GAME_CLI_INTEGRATION_PASS movement/jump/artifact/save/restore/live SVG frame')
