using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JokesMod
{
    // Yarnaby's original Dialogue FSM sets BelltownDoctorCuredCurse in
    // "Cursed Fixed 2", AFTER UnlockCrest/AutoEquipCrestV2 in "Crest Change".
    // Observe that native edge, not a persistent story flag or the equipped crest.
    internal sealed class DoctorTreatment : IDisposable
    {
        const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance |
                                   BindingFlags.Public | BindingFlags.NonPublic;
        const string Clinic = "Belltown_room_doctor";
        const string Cured = "BelltownDoctorCuredCurse";
        readonly Plugin owner;
        readonly JokesSettings settings;
        readonly Harmony harmony = new Harmony("local.hsfzxjy.silksong.jokes.doctor-treatment");
        readonly FieldInfo playerInstance, cured, frostTimer;
        readonly PropertyInfo heroInstance;
        readonly MethodInfo resetPlasma, resetSalt, tickSalt, setFrost, tickFrost, sendEvent;
        readonly object[] healthRefresh;
        static DoctorTreatment current;

        internal DoctorTreatment(Plugin owner, JokesSettings settings)
        {
            this.owner = owner;
            this.settings = settings;
            var player = GameType("PlayerData");
            var hero = GameType("HeroController");
            playerInstance = Required(player.GetField("_instance", Flags));
            cured = Required(player.GetField(Cured, Flags));
            heroInstance = Required(hero.GetProperty("SilentInstance", Flags));
            frostTimer = Required(hero.GetField("frostDamageTimer", Flags));
            resetPlasma = Required(hero.GetMethod("ResetLifebloodState", Flags, null, Type.EmptyTypes, null));
            resetSalt = Required(hero.GetMethod("ResetSaltEffect", Flags, null, Type.EmptyTypes, null));
            tickSalt = Required(hero.GetMethod("TickSaltEffect", Flags, null, new[] { typeof(bool) }, null));
            setFrost = Required(hero.GetMethod("SetFrostAmount", Flags, null, new[] { typeof(float) }, null));
            tickFrost = Required(hero.GetMethod("TickFrostEffect", Flags, null, new[] { typeof(bool) }, null));
            sendEvent = Required(GameType("EventRegister").GetMethod("SendEvent", Flags, null, new[] { typeof(int), typeof(GameObject) }, null));
            healthRefresh = new[] { Required(GameType("EventRegisterEvents").GetField("HealthUpdate", Flags)).GetValue(null), null };
            var setBool = Required(player.GetMethod("SetBool", Flags, null, new[] { typeof(string), typeof(bool) }, null));
            try
            {
                harmony.Patch(setBool,
                    prefix: new HarmonyMethod(typeof(DoctorTreatment).GetMethod("BeforeSetBool", Flags)),
                    postfix: new HarmonyMethod(typeof(DoctorTreatment).GetMethod("AfterSetBool", Flags)));
                current = this;
            }
            catch { harmony.UnpatchSelf(); throw; }
        }

        static Type GameType(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
        static T Required<T>(T member) where T : MemberInfo
        {
            if (member == null) throw new MissingMemberException("Native doctor treatment API");
            return member;
        }

        static void BeforeSetBool(object __instance, string __0, bool __1, out bool __state)
        {
            __state = false;
            var m = current;
            // This test is inexpensive even for unrelated PlayerData.SetBool calls.
            if (m == null || __0 != Cured || !__1) return;
            if (!string.Equals(SceneManager.GetActiveScene().name, Clinic, StringComparison.OrdinalIgnoreCase)) return;
            if (!ReferenceEquals(__instance, m.playerInstance.GetValue(null))) return;
            __state = !(bool)m.cured.GetValue(__instance);
        }

        static void AfterSetBool(object __instance, bool __state)
        {
            var m = current;
            if (m == null || !__state || !(bool)m.cured.GetValue(__instance)) return;
            // Disable overrides immediately. In particular, do not use the
            // curse toggle's prior-crest snapshot to overwrite native Witch.
            try { m.Complete(); }
            catch (Exception e) { m.owner.Warn("Doctor treatment: " + e.GetBaseException().Message); }
        }

        void Complete()
        {
            settings.BlueBlood.Value = false;
            settings.PersistentSalt.Value = false;
            settings.CursedMode.Value = false;
            settings.NoFrostDamage.Value = false;
            var hero = heroInstance.GetValue(null, null) as UnityEngine.Object;
            if (hero == null) return;

            // Keep the original game responsible for its VFX/HUD transitions.
            ClearEffect("blue blood", delegate {
                resetPlasma.Invoke(hero, null);
                sendEvent.Invoke(null, healthRefresh);
            });
            ClearEffect("salt", delegate {
                resetSalt.Invoke(hero, null);
                tickSalt.Invoke(hero, new object[] { true });
            });
            ClearEffect("frost", delegate {
                setFrost.Invoke(hero, new object[] { 0f });
                frostTimer.SetValue(hero, 0f);
                tickFrost.Invoke(hero, new object[] { true });
            });
            owner.Report("Yarnaby treatment completed: four debuff overrides disabled.");
        }

        void ClearEffect(string name, Action clear)
        {
            try { clear(); }
            catch (Exception e) { owner.Warn("Doctor treatment could not clear " + name + ": " + e.GetBaseException().Message); }
        }

        public void Dispose()
        {
            if (current == this) current = null;
            harmony.UnpatchSelf();
        }
    }
}
