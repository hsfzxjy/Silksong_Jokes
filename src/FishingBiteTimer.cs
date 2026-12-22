using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace JokesMod
{
    // Independent of monster fishing. Cap valid waiting/nibbling, not cast
    // travel, failed casts, empty pools, or the player's reeling time.
    internal sealed class FishingBiteTimer : IDisposable
    {
        const BindingFlags F=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        readonly Plugin plugin;
        readonly JokesSettings settings;
        readonly Harmony harmony=new Harmony("local.hsfzxjy.silksong.jokes.bite");
        readonly PropertyInfo name, owner, active, variables;
        readonly MethodInfo setState;
        readonly Dictionary<GameObject,Wait> waits=new Dictionary<GameObject,Wait>();
        static FishingBiteTimer current;
        sealed class Wait { internal object Fsm; internal float Started; }
        internal FishingBiteTimer(Plugin plugin,JokesSettings settings)
        {
            this.plugin=plugin;this.settings=settings;
            var fsm=Type.GetType("HutongGames.PlayMaker.Fsm, PlayMaker",true);
            var state=Type.GetType("HutongGames.PlayMaker.FsmState, PlayMaker",true);
            name=state.GetProperty("Name",F);owner=fsm.GetProperty("GameObject",F);
            active=fsm.GetProperty("ActiveStateName",F);variables=fsm.GetProperty("Variables",F);
            setState=fsm.GetMethod("SetState",new[]{typeof(string)});
            var transition=fsm.GetMethod("SwitchState",F,null,new[]{state},null);
            if(name==null||owner==null||active==null||setState==null||transition==null)throw new MissingMemberException("Linecaster FSM API");
            harmony.Patch(transition,prefix:new HarmonyMethod(typeof(FishingBiteTimer).GetMethod("OnTransition",BindingFlags.Static|BindingFlags.NonPublic)));
            current=this;
        }
        static void OnTransition(object __instance,object[] __args)
        {
            var m=current;
            if(m==null||m.settings.MaxBiteWait.Value<=0||__args.Length!=1||__args[0]==null)return;
            try
            {
                var n=(string)m.name.GetValue(__args[0],null);
                if(n!="Wait Start"&&n!="Wait For Reelbug")return;
                var go=m.owner.GetValue(__instance,null) as GameObject;
                if(go==null||!go.name.StartsWith("Linecaster Lure",StringComparison.Ordinal))return;
                if(n=="Wait Start"||!m.waits.ContainsKey(go))m.waits[go]=new Wait{Fsm=__instance,Started=Time.time};
            }
            catch(Exception e){m.plugin.Warn("Fishing bite timer: "+e.GetBaseException().Message);}
        }
        static bool IsWaiting(string n)
        {
            return n=="Wait Start"||n=="Wait For Reelbug"||n=="Nibble"||n=="Nibble Pull"||n=="Nibble Pause"||
                n=="False Nibble"||n=="False Nibble Pull"||n=="False Nibble Pause";
        }
        internal void Update()
        {
            int cap=settings.MaxBiteWait.Value;
            if(cap<=0){waits.Clear();return;}
            if(waits.Count==0)return;
            var finished=new List<GameObject>();
            var due=new List<KeyValuePair<GameObject,Wait>>();
            foreach(var pair in waits)
            {
                var go=pair.Key;
                try
                {
                    if(go==null||!go.activeInHierarchy||!IsWaiting((string)active.GetValue(pair.Value.Fsm,null)))
                    {finished.Add(go);continue;}
                    if(Time.time-pair.Value.Started<cap)continue;
                    finished.Add(go);due.Add(pair);
                }
                catch(Exception e){finished.Add(go);plugin.Warn("Fishing bite timer: "+e.GetBaseException().Message);}
            }
            foreach(var go in finished)waits.Remove(go);
            foreach(var item in due)
            {
                try
                {
                    var go=item.Key;var fsm=item.Value.Fsm;
                    if(go==null||!go.activeInHierarchy||!IsWaiting((string)active.GetValue(fsm,null)))continue;
                    var vars=variables.GetValue(fsm,null);
                    var heroVar=vars.GetType().GetMethod("GetFsmGameObject",new[]{typeof(string)}).Invoke(vars,new object[]{"Hero"});
                    var hero=heroVar.GetType().GetProperty("Value").GetValue(heroVar,null) as GameObject;
                    var maxVar=vars.GetType().GetMethod("GetFsmFloat",new[]{typeof(string)}).Invoke(vars,new object[]{"Max Distance From Hero"});
                    float max=(float)maxVar.GetType().GetProperty("Value").GetValue(maxVar,null);
                    if(hero==null||max<=0||Vector3.Distance(go.transform.position,hero.transform.position)>max)continue;
                    // Hooked is the original real bite and retains its feedback
                    // and timed attack/reeling input window.
                    setState.Invoke(fsm,new object[]{"Hooked"});
                    plugin.Report("Fishing bite capped at "+cap+"s.");
                }
                catch(Exception e){plugin.Warn("Fishing bite timer: "+e.GetBaseException().Message);}
            }
        }
        public void Dispose(){if(current==this)current=null;harmony.UnpatchSelf();waits.Clear();}
    }
}

