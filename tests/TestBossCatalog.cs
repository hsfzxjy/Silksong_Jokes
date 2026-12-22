using System;
using System.Collections.Generic;
using JokesMod;
class TestBossCatalog
{
    static void Main()
    {
        var names=new HashSet<string>();
        var ids=new HashSet<string>();
        for(int i=0;i<FishingBossCatalog.Rows.GetLength(0);i++)
        {
            string name=FishingBossCatalog.Rows[i,0],id=FishingBossCatalog.Rows[i,1];
            if(!names.Add(name))throw new Exception("Duplicate boss "+name);
            if(id.Length>0&&!ids.Add(id))throw new Exception("Duplicate adapter ID "+id);
        }
        if(names.Count!=46||names.Contains("Bone Hunter Throw")||names.Contains("Bone Hunter Fly Chief")||names.Contains("Grand Mother Silk")||names.Contains("Bell Eater")||names.Contains("Father of the Flame"))
            throw new Exception("Incorrect boss target roster");
        var experiments=new HashSet<string>();
        for(int i=0;i<FishingBossCatalog.SceneAdapters.GetLength(0);i++)
        {
            string name=FishingBossCatalog.SceneAdapters[i,0];
            if(!names.Contains(name)||!experiments.Add(name))throw new Exception("Invalid experimental entry "+name);
        }
        var verified=new HashSet<string>();
        foreach(var name in FishingBossCatalog.Verified)
        {
            if(!names.Contains(name)||!verified.Add(name))throw new Exception("Invalid verified roster: "+name);
        }
        if(!verified.SetEquals(names))throw new Exception("Every retained boss must be verified");
        var pairs=new HashSet<string>();
        for(int i=0;i<FishingBossCatalog.Pairs.GetLength(0);i++)
        {
            string name=FishingBossCatalog.Pairs[i,0];
            if(!names.Contains(name)||!pairs.Add(name))throw new Exception("Invalid pair: "+name);
            if(FishingBossCatalog.Pairs[i,1].Length==0||FishingBossCatalog.Pairs[i,2].Length==0)throw new Exception("Pair requires both native actor adapters");
        }
        bool hasThrow=false,hasChief=false;
        for(int i=0;i<FishingEnemyCatalog.Rows.GetLength(0);i++)
        {
            string name=FishingEnemyCatalog.Rows[i,2];
            hasThrow|=name=="Bone Hunter Throw";hasChief|=name=="Bone Hunter Fly Chief";
            if(names.Contains(name))throw new Exception("Normal roster contains boss "+name);
        }
        if(!hasThrow||!hasChief)throw new Exception("Previously working elites lost");
        Console.WriteLine("Passed boss roster: 46 unique encounters, all adapters verified, elites remain ordinary.");
    }
}
