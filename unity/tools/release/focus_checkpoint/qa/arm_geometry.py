"""Private GUI QA: detect a uniquely rendered Arm button for the fixed test fixture.

Not a general image classifier. Fail closed on different viewport, unknown
theme or ambiguous geometry. Match measured Unity 2022 and previously
observed Unity 6 button fills; Unity 6 Focus fixture remains unverified.
"""
from PIL import Image

def locate(im):
    im=im.convert("RGB")
    w,h=im.size
    if w!=1040 or not 850<=h<=890:
        return None
    samples=tuple(int(w*f) for f in (.02,.04,.2,.3,.7,.8,.94,.97))
    candidates=[]
    for level in (70,88):
        rows=[y for y in range(188,250)
              if all(im.getpixel((x,y))==(level,)*3 for x in samples)]
        runs=[]
        for y in rows:
            if runs and y==runs[-1][-1]+1:runs[-1].append(y)
            else:runs.append([y])
        for run in runs:
            lo,hi=run[0],run[-1]
            if not (12<=len(run)<=22 and 190<=lo<=230 and hi<249):
                continue
            # A real button has dark borders and centred, contrasting glyphs.
            if any(min(im.getpixel((x,y)))>=level
                   for x in (samples[0],samples[-1]) for y in (lo-1,hi+1)):
                continue
            ink=sum(min(im.getpixel((x,y)))>=level+35
                    for y in run for x in range(w//3,w*2//3))
            if not 100<=ink<=2500:
                continue
            # Reject a plain horizontal stripe or a disabled full-width field.
            candidates.append((w//2,(lo+hi)//2,lo,hi,level,ink))
    return candidates[0] if len(candidates)==1 else None
