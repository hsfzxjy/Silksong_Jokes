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

Reuse the isolated fixture cache with `-ReusableFixture debuff-smoke-<id>`.
It is not necessary to install the smoke DLL in a daily Gale profile. The
doctor reset test verifies game data/API, not an entire dialogue/surgery replay.
