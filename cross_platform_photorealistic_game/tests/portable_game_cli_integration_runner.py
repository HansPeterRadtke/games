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
    # First confirm interaction cannot happen before reaching the artifact,
    # then exercise movement, jump, save, restore and state rollback.
    script='\n'.join(['status','interact','move 1 0 70','jump','move 1 0 80',
                      'move 1 .35 240','move 1 0 140','interact',
                      f'save {save}','move -1 0 35',f'load {save}',
                      'move nan 0 3','quit'])+'\n'
    result=subprocess.run([str(args.cli)],input=script,text=True,capture_output=True,timeout=12,check=True)
    text=result.stdout
    assert 'WORKSHOP_CLI_READY' in text and 'WORKSHOP_CLI_EXIT' in text
    assert 'INTERACT_OUT_OF_RANGE_OR_ALREADY_COLLECTED' in text
    assert 'JUMP_OK' in text and 'INTERACT_OK' in text and 'SAVE_OK' in text and 'LOAD_OK' in text
    assert 'ERROR move expects finite' in text
    assert save.is_file() and save.stat().st_size>100
    states=[(int(t),float(x),float(y),float(z),int(a)) for t,x,y,z,a in
            re.findall(r'STATE tick=(\d+) x=([-\d.]+) y=([-\d.]+) z=([-\d.]+) grounded=\d artifact=(\d)',text)]
    assert len(states)>=10
    saved=states[-3]
    changed=states[-2]
    loaded=states[-1]
    assert abs(saved[1]-changed[1])>.01
    assert abs(saved[1]-loaded[1])<.001 and saved[4]==loaded[4]==1
    print('PORTABLE_GAME_CLI_INTEGRATION_PASS movement/jump/artifact/save/restore')
