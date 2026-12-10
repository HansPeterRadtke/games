"""Independent integer-tick oracle for the actual native reports.
Uses job lists, not the event scheduler or trace implementation.
"""
from pathlib import Path
import copy,json,sys
from verify_flow_timeline_archive import verify

def station(name,cycle,machines=1,waiting=0):
    return dict(id=name,processingTicks=cycle,machines=machines,waitingSlots=waiting)
def line(horizon,interval,limit,*stations):
    return dict(horizonTicks=horizon,arrivalIntervalTicks=interval,arrivalLimit=limit,stations=list(stations))
def oracle(spec,requested):
    h=spec['horizonTicks'];n=min(h,requested);ss=spec['stations']
    report=dict(schema='hpr-production-flow-lab-v1',**{k:spec[k] for k in ('horizonTicks','arrivalIntervalTicks','arrivalLimit')},
                offered=0,accepted=0,rejected=0,completed=0,remaining=0,peakWip=0,wipItemTicks=0,completedLeadTicks=0,
                stations=[dict(**s,admitted=0,processed=0,released=0,finalWaiting=0,finalProcessing=0,finalBlocked=0,
                    peakWaiting=0,busyMachineTicks=0,blockedMachineTicks=0,idleMachineTicks=0,queueItemTicks=0) for s in ss])
    def new_stats(s):return dict(id=s['id'],machines=s['machines'],waitingSlots=s['waitingSlots'],
                                 busyMachineTicks=0,blockedMachineTicks=0,idleMachineTicks=0,queueItemTicks=0)
    bins=[dict(startTick=i*h//n,endTick=(i+1)*h//n,offered=0,accepted=0,rejected=0,completed=0,wipItemTicks=0,
               stations=[new_stats(s) for s in ss]) for i in range(n)]
    waiting=[[] for s in ss];active=[[] for s in ss]
    def locate(t):return next(b for b in bins if b['startTick']<=t<b['endTick'])
    def start(i,j):
        j['left']=ss[i]['processingTicks'];j['done']=None;active[i].append(j)
    def fill(i):
        while waiting[i] and len(active[i])<ss[i]['machines']:start(i,waiting[i].pop(0))
    def admit(i,j):
        fill(i)
        if len(active[i])<ss[i]['machines']:start(i,j)
        elif len(waiting[i])<ss[i]['waitingSlots']:
            waiting[i].append(j);report['stations'][i]['peakWaiting']=max(report['stations'][i]['peakWaiting'],len(waiting[i]))
        else:return False
        report['stations'][i]['admitted']+=1;return True
    for t in range(h+1):
        if t:
            b=locate(t-1)
            for i,s in enumerate(ss):
                busy=sum(j['done'] is None for j in active[i]);blocked=len(active[i])-busy
                vals=dict(busyMachineTicks=busy,blockedMachineTicks=blocked,idleMachineTicks=s['machines']-busy-blocked,queueItemTicks=len(waiting[i]))
                for k,v in vals.items():
                    report['stations'][i][k]+=v;b['stations'][i][k]+=v
                w=len(active[i])+len(waiting[i]);b['wipItemTicks']+=w;report['wipItemTicks']+=w
                for j in active[i]:
                    if j['done'] is None:
                        j['left']-=1
                        if j['left']==0:j['done']=t;report['stations'][i]['processed']+=1
        for i in reversed(range(len(ss))):
            finished=sorted([j for j in active[i] if j['done'] is not None],key=lambda j:(j['done'],j['id']))
            for j in finished:
                if i==len(ss)-1:
                    report['completed']+=1;report['completedLeadTicks']+=t-j['arrival'];locate(t-1)['completed']+=1
                elif not admit(i+1,j):break
                active[i].remove(j);report['stations'][i]['released']+=1
            fill(i)
        if t<h and t%spec['arrivalIntervalTicks']==0 and report['offered']<spec['arrivalLimit']:
            b=locate(t);j=dict(id=report['offered'],arrival=t)
            b['offered']+=1;report['offered']+=1
            key='accepted' if admit(0,j) else 'rejected';b[key]+=1;report[key]+=1
        report['peakWip']=max(report['peakWip'],sum(map(len,active))+sum(map(len,waiting)))
    report['remaining']=sum(map(len,active))+sum(map(len,waiting))
    for i,r in enumerate(report['stations']):
        r['finalWaiting']=len(waiting[i]);r['finalBlocked']=sum(j['done'] is not None for j in active[i])
        r['finalProcessing']=len(active[i])-r['finalBlocked']
    return dict(summary=report,intervals=bins)
def main(root):
    base=line(120,2,60,station('Unload',3,2,3),station('Inspect',7,1,2),station('Pack',3,1,2))
    changed=copy.deepcopy(base);changed['stations'][1]['machines']=2
    cases={
      'timeline-boundary.json':oracle(line(10,2,4,station('A',2),station('B',5)),3),
      'timeline-horizon.json':oracle(line(3,3,2,station('Only',3)),3),
      'timeline-empty.json':oracle(line(8,1,0,station('Idle',3,2)),3),
      'timeline-short.json':oracle(line(1,1,1,station('Short',1)),60)}
    expected_scenario='HPR_PRODUCTION_FLOW_SCENARIO_V1\nline\t120\t2\t60\t3\nstation\tUnload\t3\t2\t3\nstation\tInspect\t7\t1\t2\nstation\tPack\t3\t1\t2\nvariant\t1\t7\t2\t2\n'
    pair=dict(schema='hpr-production-flow-timeline-v1',scenario=expected_scenario,changedStationId='Inspect',requestedIntervals=24,baseline=oracle(base,24),variant=oracle(changed,24))
    cases['timeline-example.json']=pair
    rows=[]
    for v in ('2022.3.22f1','6000.6.8f1'):
        p=root/('buyer-'+v);a=verify(root/'HPR_Production_Flow_Lab_0.1.3_PRIVATE.unitypackage',p/'project')
        for file,expected in cases.items():
            actual=json.loads((p/file).read_text());assert actual==expected,(v,file)
        assert (p/'result.txt').read_text().strip()=='HPR_FLOW_TIMELINE_NATIVE_PASS '+v
        rows.append(dict(editor=v,archive=a,independent_cases=len(cases),baseline_completed=pair['baseline']['summary']['completed'],
                         variant_completed=pair['variant']['summary']['completed'],baseline_rejected=pair['baseline']['summary']['rejected'],
                         variant_rejected=pair['variant']['summary']['rejected'],independent_interval_count=sum(len(x['intervals']) for x in cases.values() if 'intervals' in x)+48))
    print(json.dumps(rows,indent=2))
if __name__=='__main__':main(Path(sys.argv[1]))
