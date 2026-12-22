namespace JokesMod
{
    // Target roster; a nonempty ID names the independent Architect object,
    // not a claim that the installed Architect version actually registers it.
    internal static class FishingBossCatalog
    {
        internal static readonly string[,] Rows = {
            { "Moss Mother", "moss_mother" },
            { "Bell Beast", "bell_beast_boss" },
            { "Lace", "lace_1" },
            { "Savage Beastfly", "savage_beastfly" },
            { "Great Conchfly", "" },
            { "Raging Conchfly", "raging_conchfly" },
            { "Skull Tyrant", "skull_tyrant" },
            { "Last Judge", "last_judge" },
            { "Widow", "widow" },
            { "Phantom", "phantom" },
            { "Moorwing", "moorwing" },
            { "Broodmother", "broodmother" },
            { "Father of the Flame", "" },
            { "Summoned Saviour", "summoned_saviour" },
            { "Voltvyrm", "" },
            { "Bell Eater", "" },
            { "Disgraced Chef Lugoli", "disgraced_chef" },
            { "Watcher at the Edge", "watcher" },
            { "Shakra", "shakra_boss" },
            { "Trobbio", "trobbio" },
            { "Tormented Trobbio", "tormented_trobbio" },
            { "Sister Splinter", "sister_splinter" },
            { "Pale Stag", "" },
            { "Pinstress", "pinstress_boss" },
            { "Second Sentinel", "second_sentinel_boss" },
            { "Crawfather", "crawfather" },
            { "The Unravelled", "the_unravelled" },
            { "Lost Garmond", "lost_garmond" },
            { "Lost Lace", "" },
            { "Nyleth", "" },
            { "First Sinner", "first_sinner" },
            { "Skarrsinger Karmelita", "karmelita" },
            { "Crust King Khann", "crust_king" },
            { "Gurr the Outcast", "" },
            { "Seth", "seth_boss" },
            { "Plasmified Zango", "zango_boss" },
            { "Double Moss Mother", "" },
            { "Clover Dancers", "" },
            { "Cogwork Dancers", "" },
            { "Garmond and Zaza", "garmond_zaza_boss" },
            { "Forebrothers Signis and Gron", "forebrother_signis" },
            { "Groal the Great", "groal" },
            { "Fourth Chorus", "fourth_chorus" },
            { "Grand Mother Silk", "gms_boss" },
            { "Plasmalax", "" },
            { "Captain Blueblood", "captain_blueblood" },
            { "Dreadclaw", "dreadclaw" },
            { "Abersham the Insatiable", "" },
            { "Plasmidia", "" },
        };
        // Updated only after the isolated native-catch / attack / HP / defeat
        // test matrix passes. Other candidates must be explicitly opted into.
        internal static readonly string[] Verified = {
            "Moss Mother","Bell Beast","Lace","Savage Beastfly","Raging Conchfly","Skull Tyrant",
            "Last Judge","Widow","Phantom","Moorwing","Broodmother","Summoned Saviour",
            "Disgraced Chef Lugoli","Watcher at the Edge","Shakra","Trobbio","Tormented Trobbio","Sister Splinter",
            "Pale Stag","Pinstress","Double Moss Mother","Abersham the Insatiable","Voltvyrm","Second Sentinel","Crawfather","Lost Garmond","First Sinner",
            "Skarrsinger Karmelita","Crust King Khann","Seth","Plasmified Zango","Garmond and Zaza","Forebrothers Signis and Gron","Groal the Great","Fourth Chorus","Captain Blueblood","Dreadclaw","The Unravelled","Gurr the Outcast","Clover Dancers","Plasmalax","Cogwork Dancers"
        };
        internal static bool IsVerified(string name) { return System.Array.IndexOf(Verified,name)>=0; }
        // Known nonfunctional hooks remain in the research catalog, never in a live draw.
        internal static bool IsKnownBroken(string name) { return name=="Grand Mother Silk"; }
        // A matched encounter consumes two slots of the configured actor limit;
        // it is offered only when both actors can be prepared together.
        internal static readonly string[,] Pairs = {
            { "Double Moss Mother", "moss_mother", "moss_mother" },
            { "Forebrothers Signis and Gron", "forebrother_signis", "forebrother_gron" },
        };
        // Native scene paths for published fixer methods which are not enabled
        // in Architect's editor registry. These are experimental until tested.
        internal static readonly string[,] Experimental = {
            { "Bell Beast","Bone_05_boss","Boss Scene/Bone Beast","FixBellBeast","Bosses" },
            { "Lace","Bone_East_12","Boss Scene/Lace Boss1","FixLace1","WakeableBosses" },
            { "Raging Conchfly","Coral_27","Battle Scene/Wave 1/Coral Conch Driller Giant Solo","FixRagingConchfly","Bosses" },
            { "Widow","Belltown_Shrine","Black Thread States Thread Only Variant/Normal World/Boss Scene/Spinner Boss","FixWidow","Bosses" },
            { "Sister Splinter","Shellwood_18","Boss Scene Parent/Boss Scene/Splinter Queen","FixSisterSplinter","Bosses" },
            { "Pinstress","Peak_07","Pinstress Control/Pinstress Scene/Pinstress Boss","FixPinstress","Bosses" },
            { "The Unravelled","Ward_02_boss","Boss Scene/Conductor Boss","FixUnravelled","Wakeable" },
            { "Seth","Shellwood_22","Boss Scene/Seth","FixSeth","Bosses" },
            { "Grand Mother Silk","Cradle_03","Boss Scene/Silk Boss","FixGms","Bosses" },
            { "Pale Stag","Clover_19","Boss Scene/Cloverstag White Boss","PreparePaleStag","" },
            { "Voltvyrm","Coral_29","Boss Scene/Zap Core Enemy","PrepareVoltvyrm","" },
            { "Abersham the Insatiable","Bay_Island_Pillars","Boss Scene/Bay Gull Huge","PrepareAbersham","" },
            { "Plasmidia","Bay_Cave_10","Boss Scene/Blue Angel","PreparePlasmidia","" },
            { "Gurr the Outcast","Bone_East_18b","Boss Scene/Bone Hunter Trapper","PrepareGurr","" },
            { "Cogwork Dancers","Cog_Dancers_boss","Dancer Control","PrepareCogworkDancers","" },
            { "Clover Dancers","Clover_10","Boss Scene/Dancer Control","PrepareCloverDancers","" },
            { "Great Conchfly","Coral_11","Black Thread States Thread Only Variant/Normal World/Boss Scene","PrepareGreatConchflies","" },
            { "Plasmalax","Bay_Island_Basement_boss","Boss Scene/Blue Whale Boss","PreparePlasmalax","" },
            { "Lost Lace","Abyss_Cocoon","Boss Control/Lost Lace Boss","PrepareLostLace","" },
            { "Nyleth","Shellwood_11b_Memory","Boss Scene/Flower Queen Boss","PrepareNyleth","" },
        };
    }
}
