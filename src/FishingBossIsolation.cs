using System;
using System.Reflection;
using UnityEngine;

namespace JokesMod
{
    // The campaign records boss deaths independently of actual HealthManager
    // persistence. A detached fishing encounter must not mark the real boss
    // defeated or send its original arena's completion events.
    internal static class FishingBossIsolation
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        static FieldInfo Field(Type type,string name)
        {
            while(type!=null)
            {
                var f=type.GetField(name,Flags|BindingFlags.DeclaredOnly);
                if(f!=null)return f;
                type=type.BaseType;
            }
            return null;
        }
        static void Clear(object obj,string name)
        {
            var f=Field(obj.GetType(),name);
            if(f!=null)f.SetValue(obj,f.FieldType==typeof(string)?"":null);
        }
        static void ClearExternal(GameObject root,object obj,string name)
        {
            var f=Field(obj.GetType(),name);
            if(f==null)return;
            var target=f.GetValue(obj) as GameObject;
            if(target!=null && target!=root && !target.transform.IsChildOf(root.transform))f.SetValue(obj,null);
        }
        internal static void Apply(GameObject actor)
        {
            foreach(var b in actor.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if(b==null)continue;
                var type=b.GetType();
                if(type.Name=="DeactivateIfPlayerdataTrue"||type.Name=="DeactivateIfPlayerdataFalse")
                {b.enabled=false;UnityEngine.Object.Destroy(b);continue;}
                if(type.Name=="HealthManager")
                {
                    ClearExternal(actor,b,"battleScene");
                    ClearExternal(actor,b,"sendKilledToObject");
                    Clear(b,"sendKilledToName");
                }
                if(Field(type,"setPlayerDataBool")!=null && Field(type,"awardAchievement")!=null)
                {
                    Clear(b,"setPlayerDataBool");Clear(b,"awardAchievement");Clear(b,"sendEventRegister");
                }
                if(type.Name!="PlayMakerFSM")continue;
                var states=type.GetProperty("FsmStates",Flags);
                if(states==null)continue;
                var allStates=states.GetValue(b,null) as Array;
                if(allStates==null)continue;
                foreach(var state in allStates)
                {
                    if(state==null)continue;
                    var st=state.GetType();
                    var name=(string)st.GetProperty("Name",Flags).GetValue(state,null);
                    var allActions=st.GetProperty("Actions",Flags).GetValue(state,null) as Array;
                    if(allActions==null)continue;
                    foreach(var action in allActions)
                    {
                        if(action==null)continue;
                        var at=action.GetType();
                        bool campaign=at.Name.StartsWith("SetPlayerData",StringComparison.Ordinal)||at.Name=="AwardAchievement";
                        bool completion=at.Name=="SendEventToRegister" &&
                            (name.StartsWith("Death",StringComparison.OrdinalIgnoreCase)||name.StartsWith("Final Death",StringComparison.OrdinalIgnoreCase));
                        if(!campaign&&!completion)continue;
                        var enabled=at.GetProperty("Enabled",Flags);
                        if(enabled!=null&&enabled.CanWrite)enabled.SetValue(action,false,null);
                    }
                }
            }
        }
    }
}
