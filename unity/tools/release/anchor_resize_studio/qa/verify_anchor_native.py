"""Reopen the original exact native buyer evidence using an independent
explicit teaching-example oracle. No editor launch or source mutation."""
from pathlib import Path
import hashlib,json,sys
from verify_anchor_archive import verify

def point(x,y):return dict(x=x,y=y)
def box(a,b,c,d):return dict(min=point(a,b),max=point(c,d))
def pin(p):return dict(path=str(p),bytes=p.stat().st_size,sha256=hashlib.sha256(p.read_bytes()).hexdigest())
def expected():
    # The manually authored teaching fixture's reference dimensions/edges.
    source=dict(anchorMin=point(.5,.5),anchorMax=point(.5,.5),pivot=point(.5,.5),
                offsetMin=point(220,140),offsetMax=point(450,260))
    proposed=dict(anchorMin=point(1,1),anchorMax=point(1,1),pivot=point(.5,.5),
                  offsetMin=point(-280,-160),offsetMax=point(-50,-40))
    cases=[]
    for name,w,h in [('Reference',1000,600),('Compact',600,510),('Wide',1500,540)]:
        # Independent derivation: old center-anchored pivot is shifted
        # 335/200 from parent center. New pivot is 165/100 from top right.
        ax,ay=w/2+335,h/2+200;bx,by=w-165,h-100
        before=box(ax-115,ay-60,ax+115,ay+60)
        after=box(bx-115,by-60,bx+115,by+60)
        def status(b):return 'Within parent' if 0<=b['min']['x']<=b['max']['x']<=w and 0<=b['min']['y']<=b['max']['y']<=h else 'Outside parent'
        cases.append(dict(name=name,parentSize=point(w,h),before=before,proposed=after,
                          beforeStatus=status(before),proposedStatus=status(after)))
    return dict(schema='hpr-anchor-resize-studio-v1',referenceParent=point(1000,600),before=source,proposed=proposed,cases=cases)
def main(root):
    archive=root/'HPR_Anchor_Resize_Studio_0.1.0_PRIVATE.unitypackage'
    oracle=expected();rows=[]
    for editor in ('2022.3.22f1','6000.6.8f1'):
        p=root/('buyer-'+editor)
        archive_readback=verify(archive,p/'project')
        assert json.loads((p/'teaching-comparison.json').read_text())==oracle
        assert (p/'result.txt').read_text().strip()=='HPR_ANCHOR_NATIVE_PASS '+editor+' checks=325 randomized=140'
        log=root/(editor+'-verify.log')
        assert 'HPR_ANCHOR_NATIVE_PASS '+editor+' checks=325' in log.read_text(errors='replace')
        assert 'error CS' not in log.read_text(errors='replace')
        rows.append(dict(editor=editor,archive=archive_readback,observed_native_checks=325,randomized_native_cases=140,
                         teaching_report=pin(p/'teaching-comparison.json'),native_log=pin(log),exact_independent_oracle=True))
    assert json.loads((root/'author/teaching-comparison.json').read_text())==oracle
    assert (root/'result.txt').read_text().strip()=='HPR_ANCHOR_NATIVE_MATRIX_PASS'
    print(json.dumps(dict(editors=rows,oracle=oracle,native_matrix=pin(root/'result.txt')),indent=2))
if __name__=='__main__':main(Path(sys.argv[1]))
