"""Private actual GUI witness: unique title, rendered button bands and native state."""
import os,time,subprocess
from pathlib import Path
from PIL import Image

def locate(im,second,first=None):
    im=im.convert("RGB");w,h=im.size
    if w!=1040 or not 850<=h<=890:return None
    samples=[int(w*f) for f in (.02,.04,.2,.3,.7,.8,.94,.97)]
    found=[]
    for level in (70,88):
        ys=[y for y in range(90,310) if all(im.getpixel((x,y))==(level,)*3 for x in samples)]
        runs=[]
        for y in ys:
            if runs and y==runs[-1][-1]+1:runs[-1].append(y)
            else:runs.append([y])
        for r in runs:
            lo,hi=r[0],r[-1]
            if not (24<=len(r)<=31 and hi<300):continue
            if any(min(im.getpixel((x,y)))>=level for x in (samples[0],samples[-1]) for y in (lo-1,hi+1)):continue
            ink=sum(min(im.getpixel((x,y)))>=level+35 for y in r for x in range(w//3,w*2//3))
            if 70<=ink<=3000:found.append((w//2,(lo+hi)//2,lo,hi,level,ink))
    found.sort(key=lambda t:t[2])
    if second:
        # Calibrate the second control to the actual preceding first button.
        # The mouse-over fill of the first button may no longer be 70/88.
        if not first:return None
        candidates=[g for g in found if g[0]==first[0] and
                    31<=g[2]-first[2]<=33 and g[3]-g[2]==first[3]-first[2]]
    else:
        candidates=[g for g in found if 100<=g[2]<=124]
    return candidates[0] if len(candidates)==1 else None

def main():
    out=Path(os.environ["HPR_LIGHTMAP_QA_OUT"])
    def wait(name,t):
        end=time.monotonic()+t
        while time.monotonic()<end:
            if (out/"FAIL.txt").exists():raise RuntimeError((out/"FAIL.txt").read_text())
            if (out/name).is_file():return
            time.sleep(.25)
        raise RuntimeError("missing "+name)
    def search():
        p=subprocess.run(["xdotool","search","--onlyvisible","--name","^Lightmap Binding Compare$"],capture_output=True,text=True)
        a=p.stdout.split();return a[0] if len(a)==1 else None
    def shot(win,p):
        subprocess.run(["import","-window",win,str(p)],check=True,timeout=10)
    def click(second,name,first=None,expected_window=None):
        end=time.monotonic()+30;last=None
        while time.monotonic()<end:
            win=search()
            if not win:time.sleep(.4);continue
            if expected_window is not None and win!=expected_window:raise RuntimeError("Owned window identity changed")
            p=out/("render-probe-"+name+".png");shot(win,p)
            with Image.open(p) as im:geometry=locate(im,second,first);size=im.size
            if geometry:
                sig=(win,size,geometry)
                if sig==last:p.rename(out/(name+".png"));break
                last=sig
            else:last=None
            time.sleep(.6)
        else:raise RuntimeError("No unique actual rendered capture button "+name)
        x,y,*_=geometry
        (out/(name+"-click.txt")).write_text(f"native window {win} {size} {geometry}\n")
        subprocess.run(["xdotool","mousemove","--window",win,str(x),str(y),"click","1"],check=True,timeout=10)
        subprocess.run(["xdotool","mousemove","--window",win,"30",str(size[1]-30)],check=True,timeout=10)
        return win,geometry
    wait("READY.txt",120)
    win,first=click(False,"01-ready");wait("BASELINE_PASS.txt",20)
    win,_=click(True,"02-baseline",first,win);wait("COMPARE_PASS.txt",20)
    time.sleep(.7);shot(win,out/"03-comparison.png")
    (out/"FINISH.go").touch(exist_ok=False)

if __name__=="__main__":main()
