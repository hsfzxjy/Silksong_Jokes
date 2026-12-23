using System;
using System.Collections.Generic;
using JokesMod;

internal static class TestDoctorQuestReset
{
    public struct Completion { public bool HasBeenSeen, IsAccepted; public int CompletedCount; }
    public struct Collectable { public int Amount, IsSeenMask, AmountWhileHidden; }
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
        public int BelltownDoctorConvo = 3;
        public bool unrelated = true;
        public NamedList<Completion> QuestCompletionData = new NamedList<Completion>();
        public NamedList<Collectable> Collectables = new NamedList<Collectable>();
        public FakeData()
        {
            QuestCompletionData.Records["Doctor Curse Cure"] = new Completion { HasBeenSeen=true, IsAccepted=true, CompletedCount=1 };
            QuestCompletionData.Records["Other Quest"] = new Completion { HasBeenSeen=true, IsAccepted=true, CompletedCount=2 };
            Collectables.Records["Extractor Machine Pins"] = new Collectable { Amount=1, IsSeenMask=1, AmountWhileHidden=1 };
            Collectables.Records["Other Item"] = new Collectable { Amount=7 };
        }
    }
    static void Check(bool ok,string name) { if(!ok)throw new Exception(name); }
    static void Main()
    {
        var d = new FakeData(); int invalidations = 0;
        DoctorQuestReset.ResetData(d,delegate { invalidations++; });
        Check(!d.MetBelltownDoctorDoor && !d.MetBelltownDoctorDoorAct3 && !d.MetBelltownDoctor && !d.BelltownDoctorQuestOffered && !d.BelltownDoctorFixOffered && !d.BelltownDoctorMaggotSpoke && !d.BelltownDoctorLifebloodSpoke && !d.BelltownDoctorCuredCurse && !d.DustTradersOfferedPins && d.BelltownDoctorConvo==0,"doctor flags reset");
        var q=d.QuestCompletionData.GetData("Doctor Curse Cure"); var p=d.Collectables.GetData("Extractor Machine Pins");
        Check(!q.IsAccepted&&!q.HasBeenSeen&&q.CompletedCount==0&&p.Amount==0&&p.IsSeenMask==0&&p.AmountWhileHidden==0,"doctor records reset");
        Check(d.unrelated && d.QuestCompletionData.GetData("Other Quest").CompletedCount==2 && d.Collectables.GetData("Other Item").Amount==7,"other records preserved");
        DoctorQuestReset.ResetData(d,delegate { invalidations++; }); Check(invalidations==2,"reset repeatable");
        d=new FakeData(); bool failed=false;
        try { DoctorQuestReset.ResetData(d,delegate { throw new InvalidOperationException("synthetic"); }); } catch(InvalidOperationException) { failed=true; }
        Check(failed && d.MetBelltownDoctorDoor && d.BelltownDoctorCuredCurse && d.DustTradersOfferedPins && d.BelltownDoctorConvo==3 && d.QuestCompletionData.GetData("Doctor Curse Cure").CompletedCount==1 && d.Collectables.GetData("Extractor Machine Pins").Amount==1,"rollback");
        Console.WriteLine("Doctor quest reset PASS (targeted records, unrelated state, idempotence, rollback)");
    }
}
