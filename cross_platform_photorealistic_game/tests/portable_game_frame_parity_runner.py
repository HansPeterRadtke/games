import argparse
import subprocess
import sys
import tempfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('--cli',type=Path,required=True)
args=parser.parse_args()
with tempfile.TemporaryDirectory(prefix='gamecore-svg-parity-') as tmp:
    subprocess.run([sys.executable,str(ROOT/'tests/generate_portable_game_frames.py'),
                    '--cli',str(args.cli.resolve()),'--output-dir',tmp],check=True,capture_output=True,timeout=12)
    for name in ('workshop-before.svg','workshop-collected.svg','workshop-before-isometric.svg','workshop-collected-isometric.svg'):
        assert (Path(tmp)/name).read_bytes()==(ROOT/'docs/previews'/name).read_bytes(),name
print('PORTABLE_GAME_FRAME_PARITY_PASS four real native views of two world states')
