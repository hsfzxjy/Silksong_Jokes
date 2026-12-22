using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JokesMod
{
    internal sealed class FishingMonsters
    {
        const int Terrain = 1 << 8;
        const int MaxAlive = 30;
        const string PatchId = "local.hsfzxjy.silksong.jokes.fishing";
        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        readonly Plugin plugin;
        readonly JokesSettings settings;
        readonly Harmony harmony = new Harmony(PatchId);
        readonly System.Random random = new System.Random();
        readonly List<Entry> entries = new List<Entry>();
        readonly List<Spawned> living = new List<Spawned>();
        readonly Type reelbug, healthManager, constrainPosition, waterType;
        readonly PropertyInfo stateName, owner, heroInstance, gameInstance;
        readonly MethodInfo getState, isGameplay, nativeSwitch, collectibleFish, getCurrentMapZone;
        readonly PropertyInfo fsmVariables;
        static FishingMonsters current;
        readonly List<Entry> readyPool=new List<Entry>();
        Entry fallback;
        GameObject decidedFish;
        Transport transport;
        Coroutine preparation, flight;
        int last = -1;
        float prepareAfter,nextReap;
        bool assetsReady;
        int activeRegion;

        sealed class Entry
        {
            internal string Room, Name;
            internal bool Boss, Unavailable;
            internal SceneAsset<GameObject> Asset;
            internal ArchitectBoss BossAdapter, PartnerAdapter;
            internal GameObject PartnerPrefab;
            internal bool DancerGroup {get{return Name=="Cogwork Dancers"||Name=="Clover Dancers"||Name=="Great Conchfly";}}
            internal int ActorCount { get {return PartnerAdapter==null&&!DancerGroup?1:2;} }
            internal GameObject Prefab;
        }
        sealed class Spawned
        {
            internal GameObject Actor;
            internal Entry Source;
            internal float DeadSince=-1f;
        }
        sealed class Transport
        {
            internal Entry Source;
            internal bool IsPartner;
            internal GameObject Fish;
            internal FishingFlightVisual Visual;
            internal Scene Scene;
            internal Vector3 Target;
            internal Renderer[] Renderers;
            internal bool[] Hidden;
            internal bool Flying, HasTarget, Done;
            internal List<Transport> Group;
            internal int Index;
        }

        internal FishingMonsters(Plugin plugin, JokesSettings settings)
        {
            this.plugin = plugin;
            this.settings = settings;
            reelbug = GameType("ReelbugEnemy");
            healthManager = GameType("HealthManager");
            constrainPosition = GameType("ConstrainPosition");
            waterType = GameType("SurfaceWaterRegion");
            heroInstance = GameType("HeroController").GetProperty("SilentInstance", Members);
            var game = GameType("GameManager");
            gameInstance = game.GetProperty("SilentInstance", Members);
            isGameplay = game.GetMethod("IsGameplayScene", Members);
            getCurrentMapZone = game.GetMethod("GetCurrentMapZoneEnum", Members, null, Type.EmptyTypes, null);
            var fsm = Type.GetType("HutongGames.PlayMaker.Fsm, PlayMaker", true);
            var state = Type.GetType("HutongGames.PlayMaker.FsmState, PlayMaker", true);
            stateName = state.GetProperty("Name", Members);
            owner = fsm.GetProperty("GameObject", Members);
            getState = fsm.GetMethod("GetState", Members, null, new[]{ typeof(string) }, null);
            fsmVariables=fsm.GetProperty("Variables",Members);
            collectibleFish=GameType("Reelbug").GetMethod("GetCollectibleReelbug",Members);
            nativeSwitch = fsm.GetMethod("SwitchState", Members, null, new[]{ state }, null);
            if (stateName == null || owner == null || getState == null || nativeSwitch == null)
                throw new MissingMemberException("Unsupported Reelbug transition API.");
            Register(FishingEnemyCatalog.Rows, false);
            try{RegisterBosses();}
            catch(Exception ex){plugin.Warn("Fishing boss adapter discovery incomplete: "+ex.GetBaseException().Message);RefreshBossCounts();}
            fallback=entries.Find(x=>x.Name=="Bell Goomba");
            harmony.Patch(nativeSwitch, prefix: new HarmonyMethod(typeof(FishingMonsters).GetMethod("OnSwitch", Members)));
            current = this;
            try
            {
                var api=Type.GetType("Silksong.AssetHelper.Plugin.AssetRequestAPI, AssetHelper",false);
                var callback=api==null?null:api.GetMethod("InvokeAfterBundleCreation",Members,null,new[]{typeof(Action)},null);
                if(callback!=null)callback.Invoke(null,new object[]{(Action)(()=>assetsReady=true)});
            }
            catch(Exception ex){plugin.Warn("Fishing prewarm callback unavailable: "+ex.GetBaseException().Message);}
            SceneManager.activeSceneChanged += OnSceneChanged;
            plugin.Report("Fishing monsters: registered " + entries.Count + " native actors.");
        }

        void Register(string[,] rows, bool boss)
        {
            for (int i=0;i<rows.GetLength(0);i++)
            {
                try
                {
                    entries.Add(new Entry { Room=rows[i,0], Name=rows[i,2], Boss=boss,
                        Asset=SceneAsset<GameObject>.FromScene(rows[i,0], rows[i,1]) });
                }
                catch (Exception ex) { plugin.Warn("Fishing monsters: "+rows[i,2]+": "+ex.GetBaseException().Message); }
            }
        }
        void RegisterBosses()
        {
            for (int i=0;i<FishingBossCatalog.Rows.GetLength(0);i++)
            {
                var name=FishingBossCatalog.Rows[i,0];
                var id=FishingBossCatalog.Rows[i,1];
                var adapter=ArchitectBoss.Find(id);
                bool pair=false;
                for(int j=0;j<FishingBossCatalog.Pairs.GetLength(0);j++)
                {
                    if(FishingBossCatalog.Pairs[j,0]!=name)continue;
                    pair=true;
                    var first=ArchitectBoss.Find(FishingBossCatalog.Pairs[j,1]);
                    var second=ArchitectBoss.Find(FishingBossCatalog.Pairs[j,2]);
                    if(first!=null&&second!=null)entries.Add(new Entry{Name=name,Boss=true,BossAdapter=first,PartnerAdapter=second});
                    else plugin.Report("Fishing boss pair pending: "+name);
                    break;
                }
                if(pair)continue;
                if(adapter==null)
                {
                    for(int j=0;j<FishingBossCatalog.SceneAdapters.GetLength(0);j++)
                    {
                        if(FishingBossCatalog.SceneAdapters[j,0]!=name)continue;
                        adapter=ArchitectBoss.FindNative(FishingBossCatalog.SceneAdapters[j,3],FishingBossCatalog.SceneAdapters[j,4]);
                        if(adapter!=null)
                        {
                            try { entries.Add(new Entry { Name=name, Boss=true, BossAdapter=adapter,
                                Room=FishingBossCatalog.SceneAdapters[j,1],
                                Asset=SceneAsset<GameObject>.FromScene(FishingBossCatalog.SceneAdapters[j,1],FishingBossCatalog.SceneAdapters[j,2]) }); }
                            catch(Exception ex) { plugin.Warn("Fishing boss unavailable: "+name+" "+ex.GetBaseException().Message); }
                        }
                        break;
                    }
                    if(adapter==null)plugin.Report("Fishing boss pending: "+name);
                    continue;
                }
                entries.Add(new Entry {Name=name, Boss=true, BossAdapter=adapter});
            }
            settings.BossVerified=entries.FindAll(e=>e.Boss&&FishingBossCatalog.IsVerified(e.Name)).Count;
            plugin.Report("Fishing bosses: "+settings.BossVerified+" verified adapters registered of "+FishingBossCatalog.Rows.GetLength(0)+" planned.");
        }
        bool Eligible(Entry e)
        {
            return !e.Unavailable && (!e.Boss || FishingBossCatalog.IsVerified(e.Name)) &&
                FishingRegionCatalog.Allows(e.Name,settings.FishingRegionOnly.Value,activeRegion);
        }
        void RefreshRegion()
        {
            if(!settings.FishingRegionOnly.Value){activeRegion=0;return;}
            var manager=gameInstance.GetValue(null,null) as Component;
            activeRegion=manager!=null&&getCurrentMapZone!=null&&(bool)isGameplay.Invoke(manager,null)
                ? Convert.ToInt32(getCurrentMapZone.Invoke(manager,null)):0;
        }
        void RefreshBossCounts()
        {
            settings.BossVerified=entries.FindAll(x=>x.Boss&&!x.Unavailable&&FishingBossCatalog.IsVerified(x.Name)).Count;
        }
        static Type GameType(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
        bool InGame()
        {
            var manager = gameInstance.GetValue(null,null) as Component;
            return manager != null && (bool)isGameplay.Invoke(manager,null);
        }

        // Replace the destination before PlayMaker enters its Catch actions.
        // Recycle is the native pool exit, so no ordinary fish/reward is spawned.
        static bool OnSwitch(object __instance, object[] __args)
        {
            var m=current;
            if (m==null || __args.Length!=1 || __args[0]==null) return true;
            if (!m.settings.FishingMonstersEnabled.Value && m.transport==null) return true;
            try
            {
                var name=(string)m.stateName.GetValue(__args[0],null);
                if (name!="Start Reel" && name!="Reeling" && name!="Can Pick Up?" && name!="Catch" && name!="Recycle") return true;
                var fish=m.owner.GetValue(__instance,null) as GameObject;
                if (fish==null || fish.GetComponent(m.reelbug)==null) return true;
                if (name=="Recycle")
                {
                    if(m.decidedFish==fish)m.decidedFish=null;
                    if(m.transport!=null && m.transport.Fish==fish && !m.transport.Flying) m.CancelTransport();
                    return true;
                }
                if (!m.settings.FishingMonstersEnabled.Value || !m.InGame()) return true;
                if (name=="Start Reel" || name=="Reeling")
                {
                    if (m.transport==null && m.decidedFish!=fish && m.IsOrdinaryCatch(__instance,name=="Start Reel")) { m.decidedFish=fish; m.BeginTransport(fish); }
                    return true;
                }
                if (m.transport==null && m.decidedFish!=fish && m.IsOrdinaryCatch(__instance,name=="Start Reel")) { m.decidedFish=fish; m.BeginTransport(fish); }
                var t=m.transport;
                if (t==null || t.Fish!=fish || t.Flying)
                {
                    if(name=="Catch")m.decidedFish=null;
                    return true;
                }
                foreach(var member in t.Group)
                {
                    Vector3 landing;
                    if(!member.HasTarget && m.TryFindBank(fish.transform.position,member.Visual,out landing,t.Group,member))
                    {member.Target=landing;member.HasTarget=true;}
                }
                var recycle=m.getState.Invoke(__instance,new object[]{"Recycle"});
                if(recycle==null){m.CancelTransport();return true;}
                t.Flying=true;
                // HarmonyX on this Mono runtime does not reliably propagate
                // edits to __args. Explicitly invoke the real native transition,
                // which reenters this prefix only for Recycle, then skip Catch.
                m.nativeSwitch.Invoke(__instance,new[]{recycle});
                m.flight=m.plugin.StartCoroutine(m.Land(t));
                m.plugin.Report("Fishing monsters: native Recycle replaced "+name+" with "+t.Group.Count+" monsters.");
                return false;
            }
            catch(Exception ex) { m.plugin.Warn("Fishing monsters: "+ex.GetBaseException()); return true; }
        }

        bool IsOrdinaryCatch(object fsm, bool early)
        {
            // Do not consume a one-time treasure/quest reward in place of a
            // monster. Ordinary reelbug entries have a CollectableItemReelbug.
            if(fsmVariables==null || collectibleFish==null)return !early;
            var vars=fsmVariables.GetValue(fsm,null);
            var method=vars.GetType().GetMethod("GetFsmObject",Members,null,new[]{typeof(string)},null);
            if(method==null)return !early;
            var reference=method.Invoke(vars,new object[]{"Reelbug Reference"});
            var reel=reference==null?null:reference.GetType().GetProperty("Value",Members).GetValue(reference,null);
            if(reel==null)return !early;
            return collectibleFish.Invoke(reel,null)!=null;
        }

        // Prepare a single random candidate before casting. A local async load
        // is never waited on by the catch callback.
        internal void Update()
        {
            if (transport!=null && !transport.Flying)
            {
                if (transport.Fish==null || !transport.Fish.activeInHierarchy || transport.Scene!=SceneManager.GetActiveScene() ||
                    !settings.FishingMonstersEnabled.Value) CancelTransport();
                else foreach(var member in transport.Group)
                    member.Visual.Object.transform.position=transport.Fish.transform.position+GroupOffset(member.Index);
            }
            if(Time.unscaledTime>=nextReap)
            {
                nextReap=Time.unscaledTime+0.5f;
                Reap();
            }
            if (!settings.FishingMonstersEnabled.Value || (!assetsReady&&!InGame())) return;
            if(preparation!=null || transport!=null || Time.unscaledTime<prepareAfter)return;
            RefreshRegion();
            // Even an empty regional pool is checked only a few times a second.
            prepareAfter=Time.unscaledTime+0.25f;
            // Maintain small independently prepared pools, so a 0% / 100%
            // ratio and changes made in settings take effect on the next draw.
            for(int i=readyPool.Count-1;i>=0;i--)
            {
                var e=readyPool[i];
                if(!Eligible(e)||(e.Boss&&!settings.FishingBossesEnabled.Value))
                {readyPool.RemoveAt(i);Release(e);}
            }
            if(fallback!=null && fallback.Prefab==null && Eligible(fallback))
            { preparation=plugin.StartCoroutine(PrepareFallback());return; }
            Reap();
            if(LivingActorCount()>=MaxAlive)return;
            int maximum=settings.FishingMaxPerCatch.Value;
            int share=settings.FishingBossesEnabled.Value?settings.FishingBossPercent.Value:0;
            int normalTarget=share==100?0:Math.Min(Math.Min(6,maximum+1),entries.FindAll(x=>!x.Boss&&Eligible(x)).Count);
            int bossTarget=share>0?Math.Min(Math.Max(6,maximum+2),entries.FindAll(x=>x.Boss&&Eligible(x)&&x.ActorCount<=maximum).Count):0;
            int bossReady=readyPool.FindAll(x=>x.Boss&&x.ActorCount<=maximum).Count;
            int normalReady=readyPool.FindAll(x=>!x.Boss).Count;
            bool wantBoss=bossReady<bossTarget&&(normalReady>=normalTarget||bossReady==0||bossReady*normalTarget<=normalReady*bossTarget);
            if(!wantBoss && normalReady>=normalTarget)return;
            Entry candidate=null;int seen=0;
            foreach(var e in entries)
            {
                if(!Eligible(e)||e.Boss!=wantBoss||e.ActorCount>maximum||readyPool.Contains(e))continue;
                if(random.Next(++seen)==0)candidate=e;
            }
            if(candidate!=null)preparation=plugin.StartCoroutine(Prepare(candidate));
        }

        IEnumerator PrepareFallback()
        {
            yield return null;
            try
            {
                IEnumerator handle;
                try{handle=fallback.Asset.Load();}
                catch(Exception ex){fallback.Unavailable=true;plugin.Warn(ex.GetBaseException().Message);yield break;}
                yield return handle;
                Exception error;
                fallback.Prefab=fallback.Asset.Result(handle,out error);
                if(fallback.Prefab==null){fallback.Unavailable=true;plugin.Warn("Fishing fallback unavailable: "+error);}
            }
            finally{preparation=null;}
        }

        IEnumerator Prepare(Entry e)
        {
            yield return null;
            try
            {
                IEnumerator handle;
                try { handle=e.BossAdapter!=null&&e.BossAdapter.IsRegistryBacked?e.BossAdapter.Load():e.Asset.Load(); }
                catch(Exception ex) { e.Unavailable=true; plugin.Warn(ex.GetBaseException().Message); yield break; }
                yield return handle;
                Exception error;
                error=null;
                e.Prefab=e.BossAdapter!=null&&e.BossAdapter.IsRegistryBacked?e.BossAdapter.Prefab:e.Asset.Result(handle,out error);
                if(e.Prefab==null || e.Prefab.GetComponentsInChildren(healthManager,true).Length==0)
                {
                    e.Unavailable=true;
                    if(e.Boss)RefreshBossCounts();
                    plugin.Warn("Fishing monsters: unavailable "+e.Name+" "+error);
                    Release(e);
                    yield break;
                }
                if(e.BossAdapter!=null)
                {
                    yield return e.BossAdapter.LoadResources();
                    if(!e.BossAdapter.ResourcesReady)
                    {
                        e.Unavailable=true;
                        RefreshBossCounts();
                        plugin.Warn("Fishing boss missing required support assets: "+e.Name);
                        Release(e);yield break;
                    }
                }
                if(e.PartnerAdapter!=null)
                {
                    yield return e.PartnerAdapter.Load();
                    e.PartnerPrefab=e.PartnerAdapter.Prefab;
                    if(e.PartnerPrefab==null || e.PartnerPrefab.GetComponentsInChildren(healthManager,true).Length==0)
                    {e.Unavailable=true;Release(e);yield break;}
                }
                RefreshRegion();
                if(Eligible(e)){if(!readyPool.Contains(e))readyPool.Add(e);}
                else Release(e);
            }
            finally { preparation=null; prepareAfter=Time.unscaledTime+0.5f; }
        }

        static Vector3 GroupOffset(int i)
        {
            if(i==0)return Vector3.zero;
            int ring=(i+1)/2;
            return new Vector3((i%2==0?1f:-1f)*ring*0.9f,ring*0.65f,-i*0.01f);
        }

        Entry DrawReady(List<Transport> group,int remaining,bool boss)
        {
            var pool=readyPool.FindAll(x=>x.Prefab!=null&&Eligible(x)&&x.Boss==boss&&x.ActorCount<=remaining&&(x.PartnerAdapter==null||x.PartnerPrefab!=null));
            if(pool.Count==0)pool=entries.FindAll(x=>x.Prefab!=null&&Eligible(x)&&x.Boss==boss&&x.ActorCount<=remaining&&(x.PartnerAdapter==null||x.PartnerPrefab!=null));
            if(pool.Count==0 && boss) return null;
            if(pool.Count==0)
            {
                // A newly enabled pool may still be loading; don't silently
                // draw a boss when the user set its share to zero.
                pool=readyPool.FindAll(x=>x.Prefab!=null&&Eligible(x)&&!x.Boss);
                if(pool.Count==0)return fallback!=null&&fallback.Prefab!=null&&Eligible(fallback)?fallback:null;
            }
            var distinct=pool.FindAll(x=>!group.Exists(y=>y.Source==x));
            if(distinct.Count>0)pool=distinct;
            if(last>=0&&pool.Count>1)
            {
                var variety=pool.FindAll(x=>entries.IndexOf(x)!=last);
                if(variety.Count>0)pool=variety;
            }
            return pool[random.Next(pool.Count)];
        }

        void BeginTransport(GameObject fish)
        {
            Reap();
            if(transport!=null||LivingActorCount()>=MaxAlive||random.Next(100)>=settings.FishingMonsterChance.Value)return;
            RefreshRegion();
            int count=FishingDrawPolicy.DrawCount(random,settings.FishingMaxPerCatch.Value,MaxAlive-LivingActorCount());
            var group=new List<Transport>();
            int share=settings.FishingBossesEnabled.Value?settings.FishingBossPercent.Value:0;
            var slots=FishingDrawPolicy.PlanSlots(random,count,share);
            for(int i=0;i<count;i++)
            {
                var e=DrawReady(group,FishingDrawPolicy.RunLength(slots,i),slots[i]);
                if(e==null)continue;
                int groupStart=group.Count;
                try
                {
                    for(int part=0;part<(e.DancerGroup?1:e.ActorCount);part++)
                    {
                        int index=i+part;
                        var member=PrepareMember(e,part==1,fish,index,group);
                        group.Add(member);
                    }
                    i+=e.ActorCount-1;
                }
                catch(Exception ex)
                {
                    while(group.Count>groupStart)
                    {
                        var removed=group[group.Count-1];removed.Visual.Dispose();group.RemoveAt(group.Count-1);
                    }
                    plugin.Warn("Fishing monsters: cannot prepare encounter "+e.Name+": "+ex.GetBaseException().Message);
                }
            }
            if(group.Count==0)return;
            var primary=group[0];
            primary.Fish=fish;
            primary.Renderers=fish.GetComponentsInChildren<Renderer>(true);
            primary.Hidden=new bool[primary.Renderers.Length];
            for(int i=0;i<primary.Renderers.Length;i++)
            {primary.Hidden[i]=primary.Renderers[i].forceRenderingOff;primary.Renderers[i].forceRenderingOff=true;}
            transport=primary;
            foreach(var member in group)readyPool.Remove(member.Source);
            plugin.Report("Fishing monsters: visual-only batch of "+group.Count+" attached while reeling.");
        }

        Transport PrepareMember(Entry e,bool partner,GameObject fish,int index,List<Transport> group)
        {
            FishingFlightVisual visual=null;
            try
            {
                var prefab=partner?e.PartnerPrefab:e.Prefab;
                if(e.Name=="Plasmalax"&&prefab.transform.Find("Sorting Group/Head")!=null)
                    prefab=prefab.transform.Find("Sorting Group/Head").gameObject;
                try{visual=e.DancerGroup?FishingFlightVisual.CreateNativePair(prefab,fish.transform.position+GroupOffset(index),e.Name=="Great Conchfly"?"Driller A":"Dancer A",e.Name=="Great Conchfly"?"Driller B":"Dancer B"):e.Boss?FishingFlightVisual.CreateBoss(prefab,fish.transform.position+GroupOffset(index)):FishingFlightVisual.Create(prefab,fish.transform.position+GroupOffset(index));}
                catch
                {
                    if(e.Boss||e==fallback||fallback==null||fallback.Prefab==null||!Eligible(fallback))throw;
                    e.Unavailable=true;readyPool.Remove(e);Release(e);e=fallback;
                    visual=FishingFlightVisual.Create(fallback.Prefab,fish.transform.position+GroupOffset(index));
                }
                var member=new Transport{Source=e,IsPartner=partner,Visual=visual,Scene=SceneManager.GetActiveScene(),Index=index,Group=group};
                Vector3 point;
                bool found=TryFindBank(fish.transform.position,visual,out point,group,member);
                if(!found&&!e.Boss&&fallback!=null&&fallback.Prefab!=null&&e!=fallback&&Eligible(fallback))
                {
                    var compact=FishingFlightVisual.Create(fallback.Prefab,fish.transform.position+GroupOffset(index));
                    visual.Dispose();visual=compact;member.Source=fallback;member.Visual=visual;
                    found=TryFindBank(fish.transform.position,visual,out point,group,member);
                }
                member.Target=point;member.HasTarget=found;
                return member;
            }
            catch {if(visual!=null)visual.Dispose();throw;}
        }

        bool TryFindBank(Vector3 near, FishingFlightVisual visual, out Vector3 point, List<Transport> group, Transport member)
        {
            var hero=heroInstance.GetValue(null,null) as Component;
            if(hero==null){point=default(Vector3);return false;}
            var p=hero.transform.position;
            float direction=near.x<p.x?-1f:1f;
            if(member.Index%2!=0)direction=-direction;
            float width=Mathf.Clamp(visual.Width,0.8f,5f), height=Mathf.Clamp(visual.Height,1.5f,6f);
            for(int i=0;i<36;i++)
            {
                float x=p.x+direction*(i%2==0?1f:-1f)*(Mathf.Max(2.3f,width/2f+1.2f)+(i/2)*1.35f);
                if(i<10 && Physics2D.Linecast(new Vector2(p.x,p.y+0.8f),new Vector2(x,p.y+0.8f),Terrain).collider)continue;
                var ground=Physics2D.Raycast(new Vector2(x,p.y+2f),Vector2.down,i<10?6f:16f,Terrain);
                if(!ground.collider || ground.normal.y<0.6f)continue;
                var center=ground.point+Vector2.up*(height/2f+0.1f);
                if(Physics2D.OverlapBox(center,new Vector2(width,height),0f,Terrain))continue;
                bool wet=false;
                foreach(var c in Physics2D.OverlapPointAll(ground.point+Vector2.up*0.3f))
                    if(c.GetComponentInParent(waterType)!=null){wet=true;break;}
                if(wet)continue;
                var candidate=new Vector3(center.x,ground.point.y-visual.Bottom+0.04f,p.z-0.01f);
                if(group.Exists(other=>other!=member&&!other.Done&&other.HasTarget&&Mathf.Abs(other.Target.x-candidate.x)<(Mathf.Clamp(other.Visual.Width,0.8f,5f)+width)/2f+0.55f&&Mathf.Abs(other.Target.y-candidate.y)<Mathf.Max(height,other.Visual.Height)))continue;
                point=candidate;
                return true;
            }
            point=default(Vector3);return false;
        }

        IEnumerator Land(Transport t)
        {
            yield return null;
            RestoreFish(t);
            var flights=new List<IEnumerator>();
            foreach(var member in t.Group)flights.Add(LandOne(member));
            try
            {
                while(flights.Count>0)
                {
                    for(int i=flights.Count-1;i>=0;i--)
                    {
                        try{if(!flights[i].MoveNext())flights.RemoveAt(i);}
                        catch(Exception ex){flights.RemoveAt(i);plugin.Warn("Fishing flight: "+ex.GetBaseException());}
                    }
                    yield return null;
                }
            }
            finally { FinishBatch(t); }
        }

        IEnumerator LandOne(Transport t)
        {
            float nextSearch=0f;
            while(!t.HasTarget)
            {
                if(t.Scene!=SceneManager.GetActiveScene()||t.Visual.Object==null)yield break;
                if(Time.unscaledTime>=nextSearch)
                {
                    nextSearch=Time.unscaledTime+0.15f;Vector3 found;
                    if(TryFindBank(t.Visual.Object.transform.position,t.Visual,out found,t.Group,t))
                    {t.Target=found;t.HasTarget=true;break;}
                }
                var hero=heroInstance.GetValue(null,null) as Component;
                if(hero!=null)t.Visual.Object.transform.position=Vector3.MoveTowards(t.Visual.Object.transform.position,hero.transform.position+Vector3.up*2f+GroupOffset(t.Index),5f*Time.deltaTime);
                yield return null;
            }
            var start=t.Visual.Object.transform.position;
            float duration=Mathf.Clamp(Vector3.Distance(start,t.Target)/12f,0.45f,1.15f)+t.Index*0.06f;
            float elapsed=0f;
            while(elapsed<duration)
            {
                if(t.Scene!=SceneManager.GetActiveScene()||t.Visual.Object==null)yield break;
                elapsed+=Time.deltaTime;
                float q=Mathf.Clamp01(elapsed/duration);
                t.Visual.Object.transform.position=Vector3.Lerp(start,t.Target,q)+Vector3.up*(4f*q*(1f-q)*Mathf.Max(2f,duration*3f));
                yield return null;
            }
            if(t.Scene!=SceneManager.GetActiveScene())yield break;
            t.Visual.Object.SetActive(false);
            SpawnActor(t);
            t.Done=true;
        }

        void SpawnActor(Transport t)
        {
            var stage=new GameObject("Jokes fishing staging");stage.SetActive(false);
            GameObject enemy=null;
            try
            {
                enemy=UnityEngine.Object.Instantiate(t.IsPartner?t.Source.PartnerPrefab:t.Source.Prefab,stage.transform,false);
                enemy.SetActive(false);enemy.transform.SetParent(null,false);
                SceneManager.MoveGameObjectToScene(enemy,t.Scene);
                enemy.name="Jokes Fishing | "+t.Source.Name+(t.IsPartner?" [partner]":"");
                var adapter=t.IsPartner?t.Source.PartnerAdapter:t.Source.BossAdapter;
                enemy.transform.position=t.Target;
                foreach(var clamp in enemy.GetComponentsInChildren(constrainPosition,true))
                {
                    var b=clamp as Behaviour;if(b!=null)b.enabled=false;
                }
                foreach(var b in enemy.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if(b==null)continue;
                    var type=b.GetType();
                    if(type.GetField("itemData",Members)==null)continue;
                    var noSave=type.GetField("dontSave",Members);
                    if(noSave!=null && noSave.FieldType==typeof(bool))noSave.SetValue(b,true);
                }
                if(adapter!=null)
                {
                    // Remove native completed-boss deactivation before adapter
                    // hooks and again after they configure the clone.
                    FishingBossIsolation.Apply(enemy);
                    adapter.PreActivate(enemy);
                    FishingBossIsolation.Apply(enemy);
                }
                foreach(var hp in enemy.GetComponentsInChildren(healthManager,true))
                {
                    var ignore=healthManager.GetField("ignorePersistence",Members);
                    if(ignore!=null && ignore.FieldType==typeof(bool))ignore.SetValue(hp,true);
                    if(t.Source.Boss)
                    {
                        foreach(var fieldName in new[]{"immuneToWater","ignoreWater"})
                        {
                            var water=healthManager.GetField(fieldName,Members);
                            if(water!=null&&water.FieldType==typeof(bool))water.SetValue(hp,true);
                        }
                    }
                }
                enemy.SetActive(true);
                if(adapter!=null)
                {
                    adapter.PostActivate(enemy);
                    if(t.Source.Name=="The Unravelled")plugin.StartCoroutine(RouteUnravelledDefeat(enemy,t.Scene));
                    if(t.Source.Name=="Seth"||t.Source.Name=="Lost Garmond"||t.Source.Name=="Pinstress")
                        plugin.StartCoroutine(WakeNamedBoss(enemy,t.Source.Name,t.Scene));
                }
                if(t.Source.Name=="Bone Hunter Throw") SilenceArenaDeathSignals(enemy);
                if(t.Source.Name=="Bone Hunter Fly Chief")
                    plugin.StartCoroutine(StartChiefBattle(enemy,t.Scene));

                living.Add(new Spawned{Actor=enemy,Source=t.Source});
                last=entries.IndexOf(t.Source);
                plugin.Report("Fishing monsters: landed and activated "+t.Source.Name+" in "+t.Scene.name);
            }
            catch(Exception ex)
            {
                if(enemy!=null)UnityEngine.Object.Destroy(enemy);
                plugin.Warn("Fishing monsters: activation failed "+ex.GetBaseException());
            }
            finally{UnityEngine.Object.Destroy(stage);}
        }

        void SilenceArenaDeathSignals(GameObject actor)
        {
            // The original wave guard emits scene-wide DEATH and ANT GUARD WOKE
            // messages. These are arena progression, not the enemy's attack AI.
            var fsm=Type.GetType("PlayMakerFSM, PlayMaker",true);
            var states=fsm.GetProperty("FsmStates",Members);
            var stateType=states.PropertyType.GetElementType();
            var name=stateType.GetProperty("Name",Members);
            var actions=stateType.GetProperty("Actions",Members);
            foreach(var component in actor.GetComponents(fsm))
                foreach(var state in (Array)states.GetValue(component,null))
                {
                    if(!Equals(name.GetValue(state,null),"Death"))continue;
                    foreach(var action in (Array)actions.GetValue(state,null))
                    {
                        var type=action.GetType();
                        if(type.Name!="SendEventByName" && type.Name!="SendEventToRegister")continue;
                        var enabled=type.GetProperty("Enabled",Members);
                        if(enabled!=null && enabled.CanWrite)enabled.SetValue(action,false,null);
                    }
                }
        }

        IEnumerator StartChiefBattle(GameObject actor, Scene scene)
        {
            // This original elite waits for the arena wave's BATTLE START.
            // Dispatch that exact event only to this clone's own Control FSM.
            var type=Type.GetType("PlayMakerFSM, PlayMaker",true);
            var name=type.GetProperty("FsmName",Members);
            var state=type.GetProperty("ActiveStateName",Members);
            var send=type.GetMethod("SendEvent",new[]{typeof(string)});
            var limit=Time.unscaledTime+3f;
            while(actor!=null && scene==SceneManager.GetActiveScene() && Time.unscaledTime<limit)
            {
                foreach(var f in actor.GetComponents(type))
                {
                    if(!Equals(name.GetValue(f,null),"Control") || !Equals(state.GetValue(f,null),"Guard"))continue;
                    send.Invoke(f,new object[]{"BATTLE START"});
                    yield break;
                }
                yield return null;
            }
        }

        IEnumerator RouteUnravelledDefeat(GameObject actor,Scene scene)
        {
            var hp=actor.GetComponent(healthManager);
            var field=healthManager.GetField("hp",Members);
            if(hp==null||field==null)yield break;
            var fsmType=Type.GetType("PlayMakerFSM, PlayMaker",true);
            while(actor!=null&&hp!=null&&SceneManager.GetActiveScene()==scene)
            {
                if((int)field.GetValue(hp)<=0)
                {
                    foreach(var f in actor.GetComponents(fsmType))
                    {
                        if(!Equals(fsmType.GetProperty("FsmName",Members).GetValue(f,null),"Control"))continue;
                        var state=(string)fsmType.GetProperty("ActiveStateName",Members).GetValue(f,null);
                        if(state!="Die"&&!state.StartsWith("Death",StringComparison.Ordinal))
                            fsmType.GetMethod("SendEvent",new[]{typeof(string)}).Invoke(f,new object[]{"DIE"});
                        break;
                    }
                    yield break;
                }
                yield return new WaitForSeconds(.1f);
            }
        }

        IEnumerator WakeNamedBoss(GameObject actor,string name,Scene scene)
        {
            var type=Type.GetType("PlayMakerFSM, PlayMaker",true);
            var fsmName=type.GetProperty("FsmName",Members);
            var state=type.GetProperty("ActiveStateName",Members);
            var send=type.GetMethod("SendEvent",new[]{typeof(string)});
            var sent=new HashSet<string>();
            float timeout=Time.unscaledTime+8f;
            while(actor!=null&&SceneManager.GetActiveScene()==scene&&Time.unscaledTime<timeout)
            {
                foreach(var f in actor.GetComponents(type))
                {
                    if(!Equals(fsmName.GetValue(f,null),"Control"))continue;
                    var currentState=(string)state.GetValue(f,null);
                    string wake=null;
                    if(name=="Seth"&&(currentState=="Dormant"||currentState=="Wake Antic"))wake="WAKE";
                    if(name=="Lost Garmond"&&currentState=="Out of Start Range")wake="ENTER";
                    if(name=="Lost Garmond"&&currentState=="Dormant")wake="WAKE";
                    if(name=="Pinstress"&&currentState=="Dormant")wake="START BATTLE";
                    if(wake!=null&&sent.Add(currentState))send.Invoke(f,new object[]{wake});
                }
                yield return null;
            }
        }

        void RestoreFish(Transport t)
        {
            if(t.Renderers==null)return;
            for(int i=0;i<t.Renderers.Length;i++)if(t.Renderers[i]!=null)t.Renderers[i].forceRenderingOff=t.Hidden[i];
            t.Renderers=null;
        }
        void FinishBatch(Transport t)
        {
            if(transport!=t)return;
            RestoreFish(t);
            transport=null;flight=null;
            foreach(var member in t.Group)member.Visual.Dispose();
            foreach(var member in t.Group)Release(member.Source);
        }
        void CancelTransport()
        {
            var t=transport;if(t==null)return;
            if(flight!=null){plugin.StopCoroutine(flight);flight=null;}
            FinishBatch(t);
        }
        void Release(Entry e)
        {
            if(e==null||e==fallback||readyPool.Contains(e)||living.Exists(x=>x.Source==e)||
                (transport!=null&&transport.Group.Exists(x=>x.Source==e)))return;
            if(e.Asset!=null)e.Asset.Unload();e.Prefab=null;e.PartnerPrefab=null;
        }
        void OnSceneChanged(Scene old,Scene next){activeRegion=0;decidedFish=null;last=-1;CancelTransport();Reap();}
        int LivingActorCount()
        {
            int count=0;
            foreach(var item in living)count+=item.Source.DancerGroup?2:1;
            return count;
        }
        string BossControlState(GameObject obj)
        {
            var fsm=Type.GetType("PlayMakerFSM, PlayMaker",false);
            if(fsm==null)return null;
            foreach(var comp in obj.GetComponents(fsm))
                if(Equals(fsm.GetProperty("FsmName",Members).GetValue(comp,null),"Control"))
                    return fsm.GetProperty("ActiveStateName",Members).GetValue(comp,null) as string;
            return null;
        }
        bool InTerminalBossState(GameObject obj)
        {
            var fsm=Type.GetType("PlayMakerFSM, PlayMaker",false);
            if(fsm==null)return false;
            var active=fsm.GetProperty("ActiveStateName",Members);
            if(active==null)return false;
            foreach(var comp in obj.GetComponents(fsm))
            {
                var name=active.GetValue(comp,null) as string;
                if(name=="Dead"||name=="Death Pose"||name=="Death Blow"||
                   name=="Final Death Land"||name=="Death Explode"||name=="Death Land")return true;
            }
            return false;
        }
        void Reap()
        {
            for(int i=living.Count-1;i>=0;i--)
            {
                var old=living[i];
                if(old.Actor!=null && old.Actor.activeInHierarchy && old.Actor.scene==SceneManager.GetActiveScene())
                {
                    // Some native boss defeat animations leave the object enabled.
                    // Let the native animation finish, then collect the dead actor.
                    if(old.Source.Boss)
                    {
                        var hp=old.Actor.GetComponentsInChildren(healthManager,true);
                        var dead=healthManager.GetField("isDead",Members);
                        var hpField=healthManager.GetField("hp",Members);
                        var special=healthManager.GetField("hasSpecialDeath",Members);
                        bool allDead=hp.Length>0&&(dead!=null||hpField!=null);
                        foreach(var h in hp)
                        {
                            if(dead!=null&&(bool)dead.GetValue(h))continue;
                            // Negative HP can be a normal native phase transition.
                            bool phaseActive=special!=null&&(bool)special.GetValue(h);
                            if(hpField!=null&&(int)hpField.GetValue(h)<=0 &&
                               (!phaseActive||InTerminalBossState(h.gameObject)))continue;
                            allDead=false;
                        }
                        // The last Cogwork dancer resets HP to an invulnerable
                        // sentinel while the native shared controller reaches End.
                        if(old.Source.Name=="Cogwork Dancers"&&BossControlState(old.Actor)=="End")allDead=true;
                        if(old.Source.Name=="Great Conchfly"&&BossControlState(old.Actor)=="Battle End")allDead=true;
                        if(!allDead)old.DeadSince=-1f;
                        else if(old.DeadSince<0)old.DeadSince=Time.unscaledTime;
                    }
                    if(old.DeadSince<0||Time.unscaledTime-old.DeadSince<30f)continue;
                }
                if(old.Actor!=null)UnityEngine.Object.Destroy(old.Actor);
                living.RemoveAt(i);Release(old.Source);
            }
        }
        internal void Dispose()
        {
            SceneManager.activeSceneChanged-=OnSceneChanged;
            if(current==this)current=null;
            harmony.UnpatchSelf();
            CancelTransport();
            if(preparation!=null)plugin.StopCoroutine(preparation);
            foreach(var x in living)if(x.Actor!=null)UnityEngine.Object.Destroy(x.Actor);
            foreach(var e in entries)if(e.Asset!=null)e.Asset.Unload();
            living.Clear();
            LocalBossFixes.UnloadSupport();
        }
    }
}

