"""Generate exact original teaching waveforms into a new private directory."""
from pathlib import Path
import math,struct,sys,wave,hashlib,json

def generate(folder):
    assert not folder.exists()
    folder.mkdir()
    rows=[]
    for name,duration,frequency in [('Click',0.15,880),('Pad',1.25,220),('Pulse',0.5,440)]:
        path=folder/(name+'.wav');rate=44100;n=int(duration*rate)
        pcm=[]
        for i in range(n):
            t=i/rate;env=min(1.,t/.012,max(0.,(duration-t)/.035))
            if name=='Click':env*=math.exp(-t*18)
            x=math.sin(2*math.pi*frequency*t)+.18*math.sin(2*math.pi*2*frequency*t)
            if name=='Pulse':env*=0.7+0.3*math.sin(2*math.pi*8*t)
            pcm.append(int(11000*env*x))
        with wave.open(str(path),'wb') as f:
            f.setnchannels(1);f.setsampwidth(2);f.setframerate(rate)
            f.writeframes(struct.pack('<'+'h'*n,*pcm))
        rows.append(dict(name=name,frames=n,rate=rate,bytes=path.stat().st_size,
                         sha256=hashlib.sha256(path.read_bytes()).hexdigest()))
    return rows

if __name__=='__main__':
    print(json.dumps(generate(Path(sys.argv[1])),indent=2))
