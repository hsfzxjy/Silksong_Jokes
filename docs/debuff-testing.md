# Debuff verification

`./build.ps1` runs the existing regression suite and the targeted doctor-reset
test. The latter exercises the same reset implementation against synthetic
records and checks unrelated state preservation, repeatability, and rollback.

On Windows with the Steam game and cached build dependencies, run
`./tools/test-debuff.ps1`. The smoke plugin uses a distinct BepInEx root,
blocks game save-slot reads and writes and achievement awards, and loads a
fresh in-memory SaveGameData object rather than a real save. It asserts that:

- The native plasmified flag, temporary cursed crest and retained salt amount
  coexist; the player's health and bonus masks are not changed by activation.
- Native TakeHealth reduces health from 5 to 4.
- Disabling the salt override allows the native clearing routine to run.
- Disabling both other toggles clears the mod-owned plasmified state and
  restores the previous crest.
- The doctor reset succeeds through the actual loaded game API.
- The forced frost setting reaches the native frozen state and does not
  decrease health when the game's TakeFrostDamage entry point is called.
- The resisted frost tick refreshes a stale native HUD into the Frosted
  Idle / Frosted Antic Idle states; the original jitter actions actually
  change the positions of the live mask targets without health loss.
- In the native clinic, equipping Witch followed by the native
  SetPlayerDataBool("BelltownDoctorCuredCurse", true) completion edge clears
  all four toggles and native states while keeping Witch equipped.
- Repeated true writes do not clear newly enabled effects, but the next
  false-to-true completion edge triggers treatment again.
- The one-shot eight-mask UI request resets itself, queues exactly eight
  additional masks without plasmification on a clean fixture, and the next
  original AddBlueHealthQueued call triggers the native ninth-mask threshold.

Reuse the isolated fixture cache with `-ReusableFixture debuff-smoke-<id>`.
It is not necessary to install the smoke DLL in a daily Gale profile. The
doctor test verifies the actual completion API in the clinic and its observable effects, not an entire dialogue/surgery replay.

Run with `-WithPrepatcher` to also exercise SilksongPrepatcher 1.3.0,
which rewrites the native cloak field access to a PlayerData.GetBool call.
Test both native and prepatched layouts when modifying frost hooks.


### Third-act quest replay

Use `./tools/test-debuff.ps1 -WithPrepatcher -DoctorReplay` in a fresh or
reusable isolated fixture. The smoke runner enables the actual Act 3 scene
variant on its synthetic save, accepts the native Doctor Curse Cure quest,
and seeds the previously collected Dust_Shack / Collectable Item Extractor Pins
persistent boolean. The old pickup is inactive. After leaving the room,
the actual reset removes the scene record, clears all ten NPC dialogue flags,
and permits the original wish to be accepted again. On re-entry the original
pickup is active; invoking its native pickup action grants one Steel Spines
item and makes the wish completable. This test does not revive either merchant
or change the original save.
