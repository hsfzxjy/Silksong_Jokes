using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using BepInEx.Bootstrap;

namespace JokesMod
{
    // Integrate the published Architect adapters without copying their code or
    // mutating its cached prefabs. All battle logic starts after landing.
    internal sealed class ArchitectBoss
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        readonly object descriptor;
        readonly Type type;
        readonly MethodInfo nativeFix;
        readonly string nativeGroup;
        internal bool IsRegistryBacked {get{return descriptor!=null;}}
        readonly List<object> configured=new List<object>();
        private ArchitectBoss(object descriptor) { this.descriptor=descriptor;type=descriptor.GetType(); }
        private ArchitectBoss(MethodInfo nativeFix,string nativeGroup){this.nativeFix=nativeFix;this.nativeGroup=nativeGroup;}
        internal static ArchitectBoss FindNative(string method,string configGroup)
        {
            var local=typeof(LocalBossFixes).GetMethod(method,Flags,null,new[]{typeof(GameObject)},null);
            if(local!=null){LocalBossFixes.RegisterSupport(method);return new ArchitectBoss(local,null);}
            if(!Chainloader.PluginInfos.ContainsKey("com.cometcake575.architect"))return null;
            var t=Type.GetType("Architect.Behaviour.Fixers.EnemyFixers, Architect",false);
            var m=t==null?null:t.GetMethod(method,Flags,null,new[]{typeof(GameObject)},null);
            return m==null?null:new ArchitectBoss(m,configGroup);
        }
        internal static ArchitectBoss Find(string id)
        {
            if(string.IsNullOrEmpty(id)||!Chainloader.PluginInfos.ContainsKey("com.cometcake575.architect"))return null;
            var t=Type.GetType("Architect.Objects.Placeable.PlaceableObject, Architect",false);
            var registry=t==null?null:t.GetField("RegisteredObjects",Flags).GetValue(null) as IDictionary;
            if(registry==null||!registry.Contains(id))return null;
            return new ArchitectBoss(registry[id]);
        }
        internal GameObject Prefab {get { return type.GetField("Prefab",Flags).GetValue(descriptor) as GameObject; }}
        internal bool ResourcesReady { get {return nativeFix==null||nativeFix.DeclaringType!=typeof(LocalBossFixes)||LocalBossFixes.SupportReady(nativeFix.Name);} }
        internal IEnumerator LoadResources()
        { if(nativeFix!=null&&nativeFix.DeclaringType==typeof(LocalBossFixes))yield return LocalBossFixes.LoadSupport(nativeFix.Name); }
        internal IEnumerator Load()
        {
            var ready=Type.GetType("Architect.Content.Preloads.PreloadManager, Architect",true).GetField("HasPreloaded",Flags);
            float deadline=Time.realtimeSinceStartup+90f;
            while(!(bool)ready.GetValue(null))
            {
                if(Time.realtimeSinceStartup>=deadline)yield break;
                yield return null;
            }
            yield return (IEnumerator)type.GetMethod("EnsureLoaded",Flags).Invoke(descriptor,null);
        }
        internal void PreActivate(GameObject actor)
        {
            IEnumerable config;
            if(descriptor!=null)
            {
                var fix=type.GetField("PostSpawnAction",Flags).GetValue(descriptor) as Action<GameObject>;
                if(fix!=null)fix(actor);
                config=(IEnumerable)type.GetField("ConfigGroup",Flags).GetValue(descriptor);
            }
            else
            {
                nativeFix.Invoke(null,new object[]{actor});
                if(string.IsNullOrEmpty(nativeGroup))config=new object[0];
                else {
                    var group=Type.GetType("Architect.Objects.Groups.ConfigGroup, Architect",true);
                    config=(IEnumerable)group.GetField(nativeGroup,Flags).GetValue(null);
                }
            }
            // Reproduce the adapter configuration's default pre/post ordering;
            // no Architect placements or save records are created.
            configured.Clear();
            foreach(var cfg in config)
            {
                var value=cfg.GetType().GetMethod("GetDefaultValue",Flags).Invoke(cfg,null);
                if(value!=null)configured.Add(value);
            }
            configured.Sort((a,b)=>Priority(a).CompareTo(Priority(b)));
            Apply(actor,true);
            foreach(var b in actor.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if(b==null)continue;
                var baseType=b.GetType();
                while(baseType!=null)
                {
                    if(baseType.Name.StartsWith("PersistentItem")||baseType.Name=="PersistentBoolItem"||baseType.Name=="PersistentIntItem")
                    { b.enabled=false;UnityEngine.Object.Destroy(b);break; }
                    baseType=baseType.BaseType;
                }
            }
        }
        internal void PostActivate(GameObject actor)
        {
            try{Apply(actor,false);}finally{configured.Clear();}
        }
        static int Priority(object cfg) {return (int)cfg.GetType().GetMethod("GetPriority",Flags).Invoke(cfg,null);}
        void Apply(GameObject actor, bool before)
        {
            foreach(var cfg in configured)
            {
                var t=cfg.GetType();
                if((Priority(cfg)<0)!=before)continue;
                var id=(string)t.GetMethod("GetTypeId",Flags).Invoke(cfg,null);
                if(id=="enemy_stay_dead"||id=="boss_title")continue;
                t.GetMethod("Setup",Flags).Invoke(cfg,new object[]{actor,null});
            }
        }
    }
}
