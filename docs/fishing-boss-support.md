# Fishing boss portability

Scope: 46 distinct boss encounters (base game + Sea of Sorrow), including paired encounters. The earlier Bone Hunter Throw and Bone Hunter Fly Chief are ordinary/elite enemies and no longer contribute to Boss probability. The two rematches sharing the same encounter identity do not get extra random-selection weight.

## Approach

The original game actor's PlayMaker control states and assets are retained. Architect 3.52.11 provides scene-independent fixers for many actors. Jokes uses public runtime descriptors and their per-actor configuration and fixers, never Architect's editor placements. The user-visible fishing flight is render-only. The original actor is created only at touchdown. Each pair uses two slots of the configured maximum actor count. If a requested category has no ready candidate, it is not replaced by the other category.

A registered adapter is not a passing test. A portable enemy must land, enter a meaningful original attack state, react to actual damage, and enter or finish its native defeat behavior. Isolated test runs block normal game save and achievement writes. Boss clones must not mark the real encounter defeated, open the original arena's gates, or interfere with another fished encounter.

## Acceptance status

Grand Mother Silk, Bell Eater, and Father of the Flame are intentionally excluded from the supported target roster at the owner閳ユ獨 request.

All 46 retained encounters passed the isolated catch, native attack, hit and defeat-state acceptance matrix. Every retained target is in the verified pool; paired encounters require a maximum catch count of at least two.

| Status | Encounter | Evidence or remaining issue |
|---|---|---|
| Verified | Double Moss Mother; Forebrothers Signis and Gron | Both actors landed, showed native attack states and took damage; native defeat behavior observed. |
| Verified | Clover Dancers; Cogwork Dancers | Shared control, original sequences, phase HP and final defeat. Cogwork reached Final Kill and End. |
| Verified | Plasmalax; Voltvyrm; Abersham the Insatiable; Gurr the Outcast; Pale Stag | Native scene support and original attacks, HP and defeat. |
| Verified | Great Conchfly | Original shared Boss AI Double V; native hit and final driller kill, mourning, flight away, Battle End. |
| Verified | Lost Lace | Slashes, counters, tendrils, dive and summons; native mid-fight death, cocoon break, P3, special death released, native hit removed the actor. |
| Verified | Nyleth | Native shooting, spike roar, leaps, phase shift, pollen blast; native hit released special death and removed the actor. |
| Verified | Plasmidia | Original teleport, heatseeker, bubble and dive stages; TK Final released special death, native hit removed the actor. |

All other entries in the source's verified set passed the isolated matrix. The settings count denotes installed, verified adapters; missing dependency or asset load failure may reduce runtime availability. A raw prefab is not automatically safe to fight outside its source room.

## Regional fishing

The optional `CurrentRegionOnly` setting defaults to false. When enabled the
native `GameManager.GetCurrentMapZoneEnum()` selects the region. The membership
index covers the complete roster (188 ordinary actors and 46 bosses) using map
zones extracted from all 662 scene bundles (615 gameplay-zone scenes), and
original HealthManager actor names across each scene. Additive encounter
scenes use their parent gameplay scene's zone. No map-zone labels or room-name
prefix approximations determine runtime membership.

The predicate is enforced during preparation, selection, and compact-enemy
fallback. Region changes invalidate stale prepared candidates. An empty
regional/category pool does not silently substitute a foreign enemy or a
different category. Before a conversion the ordinary catch may proceed;
an already converted catch still follows the existing visual-only and safe
landing flow. This preserves the configured Boss ratio and actor limit.

To regenerate the index, run `tools/generate_fishing_regions.py --scene-dir
<installed scene bundles directory> --architect-objects <pinned Architect
VanillaObjects.cs>` using UnityPy. Generated metadata consists solely of
actor identities and numeric region memberships, not packaged game assets.

## Evidence

The local matrix test instantiates the chosen native catch FSM, observes the render-only flight, waits for an actual actor at landing, observes the original FSM states, and invokes native HealthManager damage (direct damage for initial matrices; native HitInstance for the later multi-phase checks) in an isolated game instance. This is not keyboard-driven fishing or a full manual boss fight. Bosses designed as nonlethal sparring matches must finish their original defeat behavior, rather than being forced to die.

Reference: https://github.com/cometcake575/Architect-Silksong (public API and per-boss fixers). No third-party source or game assets are bundled in Jokes.
