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
        while (Time.realtimeSinceStartup < until)
        {
            hero=Instance("HeroController");
            if(hero!=null && (bool)Call(gm,"IsGameplayScene") && (bool)Call(hero,"CanInput")) break;
            yield return null;
        }
        if(hero==null || !(bool)Call(hero,"CanInput")) { Note("FAIL gameplay"); Application.Quit(2); yield break; }
        var actualPd = Instance("PlayerData","instance");
        // The nonzero saved maximum triggers the native bench-rest animation
        // on loading; this synthetic fixture sets its masks after entry.
        Set(actualPd,"maxHealthBase",5);
        Set(actualPd,"maxHealth",5);
        Set(actualPd,"health",5);
        var mod=Chainloader.PluginInfos["local.hsfzxjy.silksong.jokes"].Instance;
        var settings=Get(mod,"settings");
        var blue=(ConfigEntry<bool>)Get(settings,"BlueBlood");
        var salt=(ConfigEntry<bool>)Get(settings,"PersistentSalt");
        var curse=(ConfigEntry<bool>)Get(settings,"CursedMode");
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
        Note("Errors="+errors);
        Application.Quit(errors==0?0:3);
    }
}
public sealed class DebuffSmokeRunner : MonoBehaviour { }
