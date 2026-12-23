using System;
using System.Collections.Generic;
using JokesMod;

internal static class TestDoctorQuestReset
{
    public struct Completion { public bool HasBeenSeen, IsAccepted; public int CompletedCount; }
    public struct Collectable { public int Amount, IsSeenMask, AmountWhileHidden; }
    public struct Materium { public bool IsCollected, HasSeenInRelicBoard; }
    public sealed class PersistentRecord { public string SceneName, ID; public bool Value; }
    public sealed class PersistentList
    {
        public readonly Dictionary<string,PersistentRecord> Records = new Dictionary<string,PersistentRecord>();
        public bool TryGetValue(string scene,string id,out PersistentRecord value) { return Records.TryGetValue(scene+"/"+id,out value); }
        public void SetValue(PersistentRecord value) { Records[value.SceneName+"/"+value.ID]=value; }
        public bool Remove(string scene,string id) { return Records.Remove(scene+"/"+id); }
    }
    public sealed class FakeScene
    {
        public PersistentList PersistentBools { get; private set; }
        public FakeScene()
        {
            PersistentBools=new PersistentList();
            PersistentBools.SetValue(new PersistentRecord { SceneName="Dust_Shack",ID="Collectable Item Extractor Pins",Value=true });
            PersistentBools.SetValue(new PersistentRecord { SceneName="Dust_Shack",ID="Collectable Item Dustpilo",Value=true });
            PersistentBools.SetValue(new PersistentRecord { SceneName="Other",ID="Collectable Item Extractor Pins",Value=true });
        }
    }
    public class NamedList<T> where T : struct
    {
        public readonly Dictionary<string,T> Records = new Dictionary<string,T>();
        public T GetData(string name) { T value; return Records.TryGetValue(name,out value) ? value : new T(); }
        public void SetData(string name,T value) { Records[name] = value; }
    }
    public class FakeData
    {
        public bool MetBelltownDoctorDoor = true, MetBelltownDoctorDoorAct3 = true, MetBelltownDoctor = true,
            BelltownDoctorQuestOffered = true, BelltownDoctorFixOffered = true, BelltownDoctorMaggotSpoke = true,
            BelltownDoctorLifebloodSpoke = true, BelltownDoctorCuredCurse = true, DustTradersOfferedPins = true;
        public bool mapperCursedConvo = true, mapperMaggottedConvo = true, churchKeeperCursedConvo = true,
            HalfwayBartenderCursedConvo = true, BelltownShopkeepCursedConvo = true, BelltownGreetCursedConvo = true,
            BelltownCouriersTalkedCursed = true, BelltownHermitCursedConvo = true, ShamanRitualCursedConvo = true, LastDiveCursedConvo = true;
        public int BelltownDoctorConvo = 3;
        public bool unrelated = true;
        public NamedList<Completion> QuestCompletionData = new NamedList<Completion>();
        public NamedList<Collectable> Collectables = new NamedList<Collectable>();
        public NamedList<Materium> MateriumCollected = new NamedList<Materium>();
        public FakeData()
        {
            QuestCompletionData.Records["Doctor Curse Cure"] = new Completion { HasBeenSeen=true, IsAccepted=true, CompletedCount=1 };
            QuestCompletionData.Records["Other Quest"] = new Completion { HasBeenSeen=true, IsAccepted=true, CompletedCount=2 };
            Collectables.Records["Extractor Machine Pins"] = new Collectable { Amount=1, IsSeenMask=1, AmountWhileHidden=1 };
            Collectables.Records["Other Item"] = new Collectable { Amount=7 };
            MateriumCollected.Records["Extractor Machine Pins"] = new Materium { IsCollected=true, HasSeenInRelicBoard=true };
            MateriumCollected.Records["Other Item"] = new Materium { IsCollected=true };
        }
    }
    static void Check(bool ok,string name) { if(!ok)throw new Exception(name); }
    static void Main()
    {
        var d = new FakeData(); var scene=new FakeScene(); int invalidations = 0;
        DoctorQuestReset.ResetData(d,scene,delegate { invalidations++; });
        Check(!d.MetBelltownDoctorDoor && !d.MetBelltownDoctorDoorAct3 && !d.MetBelltownDoctor && !d.BelltownDoctorQuestOffered && !d.BelltownDoctorFixOffered && !d.BelltownDoctorMaggotSpoke && !d.BelltownDoctorLifebloodSpoke && !d.BelltownDoctorCuredCurse && !d.DustTradersOfferedPins && d.BelltownDoctorConvo==0,"doctor flags reset");
        foreach(string name in DoctorDialogueResetData.BooleanFields) Check(!(bool)typeof(FakeData).GetField(name).GetValue(d),"NPC dialogue reset: "+name);
        var q=d.QuestCompletionData.GetData("Doctor Curse Cure"); var p=d.Collectables.GetData("Extractor Machine Pins");
        Check(!q.IsAccepted&&!q.HasBeenSeen&&q.CompletedCount==0&&p.Amount==0&&p.IsSeenMask==0&&p.AmountWhileHidden==0,"doctor records reset");
        Check(d.unrelated && d.QuestCompletionData.GetData("Other Quest").CompletedCount==2 && d.Collectables.GetData("Other Item").Amount==7,"other records preserved");
        DoctorQuestReset.ResetData(d,scene,delegate { invalidations++; }); Check(invalidations==2,"reset repeatable");
        PersistentRecord saved;
        Check(!scene.PersistentBools.TryGetValue("Dust_Shack","Collectable Item Extractor Pins",out saved),"pins pickup cleared");
        Check(scene.PersistentBools.TryGetValue("Dust_Shack","Collectable Item Dustpilo",out saved)&&saved.Value &&
              scene.PersistentBools.TryGetValue("Other","Collectable Item Extractor Pins",out saved)&&saved.Value,"unrelated pickups preserved");
        Check(!d.MateriumCollected.GetData("Extractor Machine Pins").IsCollected&&d.MateriumCollected.GetData("Other Item").IsCollected,"materium scoped reset");
        d=new FakeData(); scene=new FakeScene(); bool failed=false;
        try { DoctorQuestReset.ResetData(d,scene,delegate { throw new InvalidOperationException("synthetic"); }); } catch(InvalidOperationException) { failed=true; }
        Check(failed && d.MetBelltownDoctorDoor && d.BelltownDoctorCuredCurse && d.DustTradersOfferedPins && d.BelltownDoctorConvo==3 && d.QuestCompletionData.GetData("Doctor Curse Cure").CompletedCount==1 && d.Collectables.GetData("Extractor Machine Pins").Amount==1,"rollback");
        foreach(string name in DoctorDialogueResetData.BooleanFields) Check((bool)typeof(FakeData).GetField(name).GetValue(d),"NPC dialogue rollback: "+name);
        Check(scene.PersistentBools.TryGetValue("Dust_Shack","Collectable Item Extractor Pins",out saved)&&saved.Value &&
              d.MateriumCollected.GetData("Extractor Machine Pins").IsCollected,"pickup and collection rollback");
        Console.WriteLine("Doctor quest reset PASS (targeted records, persistent pickup, unrelated state, idempotence, rollback)");
    }
}
