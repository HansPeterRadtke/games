"""Generate original small icon themes for the existing Sprite Theme Contract.
No third-party art, fonts or references; intentionally different names/layout.
Staging only; native importer verification is separate."""
from pathlib import Path
from PIL import Image,ImageDraw
import sys,uuid,math,re,hashlib,json
out=Path(sys.argv[1]);fixture=Path(__file__).with_name("sample-single-sprite-importer.template")
assert not out.exists();out.mkdir()
root=out/'Samples';root.mkdir()
BASE=[('Confirm','confirm',64,64,100,0),('Close','close',64,64,100,0),('Settings','settings',64,64,100,0),('Inventory','inventory',64,64,100,0),('Panel','panel',128,64,100,16),('Shop','shop',64,64,100,0),('InGame/Shop','shop_game',64,64,100,0)]
CAND=[('Confirm','confirm',64,64,100,0),('close','close',64,64,100,0),('Settings','settings',128,128,200,0),('Panel','panel',128,64,100,24),('Shop','shop',64,64,100,0),('Help','help',64,64,100,0)]
palettes={'Baseline':((18,42,64,255),(35,90,116,255),(111,221,231,255),(232,246,252,255)),
          'Candidate':((61,31,42,255),(122,57,76,255),(255,179,128,255),(255,239,214,255))}
def guid(path):
 return uuid.uuid5(uuid.NAMESPACE_URL,'hpr/sprite-theme-contract/sample-v1/'+path.relative_to(out).as_posix()).hex
def meta_for(p,folder=False):
 m=Path(str(p)+'.meta')
 if folder:m.write_text('fileFormatVersion: 2\nguid: '+guid(p)+'\nfolderAsset: yes\n')
 else:m.write_text('fileFormatVersion: 2\nguid: '+guid(p)+'\n')
def make_icon(symbol,w,h,palette,border):
 scale=4;im=Image.new('RGBA',(w*scale,h*scale));d=ImageDraw.Draw(im)
 bg,body,accent,ink=palette
 # All drawing coordinates in the logical 64-unit icon plane.
 def pts(seq):return [(round(x*w/64*scale),round(y*h/64*scale)) for x,y in seq]
 def box(seq):return pts([(seq[0],seq[1]),(seq[2],seq[3])])
 def rect(seq,fill,r=0,outline=None,width=1):
  d.rounded_rectangle(box(seq),radius=round(r*min(w,h)/64*scale),fill=fill,outline=outline,width=max(1,round(width*min(w,h)/64*scale)))
 def line(seq,fill,width=3):
  d.line(pts(seq),fill=fill,width=max(1,round(width*min(w,h)/64*scale)),joint='curve')
 def circle(x,y,r,fill,outline=None,width=1):
  d.ellipse(box((x-r,y-r,x+r,y+r)),fill=fill,outline=outline,width=max(1,round(width*min(w,h)/64*scale)))
 def poly(seq,fill):d.polygon(pts(seq),fill)
 rect((3,4,61,62),(4,12,22,150),13)
 rect((3,2,61,60),bg,13,accent,1.2)
 rect((6,5,58,56),body,10)
 if symbol=='panel':
  # Border changes are deliberate importer metadata, not visual parity.
  rect((9,9,55,49),bg,7,accent,1)
  rect((12,12,52,19),accent,2)
  rect((12,24,51,28),body,2)
  rect((12,32,41,36),body,2)
  rect((12,40,47,44),body,2)
 elif symbol=='confirm':
  circle(32,31,17,bg,accent,1.5);line([(20,31),(28,39),(44,22)],ink,5)
 elif symbol=='close':
  circle(32,31,17,bg,accent,1.5);line([(23,22),(41,40)],ink,4.8);line([(41,22),(23,40)],ink,4.8)
 elif symbol=='settings':
  p=[]
  for i in range(32):
   r=18 if i%4 in (1,2) else 14
   a=math.tau*i/32
   p.append((32+math.cos(a)*r,31+math.sin(a)*r))
  poly(p,ink);circle(32,31,8,bg);circle(32,31,3,accent)
 elif symbol=='inventory':
  rect((15,18,49,47),bg,4,ink,2)
  rect((25,13,39,22),accent,3)
  line([(16,32),(48,32)],ink,2)
  rect((29,29,35,36),accent,2)
 elif symbol=='shop':
  rect((16,25,48,47),bg,3,ink,2)
  poly([(13,25),(18,15),(46,15),(51,25)],accent)
  for x in (20,28,36,44):line([(x,16),(x,24)],bg,2.4)
  rect((22,32,31,43),ink,2);rect((36,32,43,47),accent,2)
 elif symbol=='shop_game':
  rect((14,17,50,45),bg,5,ink,2)
  line([(22,17),(25,11),(39,11),(42,17)],accent,3)
  line([(16,28),(48,28)],ink,2)
  rect((29,26,35,34),accent,1.8)
 elif symbol=='help':
  circle(32,31,17,bg,accent,1.5)
  line([(24,24),(26,19),(32,17),(38,19),(40,24),(38,28),(32,32),(32,36)],ink,4)
  circle(32,43,2.6,ink)
 else:raise ValueError(symbol)
 return im.resize((w,h),Image.Resampling.LANCZOS)
