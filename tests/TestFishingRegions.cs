using System;
using System.Collections.Generic;
using JokesMod;

class TestFishingRegions
{
    static void Assert(bool condition,string message)
    {
        if(!condition)throw new Exception(message);
    }
    static void Main()
    {
        var names=new HashSet<string>();
        for(int i=0;i<FishingEnemyCatalog.Rows.GetLength(0);i++)
            names.Add(FishingEnemyCatalog.Rows[i,2]);
        foreach(var s in FishingBossCatalog.Verified)names.Add(s);
        Assert(names.SetEquals(FishingRegionData.Zones.Keys),"Every retained encounter needs a region, no extra entries");
        foreach(var kv in FishingRegionData.Zones)
        {
            Assert(kv.Value!=0,"Missing regions: "+kv.Key);
            Assert((kv.Value&3UL)==0,"Non-gameplay zone assigned: "+kv.Key);
            for(int zone=0;zone<=45;zone++)
            {
                bool expected=zone>=2&&(kv.Value&(1UL<<zone))!=0;
                Assert(FishingRegionCatalog.Allows(kv.Key,true,zone)==expected,"Regional predicate: "+kv.Key);
                Assert(FishingRegionCatalog.Allows(kv.Key,false,zone),"Disabled switch must not restrict: "+kv.Key);
            }
        }
        Assert(!FishingRegionCatalog.Allows("Unknown",true,14),"Unknown candidate must not leak");
        Assert(FishingRegionCatalog.Allows("Unknown",false,0),"Disabled switch preserves global behavior");
        Assert(FishingRegionCatalog.Allows("Bay Pirate Cannon",true,43),"Fort cannon enemy belongs to Fort");
        Assert(!FishingRegionCatalog.Allows("Bay Pirate Cannon",true,2),"Fort enemy must not appear at Bone Bottom");
        Assert(FishingRegionCatalog.Allows("Plasmidia",true,42),"Plasmidia belongs to Kelp Forest");
        Assert(!FishingRegionCatalog.Allows("Plasmidia",true,15),"Plasmidia must not appear in Deep Docks");
        Assert(!FishingRegionCatalog.Allows("Bell Goomba",true,42),"Global fallback must not cross into Kelp Forest");
        Console.WriteLine("Passed regional filtering for "+names.Count+" encounters, region-only toggle and fallback exclusion.");
    }
}
