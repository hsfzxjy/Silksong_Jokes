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
        readonly MethodInfo getState, isGameplay, nativeSwitch, collectibleFish;
        readonly PropertyInfo fsmVariables;
        static FishingMonsters current;
        readonly List<Entry> readyPool=new List<Entry>();
        Entry fallback;
        GameObject decidedFish;
        Transport transport;
        Coroutine preparation, flight;
        int last = -1;
        float prepareAfter;

        sealed class Entry
        {
            internal string Room, Name;
            internal bool Boss, Unavailable;
            internal SceneAsset<GameObject> Asset;
            internal GameObject Prefab;
        }
        sealed class Spawned
        {
            internal GameObject Actor;
            internal Entry Source;
        }
        sealed class Transport
        {
            internal Entry Source;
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
            Register(FishingEnemyCatalog.BossRows, true);
            fallback=entries.Find(x=>x.Name=="Bell Goomba");
            harmony.Patch(nativeSwitch, prefix: new HarmonyMethod(typeof(FishingMonsters).GetMethod("OnSwitch", Members)));
            current = this;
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
            if (!settings.FishingMonstersEnabled.Value || !InGame()) return;
            if(preparation!=null || transport!=null || Time.unscaledTime<prepareAfter)return;
            // Maintain small independently prepared pools, so a 0% / 100%
            // ratio and changes made in settings take effect on the next draw.
            for(int i=readyPool.Count-1;i>=0;i--)
            {
                var e=readyPool[i];
                if(e.Boss&&!settings.FishingBossesEnabled.Value)
                {readyPool.RemoveAt(i);Release(e);}
            }
            if(fallback!=null && fallback.Prefab==null && !fallback.Unavailable)
            { preparation=plugin.StartCoroutine(PrepareFallback());return; }
            Reap();
            if(living.Count>=MaxAlive)return;
            int normalTarget=Math.Min(6,settings.FishingMaxPerCatch.Value+1);
            int bossTarget=settings.FishingBossesEnabled.Value?Math.Min(2,entries.FindAll(x=>x.Boss&&!x.Unavailable).Count):0;
            bool wantBoss=readyPool.FindAll(x=>x.Boss).Count<bossTarget;
            if(!wantBoss && readyPool.FindAll(x=>!x.Boss).Count>=normalTarget)return;
            Entry candidate=null;int seen=0;
            foreach(var e in entries)
            {
                if(e.Unavailable||e.Boss!=wantBoss||readyPool.Contains(e))continue;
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
                try { handle=e.Asset.Load(); }
                catch(Exception ex) { e.Unavailable=true; plugin.Warn(ex.GetBaseException().Message); yield break; }
                yield return handle;
                Exception error;
                e.Prefab=e.Asset.Result(handle,out error);
                if(e.Prefab==null || e.Prefab.GetComponent(healthManager)==null)
                {
                    e.Unavailable=true;
                    plugin.Warn("Fishing monsters: unavailable "+e.Name+" "+error);
                    Release(e);
                    yield break;
                }
                if(!readyPool.Contains(e))readyPool.Add(e);
            }
            finally { preparation=null; prepareAfter=Time.unscaledTime+0.5f; }
        }

        static Vector3 GroupOffset(int i)
        {
            if(i==0)return Vector3.zero;
            int ring=(i+1)/2;
            return new Vector3((i%2==0?1f:-1f)*ring*0.9f,ring*0.65f,-i*0.01f);
        }

        Entry DrawReady(List<Transport> group)
        {
            int share=settings.FishingBossesEnabled.Value?settings.FishingBossPercent.Value:0;
            bool boss=FishingDrawPolicy.DrawBoss(random,share);
            var pool=readyPool.FindAll(x=>x.Prefab!=null&&!x.Unavailable&&x.Boss==boss);
            if(pool.Count==0)pool=entries.FindAll(x=>x.Prefab!=null&&!x.Unavailable&&x.Boss==boss);
            if(pool.Count==0)
            {
                // A newly enabled pool may still be loading; don't silently
                // draw a boss when the user set its share to zero.
                pool=readyPool.FindAll(x=>x.Prefab!=null&&!x.Unavailable&&(!x.Boss||share>0));
                if(pool.Count==0)return fallback!=null&&fallback.Prefab!=null?fallback:null;
            }
            var distinct=pool.FindAll(x=>!group.Exists(y=>y.Source==x));
            if(distinct.Count>0)pool=distinct;
            return pool[random.Next(pool.Count)];
        }

        void BeginTransport(GameObject fish)
        {
            Reap();
            if(transport!=null||living.Count>=MaxAlive||random.Next(100)>=settings.FishingMonsterChance.Value)return;
            int count=FishingDrawPolicy.DrawCount(random,settings.FishingMaxPerCatch.Value,MaxAlive-living.Count);
            var group=new List<Transport>();
            for(int i=0;i<count;i++)
            {
                var e=DrawReady(group);
                if(e==null)break;
                FishingFlightVisual visual=null;
                try
                {
                    try{visual=FishingFlightVisual.Create(e.Prefab,fish.transform.position+GroupOffset(i));}
                    catch(Exception ex)
                    {
                        if(e==fallback||fallback==null||fallback.Prefab==null)throw;
                        e.Unavailable=true;readyPool.Remove(e);Release(e);
                        plugin.Warn("Fishing monsters: missing sprite; using compact enemy: "+ex.GetBaseException().Message);
                        e=fallback;visual=FishingFlightVisual.Create(e.Prefab,fish.transform.position+GroupOffset(i));
                    }
                    var member=new Transport{Source=e,Visual=visual,Scene=SceneManager.GetActiveScene(),Index=i,Group=group};
                    Vector3 point;
                    bool found=TryFindBank(fish.transform.position,visual,out point,group,member);
                    if(!found&&fallback!=null&&fallback.Prefab!=null&&e!=fallback)
                    {
                        var compact=FishingFlightVisual.Create(fallback.Prefab,fish.transform.position+GroupOffset(i));
                        visual.Dispose();visual=compact;e=fallback;
                        member.Source=e;member.Visual=visual;
                        found=TryFindBank(fish.transform.position,visual,out point,group,member);
                    }
                    member.Target=point;member.HasTarget=found;
                    group.Add(member);
                }
                catch(Exception ex)
                {
                    if(visual!=null)visual.Dispose();
                    plugin.Warn("Fishing monsters: cannot prepare member "+i+": "+ex.GetBaseException().Message);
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
                enemy=UnityEngine.Object.Instantiate(t.Source.Prefab,stage.transform,false);
                enemy.SetActive(false);enemy.transform.SetParent(null,false);
                SceneManager.MoveGameObjectToScene(enemy,t.Scene);
                enemy.name="Jokes Fishing | "+t.Source.Name;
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
                var hp=enemy.GetComponent(healthManager);
                var ignore=healthManager.GetField("ignorePersistence",Members);
                if(ignore!=null && ignore.FieldType==typeof(bool))ignore.SetValue(hp,true);
                enemy.SetActive(true);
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
            e.Asset.Unload();e.Prefab=null;
        }
        void OnSceneChanged(Scene old,Scene next){decidedFish=null;CancelTransport();Reap();}
        void Reap()
        {
            for(int i=living.Count-1;i>=0;i--)
            {
                var old=living[i];if(old.Actor!=null && old.Actor.activeInHierarchy && old.Actor.scene==SceneManager.GetActiveScene())continue;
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
            foreach(var e in entries)e.Asset.Unload();
            living.Clear();
        }
    }
}