template=fixture.read_text()
assert 'spriteMode: 1' in template and 'textureType: 8' in template
rows=[]
for theme,items in [('Baseline',BASE),('Candidate',CAND)]:
 for name,symbol,w,h,ppu,border in items:
  p=root/theme/(name+'.png');p.parent.mkdir(parents=True,exist_ok=True)
  make_icon(symbol,w,h,palettes[theme],border).save(p,optimize=True)
  body=re.sub(r'(?m)^guid: [0-9a-f]{32}$','guid: '+guid(p),template)
  body=re.sub(r'(?m)^  spritePixelsToUnits: [0-9.]+$','  spritePixelsToUnits: '+str(ppu),body)
  body=re.sub(r'(?m)^  spriteBorder: \{[^}]+\}$','  spriteBorder: {x: %d, y: %d, z: %d, w: %d}'%((border,)*4),body)
  Path(str(p)+'.meta').write_text(body)
  rows.append(dict(path=p.relative_to(out).as_posix(),guid=guid(p),name=p.stem,width=w,height=h,ppu=ppu,border=border,sha256=hashlib.sha256(p.read_bytes()).hexdigest()))
guide=root/'START_HERE.md'
guide.write_text("""# Sample: cool and warm interface themes

These original demonstration icons intentionally contain different sprite names
and layout metadata. They are instructional examples, not a production UI kit.

1. Open **Tools > HPR > Sprite Theme Contract**.
2. Select the `Samples/Baseline` and `Samples/Candidate` folders under
   `Assets/HPRSpriteThemeContract`. Click **Review theme contract**.
3. Inspect the eight findings: two missing names (Close, Inventory), two
   added names (close, Help), one ambiguous name (Shop), two layout
   differences (Panel, Settings), and one case-only suggestion (Close).
4. Filter by `Shop`, then clear the filter. Distinct Shop assets in the
   baseline folder and its InGame subfolder share the exact same name.
5. The Confirm icon retains the same observed layout even though its colors
   differ. Equal metadata never means equal artwork.
6. Optionally create two master Sprite Atlases yourself and add the two
   source folders separately; select those atlases in the same tool. This
   sample ships no packed atlas or runtime theme manager.
7. Save a fresh JSON report outside the project if desired.

The intentional discrepancies are not suggested production settings. This
is a read-only editor workflow; review before changing any source asset.
All thirteen PNGs were created specifically for this demonstration using
deterministic original procedural drawings. No third-party artwork or
font is included. ChatGPT assisted the sample generator and documentation.
Private evaluation license applies. Do not redistribute or publish.
""")
meta_for(guide)
for p in sorted(x for x in root.rglob('*') if x.is_dir()):meta_for(p,True)
meta_for(root,True)
with (out/'sample-manifest.json').open('x') as f:json.dump(rows,f,indent=2)
print('ORIGINAL_THEME_SAMPLE_STAGED',len(rows),'sprites',len({x['guid'] for x in rows}),'unique GUIDs')
# Actual source preview for inspection; not shipped.
sheet=Image.new('RGB',(760,250),(21,26,35));d=ImageDraw.Draw(sheet)
for y,(theme,items) in zip((6,130),[('Baseline',BASE),('Candidate',CAND)]):
 for i,(name,symbol,w,h,ppu,border) in enumerate(items):
  p=root/theme/(name+'.png');im=Image.open(p).convert('RGBA');im.thumbnail((90,78))
  sheet.paste(im,(12+i*106,y+(80-im.height)//2),im);d.text((12+i*106,y+84),name,fill=(230,235,240))
sheet.save(out/'sample-preview.png')
