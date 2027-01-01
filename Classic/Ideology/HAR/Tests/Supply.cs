using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using AlienRace;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;
namespace RaceFleetProbe;

// Read the resolved Def databases, including generated recipes and modified recipe users.
// Never instantiate a live bill, assign a bill ID, spawn an item or finish a project.
internal sealed class Supply
{
    static readonly HashSet<string> packs=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "solaris.ratkinracemod","runnelatki.rabbieracemod","zal.simpleogrerace","roo.antyracemod",
        "seioch.kurin.har","ancot.kiirorace","hsk.local.ogrebridge","hsk.local.harraces","hsk.local.ratkinbridge",
        "hsk.local.rabbiebridge","hsk.local.fieldkit"
    };
    static readonly string[] prefixes={"RK_","RB_","AT_","Kiiro_","Kurin_","Ratkin","Rabbie","Anty","FP_OGRE_","HalfOgre"};
    static bool Focus(Def d)=>d!=null&&(packs.Contains(d.modContentPack?.PackageId) ||
        (d.modContentPack==null && prefixes.Any(p=>d.defName.StartsWith(p,StringComparison.OrdinalIgnoreCase))));
    static string Pack(Def d)=>d?.modContentPack?.PackageId??"generated";
    static string Cell(object x)=>(x is Def d?d.defName:Convert.ToString(x,CultureInfo.InvariantCulture))?.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');
    static string Row(params object[] o)=>string.Join("\t",o.Select(Cell));
    static string Join<T>(IEnumerable<T> defs)=>defs==null?"":string.Join(",",defs.Select(x=>Cell(x)).Distinct().OrderBy(x=>x,StringComparer.Ordinal));
    static string Cost(IEnumerable<ThingDefCountClass> costs)=>costs==null?"":Join(costs.Where(p=>p?.thingDef!=null).Select(p=>p.thingDef.defName+"*"+p.count));
    static List<T> List<T>(List<T> l)=>l??new List<T>();
    static IEnumerable<ResearchProjectDef> Tech(RecipeDef r)=>List(r.researchPrerequisites).Append(r.researchPrerequisite).Where(x=>x!=null).Distinct();
    static IEnumerable<ResearchProjectDef> Parents(ResearchProjectDef p)=>List(p.prerequisites).Concat(List(p.hiddenPrerequisites)).Where(x=>x!=null).Distinct();
    readonly ThingDef[] things=DefDatabase<ThingDef>.AllDefs.ToArray();
    readonly RecipeDef[] recipes=DefDatabase<RecipeDef>.AllDefs.ToArray();
    readonly ResearchProjectDef[] projects=DefDatabase<ResearchProjectDef>.AllDefs.ToArray();
    readonly List<ThingDef> races=new List<ThingDef>();
    readonly Dictionary<ThingDef,string> sources=new Dictionary<ThingDef,string>();
    readonly Dictionary<ResearchProjectDef,HashSet<ResearchProjectDef>> parents=new Dictionary<ResearchProjectDef,HashSet<ResearchProjectDef>>();
    readonly HashSet<ResearchProjectDef> cycles=new HashSet<ResearchProjectDef>();
    readonly List<string> issues=new List<string>{"scope\tkey\tproblem\tdetail"};
    readonly List<string> ingredients=new List<string>{"recipe\tslot\tbaseCount\tfixed\tvalueGetter\tallowedBySlot\tallowedByBill\tchangeableTo\tpossibleStock\tcountPerChoice"};
    readonly List<string> stations=new List<string>{"recipe\tstation\tstationType\tbuildMenu\tinAllRecipes\tstationTech\tallRequiredTech\tallAncestors\tunlockedInFixture\tusable\tissues"};
    readonly List<string> output=new List<string>{"recipe\tpack\tfocus\tproducts\tspecialProducts\tworker\tsurgery\twork\tworkSkill\tskills\ttech\tancestors\tdeclaredUsers\tallUsers\tinstalledUsers\tproductionUsers\tinputSlots\tfilterValid\tchainEstimate\tHARworkers\tfactionTags\tmemeRequirements\tideology\tmechanitor\tissues\tlabel"};
    readonly List<string> weapons=new List<string>{"weapon\tpack\tmode\tkind\tverb\tceVerb\tdefaultProjectile\tprojectileClass\tammoSet\tmagazine\trange\twarmup\tburst\tmass\tbulk\tsights\tspread\tsway\ttech\tweaponTags\tHARallowed\trecipes\tproduction\tturrets\tdestroyOnDrop\tlabel"};
    readonly List<string> ammoRows=new List<string>{"weapon\tmode\tset\tammo\tprojectile\tceProjectile\tspeed\tchargeSpeeds\tsharp\tblunt\trecipes\tstations\ttech\tancestors\tstructuralRecipes\tfixtureOpenRecipes\testimatedSource\tissues"};
    readonly HashSet<ThingDef> targetProducts=new HashSet<ThingDef>();
    readonly HashSet<ThingDef> stock=new HashSet<ThingDef>();
    readonly HashSet<ThingDef> buildings=new HashSet<ThingDef>();
    readonly HashSet<ThingDef> guns=new HashSet<ThingDef>();
    readonly Dictionary<RecipeDef,Plan> plans=new Dictionary<RecipeDef,Plan>();
    readonly HashSet<RecipeDef> useful=new HashSet<RecipeDef>();
    ILookup<ThingDef,RecipeDef> produces;
    ILookup<ThingDef,ThingDef> turrets;
    bool play=>Probe.Quick && Current.Game!=null && Find.ResearchManager!=null;
    void Issue(string scope,Def key,string problem,object detail=null)=>issues.Add(Row(scope,key,problem,detail));
    sealed class Plan
    {
        public RecipeDef r;
        public List<ThingDef> declared=new(),installed=new(),usable=new(),open=new();
        public List<string> problems=new();
        public List<Slot> slots=new();
        public bool viable=>usable.Count!=0&&problems.Count==0;
    }
    sealed class Slot
    {
        public IngredientCount ingredient;
        public ThingDef[] raw,allowed,possible;
    }
    static bool BillUser(ThingDef t,RecipeDef r)=>t!=null&&(t.IsWorkTable||typeof(IBillGiver).IsAssignableFrom(t.thingClass)||
        (r.IsSurgery && t.category==ThingCategory.Pawn));
    static bool IsProduction(ThingDef t)=>t!=null&&t.category!=ThingCategory.Pawn&&(t.IsWorkTable||typeof(IBillGiver).IsAssignableFrom(t.thingClass));
    string Workers(Func<ThingDef,bool> allowed)=>Join(races.Where(allowed));
    void Index()
    {
        races.AddRange(things.Where(t=>t.category==ThingCategory.Pawn&&t.race?.Humanlike==true&&(Focus(t)||t.defName=="Human")));
        foreach(var p in projects)
        {
            var set=new HashSet<ResearchProjectDef>();
            void Visit(ResearchProjectDef x){if(set.Add(x))foreach(var a in Parents(x))Visit(a);}
            foreach(var x in Parents(p))Visit(x);
            if(set.Contains(p)){cycles.Add(p);Issue("research",p,"cycle",Join(set));}
            parents[p]=set;
        }
        produces=recipes.SelectMany(r=>List(r.products).Where(p=>p?.thingDef!=null&&p.count>0).Select(p=>(p.thingDef,r))).ToLookup(e=>e.thingDef,e=>e.r);
        turrets=things.Where(t=>t.building?.turretGunDef!=null).ToLookup(t=>t.building.turretGunDef);
        foreach(var t in things.Where(Focus))
        {
            if(t.category==ThingCategory.Building&&t.entityDefToBuild==null)buildings.Add(t);
            if(t.category==ThingCategory.Item)stock.Add(t);
            if(t.IsWeapon||t.equipmentType!=EquipmentType.None||t.GetCompProperties<CompProperties_AmmoUser>()!=null)guns.Add(t);
            if(t.building?.turretGunDef!=null)guns.Add(t.building.turretGunDef);
        }
        foreach(var w in guns)
        {
            targetProducts.Add(w);
            foreach(var a in new[]{w.GetCompProperties<CompProperties_AmmoUser>(),w.GetCompProperties<CompProperties_UnderBarrel>()?.propsUnderBarrel})
                if(a?.ammoSet?.ammoTypes!=null)foreach(var link in a.ammoSet.ammoTypes)if(link?.ammo!=null)targetProducts.Add(link.ammo);
        }
        foreach(var r in recipes)
        {
            var p=plans[r]=new Plan{r=r};
            p.declared=List(r.recipeUsers).Where(t=>t!=null).Distinct().ToList();
            if(Focus(r)||List(r.products).Any(x=>Focus(x.thingDef)||targetProducts.Contains(x.thingDef))||p.declared.Any(t=>Focus(t)&&IsProduction(t)))useful.Add(r);
        }
        var potential=things.Where(t=>t.recipes?.Count>0||t.IsWorkTable||t.category==ThingCategory.Pawn||typeof(IBillGiver).IsAssignableFrom(t.thingClass))
            .Concat(plans.Values.SelectMany(p=>p.declared)).Distinct();
        foreach(var t in potential)
        {
            foreach(var g in t.AllRecipes.Where(r=>r!=null).GroupBy(r=>r))
            {
                if(!plans.TryGetValue(g.Key,out var p))continue;
                p.installed.Add(t);
                if(Focus(t)&&IsProduction(t))useful.Add(g.Key);
                if(g.Count()>1&&useful.Contains(g.Key))Issue("recipe",g.Key,"duplicate-user",t);
            }
        }
        foreach(var p in plans.Values)
        {
            var r=p.r;
            var bill=new Bill_Production{recipe=r,ingredientFilter=r.defaultIngredientFilter??r.fixedIngredientFilter};
            var fixedDefs=new HashSet<ThingDef>(r.ingredients.Where(i=>i.IsFixedIngredient).Select(i=>i.FixedIngredient));
            foreach(var i in r.ingredients)
            {
                var raw=i.filter.AllowedThingDefs.Where(t=>t!=null).ToArray();
                var allowed=raw.Where(t=>bill.IsFixedOrAllowedIngredient(t)).ToArray();
                var possible=raw.Where(t=>fixedDefs.Contains(t)||r.fixedIngredientFilter.Allows(t)).ToArray();
                if(possible.Length==0)p.problems.Add("empty-filter-"+p.slots.Count);
                p.slots.Add(new Slot{ingredient=i,raw=raw,allowed=allowed,possible=possible});
            }
            if(p.installed.Count==0)p.problems.Add("no-user");
            p.usable=p.installed.Where(t=>BillUser(t,r)&&!Tech(r).Concat(List(t.researchPrerequisites)).Any(Cyclic)).ToList();
            if(p.usable.Count==0&&p.installed.Count!=0)p.problems.Add("no-bill-user-or-cycle");
            if(Tech(r).Any(Cyclic))p.problems.Add("tech-cycle");
            if(useful.Contains(r)&&!races.Any(t=>RaceRestrictionSettings.CanDoRecipe(r,t)))p.problems.Add("no-HAR-worker-in-sample");
        }
    }
    bool Cyclic(ResearchProjectDef p)=>p!=null&&(cycles.Contains(p)||parents.TryGetValue(p,out var set)&&set.Overlaps(cycles));
    IEnumerable<ResearchProjectDef> Closure(IEnumerable<ResearchProjectDef> roots)=>roots.Where(x=>x!=null)
        .SelectMany(p=>parents.TryGetValue(p,out var set)?set.Append(p):new[]{p}).Distinct();

    static bool MenuBuilding(ThingDef t)=>t?.category==ThingCategory.Building&&t.designationCategory!=null;
    static bool HasStuff(ThingDef b,ThingDef s)=>s.stuffProps!=null&&s.stuffProps.CanMake(b);
    // A conservative route from common raw inputs and positive-output bills.
    // Unknowns (e.g. HSK custom production, trading and quest drops) remain unknown.
    void Routes()
    {
        void Add(ThingDef t,string s){if(t!=null&&!sources.ContainsKey(t))sources[t]=s;}
        foreach(var t in things)
        {
            if(t.building?.mineableThing!=null&&t.mineable)Add(t.building.mineableThing,"mine:"+t.defName);
            if(t.plant?.harvestedThingDef!=null)Add(t.plant.harvestedThingDef,"harvest:"+t.defName);
            if(t.deepCommonality>0)Add(t,"deep");
            if(t.category==ThingCategory.Pawn&&t.race!=null&&t.race.Animal)
            {
                Add(t.race.meatDef,"meat:"+t.defName);
                Add(t.race.leatherDef,"leather:"+t.defName);
                foreach(var q in List(t.butcherProducts))Add(q.thingDef,"butcher:"+t.defName);
            }
        }
        var builders=things.Where(MenuBuilding).Where(t=>!List(t.researchPrerequisites).Any(Cyclic)).ToArray();
        var production=plans.Values.Where(p=>p.viable&&!p.r.IsSurgery&&p.r.products?.Count>0).ToArray();
        int n;
        do
        {
            n=sources.Count;
            foreach(var t in builders)
            {
                if(sources.ContainsKey(t)||List(t.costList).Any(c=>c.thingDef==null||!sources.ContainsKey(c.thingDef)))continue;
                if(t.costStuffCount>0&&!sources.Keys.Any(s=>HasStuff(t,s)))continue;
                if(List(t.buildingPrerequisites).Any(x=>!sources.ContainsKey(x)))continue;
                Add(t,"construct");
            }
            foreach(var p in production)
            {
                var station=p.usable.FirstOrDefault(b=>IsProduction(b)&&sources.ContainsKey(b));
                if(station==null || !p.slots.All(s=>s.possible.Any(sources.ContainsKey)))continue;
                foreach(var product in p.r.products)if(product.count>0)Add(product.thingDef,"bill:"+p.r.defName+"@"+station.defName);
            }
        }while(n!=sources.Count);
        foreach(var t in targetProducts)stock.Add(t);
        foreach(var t in stock.ToArray())foreach(var r in produces[t])useful.Add(r);
    }
    string Source(ThingDef t)=>t!=null&&sources.TryGetValue(t,out var s)?s:"unknown";
    // Temporary, isolated research fixture, as in HSK_RatkinBridge/Tests.
    // Never writes a project or mutates a live profile at the menu.
    sealed class Fixture:IDisposable
    {
        readonly Dictionary<ResearchProjectDef,float> progress;
        readonly Dictionary<ResearchProjectDef,float> saved;
        internal Fixture(bool inGame)
        {
            if(!inGame)return;
            progress=(Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress").GetValue(Find.ResearchManager);
            saved=new Dictionary<ResearchProjectDef,float>(progress);
        }
        internal bool? Open(RecipeDef r,ThingDef bench,IEnumerable<ResearchProjectDef> projects)
        {
            if(progress==null)return null;
            var touched=new List<ResearchProjectDef>();
            try
            {
                foreach(var x in projects){touched.Add(x);progress[x]=x.Cost;}
                return r.AvailableNow&&bench.IsResearchFinished&&bench.AllRecipes.Contains(r);
            }
            finally
            {
                foreach(var x in touched)
                    if(saved.TryGetValue(x,out var v))progress[x]=v;else progress.Remove(x);
            }
        }
        public void Dispose()
        {
            if(progress==null)return;
            progress.Clear();
            foreach(var x in saved)progress.Add(x.Key,x.Value);
        }
    }
    void Recipes()
    {
        using var fixture=new Fixture(play);
        foreach(var r in useful.OrderBy(x=>x.defName,StringComparer.Ordinal))
        {
            var p=plans[r];
            var userList=r.AllRecipeUsers.Where(t=>t!=null).Distinct().ToList();
            var tech=Tech(r).ToArray();
            foreach(var prod in List(r.products))if(prod?.thingDef!=null)stock.Add(prod.thingDef);
            int i=0;
            foreach(var s in p.slots)
            {
                foreach(var t in s.possible)stock.Add(t);
                if(s.allowed.Length==0&&s.possible.Length>0)Issue("recipe",r,"empty-default-filter",i);
                if(s.possible.Length>0&&!s.possible.Any(sources.ContainsKey))Issue("route",r,"unknown-input-source",i+"="+Join(s.possible));
                string Count(ThingDef t)
                {
                    try{return t.defName+"*"+s.ingredient.CountRequiredOfFor(t,r,null);}
                    catch(Exception ex){Issue("recipe",r,"count-exception",ex.Message);return t.defName+"*?";}
                }
                ingredients.Add(Row(r,i++,s.ingredient.GetBaseCount(),s.ingredient.IsFixedIngredient,r.IngredientValueGetter?.GetType().Name,
                    Join(s.raw),Join(s.allowed),Join(s.possible),Join(s.possible.Where(sources.ContainsKey)),Join(s.possible.Select(Count))));
            }
            foreach(var b in p.installed.Union(p.declared).Union(userList))
            {
                var reasons=new List<string>();
                if(b.category==ThingCategory.Building)buildings.Add(b);
                var stats=tech.Concat(List(b.researchPrerequisites)).Distinct().ToArray();
                var parents=Closure(stats).ToArray();
                if(!p.installed.Contains(b))reasons.Add("user-not-installed");
                if(!BillUser(b,r))reasons.Add("not-bill-giver");
                if(parents.Any(Cyclic))reasons.Add("cycle");
                if(IsProduction(b)&&!MenuBuilding(b)&&!produces[b].Any())reasons.Add("no-build-menu");
                if(IsProduction(b)&&!races.Any(t=>RaceRestrictionSettings.CanBuild(b,t)))reasons.Add("no-HAR-builder-in-sample");
                bool? open=null;
                if(play&&p.usable.Contains(b))try
                {
                    open=fixture.Open(r,b,parents);
                    if(open==false)reasons.Add("locked-after-tech");
                }
                catch(Exception e){reasons.Add("unlock-exception");Issue("recipe",r,"unlock-exception",e.Message);}
                if(open==true&&reasons.Count==0&&p.viable)p.open.Add(b);
                stations.Add(Row(r,b,b.thingClass?.Name,MenuBuilding(b),p.installed.Contains(b),Join(b.researchPrerequisites),Join(stats),
                    Join(parents),open,reasons.Count==0&&p.viable,Join(reasons)));
                foreach(var why in reasons)Issue("station",r,why,b);
            }
            if(p.usable.Count>0&&p.usable.All(b=>IsProduction(b)&&!MenuBuilding(b)&&!produces[b].Any()))p.problems.Add("no-buildable-user");
            if(play&&p.usable.Count>0&&p.open.Count==0)p.problems.Add("no-open-user");
            foreach(var why in p.problems)Issue("recipe",r,why);
            var estimate=p.viable&&p.usable.Any(t=>sources.ContainsKey(t))&&p.slots.All(s=>s.possible.Any(sources.ContainsKey));
            output.Add(Row(r,Pack(r),Focus(r),Cost(r.products),Join(r.specialProducts),r.workerClass?.FullName,r.IsSurgery,r.workAmount,
                r.workSkill,Join(r.skillRequirements?.Select(s=>s.skill.defName+":"+s.minLevel)),Join(tech),Join(Closure(tech)),
                Join(p.declared),Join(userList),Join(p.installed),Join(p.usable.Where(IsProduction)),p.slots.Count,p.slots.All(s=>s.possible.Length>0),
                estimate,Workers(t=>RaceRestrictionSettings.CanDoRecipe(r,t)),Join(r.factionPrerequisiteTags),Join(r.memePrerequisitesAny),
                r.fromIdeoBuildingPreceptOnly,r.mechanitorOnlyRecipe,Join(p.problems),r.label));
        }
    }

    static float? Stat(ThingDef t,StatDef stat)=>t.statBases?.FirstOrDefault(s=>s.stat==stat)?.value;
    static bool CeVerb(VerbProperties v)=>v?.verbClass!=null&&typeof(Verb_LaunchProjectileCE).IsAssignableFrom(v.verbClass);
    void Weapons()
    {
        foreach(var w in guns.OrderBy(x=>x.defName,StringComparer.Ordinal))
        {
            void Describe(string mode,VerbProperties v,CompProperties_AmmoUser user)
            {
                var set=user?.ammoSet;
                var kind=turrets.Contains(w)?"turret":w.IsRangedWeapon?"ranged":w.IsMeleeWeapon?"melee":"other";
                weapons.Add(Row(w,Pack(w),mode,kind,v?.verbClass?.FullName,CeVerb(v),v?.defaultProjectile,v?.defaultProjectile?.projectile?.GetType().Name,
                    set,user?.magazineSize,v?.range,v?.warmupTime,v?.burstShotCount,Stat(w,StatDefOf.Mass),Stat(w,CE_StatDefOf.Bulk),
                    Stat(w,CE_StatDefOf.SightsEfficiency),Stat(w,CE_StatDefOf.ShotSpread),Stat(w,CE_StatDefOf.SwayFactor),
                    w.techLevel,Join(w.weaponTags),Workers(t=>RaceRestrictionSettings.CanEquip(w,t)),Join(produces[w]),Source(w),
                    Join(turrets[w]),w.destroyOnDrop,w.label));
                if(v!=null&&v.defaultProjectile!=null&&!CeVerb(v))Issue("weapon",w,"review-non-CE-launcher",v.verbClass?.Name);
                if(CeVerb(v)&&set==null)Issue("weapon",w,"review-no-ammo-set",mode);
                if(set==null)return;
                if(set.ammoTypes==null||set.ammoTypes.Count==0){Issue("weapon",w,"empty-ammo-set",set);return;}
                int valid=0;
                foreach(var link in set.ammoTypes)
                {
                    if(link?.ammo==null){Issue("weapon",w,"null-ammo",set);continue;}
                    var a=link.ammo;
                    var bullet=link.projectile;
                    var ce=bullet?.projectile as ProjectilePropertiesCE;
                    var choices=produces[a].Distinct().Select(r=>plans[r]).ToArray();
                    var viable=choices.Where(p=>p.viable&&p.usable.Any(IsProduction)).ToArray();
                    var opened=viable.Where(p=>p.open.Any(IsProduction)).ToArray();
                    var gates=viable.SelectMany(p=>Tech(p.r).Concat(p.usable.Where(IsProduction).SelectMany(b=>List(b.researchPrerequisites)))).Distinct().ToArray();
                    var reasons=new List<string>();
                    var charges=w.GetCompProperties<CompProperties_Charges>()?.chargeSpeeds;
                    if(ce==null)reasons.Add("missing-CE-projectile");
                    else if(ce.speed<=0&&charges?.Any()!=true)reasons.Add("no-speed-or-charges");
                    if(choices.Length==0)reasons.Add("no-recipe");
                    else if(viable.Length==0)reasons.Add("no-viable-bill");
                    else if(play&&opened.Length==0)reasons.Add("locked-after-tech");
                    if(reasons.Count==0)valid++;
                    if(!sources.ContainsKey(a))Issue("route",w,"unknown-ammo-source",a);
                    foreach(var why in reasons)Issue("ammo",w,why,a);
                    ammoRows.Add(Row(w,mode,set,a,bullet,ce!=null,ce?.speed,Join(charges),ce?.armorPenetrationSharp,ce?.armorPenetrationBlunt,
                        Join(choices.Select(p=>p.r)),Join(choices.SelectMany(p=>p.usable.Where(IsProduction))),Join(gates),Join(Closure(gates)),
                        Join(viable.Select(p=>p.r)),play?Join(opened.Select(p=>p.r)):"not-run",Source(a),Join(reasons)));
                }
                if(valid==0)Issue("weapon",w,"no-valid-ammo-option",set);
            }
            var under=w.GetCompProperties<CompProperties_UnderBarrel>();
            var user=w.GetCompProperties<CompProperties_AmmoUser>();
            var verb=w.Verbs.FirstOrDefault(CeVerb)??w.Verbs.FirstOrDefault(v=>v?.defaultProjectile!=null)??w.Verbs.FirstOrDefault();
            Describe("main",verb,user);
            if(under!=null)Describe("underbarrel",under.verbPropsUnderBarrel,under.propsUnderBarrel);
            foreach(var v in w.Verbs.Where(v=>v!=null&&v!=verb&&v.defaultProjectile!=null))
                Describe("secondary",v,null);
        }
    }
    void Research()
    {
        var rows=new List<string>{"project\tpack\tfocus\ttier\tcost\ttab\ttabDefault\tprerequisites\thiddenPrerequisites\tallAncestors\tcycle\tbench\tfacilities\tprinting\tmechanitor\tanalyzed\tinspection\tknowledgeCategory\tknowledgeCost\tHARresearchers\tisHiddenInWorld\ttags\tlabel"};
        foreach(var p in projects.OrderBy(x=>x.defName,StringComparer.Ordinal))
        {
            if(p.requiredResearchBuilding!=null)buildings.Add(p.requiredResearchBuilding);
            foreach(var f in List(p.requiredResearchFacilities))if(f!=null)buildings.Add(f);
            string workers=Workers(t=>RaceRestrictionSettings.CanResearch(new List<ThingDef>{t},p));
            if(workers==""&&Focus(p))Issue("research",p,"no-HAR-researcher-in-sample");
            if(p.requiredResearchBuilding!=null&&List(p.requiredResearchBuilding.researchPrerequisites).Any(q=>q==p||parents[q].Contains(p)))
                Issue("research",p,"bench-behind-project",p.requiredResearchBuilding);
            foreach(var f in List(p.requiredResearchFacilities).Where(f=>f!=null&&List(f.researchPrerequisites).Any(q=>q==p||parents[q].Contains(p))))
                Issue("research",p,"facility-behind-project",f);
            rows.Add(Row(p,Pack(p),Focus(p),p.techLevel,p.baseCost,p.tab,p.tab?.visibleByDefault,Join(p.prerequisites),Join(p.hiddenPrerequisites),
                Join(parents[p]),Cyclic(p),p.requiredResearchBuilding,Join(p.requiredResearchFacilities),p.techprintCount,p.requiresMechanitor,
                Join(p.requiredAnalyzed),p.requireGravEngineInspected,p.knowledgeCategory,p.knowledgeCost,workers,play?p.IsHidden.ToString():"not-run",Join(p.tags),p.label));
        }
        Save("research",rows);
    }
    void Buildings()
    {
        var rows=new List<string>{"building\tpack\tfocus\tclass\tmenu\tdefaultDesignator\tblueprint\tconstruction\tartistic\ttech\tallAncestors\tneedsOtherBuildings\tcost\tstuffCount\tstuffCategories\tpossibleStuff\tfuel\tHARbuilders\tchainEstimate\tlabel"};
        foreach(var b in buildings.OrderBy(x=>x.defName,StringComparer.Ordinal))
        {
            var cost=play?b.CostList:b.costList;
            foreach(var c in List(cost))if(c.thingDef!=null)stock.Add(c.thingDef);
            var stuff=b.costStuffCount>0?things.Where(t=>HasStuff(b,t)).ToArray():Array.Empty<ThingDef>();
            foreach(var t in stuff)stock.Add(t);
            var fuel=b.GetCompProperties<CompProperties_Refuelable>()?.fuelFilter?.AllowedThingDefs;
            if(fuel!=null)foreach(var t in fuel)stock.Add(t);
            if(b.costStuffCount>0&&stuff.Length==0)Issue("building",b,"empty-stuff");
            rows.Add(Row(b,Pack(b),Focus(b),b.thingClass?.Name,b.designationCategory,b.canGenerateDefaultDesignator,b.blueprintDef,
                b.constructionSkillPrerequisite,b.artisticSkillPrerequisite,Join(b.researchPrerequisites),Join(Closure(List(b.researchPrerequisites))),
                Join(b.buildingPrerequisites),Cost(cost),b.costStuffCount,Join(b.stuffCategories),Join(stuff),Join(fuel),
                Workers(t=>RaceRestrictionSettings.CanBuild(b,t)),Source(b),b.label));
        }
        Save("buildings",rows);
    }
    void Materials()
    {
        var rows=new List<string>{"material\tpack\tcategory\ttech\trouteEstimate\tproducedBy\tworkingBills\tusers\ttradeability\ttradeTags\tdestroyOnDrop\trequiresFaction\tlabel"};
        foreach(var d in stock.Where(x=>x!=null).OrderBy(x=>x.defName,StringComparer.Ordinal))
        {
            var options=produces[d].Distinct().Select(r=>plans[r]).ToArray();
            var valid=options.Where(p=>p.viable&&p.usable.Any(IsProduction)).ToArray();
            rows.Add(Row(d,Pack(d),d.category,d.techLevel,Source(d),Join(options.Select(p=>p.r)),Join(valid.Select(p=>p.r)),
                Join(valid.SelectMany(p=>p.usable.Where(IsProduction))),d.tradeability,Join(d.tradeTags),d.destroyOnDrop,d.requiresFactionToAcquire,d.label));
        }
        Save("materials",rows);
    }
    static void Save(string key,List<string> rows)=>Probe.Lines("supply-"+key,rows);
    void Run()
    {
        Probe.S("SUPPLY start mode="+Probe.Mode+" fixture="+play+" CEammo="+Controller.settings?.EnableAmmoSystem+" generic="+Controller.settings?.GenericAmmo);
        Index();
        Routes();
        Research();
        Recipes();
        Save("recipes",output);Save("users",stations);Save("ingredients",ingredients);
        Weapons();
        Save("weapons",weapons);Save("ammo",ammoRows);
        Buildings();Materials();
        Save("issues",issues);
        Probe.S("SUPPLY completed recipes="+useful.Count+" weaponRows="+(weapons.Count-1)+" ammoRows="+(ammoRows.Count-1)+" findings="+(issues.Count-1));
    }
    public static void Export()=>new Supply().Run();
}
