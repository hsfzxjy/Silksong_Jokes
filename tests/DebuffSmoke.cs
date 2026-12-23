using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

// Run only in a separate BepInEx test profile with JOKES_DEBUFF_SMOKE=1.
// Load a new in-memory save object; never open a real save slot.
[BepInPlugin("local.jokes.debuff.smoke", "Jokes Debuff Smoke", "1.0.0")]
[BepInDependency("local.hsfzxjy.silksong.jokes")]
public sealed class DebuffSmoke : BaseUnityPlugin
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static string trace;
    static Type T(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
    static object Get(object obj, string name)
    {
        var type = obj.GetType(); var p = type.GetProperty(name, All);
        return p != null ? p.GetValue(obj, null) : type.GetField(name, All).GetValue(obj);
    }
    static void Set(object obj, string name, object value) { obj.GetType().GetField(name, All).SetValue(obj, value); }
    static object Call(object obj, string method, params object[] args)
    {
        return obj.GetType().GetMethod(method, All, null, args.Select(x => x.GetType()).ToArray(), null).Invoke(obj, args);
    }
    static object Instance(string type, string member = "SilentInstance")
    { return T(type).GetProperty(member, All).GetValue(null, null); }
    static void Note(string value) { File.AppendAllText(trace, value + Environment.NewLine); }
    static bool Block() { return false; }
    static bool BlockWrites(object[] __args)
    {
        foreach (var a in __args) if (a is Action<bool>) ((Action<bool>)a)(true);
        return false;
    }
    static bool EmptyRead(object[] __args)
    {
        foreach (var a in __args)
        {
            if (a is Action<byte[]>) ((Action<byte[]>)a)(null);
            if (a is Action<bool>) ((Action<bool>)a)(false);
        }
        return false;
    }
    void Awake()
    {
        if (Environment.GetEnvironmentVariable("JOKES_DEBUFF_SMOKE") != "1") return;
        trace = Environment.GetEnvironmentVariable("JOKES_DEBUFF_TRACE");
        var h = new Harmony("local.jokes.debuff.smoke.safety");
        var writes = new[]{"SaveGame","SaveGameWithAutoSave","SaveGameData","DoSaveRestorePoint","QueueSaveGame","QueueAutoSave","ClearSaveFile",
            "WriteSaveSlot","ClearSaveSlot","WriteSaveBackup","CreateSaveRestorePoint","PrepareForNewGame"};
        var reads = new[]{"ReadSaveSlot","LocalReadSaveSlot","IsSaveSlotInUse","LocalIsSaveSlotInUse"};
        foreach (var t in T("Platform").Assembly.GetTypes().Where(t => t == T("GameManager") || T("Platform").IsAssignableFrom(t)))
        {
            foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly).Where(m => !m.IsAbstract && m.ReturnType == typeof(void)))
            {
                if (writes.Contains(m.Name)) h.Patch(m, prefix:new HarmonyMethod(GetType().GetMethod("BlockWrites",All)));
                else if (reads.Contains(m.Name)) h.Patch(m, prefix:new HarmonyMethod(GetType().GetMethod("EmptyRead",All)));
            }
        }
        foreach(var m in T("AchievementHandler").GetMethods(All).Where(m => m.Name == "AwardAchievementToPlayer"))
            h.Patch(m,prefix:new HarmonyMethod(GetType().GetMethod("Block",All)));
        Note("Save read/write and achievement hooks installed.");
        Application.runInBackground = true;
        var runner = new GameObject("Jokes Debuff Fixture");
        DontDestroyOnLoad(runner);
        runner.AddComponent<DebuffSmokeRunner>().StartCoroutine(Run());
    }
    IEnumerator Run()
    {
        float until = Time.realtimeSinceStartup + 60;
        object gm = null;
        while(Time.realtimeSinceStartup < until)
        {
            gm = Instance("GameManager");
            if(gm != null && SceneManager.GetActiveScene().name == "Menu_Title") break;
            yield return null;
        }
        if(gm == null || SceneManager.GetActiveScene().name != "Menu_Title") { Note("FAIL title"); Application.Quit(2); yield break; }
        yield return new WaitForSecondsRealtime(2);
        var save = Activator.CreateInstance(T("SaveGameData"));
        var pd = Get(save,"playerData");
        Set(pd,"version",Application.version);
        Set(pd,"health",5);
        Set(pd,"CurrentCrestID","Hunter");
        // Select a native safe respawn point, not a user-recorded point.
        var map = (IDictionary)T("SceneTeleportMap").GetMethod("GetTeleportMap",All).Invoke(null,null);
        foreach (var room in new[]{"Bone_05_bellway","Belltown","Bone_05"})
        {
            if (!map.Contains(room)) continue;
            var points = (IList)Get(map[room],"RespawnPoints");
            if (points.Count == 0) continue;
            Set(pd,"respawnScene",room); Set(pd,"respawnMarkerName",points[0]);
            break;
        }
        Note("Synthetic fixture: " + Get(pd,"respawnScene")+" / "+Get(pd,"respawnMarkerName"));
        T("GameManager").GetMethod("LoadGameFromUI",All,null,new[]{typeof(int),T("SaveGameData")},null).Invoke(gm,new[]{(object)4,save});
        object hero = null;
        until = Time.realtimeSinceStartup + 90;
        bool released = false;
        while (Time.realtimeSinceStartup < until)
        {
            hero=Instance("HeroController");
            if(hero!=null && (bool)Call(gm,"IsGameplayScene"))
            {
                if((bool)Call(hero,"CanInput")) break;
                // A synthetic slot can be seated at a native bench without
                // physical input. Release only this isolated fixture once
                // the native scene is no longer loading/respawning.
                if(!released && Time.realtimeSinceStartup>until-80 &&
                   !(bool)Get(gm,"IsInSceneTransition") && !(bool)Get(gm,"RespawningHero"))
                {
                    Note("Releasing fixture bench input: transition="+Get(hero,"transitionState"));
                    Call(hero,"RegainControl");
                    Call(hero,"AcceptInput");
                    released=true;
                }
            }
            yield return null;
        }
        if(hero==null || !(bool)Call(hero,"CanInput")) { Note("FAIL gameplay"); Application.Quit(2); yield break; }
        var actualPd = Instance("PlayerData","instance");
        // The nonzero saved maximum triggers the native bench-rest animation
        // on loading; this synthetic fixture sets its masks after entry.
        Set(actualPd,"maxHealthBase",5);
        Set(actualPd,"maxHealth",5);
        Set(actualPd,"health",5);
        // Unlock the normal HUD for the synthetic first-game profile.
        Set(actualPd,"showHealthUI",true);
        Set(actualPd,"isFirstGame",false);
        Set(actualPd,"bindCutscenePlayed",true);
        T("EventRegister").GetMethod("SendEvent",All,null,new[]{typeof(string),typeof(GameObject)},null)
            .Invoke(null,new object[]{"SHOW HP",null});
        yield return new WaitForSecondsRealtime(3);
        var mod=Chainloader.PluginInfos["local.hsfzxjy.silksong.jokes"].Instance;
        if(Environment.GetEnvironmentVariable("JOKES_DOCTOR_REPLAY")=="1")
        {
            yield return DoctorReplay(gm,actualPd,mod);
            yield break;
        }
        var settings=Get(mod,"settings");
        var blue=(ConfigEntry<bool>)Get(settings,"BlueBlood");
        var salt=(ConfigEntry<bool>)Get(settings,"PersistentSalt");
        var curse=(ConfigEntry<bool>)Get(settings,"CursedMode");
        var frost=(ConfigEntry<bool>)Get(settings,"NoFrostDamage");
        string initialCrest = (string)Get(actualPd,"CurrentCrestID");
        int errors=0;
        Note("Gameplay fixture: "+SceneManager.GetActiveScene().name+" crest="+initialCrest);
        int health=(int)Get(actualPd,"health"), bonus=(int)Get(actualPd,"healthBlue");
        if(health<2) { Note("FAIL invalid fixture health="+health); Application.Quit(2); yield break; }
        blue.Value = true; salt.Value = true; curse.Value = true;
        yield return new WaitForSecondsRealtime(2);
        Set(hero,"saltAmount",0.6f);
        Call(hero,"ClearSaltHit"); Call(hero,"OnFootstep");
        float saltAfter=(float)Get(hero,"saltAmount");
        bool isBlue=(bool)Get(hero,"IsInLifebloodState");
        string crest=(string)Get(actualPd,"CurrentCrestID");
        Note("All on: blue="+isBlue+" crest="+crest+" salt="+saltAfter+" health="+Get(actualPd,"health"));
        if(!isBlue || crest!="Cursed" || Math.Abs(saltAfter-0.6f)>0.0001f ||
           (int)Get(actualPd,"health")!=health || (int)Get(actualPd,"healthBlue")!=bonus ||
           !(bool)Get(actualPd,"IsCurrentCrestTemp")) errors++;
        Call(hero,"TakeHealth",1);
        int damaged=(int)Get(actualPd,"health");
        Note("Native damage: "+health+" -> "+damaged);
        if(damaged!=health-1) errors++;
        salt.Value = false; Call(hero,"ClearSaltHit");
        float removed=(float)Get(hero,"saltAmount");
        Note("Salt off: salt="+removed);
        if(removed>=saltAfter)errors++;
        curse.Value=false; blue.Value=false;
        yield return new WaitForSecondsRealtime(2);
        Note("All off: blue="+Get(hero,"IsInLifebloodState")+" crest="+Get(actualPd,"CurrentCrestID"));
        if((bool)Get(hero,"IsInLifebloodState") || (string)Get(actualPd,"CurrentCrestID")!=initialCrest)errors++;
        // The actual reset runs only on the synthetic save, not on the title.
        Set(actualPd,"BelltownDoctorCuredCurse",true);
        Set(actualPd,"MetBelltownDoctor",true);
        var reset=mod.GetType().Assembly.GetType("JokesMod.DoctorQuestReset").GetMethod("TryReset",All);
        object[] result={null};
        bool ok=(bool)reset.Invoke(null,result);
        Note("Doctor reset="+ok+" result="+result[0]+" cured="+Get(actualPd,"BelltownDoctorCuredCurse"));
        if(!ok || (bool)Get(actualPd,"BelltownDoctorCuredCurse") || (bool)Get(actualPd,"MetBelltownDoctor"))errors++;
        // Enter the actual native clinic. Assert the old saved completion flag
        // cannot clear new toggles; then reproduce the two relevant original
        // FSM actions: equip Witch, then set the completed surgery flag.
        var transition=Activator.CreateInstance(T("GameManager+SceneLoadInfo"));
        Set(transition,"SceneName","Belltown_Room_doctor");
        Set(transition,"EntryGateName","left1");
        Call(gm,"BeginSceneTransition",transition);
        until=Time.realtimeSinceStartup+45;
        while(Time.realtimeSinceStartup<until)
        {
            hero=Instance("HeroController");
            if(hero!=null && SceneManager.GetActiveScene().name=="Belltown_Room_doctor" &&
               !(bool)Get(gm,"IsInSceneTransition") && (bool)Call(hero,"CanInput")) break;
            yield return null;
        }
        if(hero==null || SceneManager.GetActiveScene().name!="Belltown_Room_doctor" || !(bool)Call(hero,"CanInput"))
        { Note("FAIL clinic"); Application.Quit(2); yield break; }
        Set(actualPd,"hasDoubleJump",true);
        blue.Value=true; salt.Value=true; curse.Value=true; frost.Value=true;
        yield return new WaitForSecondsRealtime(2);
        Set(hero,"saltAmount",0.7f);
        // Observe the actual native HUD FSM and its jitter action, rather
        // than assuming cState alone implies visible mask motion.
        var fsmType=Type.GetType("PlayMakerFSM, PlayMaker",true);
        var masks = Resources.FindObjectsOfTypeAll(fsmType).Cast<Component>()
            .Where(x=>x!=null && x.gameObject.activeInHierarchy &&
                      (string)Get(x,"FsmName")=="health_display").ToArray();
        Note("Native HUD masks before refresh: "+string.Join(", ",masks.Select(x=>x.name+":"+Get(x,"ActiveStateName")).ToArray()));
        // Synthetic saves may be mid-appearance despite normal gameplay.
        // Put the five live masks in the native Idle state to model a HUD
        // that missed the frost edge; the next resisted tick must refresh it.
        foreach(var mask in masks.Where(x=>(string)Get(x,"ActiveStateName")!="Inactive"))
            Call(Get(mask,"Fsm"),"SetState","Idle");
        Call(hero,"TakeFrostDamage",1);
        yield return new WaitForSecondsRealtime(0.4f);
        Note("Native HUD masks after refresh: "+string.Join(", ",masks.Select(x=>x.name+":"+Get(x,"ActiveStateName")).ToArray()));
        int jitterCount=0;
        foreach(var mask in masks)
        {
            var native=Get(mask,"Fsm");
            var active=Get(native,"ActiveState");
            if(active==null)continue;
            var action=((Array)Get(active,"Actions")).Cast<object>().FirstOrDefault(x=>x.GetType().Name=="ObjectJitterLocal");
            if(action==null)continue;
            var target=Call(native,"GetOwnerDefaultTarget",Get(action,"gameObject")) as GameObject;
            if(target==null)continue;
            Vector3 before=target.transform.localPosition;
            yield return new WaitForSecondsRealtime(0.12f);
            Vector3 after=target.transform.localPosition;
            if(before!=after)jitterCount++;
            Note("Native HUD jitter "+mask.name+" "+Get(mask,"ActiveStateName")+" changed="+(before!=after)+" delta="+(after-before));
        }
        Note("Observed native jitter targets="+jitterCount);
        if(jitterCount<1)errors++;
        float frozen=(float)Get(hero,"frostAmount");
        int beforeFrost=(int)Get(actualPd,"health");
        Call(hero,"TakeFrostDamage",1);
        int afterFrost=(int)Get(actualPd,"health");
        Note("Frost on: amount="+frozen+" isFrosted="+Get(Get(hero,"cState"),"isFrosted")+
             " health="+beforeFrost+" -> "+afterFrost);
        if(frozen<0.99f || !(bool)Get(Get(hero,"cState"),"isFrosted") || beforeFrost!=afterFrost ||
           !(bool)Get(actualPd,"hasDoubleJump"))errors++;
        Call(hero,"TakeHealth",1);
        if((int)Get(actualPd,"health")!=afterFrost-1)errors++;
        var toolManager=T("ToolItemManager");
        var witch=toolManager.GetMethod("GetCrestByName",All,null,new[]{typeof(string)},null).Invoke(null,new object[]{"Witch"});
        toolManager.GetMethod("AutoEquip",All,null,new[]{T("ToolCrest"),typeof(bool),typeof(bool)},null)
            .Invoke(null,new[]{witch,(object)false,(object)false});
        // This is the native call made by PlayMaker SetPlayerDataBool.OnEnter.
        Call(gm,"SetPlayerDataBool","BelltownDoctorCuredCurse",true);
        yield return new WaitForSecondsRealtime(2);
        Note("Treated: toggles="+blue.Value+","+salt.Value+","+curse.Value+","+frost.Value+
             " blue="+Get(hero,"IsInLifebloodState")+" crest="+Get(actualPd,"CurrentCrestID")+
             " salt="+Get(hero,"saltAmount")+" frost="+Get(hero,"frostAmount"));
        if(blue.Value || salt.Value || curse.Value || frost.Value ||
           (bool)Get(hero,"IsInLifebloodState") || (string)Get(actualPd,"CurrentCrestID")!="Witch" ||
           (float)Get(hero,"saltAmount")!=0f || (float)Get(hero,"frostAmount")!=0f ||
           (bool)Get(Get(hero,"cState"),"isFrosted")) errors++;
        // A duplicate true or an already cured save must not clear an explicit
        // new toggle. A false -> true edge after reset must fire again.
        blue.Value=true; frost.Value=true;
        yield return new WaitForSecondsRealtime(1);
        Call(gm,"SetPlayerDataBool","BelltownDoctorCuredCurse",true);
        yield return new WaitForSecondsRealtime(1);
        if(!blue.Value || !frost.Value || !(bool)Get(hero,"IsInLifebloodState"))errors++;
        Call(gm,"SetPlayerDataBool","BelltownDoctorCuredCurse",false);
        Call(gm,"SetPlayerDataBool","BelltownDoctorCuredCurse",true);
        yield return new WaitForSecondsRealtime(1);
        if(blue.Value || frost.Value || (bool)Get(hero,"IsInLifebloodState") ||
           (float)Get(hero,"frostAmount")!=0f)errors++;
        Note("Treatment event rearmed after reset.");
        // One-shot UI command must enter the original pickup pipeline and
        // leave the native ninth-mask threshold untouched.
        Set(actualPd,"healthBlue",0);
        Set(gm,"queuedBlueHealth",0);
        Set(hero,"queuedLifeBloodState",false);
        Set(settings,"BlueGrantRequested",true);
        yield return new WaitForSecondsRealtime(1);
        int total=(int)Get(actualPd,"healthBlue")+(int)Get(gm,"QueuedBlueHealth");
        Note("Grant 8: total="+total+" blue="+Get(hero,"IsInLifebloodState")+
             " request="+Get(settings,"BlueGrantRequested")+" result="+Get(settings,"BlueGrantMessage"));
        if(total!=8 || (bool)Get(hero,"IsInLifebloodState") || (bool)Get(settings,"BlueGrantRequested"))errors++;
        Call(gm,"AddBlueHealthQueued");
        bool nativeNinth=(bool)Get(hero,"queuedLifeBloodState") || (bool)Get(hero,"IsInLifebloodState");
        Note("Native ninth triggered="+nativeNinth+" total="+((int)Get(actualPd,"healthBlue")+(int)Get(gm,"QueuedBlueHealth")));
        if(!nativeNinth)errors++;
        Note("Errors="+errors);
        Application.Quit(errors==0?0:3);
    }

    const string PinsScene="Dust_Shack", PinsPickup="Collectable Item Extractor Pins", PinsItem="Extractor Machine Pins", DoctorQuest="Doctor Curse Cure";

    static Component FindPins()
    {
        return Resources.FindObjectsOfTypeAll(T("CollectableItemPickup")).Cast<Component>()
            .FirstOrDefault(x=>x!=null && x.gameObject.scene.IsValid() &&
                x.gameObject.scene.name==PinsScene && x.name==PinsPickup);
    }

    static IEnumerator Warp(object gm,string scene,string gate)
    {
        var transition=Activator.CreateInstance(T("GameManager+SceneLoadInfo"));
        Set(transition,"SceneName",scene);
        Set(transition,"EntryGateName",gate);
        Call(gm,"BeginSceneTransition",transition);
        float until=Time.realtimeSinceStartup+40;
        while(Time.realtimeSinceStartup<until)
        {
            object hero=Instance("HeroController");
            if(hero!=null && SceneManager.GetActiveScene().name==scene &&
               !(bool)Get(gm,"IsInSceneTransition") && (bool)Call(hero,"CanInput")) break;
            yield return null;
        }
        yield return new WaitForSecondsRealtime(1);
    }

    static void BeginDoctorQuest(object quest)
    {
        T("FullQuestBase").GetMethod("BeginQuest",All,null,new[]{typeof(Action),typeof(bool)},null)
            .Invoke(quest,new object[]{null,false});
    }

    static IEnumerator DoctorReplay(object gm,object pd,BaseUnityPlugin mod)
    {
        int errors=0;
        Set(pd,"blackThreadWorld",true);
        var sceneData=Instance("SceneData","instance");
        object persistent=Get(sceneData,"PersistentBools");
        var get=persistent.GetType().GetMethods(All).First(x=>x.Name=="TryGetValue" && x.GetParameters().Length==3);
        var recordType=get.GetParameters()[2].ParameterType.GetElementType();
        var set=persistent.GetType().GetMethod("SetValue",All,null,new[]{recordType},null);
        var record=Activator.CreateInstance(recordType);
        Set(record,"SceneName",PinsScene); Set(record,"ID",PinsPickup); Set(record,"Value",true);
        set.Invoke(persistent,new[]{record});
        var quest=T("QuestManager").GetMethod("GetQuest",All,null,new[]{typeof(string)},null)
                  .Invoke(null,new object[]{DoctorQuest});
        BeginDoctorQuest(quest);
        var flags=(string[])mod.GetType().Assembly.GetType("JokesMod.DoctorDialogueResetData").GetField("BooleanFields",All).GetValue(null);
        foreach(string flag in flags)Set(pd,flag,true);
        // A previously picked-up corpse item is unavailable despite a fresh
        // active quest and zero inventory items.
        yield return Warp(gm,PinsScene,"left1");
        if(SceneManager.GetActiveScene().name!=PinsScene){Note("FAIL first Dust Shack entry");Application.Quit(2);yield break;}
        var old=FindPins();
        bool oldActive=old!=null&&old.gameObject.activeInHierarchy;
        Note("Act 3 old pickup active="+oldActive+" quest accepted="+Get(quest,"IsAccepted"));
        if(oldActive || !(bool)Get(quest,"IsAccepted"))errors++;
        yield return Warp(gm,"Belltown","right2");
        if(SceneManager.GetActiveScene().name!="Belltown"){Note("FAIL return to Bellhart");Application.Quit(2);yield break;}
        var reset=mod.GetType().Assembly.GetType("JokesMod.DoctorQuestReset").GetMethod("TryReset",All);
        object[] args={null};
        bool ok=(bool)reset.Invoke(null,args);
        object[] read={PinsScene,PinsPickup,null};
        bool remaining=(bool)get.Invoke(persistent,read);
        Note("Reset: "+ok+" persistent present="+remaining+" message="+args[0]);
        if(!ok||remaining||flags.Any(x=>(bool)Get(pd,x)))errors++;
        BeginDoctorQuest(quest);
        yield return Warp(gm,PinsScene,"left1");
        if(SceneManager.GetActiveScene().name!=PinsScene){Note("FAIL second Dust Shack entry");Application.Quit(2);yield break;}
        var fresh=FindPins();
        bool active=fresh!=null&&fresh.gameObject.activeInHierarchy;
        Note("Act 3 reset pickup active="+active+" quest accepted="+Get(quest,"IsAccepted"));
        if(!active)errors++;
        if(active)
        {
            Call(fresh,"DoPickupInstant");
            yield return new WaitForSecondsRealtime(1);
            var items=Get(pd,"Collectables");
            var data=Call(items,"GetData",PinsItem);
            int amount=(int)Get(data,"Amount");
            Note("Native pickup: Steel Spines amount="+amount+" quest completable="+Get(quest,"CanComplete"));
            if(amount!=1 || !(bool)Get(quest,"CanComplete"))errors++;
        }
        Note("Errors="+errors);
        Application.Quit(errors==0?0:3);
    }
}
public sealed class DebuffSmokeRunner : MonoBehaviour { }
