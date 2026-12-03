"""Private actual native GUI driver, calibrated against existing 2022.3.22f1 screenshot."""
import os,time,subprocess
from pathlib import Path
from PIL import Image,ImageDraw

def locate(im):
    im=im.convert("RGB");w,h=im.size
    if w!=1240 or not 950<=h<=980:return None
    samples=[int(w*f) for f in (.02,.04,.2,.3,.7,.8,.94,.97)]
    found=[]
    for level in (70,88):
        ys=[y for y in range(117,175) if all(im.getpixel((x,y))==(level,)*3 for x in samples)]
        runs=[]
        for y in ys:
            if runs and y==runs[-1][-1]+1:runs[-1].append(y)
            else:runs.append([y])
        for r in runs:
            lo,hi=r[0],r[-1]
            if not (23<=len(r)<=34 and 125<=lo<=138 and hi<=168):continue
            if any(min(im.getpixel((x,y)))>=level for x in (samples[0],samples[-1]) for y in (lo-1,hi+1)):continue
            ink=sum(min(im.getpixel((x,y)))>=level+35 for y in r for x in range(w//3,w*2//3))
            if 100<=ink<=3000:found.append((w//2,(lo+hi)//2,lo,hi,level,ink))
    return found[0] if len(found)==1 else None

def main():
    out=Path(os.environ["HPR_PREFLIGHT_PAIR_OUT"])
    def wait(name,t):
        end=time.monotonic()+t
        while time.monotonic()<end:
            if (out/"FAIL.txt").exists():raise RuntimeError((out/"FAIL.txt").read_text())
            if (out/name).is_file():return
            time.sleep(.25)
        raise RuntimeError("missing "+name)
    def search():
        p=subprocess.run(["xdotool","search","--onlyvisible","--name","^HPR Project Preflight$"],capture_output=True,text=True)
        a=p.stdout.split()
        return a[0] if len(a)==1 else None
    def shot(win,p):
        subprocess.run(["import","-window",win,str(p)],check=True,timeout=10)
    wait("READY.txt",120)
    end=time.monotonic()+35;last=None
    while time.monotonic()<end:
        win=search()
        if not win:time.sleep(.4);continue
        p=out/"render-probe.png";shot(win,p)
        with Image.open(p) as im:geometry=locate(im);size=im.size
        if geometry:
            sig=(win,size,geometry)
            if sig==last:p.rename(out/"01-ready.png");break
            last=sig
        else:last=None
        time.sleep(.7)
    else:raise RuntimeError("No unique rendered scan button")
    x,y,*_=geometry
    (out/"click-evidence.txt").write_text(f"native window {win} {size} {geometry}\n")
    subprocess.run(["xdotool","mousemove","--window",win,str(x),str(y),"click","1"],check=True,timeout=10)
    wait("SCAN_PASS.txt",30);time.sleep(.7);shot(win,out/"02-result.png")
    (out/"FINISH.go").touch(exist_ok=False)
    wait("GUI_PASS.txt",10)

if __name__=="__main__":main()
