using System;

namespace JokesMod
{
    internal static class FishingDrawPolicy
    {
        internal static bool DrawBoss(Random random,int percent) { return random.Next(100)<percent; }
        internal static bool[] PlanSlots(Random random,int count,int bossPercent)
        {
            var result=new bool[count];
            for(int i=0;i<count;i++)result[i]=DrawBoss(random,bossPercent);
            return result;
        }
        internal static int RunLength(bool[] slots,int index)
        {
            int end=index+1;
            while(end<slots.Length&&slots[end]==slots[index])end++;
            return end-index;
        }
        internal static int DrawCount(Random random,int maximum,int remaining)
        {
            int limit=Math.Min(maximum,remaining);
            return limit<=0?0:random.Next(1,limit+1);
        }
    }
}

