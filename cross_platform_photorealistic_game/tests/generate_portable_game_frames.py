"""Reproducibly capture two native-game SVG frames from the real C++ world."""
import argparse
import subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('--cli',type=Path,required=True)
parser.add_argument('--output-dir',type=Path,required=True)
args=parser.parse_args()
args.output_dir.mkdir(parents=True,exist_ok=True)
before=args.output_dir/'workshop-before.svg'
after=args.output_dir/'workshop-collected.svg'
before_iso=args.output_dir/'workshop-before-isometric.svg'
after_iso=args.output_dir/'workshop-collected-isometric.svg'
script='\n'.join([f'render {before}',f'render_iso {before_iso}','move 1 0 70','jump','move 1 0 80',
                  'move 1 .35 240','move 1 0 140','interact',f'render {after}',f'render_iso {after_iso}','quit'])+'\n'
r=subprocess.run([str(args.cli.resolve())],input=script,text=True,capture_output=True,check=True,timeout=10)
assert r.stdout.count('RENDER_OK')==2 and r.stdout.count('RENDER_ISO_OK')==2 and 'INTERACT_OK' in r.stdout
assert b'Artifact available' in before.read_bytes()
assert b'Artifact collected' in after.read_bytes()
assert before.read_bytes()!=after.read_bytes()
assert b'Artifact available' in before_iso.read_bytes() and b'Artifact collected' in after_iso.read_bytes()
assert before_iso.read_bytes()!=after_iso.read_bytes()
print('PORTABLE_GAME_FRAMES_PASS topdown+isometric '+str(before)+' '+str(after))
