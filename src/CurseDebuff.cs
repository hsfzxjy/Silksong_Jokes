using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JokesMod
{
    // Use the game's temporary crest path: PlayerData.OnBeforeSave restores the
    // prior crest and clears the temporary marker before serialization. This
    // changes actual gameplay (including Silk, tool restrictions and animation)
    // without granting a crest or altering Greyroot/Yarnaby's story flags.
    internal sealed class CurseDebuff : IDisposable
    {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic |
                                   BindingFlags.Static | BindingFlags.Instance;
        readonly Plugin owner;
        readonly PropertyInfo gameInstance, heroInstance, transitioning, cutscene;
        readonly MethodInfo gameplay, canInput, getCrest, autoEquip;
        readonly FieldInfo heroData, playerInstance, currentId, previousId, temporary;
        object ownedData;
        string originalCrest, originalPrevious;
        float nextCheck;
        bool lastEnabled, failed, inDoctorRoom, sawCurseInDoctorRoom, deferDoctorCurse;

        internal CurseDebuff(Plugin owner)
        {
            this.owner = owner;
            var game = GameType("GameManager");
            var hero = GameType("HeroController");
            var player = GameType("PlayerData");
            var manager = GameType("ToolItemManager");
            gameInstance = Require(game.GetProperty("SilentInstance", Flags));
            heroInstance = Require(hero.GetProperty("SilentInstance", Flags));
            transitioning = Require(game.GetProperty("IsInSceneTransition", Flags));
            gameplay = Require(game.GetMethod("IsGameplayScene", Flags, null, Type.EmptyTypes, null));
            canInput = Require(hero.GetMethod("CanInput", Flags, null, Type.EmptyTypes, null));
            cutscene = Require(manager.GetProperty("IsInCutscene", Flags));
            getCrest = Require(manager.GetMethod("GetCrestByName", Flags, null, new[] { typeof(string) }, null));
            autoEquip = Require(manager.GetMethod("AutoEquip", Flags, null,
                new[] { GameType("ToolCrest"), typeof(bool), typeof(bool) }, null));
            heroData = Require(hero.GetField("playerData", Flags));
            playerInstance = Require(player.GetField("_instance", Flags));
            currentId = Require(player.GetField("CurrentCrestID", Flags));
            previousId = Require(player.GetField("PreviousCrestID", Flags));
            temporary = Require(player.GetField("IsCurrentCrestTemp", Flags));
        }

        static Type GameType(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
        static T Require<T>(T member) where T : MemberInfo
        {
            if (member == null) throw new MissingMemberException("Native curse API unavailable.");
            return member;
        }

        internal void Update(bool enabled)
        {
            if (enabled != lastEnabled)
            {
                lastEnabled = enabled;
                failed = false;
                nextCheck = 0f;
            }
            if ((!enabled && ownedData == null) || failed || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.25f;
            try
            {
                // No activation or restoration in menus, scene transitions,
                // death, dialogue or scripted sequences (notably the surgery).
                var game = gameInstance.GetValue(null, null) as UnityEngine.Object;
                if (!game || !(bool)gameplay.Invoke(game, null) ||
                    (bool)transitioning.GetValue(game, null)) return;
                var hero = heroInstance.GetValue(null, null) as UnityEngine.Object;
                if (!hero || !(bool)canInput.Invoke(hero, null) || (bool)cutscene.GetValue(null, null)) return;
                var data = heroData.GetValue(hero);
                if (data == null || !ReferenceEquals(data, playerInstance.GetValue(null))) return;
                if (ownedData != null && !ReferenceEquals(ownedData, data)) Forget();
                // If native logic (such as saving or surgery) changed the crest,
                // respect that new crest as the baseline rather than undoing it.
                if (ownedData != null && !IsOurs(data)) Forget();
                if (!enabled) { Restore(); return; }
                var current = (string)currentId.GetValue(data);
                bool doctorRoom = string.Equals(SceneManager.GetActiveScene().name, "Belltown_Room_doctor", StringComparison.OrdinalIgnoreCase);
                if (doctorRoom != inDoctorRoom)
                {
                    inDoctorRoom = doctorRoom;
                    sawCurseInDoctorRoom = false;
                    deferDoctorCurse = false;
                }
                if (doctorRoom)
                {
                    if (current == "Cursed") sawCurseInDoctorRoom = true;
                    // A completed operation switches to Witch. Once cured,
                    // allow that native crest and post-operation dialogue to
                    // remain in place until leaving the clinic.
                    if (sawCurseInDoctorRoom && current == "Witch") deferDoctorCurse = true;
                    if (deferDoctorCurse) return;
                }
                if (current == "Cursed" || string.IsNullOrEmpty(current)) return;
                // Don't replace another native temporary crest. It can have its
                // own required PreviousCrestID and story-specific lifetime.
                if ((bool)temporary.GetValue(data)) return;
                var oldCrest = getCrest.Invoke(null, new object[] { current }) as UnityEngine.Object;
                var cursed = getCrest.Invoke(null, new object[] { "Cursed" }) as UnityEngine.Object;
                if (!oldCrest || !cursed) return;
                originalCrest = current;
                originalPrevious = (string)previousId.GetValue(data);
                ownedData = data;
                // markTemp=true protects the save; overwriteTools=false retains
                // one's prior loadout and does not manufacture new tools.
                autoEquip.Invoke(null, new object[] { cursed, true, false });
                if (!IsOurs(data)) throw new InvalidOperationException("Native temporary curse did not activate.");
            }
            catch (Exception e)
            {
                failed = true;
                owner.Warn("Jokes curse unavailable: " + e.GetBaseException().Message);
            }
        }

        bool IsOurs(object data)
        {
            return (string)currentId.GetValue(data) == "Cursed" &&
                   (bool)temporary.GetValue(data) &&
                   (string)previousId.GetValue(data) == originalCrest;
        }

        void Restore()
        {
            var data = ownedData;
            if (data == null) return;
            if (!ReferenceEquals(data, playerInstance.GetValue(null)) || !IsOurs(data)) { Forget(); return; }
            var original = getCrest.Invoke(null, new object[] { originalCrest }) as UnityEngine.Object;
            if (!original) throw new InvalidOperationException("Previous crest not available.");
            autoEquip.Invoke(null, new object[] { original, false, false });
            previousId.SetValue(data, originalPrevious);
            Forget();
        }

        void Forget() { ownedData = null; originalCrest = originalPrevious = null; }

        public void Dispose()
        {
            // Even if disposal occurs in a cutscene, only restore an owned,
            // still-current temporary crest, never a natural quest curse.
            try { Restore(); }
            catch (Exception e) { owner.Warn("Jokes curse restoration: " + e.GetBaseException().Message); }
            finally { Forget(); }
        }
    }
}
