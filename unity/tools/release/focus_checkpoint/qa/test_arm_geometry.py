import sys
from pathlib import Path
from PIL import Image,ImageDraw
from arm_geometry import locate
p=Path(sys.argv[1])
with Image.open(p) as f:actual=f.convert('RGB')
hit=locate(actual)
assert hit and hit[:5]==(520,216,208,224,70),hit
assert locate(Image.new('RGB',actual.size,(0,0,0))) is None
assert locate(actual.resize((800,600))) is None
# The original screenshot is the positive control. Remove actual button text.
blank=actual.copy();ImageDraw.Draw(blank).rectangle((340,208,699,224),fill=(70,)*3)
assert locate(blank) is None
# Erase its top border: invalid geometry must not result in a click.
bad=actual.copy();ImageDraw.Draw(bad).line((0,207,1039,207),fill=(70,)*3,width=1)
# A one-pixel taller band can still be valid; fully erase border and background around it.
ImageDraw.Draw(bad).rectangle((0,195,1039,207),fill=(70,)*3)
assert locate(bad) is None
# Duplicate a genuine button and ensure ambiguity fails closed.
amb=Image.new('RGB',actual.size,(45,)*3)
region=actual.crop((0,207,1040,226))
amb.paste(region,(0,189));amb.paste(region,(0,229))
assert locate(amb) is None
print('actual positive:',hit)
print('blank, resized, textless, malformed, ambiguous negative controls: pass')
