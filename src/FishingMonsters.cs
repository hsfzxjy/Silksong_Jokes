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
        const int MaxAlive = 3;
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
        Entry ready, fallback;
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
            internal bool Flying, HasTarget;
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
                Vector3 landing;
                if (m.TryFindBank(fish.transform.position,t.Visual,out landing))
                { t.Target=landing; t.HasTarget=true; }
                var recycle=m.getState.Invoke(__instance,new object[]{"Recycle"});
                if(recycle==null){m.CancelTransport();return true;}
                t.Flying=true;
                // HarmonyX on this Mono runtime does not reliably propagate
                // edits to __args. Explicitly invoke the real native transition,
                // which reenters this prefix only for Recycle, then skip Catch.
                m.nativeSwitch.Invoke(__instance,new[]{recycle});
                m.flight=m.plugin.StartCoroutine(m.Land(t));
                m.plugin.Report("Fishing monsters: native Recycle replaced "+name+" for "+t.Source.Name);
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
                else transport.Visual.Object.transform.position=transport.Fish.transform.position;
            }
            if (!settings.FishingMonstersEnabled.Value || !InGame()) return;
            if(ready!=null && ready.Boss && !settings.FishingBossesEnabled.Value){var previous=ready;ready=null;Release(previous);}
            if(preparation==null && fallback!=null && fallback.Prefab==null && !fallback.Unavailable)
            { preparation=plugin.StartCoroutine(PrepareFallback());return; }
            if (ready!=null || preparation!=null || transport!=null || Time.unscaledTime<prepareAfter) return;
            Reap();
            if (living.Count>=MaxAlive) return;
            Entry candidate=null;
            int seen=0;
            bool wantBoss=settings.FishingBossesEnabled.Value && random.Next(100)<8 && entries.Exists(x=>x.Boss && !x.Unavailable);
            for(int i=0;i<entries.Count;i++)
            {
                var e=entries[i];
                if (e.Unavailable || i==last || e.Boss!=wantBoss) continue;
                if (random.Next(++seen)==0) candidate=e;
            }
            if(candidate!=null) preparation=plugin.StartCoroutine(Prepare(candidate));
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
                ready=e;
            }
            finally { preparation=null; prepareAfter=Time.unscaledTime+0.5f; }
        }

        void BeginTransport(GameObject fish)
        {
            Reap();
            if (transport!=null || living.Count>=MaxAlive || random.Next(100)>=settings.FishingMonsterChance.Value) return;
            var e=ready ?? (fallback!=null && fallback.Prefab!=null ? fallback : null);
            if(e==null || (e.Boss && !settings.FishingBossesEnabled.Value))return;
            FishingFlightVisual visual=null;
            try
            {
                try { visual=FishingFlightVisual.Create(e.Prefab,fish.transform.position); }
                catch(Exception ex)
                {
                    if(e==fallback || fallback==null || fallback.Prefab==null)throw;
                    e.Unavailable=true;
                    plugin.Warn("Fishing monsters: sprite unavailable for "+e.Name+"; using a compact enemy. "+ex.GetBaseException().Message);
                    if(ready==e)ready=null;
                    Release(e);
                    e=fallback;
                    visual=FishingFlightVisual.Create(e.Prefab,fish.transform.position);
                }
                Vector3 point;
                bool found=TryFindBank(fish.transform.position,visual,out point);
                if(!found && fallback!=null && fallback.Prefab!=null && e!=fallback)
                {
                    var smaller=FishingFlightVisual.Create(fallback.Prefab,fish.transform.position);
                    visual.Dispose();
                    if(ready==e)ready=null;
                    Release(e);
                    e=fallback;visual=smaller;
                    found=TryFindBank(fish.transform.position,visual,out point);
                }
                var renderers=fish.GetComponentsInChildren<Renderer>(true);
                var hidden=new bool[renderers.Length];
                for(int i=0;i<renderers.Length;i++)
                {
                    hidden[i]=renderers[i].forceRenderingOff;
                    renderers[i].forceRenderingOff=true;
                }
                transport=new Transport{ Source=e,Fish=fish,Visual=visual,Scene=SceneManager.GetActiveScene(),
                    Target=point,HasTarget=found,Renderers=renderers,Hidden=hidden };
                if(ready==e)ready=null;
                plugin.Report("Fishing monsters: visual-only "+e.Name+" attached while reeling.");
            }
            catch(Exception ex)
            {
                if(visual!=null)visual.Dispose();
                e.Unavailable=true; ready=null; Release(e);
                plugin.Warn("Fishing monsters: cannot display "+e.Name+": "+ex.GetBaseException().Message);
            }
        }

        bool TryFindBank(Vector3 near, FishingFlightVisual visual, out Vector3 point)
        {
            var hero=heroInstance.GetValue(null,null) as Component;
            if(hero==null){point=default(Vector3);return false;}
            var p=hero.transform.position;
            float direction=near.x<p.x?-1f:1f;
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
                point=new Vector3(center.x,ground.point.y-visual.Bottom+0.04f,p.z-0.01f);
                return true;
            }
            point=default(Vector3);return false;
        }

        IEnumerator Land(Transport t)
        {
            // The old actor enters its standard Recycle path before another
            // frame is rendered; then the visual follows a ballistic arc.
            yield return null;
            RestoreFish(t);
            // Once a catch has been converted, it never becomes a fish again.
            // If there was no dry landing at the moment of reeling, retain the
            // inert sprite until the player reaches a suitable bank.
            float nextSearch=0f;
            while(!t.HasTarget)
            {
                if(t.Scene!=SceneManager.GetActiveScene() || t.Visual.Object==null)
                {
                    CancelTransport();yield break;
                }
                if(Time.unscaledTime>=nextSearch)
                {
                    nextSearch=Time.unscaledTime+0.15f;
                    Vector3 found;
                    if(TryFindBank(t.Visual.Object.transform.position,t.Visual,out found))
                    {t.Target=found;t.HasTarget=true;break;}
                }
                var hero=heroInstance.GetValue(null,null) as Component;
                if(hero!=null)t.Visual.Object.transform.position=Vector3.MoveTowards(t.Visual.Object.transform.position,hero.transform.position+Vector3.up*2f,5f*Time.deltaTime);
                yield return null;
            }
            var start=t.Visual.Object.transform.position;
            float duration=Mathf.Clamp(Vector3.Distance(start,t.Target)/12f,0.45f,1.15f);
            float elapsed=0f;
            try
            {
                while(elapsed<duration)
                {
                    if(t.Scene!=SceneManager.GetActiveScene() || t.Visual.Object==null)yield break;
                    elapsed+=Time.deltaTime;
                    float q=Mathf.Clamp01(elapsed/duration);
                    t.Visual.Object.transform.position=Vector3.Lerp(start,t.Target,q)+Vector3.up*(4f*q*(1f-q)*Mathf.Max(2f,duration*3f));
                    yield return null;
                }
                if(t.Scene!=SceneManager.GetActiveScene())yield break;
                t.Visual.Object.SetActive(false);
                SpawnActor(t);
            }
            finally
            {
                t.Visual.Dispose(); transport=null; flight=null;
                if(!living.Exists(x=>x.Source==t.Source))Release(t.Source);
            }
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
        void CancelTransport()
        {
            var t=transport;if(t==null)return;
            if(flight!=null){plugin.StopCoroutine(flight);flight=null;}
            RestoreFish(t);t.Visual.Dispose();transport=null;
            Release(t.Source);
        }
        void Release(Entry e)
        {
            if(e==null || e==fallback || e==ready || living.Exists(x=>x.Source==e) || (transport!=null && transport.Source==e))return;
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

