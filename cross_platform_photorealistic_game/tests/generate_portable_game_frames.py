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
script='\n'.join([f'render {before}','move 1 0 70','jump','move 1 0 80',
                  'move 1 .35 240','move 1 0 140','interact',f'render {after}','quit'])+'\n'
r=subprocess.run([str(args.cli.resolve())],input=script,text=True,capture_output=True,check=True,timeout=10)
assert r.stdout.count('RENDER_OK')==2 and 'INTERACT_OK' in r.stdout
assert b'Artifact available' in before.read_bytes()
assert b'Artifact collected' in after.read_bytes()
assert before.read_bytes()!=after.read_bytes()
print('PORTABLE_GAME_FRAMES_PASS '+str(before)+' '+str(after))
