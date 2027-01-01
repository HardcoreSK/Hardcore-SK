import json, sys, collections
data=json.load(open(sys.argv[1], encoding='utf-8-sig'))
names=[i['name'] for i in data['shared']['frames']]
profiles=data['profiles']
print(len(profiles), 'threads')
for profile in sorted(profiles,key=lambda p:-len(p.get('events',[])))[:3]:
    print(profile['name'], len(profile.get('events',[])))
for profile in sorted(profiles,key=lambda p:-len(p.get('events',[]))):
    stack=[]
    prev=0
    inc=collections.Counter()
    exc=collections.Counter()
    samples=collections.Counter()
    total=0
    for e in profile.get('events',[]):
        dur=e['at']-prev
        prev=e['at']
        if dur>0 and stack and any((sys.argv[2] if len(sys.argv)>2 else 'DoSingleTick') in a for a in stack):
            total+=dur
            for name in set(stack): inc[name]+=dur
            exc[stack[-2] if stack[-1].endswith('_TIME') else stack[-1]]+=dur
            samples[tuple(stack)]+=dur
        if e['type']=='O': stack.append(names[e['frame']])
        else: stack.pop()
    if not total: continue
    print(profile['name'],round(total,1),profile['unit'])
    if len(sys.argv)>3:
        for st,d in samples.most_common(10):
            print('%4.1f%% '%(100*d/total),' > '.join(n.split('!',1)[-1].split('(')[0][-52:] for n in st[-int(sys.argv[3]):]))
    else:
        for n,d in inc.most_common(80): print('%5.1f%% %5.1f%% '%(100*d/total,100*exc[n]/total),n.split('!',1)[-1].split('(')[0][-70:])
        print('Self')
        for n,d in exc.most_common(20):print('%5.1f%% '%(100*d/total),n.split('!',1)[-1].split('(')[0][-70:])
    break
