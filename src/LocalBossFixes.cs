using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace JokesMod
{
    // Pale Stag's own attack FSM depends on a set of fixed world teleport
    // markers. Build a private set from the target room rather than borrowing
    // the original arena, modifying the player's camera, or driving attacks.
    internal static class LocalBossFixes
    {
        const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
        static readonly int Terrain=1<<8;
        static readonly string[] NylethSupport={"Spike Balls","Spike Balls P1","Wall Spike L","Wall Spike R","Pt FloorAntic 2","Pt FloorBreak2"};
        static readonly string[] LostLaceSupport={"Abyss Wave","Black Thread Attack (deprecated)","Lost_Lace_Cross_Slash","Mid_Fight_Lace_reappear_antic","Mid_Fight_Cocoon_break","Abyss_Cocoon_Silk","still water_glows","Slam Tendrils"};
        static readonly string[] PlasmidiaSupport={"RapidShot Control","Blue Angel Bubble","Angel_Lense_Grab","Angel_Lense_Grab B","Angel_Lense_Grab C","Angel_Main_Body_AttackRoar","Heatseeker Cluster Guide","Angel_lense_grab_catch","blue_angel_bg_roar","blue_angel_ascending_light","blue_angel_descending_light"};
        static readonly Dictionary<string,SceneAsset<GameObject>> assets=new Dictionary<string,SceneAsset<GameObject>>();
        static readonly Dictionary<string,GameObject> loaded=new Dictionary<string,GameObject>();
        internal static void RegisterSupport(string method)
        {
            if(method=="PrepareNyleth")foreach(var child in NylethSupport)Register("Shellwood_11b_Memory",child);
            if(method=="PrepareLostLace")foreach(var child in LostLaceSupport)Register("Abyss_Cocoon",child,"Boss Control");
            if(method=="PrepareVoltvyrm")
                foreach(var child in new[]{"Bolts","Zap Clusters"})Register("Coral_29",child);
            if(method=="PreparePlasmalax")foreach(var child in new[]{"Vine Sets","Heatseeker Cluster Guide","Boss Drop Boulders"})Register("Bay_Island_Basement_boss",child);
            if(method=="PrepareGurr")foreach(var child in new[]{"Barb Traps","Barb Traps - Add After Intro","Spike Traps"})Register("Bone_East_18b",child);
            if(method=="PreparePlasmidia")foreach(var child in PlasmidiaSupport)Register("Bay_Cave_10",child);
            if(method=="PrepareAbersham")
                foreach(var child in new[]{"Bay Gull Small Summoner","nest"})Register("Bay_Island_Pillars",child);
        }
        static void Register(string room,string name,string parent="Boss Scene")
        {
            var key=room+"/"+name;
            if(!assets.ContainsKey(key))assets.Add(key,SceneAsset<GameObject>.FromScene(room,parent+"/"+name));
        }
        internal static IEnumerator LoadSupport(string method)
        {
            string room=method=="PrepareVoltvyrm"?"Coral_29":method=="PrepareAbersham"?"Bay_Island_Pillars":method=="PreparePlasmidia"?"Bay_Cave_10":method=="PrepareGurr"?"Bone_East_18b":method=="PreparePlasmalax"?"Bay_Island_Basement_boss":method=="PrepareLostLace"?"Abyss_Cocoon":method=="PrepareNyleth"?"Shellwood_11b_Memory":null;
            if(room==null)yield break;
            foreach(var pair in assets)
            {
                if(!pair.Key.StartsWith(room+"/")||loaded.ContainsKey(pair.Key))continue;
                var handle=pair.Value.Load();yield return handle;
                Exception failure;var result=pair.Value.Result(handle,out failure);
                if(result!=null)loaded[pair.Key]=result;
            }
        }
        internal static bool SupportReady(string method)
        {
            string room=method=="PrepareVoltvyrm"?"Coral_29":method=="PrepareAbersham"?"Bay_Island_Pillars":method=="PreparePlasmidia"?"Bay_Cave_10":method=="PrepareGurr"?"Bone_East_18b":method=="PreparePlasmalax"?"Bay_Island_Basement_boss":method=="PrepareLostLace"?"Abyss_Cocoon":method=="PrepareNyleth"?"Shellwood_11b_Memory":null;
            if(room==null)return true;
            foreach(var key in assets.Keys)if(key.StartsWith(room+"/")&&!loaded.ContainsKey(key))return false;
            return true;
        }
        internal static void UnloadSupport()
        {
            foreach(var pair in assets)pair.Value.Unload();
            assets.Clear();loaded.Clear();
        }
        static GameObject CloneLocal(string room,string name,GameObject root,Vector3 offset)
        {
            GameObject source;
            if(!loaded.TryGetValue(room+"/"+name,out source))throw new InvalidOperationException("Missing native support "+name);
            var obj=UnityEngine.Object.Instantiate(source,root.transform,false);
            obj.name=name;obj.transform.position=source.transform.position+offset;
            FishingBossIsolation.Apply(obj);
            return obj;
        }
        static Component FindControl(GameObject actor)
        {
            var type=Type.GetType("PlayMakerFSM, PlayMaker",true);
            foreach(var c in actor.GetComponents(type))
                if((string)type.GetProperty("FsmName",F).GetValue(c,null)=="Control")return c;
            throw new InvalidOperationException("No native Control FSM");
        }
        static GameObject Marker(GameObject root,string name,Vector3 pos)
        {
            var o=new GameObject(name);o.transform.SetParent(root.transform);o.transform.position=pos;return o;
        }
        static void SetFloat(object vars,string name,float value)
        {
            var v=vars.GetType().GetMethod("FindFsmFloat",F,null,new[]{typeof(string)},null).Invoke(vars,new object[]{name});
            if(v!=null)v.GetType().GetProperty("Value",F).SetValue(v,value,null);
        }
        static void FilterInit(Component control,Func<string,string,bool> shouldDisable)
        {
            var type=control.GetType();
            foreach(var state in (Array)type.GetProperty("FsmStates",F).GetValue(control,null))
            {
                var name=(string)state.GetType().GetProperty("Name",F).GetValue(state,null);
                foreach(var action in (Array)state.GetType().GetProperty("Actions",F).GetValue(state,null))
                {
                    var t=action.GetType();if(!shouldDisable(name,t.Name))continue;
                    t.GetProperty("Enabled",F).SetValue(action,false,null);
                }
            }
        }
        internal static void PrepareVoltvyrm(GameObject actor)
        {
            var control=FindControl(actor);
            var vars=control.GetType().GetProperty("FsmVariables",F).GetValue(control,null);
            var p=actor.transform.position;
            var root=new GameObject("Jokes Voltvyrm arena");root.SetActive(false);
            try
            {
                var offset=p-new Vector3(105.24f,-27.66f,0.0075f);
                var bolts=CloneLocal("Coral_29","Bolts",root,offset);
                var clouds=CloneLocal("Coral_29","Zap Clusters",root,offset);
                SetObject(vars,"Boss Scene",root);SetObject(vars,"Bolts",bolts);SetObject(vars,"Zap Clusters",clouds);
                for(int i=1;i<=6;i++){var bolt=bolts.transform.Find("Bolt "+i);if(bolt!=null)SetObject(vars,"Bolt "+i,bolt.gameObject);}
                SetObject(vars,"Point L",Marker(root,"Point L",p+new Vector3(-5,0,0)));
                SetObject(vars,"Point M",Marker(root,"Point M",p));
                SetObject(vars,"Point R",Marker(root,"Point R",p+new Vector3(5,0,0)));
                foreach(var name in new[]{"CamLock B","CamLock Pre","Break Effects","Collectable Item Pickup","Rocks Active","Rocks Inactive","Tendrils","boss_eggshell","broken_nest","coral_zap_gate","Audio Zap Boss Distant Call"})
                    SetObject(vars,name,Marker(root,name,p));
                FilterInit(control,(state,action)=>
                    (state=="Init"&&(action=="GetParent"||action=="FindNamedChild"||action=="FindAlertRange"||action=="SetParent"))||
                    ((state=="Dormant"||state=="Ready"||state=="Intro Pause"||state=="Intro Antic")&&(action=="CheckAlertRange"||action=="CheckAlertRangeByName"))||
                    action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister"||
                    (state=="Open Arena"));
                var lifetime=actor.AddComponent<PortableBossLifetime>();lifetime.Root=root;lifetime.Control=control;lifetime.State="Dormant";lifetime.Event="ALERT";lifetime.RepeatState="Ready";
                root.SetActive(true);
            }
            catch{UnityEngine.Object.Destroy(root);throw;}
        }
        internal static void PrepareAbersham(GameObject actor)
        {
            var c=FindControl(actor);
            var vars=c.GetType().GetProperty("FsmVariables",F).GetValue(c,null);
            var p=actor.transform.position;var root=new GameObject("Jokes Abersham arena");root.SetActive(false);
            try
            {
                var offset=p-new Vector3(109.85f,175.11f,0);
                var nest=CloneLocal("Bay_Island_Pillars","nest",root,offset);
                var summoner=CloneLocal("Bay_Island_Pillars","Bay Gull Small Summoner",root,offset);
                SetObject(vars,"Boss Scene",root);SetObject(vars,"nest",nest);SetObject(vars,"Bay Gull Small Summoner",summoner);
                SetObject(vars,"Arena Centre",Marker(root,"Arena Centre",p));
                SetObject(vars,"Nest Return Point L",Marker(root,"Nest Return Point L",p+new Vector3(-8,5,0)));
                SetObject(vars,"Nest Return Point R",Marker(root,"Nest Return Point R",p+new Vector3(8,5,0)));
                SetObject(vars,"Nest Return Point M",Marker(root,"Nest Return Point M",p+new Vector3(0,7,0)));
                SetObject(vars,"CamLock Boss",Marker(root,"CamLock Boss",p));
                SetFloat(vars,"Constrain Hero X Min",p.x-14);SetFloat(vars,"Constrain Hero X Max",p.x+14);
                SetFloat(vars,"Nest Y",p.y-2);SetFloat(vars,"Hero Chase Limit Y",p.y-30);SetFloat(vars,"Stomp Cancel Y",p.y-8);
                FilterInit(c,(state,action)=>(state=="Init"&&(action=="GetParent"||action=="FindNamedChild"))||
                    action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister");
                var lifetime=actor.AddComponent<PortableBossLifetime>();lifetime.Root=root;lifetime.Control=c;lifetime.State="Rest";lifetime.Event="WAKE";
                root.SetActive(true);
            }
            catch{UnityEngine.Object.Destroy(root);throw;}
        }

        internal static void PrepareGreatConchflies(GameObject actor)
        {
            var control=FindControl(actor);var p=actor.transform.position;
            // Original drilling bounds are world-space values. Recenter the
            // encounter and constrain the individual native drillers locally.
            var a=actor.transform.Find("Driller A");var b=actor.transform.Find("Driller B");
            if(a==null||b==null)throw new InvalidOperationException("Missing native driller pair");
            actor.transform.position+=p-(a.position+b.position)*.5f;
            var type=Type.GetType("PlayMakerFSM, PlayMaker",true);
            foreach(var name in new[]{"CamLocks","Gates","Start Region","Restart Region","Tension Region","Wall Mask","Audio Tension"})
            {
                var old=actor.transform.Find(name);
                if(old!=null){old.name="Inactive "+name;old.gameObject.SetActive(false);}
                Marker(actor,name,p);
            }
            // The original completion branch is based on the saved
            // campaign, not this new fishing encounter. Start at its fresh
            // Ready state after binding the same named native children.
            var vars=type.GetProperty("FsmVariables",F).GetValue(control,null);
            foreach(Transform child in actor.transform)SetObject(vars,child.name,child.gameObject);
            SetObject(vars,"Self",actor);
            var nativeFsm=type.GetProperty("Fsm",F).GetValue(control,null);
            nativeFsm.GetType().GetProperty("StartState",F).SetValue(nativeFsm,"Ready",null);
            FilterInit(control,(state,action)=>
                (state=="State"&&action.StartsWith("PlayerData",StringComparison.Ordinal))||
                (state=="Arena Start"&&(action=="PlayerDataBoolTest"||action=="CallMethodProper"))||
                action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister");
            foreach(var name in new[]{"Driller A","Driller B","Coral Conch Driller Giant Mourn"})
            {
                var child=actor.transform.Find(name);if(child==null)continue;
                foreach(var f in child.GetComponents(type))
                {
                    if(!Equals(type.GetProperty("FsmName",F).GetValue(f,null),"Control"))continue;
                    var v=type.GetProperty("FsmVariables",F).GetValue(f,null);
                    SetFloat(v,"Drill Floor Y",p.y-1.5f);SetFloat(v,"Drill Roof Y",p.y+4f);
                    SetFloat(v,"Drill Wall L",p.x-7f);SetFloat(v,"Drill Wall R",p.x+7f);
                    SetFloat(v,"xPos Min",p.x-9f);SetFloat(v,"xPos Max",p.x+9f);
                    SetFloat(v,"yPos Min",p.y-3f);SetFloat(v,"yPos Max",p.y+7f);
                    FilterInit(f,(state,action)=>action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister");
                }
            }
            var life=actor.AddComponent<PortableBossLifetime>();life.Control=control;
            life.WakeStates=new[]{"Ready","Arena Start"};
            life.WakeEvents=new[]{"ENTER","UNENCOUNTERED"};
            foreach(var f in actor.GetComponents(type))
            {
                if(!Equals(type.GetProperty("FsmName",F).GetValue(f,null),"Boss AI"))continue;
                var brain=actor.AddComponent<PortableBossLifetime>();
                brain.Control=f;brain.State="Dormant";brain.Event="START";
            }
        }

        internal static void PrepareCogworkDancers(GameObject actor) { PrepareDancers(actor,false); }
        internal static void PrepareCloverDancers(GameObject actor) { PrepareDancers(actor,true); }
        static void PrepareDancers(GameObject actor,bool clover)
        {
            var control=FindControl(actor);
            var centre=actor.transform.Find("Centre");
            if(centre==null)throw new InvalidOperationException("Native dance markers missing");
            var target=actor.transform.position;
            actor.transform.position+=target-centre.position;
            var vars=control.GetType().GetProperty("FsmVariables",F).GetValue(control,null);
            var support=new GameObject("Jokes dancer scene");
            try
            {
                support.transform.position=target;
                SetObject(vars,"Boss Scene",support);
                foreach(Transform child in actor.transform)SetObject(vars,child.name,child.gameObject);
                foreach(var name in new[]{"BG Fader","Start Range","central_spotlight","pendulum_pivot","CamLock B","Battle Gates","Death Chunks 1","Death Chunks 2"})
                    if(actor.transform.Find(name)==null)SetObject(vars,name,Marker(support,name,target));
                FilterInit(control,(state,action)=>
                    (state=="Init"&&(action=="FindNamedChild"||action=="GetParent"||action=="GetGuidReferenceHolderGameObject"))||
                    (state=="Encountered?"&&(action=="PlayerDataBoolTest"||action=="GetPersistentBool"))||
                    action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister");
                var type=control.GetType();
                foreach(var fsm in actor.GetComponents(Type.GetType("PlayMakerFSM, PlayMaker",true)))
                {
                    if((string)type.GetProperty("FsmName",F).GetValue(fsm,null)=="Music Control")
                        FilterInit(fsm,(state,action)=>action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot");
                }
                var life=actor.AddComponent<PortableBossLifetime>();
                life.Root=support;life.Control=control;life.State="Dormant";life.Event=clover?"BATTLE START":"ENTER";
            }
            catch{UnityEngine.Object.Destroy(support);throw;}
        }

        internal static void PrepareGurr(GameObject actor)
        {
            var c=FindControl(actor);
            var vars=c.GetType().GetProperty("FsmVariables",F).GetValue(c,null);
            var p=actor.transform.position;
            var root=new GameObject("Jokes Gurr arena");root.SetActive(false);
            try
            {
                var origin=p-new Vector3(0,-2.51f,0);
                root.transform.position=origin;
                actor.transform.SetParent(root.transform,true);
                SetObject(vars,"Boss Scene",root);
                foreach(var name in new[]{"Barb Traps","Barb Traps - Add After Intro","Spike Traps"})
                {
                    var obj=CloneLocal("Bone_East_18b",name,root,Vector3.zero);
                    // All three original sets sit at the source arena origin.
                    obj.transform.localPosition=Vector3.zero;
                    SetObject(vars,name,obj);
                    foreach(var child in obj.GetComponentsInChildren<Transform>(true))
                        if(child.name.StartsWith("Intro Barb",StringComparison.Ordinal))SetObject(vars,child.name,child.gameObject);
                }
                FilterInit(c,(state,action)=>action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister");
                var lifetime=actor.AddComponent<PortableBossLifetime>();lifetime.Root=root;lifetime.Control=c;lifetime.State="Hiding";lifetime.Event="START";
                root.SetActive(true);
            }
            catch {actor.transform.SetParent(null,true);UnityEngine.Object.Destroy(root);throw;}
        }

        internal static void PreparePlasmalax(GameObject actor)
        {
            var head=actor.transform.Find("Sorting Group/Head");
            if(head==null)throw new InvalidOperationException("Missing original Plasmalax head");
            var c=FindControl(head.gameObject);
            var p=actor.transform.position;
            actor.transform.position+=p-head.position;
            var body=actor.transform.position;
            var root=new GameObject("Jokes Plasmalax arena");root.SetActive(false);
            try
            {
                var offset=body-new Vector3(320f,-3f,.334418f);
                var objs=new Dictionary<string,GameObject>();
                foreach(var name in new[]{"Vine Sets","Heatseeker Cluster Guide","Boss Drop Boulders"})
                {
                    var clone=CloneLocal("Bay_Island_Basement_boss",name,root,offset);
                    foreach(var child in clone.GetComponentsInChildren<Transform>(true))if(!objs.ContainsKey(child.name))objs.Add(child.name,child.gameObject);
                }
                foreach(var child in actor.GetComponentsInChildren<Transform>(true))if(!objs.ContainsKey(child.name))objs.Add(child.name,child.gameObject);
                foreach(var name in new[]{"CamLock Arena Pre Boss","CamLock Boss","CamLock BossRoar","CamLock Pre"})objs[name]=Marker(root,name,p);
                objs["Boss Scene"]=root;objs["Blue Whale"]=actor;objs["Boss"]=actor;objs["Self"]=head.gameObject;
                var type=c.GetType();
                foreach(var f in actor.GetComponentsInChildren(type,true))
                {
                    var vars=type.GetProperty("FsmVariables",F).GetValue(f,null);
                    foreach(var kv in objs)SetObject(vars,kv.Key,kv.Value);
                    SetFloat(vars,"Deep Y",body.y-18);
                    SetFloat(vars,"Submerged Y",body.y-12);
                    SetFloat(vars,"Emerge Y",body.y);SetFloat(vars,"Emerge Y Back",body.y);
                    SetFloat(vars,"Emerge Max X",p.x+9);SetFloat(vars,"Emerge Min X",p.x-9);
                    SetFloat(vars,"Wall Pos L",p.x-16);SetFloat(vars,"Wall Pos R",p.x+16);
                    FilterInit(f,(state,action)=>(state=="Init"&&(action=="GetParent"||action=="FindNamedChild"||action=="SetParent"))||
                        action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister");
                }
                var life=actor.AddComponent<PortableBossLifetime>();life.Root=root;life.Control=c;life.State="Dormant";life.Event="BOSS START";
                root.SetActive(true);
            }
            catch{UnityEngine.Object.Destroy(root);throw;}
        }

        internal static void PreparePlasmidia(GameObject actor)
        {
            var c=FindControl(actor);var vars=c.GetType().GetProperty("FsmVariables",F).GetValue(c,null);
            var p=actor.transform.position;var root=new GameObject("Jokes Plasmidia arena");root.SetActive(false);
            try
            {
                var offset=p-new Vector3(35f,17.28f,.008f);
                var objs=new Dictionary<string,GameObject>();
                foreach(var name in PlasmidiaSupport)objs.Add(name,CloneLocal("Bay_Cave_10",name,root,offset));
                foreach(var name in new[]{"Room States","CamLock Intro Roar","Cliff Break Effects","Drop Plat Control","GradeMarker Battle","Standard","BG Darkener","Roar Point Creature","Lens Grab Crt"})
                    objs.Add(name,Marker(root,name,p));
                var points=Marker(root,"Valid Emerge Points",p);
                for(int i=-2;i<=2;i++)
                {
                    var pos=p+new Vector3(i*4.0f,0,0);
                    var mark=Marker(points,"Emerge Point "+i,pos);
                }
                objs.Add("Valid Emerge Points",points);
                objs.Add("Emerge Point",points.transform.GetChild(2).gameObject);
                objs.Add("Angel",actor);
                objs.Add("Blue Angel",actor);
                objs.Add("Battle Scene",root);
                objs.Add("Boss Scene",root);
                var type=Type.GetType("PlayMakerFSM, PlayMaker",true);
                foreach(var f in actor.GetComponentsInChildren(type,true))
                {
                    var fv=type.GetProperty("FsmVariables",F).GetValue(f,null);
                    foreach(var pair in objs)SetObject(fv,pair.Key,pair.Value);
                    var name=(string)type.GetProperty("FsmName",F).GetValue(f,null);
                    if(name=="Control")
                    {
                        SetFloat(fv,"Tele X Min",p.x-10);SetFloat(fv,"Tele X Max",p.x+10);
                        SetFloat(fv,"Tele Y Min",p.y-1);SetFloat(fv,"Tele Y Max",p.y+3);
                        FilterInit(f,(state,action)=>(state=="Init"&&(action=="GetParent"||action=="FindNamedChild"||action=="SetSendKilledToObject"||action=="SetFsmGameObject"||action=="SetPosition2d"))||
                            action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister");
                    }
                    if(name=="Ambient Heatseekers")
                    {
                        SetFloat(fv,"Spawn X Min",p.x-11);SetFloat(fv,"Spawn X Max",p.x+11);
                        SetFloat(fv,"Spawn Y Min",p.y-4);SetFloat(fv,"Spawn Y Max",p.y+5);
                        FilterInit(f,(state,action)=>state=="Init"&&(action=="GetParent"||action=="FindNamedChild"));
                    }
                }
                foreach(var obj in objs.Values)
                {
                    if(obj==actor||obj==root)continue;
                    foreach(var f in obj.GetComponentsInChildren(type,true))
                    {
                        var fv=type.GetProperty("FsmVariables",F).GetValue(f,null);
                        foreach(var pair in objs)SetObject(fv,pair.Key,pair.Value);
                        SetFloat(fv,"Pos Min X",p.x-10);SetFloat(fv,"Pos Max X",p.x+10);
                        SetFloat(fv,"Pos Min Y",p.y+1);SetFloat(fv,"Pos Max Y",p.y+5);
                    }
                }
                var life=actor.AddComponent<PortableBossLifetime>();life.Root=root;life.Control=c;life.State="Dormant";life.Event="ENTER";
                root.SetActive(true);
            }
            catch{UnityEngine.Object.Destroy(root);throw;}
        }

        internal static void PrepareNyleth(GameObject actor)
        {
            var c=FindControl(actor);
            var p=actor.transform.position;
            var root=new GameObject("Jokes Nyleth arena");root.SetActive(false);
            try
            {
                var offset=p-new Vector3(10.04f,95.7f,.006f);
                var objs=new Dictionary<string,GameObject>();
                foreach(var name in NylethSupport)
                {
                    var clone=CloneLocal("Shellwood_11b_Memory",name,root,offset);
                    foreach(var child in clone.GetComponentsInChildren<Transform>(true))
                        if(!objs.ContainsKey(child.name))objs.Add(child.name,child.gameObject);
                }
                foreach(var child in actor.GetComponentsInChildren<Transform>(true))
                    if(!objs.ContainsKey(child.name))objs.Add(child.name,child.gameObject);
                objs["Boss Scene"]=root;objs["Self"]=actor;
                objs["Flower Queen Boss"]=actor;
                objs["Wall Spikes L"]=objs["Wall Spike L"];objs["Wall Spikes R"]=objs["Wall Spike R"];
                foreach(var name in new[]{"CamLock P1","CamLock P2","Respawn Plat","Terrain Phase 1","Terrain Phase 2"})
                    objs[name]=Marker(root,name,p);
                var type=c.GetType();
                foreach(var f in actor.GetComponentsInChildren(type,true))
                {
                    var vars=type.GetProperty("FsmVariables",F).GetValue(f,null);
                    foreach(var kv in objs)SetObject(vars,kv.Key,kv.Value);
                    SetFloat(vars,"Phase1 Y",p.y);
                    SetFloat(vars,"X Min",p.x);SetFloat(vars,"X Max",p.x+10);
                    SetFloat(vars,"Y Min",p.y-2.5f);SetFloat(vars,"Y Max",p.y+4f);
                    FilterInit(f,(state,action)=>
                        (state=="Init"&&(action=="GetParent"||action=="FindNamedChild"))||
                        (state=="Start"&&action=="SetPosition")||
                        (state=="Crawl Down"&&action=="SetPosition2d")||
                        action=="SendEventToRegister"||action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot");
                }
                foreach(var kv in objs)
                {
                    if(kv.Value==actor||kv.Value==root||kv.Value.transform.IsChildOf(actor.transform))continue;
                    foreach(var f in kv.Value.GetComponents(type))
                    {
                        var vars=type.GetProperty("FsmVariables",F).GetValue(f,null);
                        foreach(var pair in objs)SetObject(vars,pair.Key,pair.Value);
                    }
                }
                var life=actor.AddComponent<PortableBossLifetime>();life.Root=root;life.Control=c;life.State="Dormant";life.Event="START";
                root.SetActive(true);
            }
            catch{UnityEngine.Object.Destroy(root);throw;}
        }

        internal static void PrepareLostLace(GameObject actor)
        {
            var c=FindControl(actor);
            var p=actor.transform.position;
            var root=new GameObject("Jokes Lost Lace arena");root.SetActive(false);
            try
            {
                var offset=p-new Vector3(38f,7.07f,.006f);
                var objs=new Dictionary<string,GameObject>();
                foreach(var name in LostLaceSupport)
                {
                    var clone=CloneLocal("Abyss_Cocoon",name,root,offset);
                    foreach(var child in clone.GetComponentsInChildren<Transform>(true))
                        if(!objs.ContainsKey(child.name))objs.Add(child.name,child.gameObject);
                }
                objs["Black Thread Attack"]=objs["Black Thread Attack (deprecated)"];
                objs["Boss Scene"]=root;objs["Self"]=actor;
                objs["Arena Centre"]=Marker(root,"Arena Centre",p);
                objs["Arena L"]=Marker(root,"Arena L",p+new Vector3(-12,0,0));
                objs["Arena R"]=Marker(root,"Arena R",p+new Vector3(12,0,0));
                objs["CamLock Midfight Reemerge"]=Marker(root,"CamLock Midfight Reemerge",p);
                objs["Silk Audio Point"]=Marker(root,"Silk Audio Point",p);
                foreach(var child in actor.GetComponentsInChildren<Transform>(true))
                    if(!objs.ContainsKey(child.name))objs.Add(child.name,child.gameObject);
                var type=c.GetType();
                foreach(var f in actor.GetComponentsInChildren(type,true))
                {
                    var vars=type.GetProperty("FsmVariables",F).GetValue(f,null);
                    foreach(var kv in objs)SetObject(vars,kv.Key,kv.Value);
                    SetFloat(vars,"Land Y",p.y-.67f);
                    SetFloat(vars,"Dive In Splash Y",p.y+.43f);
                    SetFloat(vars,"Tele X Max",p.x+12);SetFloat(vars,"Tele X Min",p.x-12);
                    SetFloat(vars,"Tele Arena Max",p.x+12);
                    SetFloat(vars,"Wallcling Min Y",p.y+5);
                    FilterInit(f,(state,action)=>
                        (state=="Init"&&(action=="GetParent"||action=="FindNamedChild"||action=="SetParent"))||
                        (state=="Dormant"&&(action=="SetPosition2D"||action=="SetPosition2d"))||
                        action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot"||action=="SendEventToRegister");
                }
                foreach(var kv in objs)
                {
                    if(kv.Value==actor||kv.Value==root||kv.Value.transform.IsChildOf(actor.transform))continue;
                    foreach(var f in kv.Value.GetComponents(type))
                    {
                        var vars=type.GetProperty("FsmVariables",F).GetValue(f,null);
                        foreach(var pair in objs)SetObject(vars,pair.Key,pair.Value);
                        FilterInit(f,(state,action)=>action=="SendEventToRegister"||action=="ApplyMusicCue"||action=="TransitionToAudioSnapshot");
                    }
                }
                var life=actor.AddComponent<PortableBossLifetime>();life.Root=root;life.Control=c;life.State="Dormant";life.Event="START";
                root.SetActive(true);
            }
            catch{UnityEngine.Object.Destroy(root);throw;}
        }

        internal static void PreparePaleStag(GameObject actor)
        {
            var type=Type.GetType("PlayMakerFSM, PlayMaker",true);
            Component control=null;
            foreach(var c in actor.GetComponents(type))
                if((string)type.GetProperty("FsmName",F).GetValue(c,null)=="Control"){control=c;break;}
            if(control==null)throw new InvalidOperationException("Pale Stag has no native Control FSM");
            var root=new GameObject("Jokes Pale Stag arena");
            try {
            var lifetime=actor.AddComponent<PortableBossLifetime>();lifetime.Root=root;
            var points=new GameObject("Tele Points");points.transform.SetParent(root.transform);
            var p=actor.transform.position;root.transform.position=p;
            int n=0;
            for(int i=-5;i<=5;i++)
            {
                float x=p.x+i*2.25f;
                var ground=Physics2D.Raycast(new Vector2(x,p.y+5),Vector2.down,12f,Terrain);
                if(!ground.collider||ground.normal.y<.6f)continue;
                var pos=new Vector3(x,ground.point.y+1.2f,p.z);
                if(Physics2D.OverlapBox((Vector2)pos,new Vector2(1.6f,2.2f),0f,Terrain))continue;
                var marker=new GameObject("Telepoint "+n++);marker.transform.SetParent(points.transform);marker.transform.position=pos;
            }
            if(n<2)throw new InvalidOperationException("No usable local Pale Stag teleport area");
            var vars=type.GetProperty("FsmVariables",F).GetValue(control,null);
            SetObject(vars,"Boss Scene",root);SetObject(vars,"Tele Points",points);
            foreach(var name in new[]{"CamLock B","CamLock Roar","Song Region Boss","Song Region Full","Lilypad Plat","Pt Cast Lilypad","Telepoint Lilypad","Gates"})
            {
                // Pure anchors without room-control components; native actor
                // never has to touch a story gate or camera from another room.
                var marker=new GameObject(name);marker.transform.SetParent(root.transform);marker.transform.position=p;
                SetObject(vars,name,marker);
            }
            var states=(Array)type.GetProperty("FsmStates",F).GetValue(control,null);
            foreach(var state in states)
            {
                var name=(string)state.GetType().GetProperty("Name",F).GetValue(state,null);
                foreach(var action in (Array)state.GetType().GetProperty("Actions",F).GetValue(state,null))
                {
                    var t=action.GetType();
                    bool skip=name=="Init"&&(t.Name=="GetParent"||t.Name=="FindNamedChild"||t.Name=="WaitForHeroInPosition");
                    skip|=t.Name=="ApplyMusicCue"||t.Name=="TransitionToAudioSnapshot"||t.Name=="SendEventToRegister";
                    if(skip)
                    {
                        t.GetProperty("Enabled",F).SetValue(action,false,null);
                        continue;
                    }
                    if(t.Name=="CheckXPosition"&&(name=="P1 Ptn Choice"||name=="P2 Ptn Choice"||name=="Pick X Offset"))
                    {
                        foreach(var field in t.GetFields(F))
                        {
                            if(field.FieldType.Name!="FsmFloat"||!field.Name.ToLowerInvariant().Contains("x"))continue;
                            var v=field.GetValue(action);
                            if(v==null)continue;
                            var use=v.GetType().GetProperty("UseVariable",F);
                            var value=v.GetType().GetProperty("Value",F);
                            if(use!=null&&value!=null&&!(bool)use.GetValue(v,null))
                            {
                                float old=(float)value.GetValue(v,null);
                                if(old>10&&old<60)value.SetValue(v,old+(p.x-31.1f),null);
                            }
                        }
                    }
                }
            }
            lifetime.Control=control;
            lifetime.State="Rest";
            lifetime.Event="WAKE";
            } catch {UnityEngine.Object.Destroy(root);throw;}
        }
        static void SetObject(object vars,string name,GameObject value)
        {
            var v=vars.GetType().GetMethod("FindFsmGameObject",F,null,new[]{typeof(string)},null).Invoke(vars,new object[]{name});
            if(v!=null)v.GetType().GetProperty("Value",F).SetValue(v,value,null);
        }
    }

    internal sealed class PortableBossLifetime : MonoBehaviour
    {
        internal GameObject Root;
        internal Component Control;
        internal string State,Event,RepeatState;
        internal string[] WakeStates,WakeEvents;
        IEnumerator Start()
        {
            if(Control==null||(string.IsNullOrEmpty(State)&&WakeStates==null))yield break;
            float deadline=Time.unscaledTime+5f;
            var t=Control.GetType();
            var state=t.GetProperty("ActiveStateName");
            var send=t.GetMethod("SendEvent",new[]{typeof(string)});
            bool woke=false;string previous=null;var sent=new HashSet<string>();
            while(Control!=null && (RepeatState!=null||Time.unscaledTime<deadline))
            {
                var now=(string)state.GetValue(Control,null);
                if(WakeStates!=null)
                {
                    for(int i=0;i<WakeStates.Length;i++)if(now==WakeStates[i]&&sent.Add(now))send.Invoke(Control,new object[]{WakeEvents[i]});
                    if(sent.Count==WakeStates.Length)yield break;
                }
                if((!woke&&now==State)||(RepeatState!=null&&now==RepeatState&&previous!=now))
                {
                    send.Invoke(Control,new object[]{Event});woke=true;
                    if(RepeatState==null)yield break;
                }
                previous=now;
                yield return new WaitForSeconds(.08f);
            }
        }
        void OnDestroy(){if(Root!=null)Destroy(Root);}
    }
}
