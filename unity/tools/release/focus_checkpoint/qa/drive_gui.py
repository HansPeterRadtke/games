import os,time,subprocess
from pathlib import Path
from PIL import Image
from arm_geometry import locate
out=Path(os.environ['HPR_FOCUS_QA_OUT'])
def wait(name,timeout):
 end=time.monotonic()+timeout
 while time.monotonic()<end:
  if (out/'FAIL.txt').exists():raise RuntimeError((out/'FAIL.txt').read_text())
  if (out/name).is_file():return
  time.sleep(.25)
 raise RuntimeError('missing '+name)
def search():
 p=subprocess.run(['xdotool','search','--onlyvisible','--name','^Focus Checkpoints$'],capture_output=True,text=True)
 ids=p.stdout.split()
 return ids[0] if len(ids)==1 else None
def shot(w,path):
 subprocess.run(['import','-window',w,str(path)],check=True,timeout=10)
wait('GUI_READY.txt',120)
end=time.monotonic()+35
last=None
while time.monotonic()<end:
 w=search()
 if not w:time.sleep(.4);continue
 p=out/'render-probe.png';shot(w,p)
 with Image.open(p) as raw:
  geometry=locate(raw);size=raw.size
 if geometry:
  x,y,lo,hi,level,ink=geometry
  sig=(w,size,x,y,lo,hi,level)
  if sig==last:
   p.rename(out/'01-ready.png');break
  last=sig
 else:last=None
 time.sleep(.7)
else:raise RuntimeError('no uniquely rendered enabled Arm button in the fixed fixture')
(out/'click-evidence.txt').write_text(f'actual window {w}, {size}, {x},{y}, fill {level}, rows {lo}-{hi}, contrasting pixels {ink}\n')
subprocess.run(['xdotool','mousemove','--window',w,str(x),str(y),'click','1'],check=True,timeout=10)
wait('GUI_RESULT_READY.txt',25)
time.sleep(.7);shot(w,out/'02-match.png')
(out/'FINISH.go').touch(exist_ok=False)
