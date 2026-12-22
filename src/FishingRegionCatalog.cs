using System;

namespace JokesMod
{
    // MapZone values are taken from the native scene manager for Steam
    // 1.1.33404, not inferred from room names or translated labels.
    internal static class FishingRegionCatalog
    {
        internal static bool Allows(string name,bool regionOnly,int mapZone)
        {
            if(!regionOnly)return true;
            // Unknown/non-gameplay zones never fall back to the global pool.
            if(mapZone<2||mapZone>=64)return false;
            ulong mask;
            return FishingRegionData.Zones.TryGetValue(name,out mask) &&
                (mask&(1UL<<mapZone))!=0;
        }
    }
}
