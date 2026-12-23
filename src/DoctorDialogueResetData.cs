using System;

namespace JokesMod
{
    // These are topic-specific one-shot dialogue markers, not NPC progression.
    // Native dialogue state machines and localization distinguish the initial
    // discussion of the parasite/maggots from their subsequent reminder lines.
    internal static class DoctorDialogueResetData
    {
        internal static readonly string[] BooleanFields = {
            "mapperCursedConvo",             // Shakra: MAPPER_CURSED
            "mapperMaggottedConvo",          // Shakra: MAPPER_MAGGOTTED
            "churchKeeperCursedConvo",       // Bone Bottom: BB_CARETAKER_CURSED
            "HalfwayBartenderCursedConvo",   // Halfway Home: HH_BARTENDER_CURSED
            "BelltownShopkeepCursedConvo",   // SHOPKEEP_CURSED
            "BelltownGreetCursedConvo",      // Pavo: GREETER_CURSED (including Act 3)
            "BelltownCouriersTalkedCursed",  // COURIER_SHOP_CURSED_TALK_1
            "BelltownHermitCursedConvo",     // BELLHERMIT_CURSED
            "ShamanRitualCursedConvo",       // SNAILS_ACT3_HORNET_RITUAL_CURSED
            "LastDiveCursedConvo"            // LACE_ABYSS_LAKE_DIVE_CURSED
        };
    }
}
