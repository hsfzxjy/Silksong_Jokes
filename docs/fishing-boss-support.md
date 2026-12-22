# Fishing boss portability

Scope: 49 distinct boss encounters (base game + Sea of Sorrow), including paired encounters. The earlier Bone Hunter Throw and Bone Hunter Fly Chief are ordinary/elite enemies and no longer contribute to Boss probability. The two rematches sharing the same encounter identity do not get extra random-selection weight.

## Approach

The original game actor's PlayMaker control states and assets are retained. Architect 3.52.11 provides scene-independent fixers for many actors. Jokes uses public runtime descriptors and their per-actor configuration and fixers, never Architect's editor placements. The user-visible fishing flight is render-only. The original actor is created only at touchdown. Each pair uses two slots of the configured maximum actor count. If a requested category has no ready candidate, it is not replaced by the other category.

A registered adapter is not a passing test. A portable enemy must land, enter a meaningful original attack state, react to actual damage, and enter or finish its native defeat behavior. Isolated test runs block normal game save and achievement writes. Boss clones must not mark the real encounter defeated, open the original arena's gates, or interfere with another fished encounter.

## Acceptance status

The source catalog enumerates every target and the default pool explicitly lists the verified subset. Experimental adapters are excluded by default.

| Status | Encounter | Evidence or remaining issue |
|---|---|---|
| Verified | Double Moss Mother; Forebrothers Signis and Gron | Both actors landed, showed native attack states and took damage; native defeat behavior observed. |
| Verified | Clover Dancers; Cogwork Dancers | Shared control, original sequences, phase HP and final defeat. Cogwork reached Final Kill and End. |
| Verified | Plasmalax; Voltvyrm; Abersham the Insatiable; Gurr the Outcast; Pale Stag | Native scene support and original attacks, HP and defeat. |
| Experimental | Great Conchfly | Original two-body controller and initial movement work; verify local bounds, coordinated attacks and final defeat. |
| Experimental | Lost Lace | Original slashes, counter, tendrils and dive work; verify full multi-phase damage and defeat. |
| Experimental | Nyleth | Original actor and attack objects mapped; requires a complete two-phase runtime test. |
| Experimental | Plasmidia | Original teleport, heatseeker, bubble and dive stages run; final defeat is not yet verified. |
| Not enabled | Grand Mother Silk | The published adapter has incomplete support preloads; scene-specific hair, rubble, strands and ending orchestration require a dedicated local adapter. |
| Not mapped | Father of the Flame | Belltown_08 / Boss Scene/Wisp Pyre Effigy. Four separate lantern nodes and final-phase FSM; not a typical HealthManager actor. |
| Not mapped | Bell Eater | Bellway_Centipede_Arena / Boss Scene/Giant Centipede Head; Giant Centipede Butt; Centipede Control. Shared tunneling endpoints, head/tail coordination and scripted defeat. |

All other entries in the source's verified set passed the isolated matrix. The candidate count denotes registered adapters rather than validated bosses. A raw prefab is not automatically safe to fight outside its source room.

## Evidence

The local matrix test instantiates the chosen native catch FSM, observes the render-only flight, waits for an actual actor at landing, observes the original FSM states, and invokes native HealthManager damage (direct damage for initial matrices; native HitInstance for the later multi-phase checks) in an isolated game instance. This is not keyboard-driven fishing or a full manual boss fight. Bosses designed as nonlethal sparring matches must finish their original defeat behavior, rather than being forced to die.

Reference: https://github.com/cometcake575/Architect-Silksong (public API and per-boss fixers). No third-party source or game assets are bundled in Jokes.
