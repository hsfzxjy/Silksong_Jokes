using System;

namespace JokesMod
{
    internal static class FishingDrawPolicy
    {
        internal static bool DrawBoss(Random random,int percent) { return random.Next(100)<percent; }
        internal static int DrawCount(Random random,int maximum,int remaining)
        {
            int limit=Math.Min(maximum,remaining);
            return limit<=0?0:random.Next(1,limit+1);
        }
    }
}

