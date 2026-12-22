using System.Collections.Generic;

namespace JokesMod
{
    // Derived from native CustomSceneManager.mapZone and exact HealthManager
    // actor names in the installed Steam 1.1.33404 scene bundles.
    // Each bit is the integer value of a GlobalEnums.MapZone.
    internal static class FishingRegionData
    {
        internal static readonly Dictionary<string,ulong> Zones=new Dictionary<string,ulong>
        {
            { "Abersham the Insatiable", 0x100000000000UL }, // 44
            { "Abyss Crawler", 0x2000000000UL }, // 37
            { "Abyss Crawler Large", 0x2000000000UL }, // 37
            { "Arborium Keeper", 0x40UL }, // 6
            { "Aspid Collector", 0x400083010UL }, // 4,12,13,19,34
            { "Bay Gull Large", 0x180000004000UL }, // 14,43,44
            { "Bay Gull Small", 0x180000004000UL }, // 14,43,44
            { "Bay Jelly Giant", 0x40000000000UL }, // 42
            { "Bay Jelly Tiny", 0x40000000000UL }, // 42
            { "Bay Pirate Bomber", 0x180000004000UL }, // 14,43,44
            { "Bay Pirate Cannon", 0x180000004000UL }, // 14,43,44
            { "Bay Pirate Crab", 0x180000004000UL }, // 14,43,44
            { "Bay Pirate Hook Fly Variant", 0x180000004000UL }, // 14,43,44
            { "Bay Pirate Hookshot", 0x180000004000UL }, // 14,43,44
            { "Bay Pirate Hulk", 0x180000000000UL }, // 43,44
            { "Bay Prawn", 0x181000004000UL }, // 14,36,43,44
            { "Bay Prawn Kelp", 0x40000000000UL }, // 42
            { "Bay Squid", 0x181000004000UL }, // 14,36,43,44
            { "Bay Squid BlueBlood", 0x100000000000UL }, // 44
            { "Bell Beast", 0x4UL }, // 2
            { "Bell Fly", 0x400UL }, // 10
            { "Bell Goomba", 0x408UL }, // 3,10
            { "Blade Spider", 0x920304060UL }, // 5,6,14,20,21,29,32,35
            { "Blade Spider Hang", 0x820324040UL }, // 6,14,17,20,21,29,35
            { "Bloat Roach", 0x1000000200UL }, // 9,36
            { "Bloom Puncher", 0x50UL }, // 4,6
            { "Bloom Shooter", 0x50UL }, // 4,6
            { "Bone Circler", 0x1A844UL }, // 2,6,11,13,15,16
            { "Bone Circler Vicious", 0x18840UL }, // 6,11,15,16
            { "Bone Crawler", 0x844UL }, // 2,6,11
            { "Bone Flyer", 0x18844UL }, // 2,6,11,15,16
            { "Bone Goomba", 0x2000090044UL }, // 2,6,16,19,37
            { "Bone Goomba Bounce Fly", 0x2000020000UL }, // 17,37
            { "Bone Goomba Large", 0x18044UL }, // 2,6,15,16
            { "Bone Hopper Giant", 0x10000UL }, // 16
            { "Bone Hopper Simple", 0x10000UL }, // 16
            { "Bone Hunter", 0x200010800UL }, // 11,16,33
            { "Bone Hunter Buzzer", 0x10800UL }, // 11,16
            { "Bone Hunter Child", 0x200010800UL }, // 11,16,33
            { "Bone Hunter Fly", 0x200010804UL }, // 2,11,16,33
            { "Bone Hunter Fly Chief", 0x200000000UL }, // 33
            { "Bone Hunter Throw", 0x10800UL }, // 11,16
            { "Bone Hunter Tiny", 0x10800UL }, // 11,16
            { "Bone Roller", 0x22040UL }, // 6,13,17
            { "Bone Spitter", 0x10000UL }, // 16
            { "Bone Thumper", 0x10022000UL }, // 13,17,28
            { "Bone Worm", 0x400000000UL }, // 34
            { "Bone Worm BlueBlood", 0x400000000UL }, // 34
            { "Bone Worm BlueTurret", 0x400000000UL }, // 34
            { "Broodmother", 0x80UL }, // 7
            { "Captain Blueblood", 0x100000000000UL }, // 44
            { "Citadel Bat", 0xC5000C0UL }, // 6,7,20,22,26,27
            { "Citadel Bat Large L", 0x40UL }, // 6
            { "Clam Air", 0x100000000000UL }, // 44
            { "Clam Goomba", 0x140000000000UL }, // 42,44
            { "Clover Dancers", 0x200000UL }, // 21
            { "Cloverstag", 0x200000UL }, // 21
            { "Cogwork Dancers", 0x800000UL }, // 23
            { "Coral Conch Driller", 0x20200000000UL }, // 33,41
            { "Coral Conch Shooter", 0x20100000040UL }, // 6,32,41
            { "Coral Conch Shooter Heavy", 0x20300000040UL }, // 6,32,33,41
            { "Coral Conch Stabber", 0x20000000000UL }, // 41
            { "Coral Goomba L", 0x200000000UL }, // 33
            { "Coral Goomba Large", 0x40UL }, // 6
            { "Coral Judge", 0x100000000UL }, // 32
            { "Coral Spike Goomba", 0x20000000000UL }, // 41
            { "Coral Swimmer Small", 0x200000000UL }, // 33
            { "Crawfather", 0x8UL }, // 3
            { "Crow", 0x208UL }, // 3,9
            { "Crowman", 0x8UL }, // 3
            { "Crowman Dagger", 0x8UL }, // 3
            { "Crowman Juror Tiny Variant - Wild", 0x8UL }, // 3
            { "Crust King Khann", 0x200000000UL }, // 33
            { "Crypt Worm", 0x400000000UL }, // 34
            { "Crystal Drifter", 0x1000000UL }, // 24
            { "Crystal Drifter Giant", 0x1000000UL }, // 24
            { "Disgraced Chef Lugoli", 0x200UL }, // 9
            { "Dock Bomber", 0x8000UL }, // 15
            { "Dock Charger", 0x8000UL }, // 15
            { "Dock Flyer", 0x8004UL }, // 2,15
            { "Dock Worker", 0x18004UL }, // 2,15,16
            { "Double Moss Mother", 0x20000UL }, // 17
            { "Dragonfly Large", 0x200000UL }, // 21
            { "Dreadclaw", 0x40000000000UL }, // 42
            { "Dustroach", 0x200UL }, // 9
            { "Dustroach Pollywog", 0x200UL }, // 9
            { "Farmer Catcher", 0x8UL }, // 3
            { "Farmer Centipede", 0x8UL }, // 3
            { "Farmer Scissors", 0x8UL }, // 3
            { "Farmer Wisp", 0x800000000UL }, // 35
            { "Fields Flock Flyer", 0x10000UL }, // 16
            { "Fields Flyer", 0x18000UL }, // 15,16
            { "Fields Goomba", 0x18000UL }, // 15,16
            { "First Sinner", 0x80UL }, // 7
            { "Flower Drifter", 0x50UL }, // 4,6
            { "Forebrothers Signis and Gron", 0x8000UL }, // 15
            { "Fourth Chorus", 0x10000UL }, // 16
            { "Garmond and Zaza", 0x40UL }, // 6
            { "Gloom Beast", 0x2000000000UL }, // 37
            { "Gnat Giant", 0x8UL }, // 3
            { "Grass Goomba", 0x200000UL }, // 21
            { "Grasshopper Child", 0x200000UL }, // 21
            { "Grasshopper Fly", 0x200000UL }, // 21
            { "Grasshopper Slasher", 0x200000UL }, // 21
            { "Great Conchfly", 0x100000000UL }, // 32
            { "Groal the Great", 0x1000000000UL }, // 36
            { "Gurr the Outcast", 0x10000UL }, // 16
            { "Hornet Dragonfly", 0x200000UL }, // 21
            { "Judge Child", 0x100000000UL }, // 32
            { "Lace", 0x8000UL }, // 15
            { "Last Judge", 0x100000000UL }, // 32
            { "Lightbearer", 0x100000UL }, // 20
            { "Lilypad Fly", 0x200000UL }, // 21
            { "Lost Garmond", 0x100000000UL }, // 32
            { "Lost Lace", 0x2000000000UL }, // 37
            { "Mite", 0xA08UL }, // 3,9,11
            { "Mite Heavy", 0x8D000C0UL }, // 6,7,20,22,23,27
            { "Mitefly", 0xA08UL }, // 3,9,11
            { "Moorwing", 0x8UL }, // 3
            { "Moss Mother", 0x3000UL }, // 12,13
            { "MossBone Crawler", 0x10022040UL }, // 6,13,17,28
            { "MossBone Crawler Fat", 0x40UL }, // 6
            { "MossBone Fly", 0x10022040UL }, // 6,13,17,28
            { "Nyleth", 0x200000000UL }, // 33
            { "Pale Stag", 0x200000UL }, // 21
            { "Peaks Drifter", 0x1000000UL }, // 24
            { "Phantom", 0x40UL }, // 6
            { "Pilgrim 01", 0x1000B101CUL }, // 2,3,4,12,16,17,19,32
            { "Pilgrim 01 Song", 0x100040UL }, // 6,20
            { "Pilgrim 02", 0x38010UL }, // 4,15,16,17
            { "Pilgrim 02 Song", 0x100040UL }, // 6,20
            { "Pilgrim 03", 0x1000B101CUL }, // 2,3,4,12,16,17,19,32
            { "Pilgrim 03 Song", 0x100040UL }, // 6,20
            { "Pilgrim 03 Understore", 0x400040UL }, // 6,22
            { "Pilgrim 04", 0x400031018UL }, // 3,4,12,16,17,34
            { "Pilgrim 04 Song", 0x100040UL }, // 6,20
            { "Pilgrim 05", 0x10000101CUL }, // 2,3,4,12,32
            { "Pilgrim BellThrower", 0x100000018UL }, // 3,4,32
            { "Pilgrim Bellthrower Fly", 0x500000018UL }, // 3,4,32,34
            { "Pilgrim Fisher Enemy", 0x10UL }, // 4
            { "Pilgrim Fly", 0x5000B101CUL }, // 2,3,4,12,16,17,19,32,34
            { "Pilgrim Hiker", 0x100000000UL }, // 32
            { "Pilgrim Moss Spitter", 0x400081000UL }, // 12,19,34
            { "Pilgrim Staff Understore", 0x400040UL }, // 6,22
            { "Pilgrim StaffWielder", 0x2101CUL }, // 2,3,4,12,17
            { "Pilgrim Stomper Song", 0x100040UL }, // 6,20
            { "Pinstress", 0x1000000UL }, // 24
            { "Plasmalax", 0x100000000000UL }, // 44
            { "Plasmidia", 0x40000000000UL }, // 42
            { "Plasmified Zango", 0x400000000UL }, // 34
            { "Pond Skater", 0x50UL }, // 4,6
            { "Raging Conchfly", 0x20000000000UL }, // 41
            { "Rhino", 0x10040UL }, // 6,16
            { "Roachfeeder Short", 0x208UL }, // 3,9
            { "Roachfeeder Tall", 0x200UL }, // 9
            { "Roachkeeper", 0x200UL }, // 9
            { "Roachkeeper Chef Tiny", 0x200UL }, // 9
            { "Rock Roller", 0x80004UL }, // 2,19
            { "Roof Crab", 0x4UL }, // 2
            { "Rosary Pilgrim", 0x1210UL }, // 4,9,12
            { "Rosary Thief", 0x1080112C0UL }, // 6,7,9,12,16,27,32
            { "Savage Beastfly", 0x10800UL }, // 11,16
            { "Scholar", 0x100000UL }, // 20
            { "Scrollkeeper", 0x100000UL }, // 20
            { "Second Sentinel", 0x8000000UL }, // 27
            { "Seth", 0x10UL }, // 4
            { "Shakra", 0x8UL }, // 3
            { "Shell Fossil Mimic", 0x20400010204UL }, // 2,9,16,34,41
            { "Shellwood Wasp", 0x10UL }, // 4
            { "Shield Dockworker", 0x8000UL }, // 15
            { "Sister Splinter", 0x10UL }, // 4
            { "Skarrsinger Karmelita", 0x200000000UL }, // 33
            { "Skull Tyrant", 0x1000UL }, // 12
            { "Slab Fly Large", 0x80UL }, // 7
            { "Slab Fly Mid", 0x80UL }, // 7
            { "Slab Fly Small", 0x80UL }, // 7
            { "Slab Fly Small Fresh", 0x80UL }, // 7
            { "Slab Prisoner Fly New", 0x80UL }, // 7
            { "Slab Prisoner Leaper New", 0x80UL }, // 7
            { "Slammer 1", 0x4000000UL }, // 26
            { "Small Crab", 0x4UL }, // 2
            { "Song Administrator", 0x8000000UL }, // 27
            { "Song Automaton 01", 0x800000UL }, // 23
            { "Song Automaton 02", 0x800000UL }, // 23
            { "Song Automaton Ball", 0x40UL }, // 6
            { "Song Automaton Fly", 0x800040UL }, // 6,23
            { "Song Automaton Fly Spike", 0x800000UL }, // 23
            { "Song Automaton Goomba", 0x800000UL }, // 23
            { "Song Automaton Shield", 0x800040UL }, // 6,23
            { "Song Creeper", 0x4000000UL }, // 26
            { "Song Handmaiden", 0x8000040UL }, // 6,27
            { "Song Heavy Sentry", 0x8000000UL }, // 27
            { "Song Pilgrim 01", 0x40UL }, // 6
            { "Song Pilgrim 02", 0x4000000UL }, // 26
            { "Song Pilgrim 03", 0x100040UL }, // 6,20
            { "Song Pilgrim Maestro", 0x8000000UL }, // 27
            { "Song Reed", 0x100040UL }, // 6,20
            { "Song Reed Grand", 0x40UL }, // 6
            { "Song Scholar Acolyte", 0x100000UL }, // 20
            { "Song Threaded Husk", 0x4000000UL }, // 26
            { "Spike Lazy Flyer", 0x8000000000UL }, // 39
            { "Spine Floater", 0x10000UL }, // 16
            { "Stick Insect", 0x10UL }, // 4
            { "Stick Insect Charger", 0x10UL }, // 4
            { "Stick Insect Flyer", 0x10UL }, // 4
            { "Summoned Saviour", 0x4UL }, // 2
            { "Surface Scuttler", 0x8000000000UL }, // 39
            { "Swamp Barnacle", 0x4000000000UL }, // 38
            { "Swamp Drifter", 0x1000000200UL }, // 9,36
            { "Swamp Ductsucker", 0x4000000000UL }, // 38
            { "Swamp Goomba", 0x1000000200UL }, // 9,36
            { "Swamp Mosquito", 0x1000000200UL }, // 9,36
            { "Swamp Mosquito Skinny", 0x4000000000UL }, // 38
            { "Tar Slug", 0x8000UL }, // 15
            { "Tar Slug Huge", 0x8000UL }, // 15
            { "The Unravelled", 0x4000000UL }, // 26
            { "Tormented Trobbio", 0x40UL }, // 6
            { "Trobbio", 0x40UL }, // 6
            { "Understore Automaton", 0x400040UL }, // 6,22
            { "Understore Automaton EX", 0x400040UL }, // 6,22
            { "Understore Heavy", 0xC00040UL }, // 6,22,23
            { "Understore Mite Giant", 0xC100000UL }, // 20,26,27
            { "Understore Poker", 0xC00200UL }, // 9,22,23
            { "Understore Small", 0xC00000UL }, // 22,23
            { "Understore Thrower", 0xC00240UL }, // 6,9,22,23
            { "Voltvyrm", 0x20000000000UL }, // 41
            { "Watcher at the Edge", 0x20000000000UL }, // 41
            { "Weaver Servitor", 0x20200UL }, // 9,17
            { "Weaver Servitor Large", 0x1000000UL }, // 24
            { "White Palace Fly Red Memory", 0x200000000UL }, // 33
            { "Widow", 0x400UL }, // 10
            { "Woodtock Adult", 0x100000000000UL }, // 44
            { "Woodtock Child", 0x100000000000UL }, // 44
            { "Wraith", 0x2000000UL }, // 25
        };
    }
}
