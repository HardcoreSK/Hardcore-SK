"""Read-only comparison for isolated HSK probe outputs, no installation required."""
from pathlib import Path
from collections import Counter, defaultdict
from argparse import ArgumentParser
import csv

def load(d,name):
    with (d/name).open(encoding="utf-8-sig",newline="") as stream:
        return list(csv.reader(stream,delimiter="\t",quoting=csv.QUOTE_NONE))

def table(d,name):
    header,*body=load(d,f"supply-{name}.txt")
    return [dict(zip(header,line,strict=True)) for line in body]

def show(text,values,limit):
    entries=sorted(set(values))
    if entries:
        print(f"{text} ({len(entries)})",", ".join(entries[:limit])+
            (f" ... +{len(entries)-limit}" if len(entries)>limit else ""))

def compare(a,b,limit):
    def lines(root,name):
        return (root/name).read_text(encoding="utf-8-sig").splitlines()
    old=lines(a,"mods.txt")
    new=lines(b,"mods.txt")
    show("added mods",set(new)-set(old),limit)
    show("removed mods",set(old)-set(new),limit)
    if [m for m in old if m in new]!=[m for m in new if m in old]:
        print("REVIEW relative load order changed")
    for path in sorted(a.glob("*Def.txt")):
        if not (b/path.name).exists():continue
        def hashes(root):
            return {row[0]:row[1] for row in load(root,path.name) if len(row)>1}
        first,second=hashes(a),hashes(b)
        print(path.name,f"{len(first)} -> {len(second)}")
        show("  removed",first.keys()-second.keys(),limit)
        show("  shortHash", (f"{n}={first[n]}->{second[n]}" for n in first.keys()&second.keys() if first[n]!=second[n]),limit)
    for name in ("bodies.txt","trees.txt"):
        if not (a/name).exists() or not (b/name).exists():continue
        def groups(root):
            result=defaultdict(list)
            for head,*row in load(root,name):result[head].append(tuple(row))
            return result
        before=groups(a)
        after=groups(b)
        print(name,f"{len(before)} -> {len(after)}")
        show("  removed",before.keys()-after.keys(),limit)
        show("  changed",(key for key in before.keys()&after.keys() if before[key]!=after[key]),limit)
    def origin(root):
        proof=(root/"proof.txt").read_text(encoding="utf-8-sig").splitlines()
        return next((line.split(" maps=")[0] for line in proof if line.startswith("MAP before ticks=")),None)
    if not origin(a) or origin(a)!=origin(b):return
    for path in sorted(a.glob("before-*.txt")):
        if not (b/path.name).exists():continue
        before=Counter(lines(a,path.name))
        after=Counter(lines(b,path.name))
        print(path.name,f"-{sum((before-after).values())} +{sum((after-before).values())}")

def supply(d,limit):
    findings=table(d,"issues")
    details=defaultdict(list)
    for row in findings:
        details[row['scope'],row['problem']].append(row['key']+("="+row['detail'] if row['detail'] else ""))
    for key in sorted(details):
        show("/".join(key),(e if len(e)<100 else e[:97]+"..." for e in details[key]),limit)
    plans=table(d,"recipes")
    users=table(d,"users")
    viable={u['recipe'] for u in users if u['usable']=="True"}
    production=[p for p in plans if p["products"] and p["surgery"]!="True"]
    blocked=[p for p in production if p['recipe'] not in viable]
    print(f"{len(plans)} recipes, {len(production)} production, {len(blocked)} without an open user")
    show("review production", (p["recipe"]+"="+p["issues"] for p in blocked),limit)
    ammo=table(d,"ammo")
    grouped=defaultdict(list)
    for item in ammo:
        grouped[item['weapon'],item['mode'],item['set']].append(item)
    print(f"{len(ammo)} ammo links, {len(grouped)} weapon modes")
    show("no usable ammo", (" / ".join(k) for k,items in grouped.items() if not any(not i["issues"] for i in items)),limit)
    show("unconfirmed ammo source",(row["ammo"] for row in ammo if row['estimatedSource']=='unknown'),limit)

    # A user must be able to manufacture the weapon and at least one valid
    # ammunition option. Compare exact defName values including hidden ancestors
    # and alternatives. Never take the union of mutually exclusive alternative paths.
    split=lambda text:set(text.split(","))-{""}
    research={row["project"]:split(row["allAncestors"]) for row in table(d,"research")}
    routes=defaultdict(list)
    for user in users:
        if user["usable"]=="True":
            routes[user["recipe"]].append(split(user["allAncestors"]))
    by_product=defaultdict(list)
    for p in production:
        for product in split(p["products"]):
            by_product[product.split("*")[0]].extend(routes[p["recipe"]])
    for b in table(d,"buildings"):
        if b["menu"]:by_product[b["building"]].append(split(b["allAncestors"]))
    launchers=defaultdict(set)
    for w in table(d,"weapons"):launchers[w["weapon"]].update(split(w["turrets"]))
    missing=[]
    for (name,mode,ammo_set),items in sorted(grouped.items()):
        paths=by_product[name]+[p for t in launchers[name] for p in by_product[t]]
        usable=[u for row in items if not row["issues"] for r in split(row["structuralRecipes"]) for u in routes[r]]
        if not paths or not usable:continue
        for path in paths:
            residual=min((u-path for u in usable),key=lambda s:(len(s),sorted(s)))
            if residual:
                gates=residual-set().union(*(research.get(t,set()) for t in residual))
                missing.append(f"{name}/{mode}="+",".join(sorted(gates or residual)))
    show("weapon available before any ammo recipe",missing,limit)
def main():
    parser=ArgumentParser()
    parser.add_argument("result",type=Path)
    parser.add_argument("--baseline",type=Path)
    parser.add_argument("--limit",type=int,default=10)
    args=parser.parse_args()
    for line in (args.result/"proof.txt").read_text(encoding="utf-8-sig").splitlines():
        if line.startswith(("FAIL","DONE","REVIEW","SKIP","SUPPLY")):print(line[:230])
    if args.baseline:compare(args.baseline,args.result,args.limit)
    if (args.result/"supply-issues.txt").exists():supply(args.result,args.limit)

if __name__=="__main__":main()


