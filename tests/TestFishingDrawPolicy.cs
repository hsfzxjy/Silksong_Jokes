using System;
using JokesMod;
class TestFishingDrawPolicy
{
    static void Main()
    {
        var r=new Random(417);
        int bosses=0, largest=0, multiple=0;
        for(int i=0;i<10000;i++)
        {
            if(FishingDrawPolicy.DrawBoss(r,0)||!FishingDrawPolicy.DrawBoss(r,100))throw new Exception("Ratio endpoints");
            if(FishingDrawPolicy.DrawBoss(r,30))bosses++;
            int n=FishingDrawPolicy.DrawCount(r,10,30);
            if(n<1||n>10)throw new Exception("Count cap");
            if(n>1)multiple++;
            largest=Math.Max(largest,n);
            if(FishingDrawPolicy.DrawCount(r,10,2)>2||FishingDrawPolicy.DrawCount(r,1,30)!=1||FishingDrawPolicy.DrawCount(r,5,0)!=0)throw new Exception("Remaining cap");
        }
        if(bosses<2800||bosses>3200||largest!=10||multiple==0)throw new Exception("Distribution");
        Console.WriteLine("Passed draw policy: 0/100 endpoints, 30% frequency, counts 1..10, remaining cap.");
    }
}

