using System;
using System.Reflection;
using UnityEngine;

namespace JokesMod
{
    // The native plasmified state changes the base masks, regeneration, damage
    // and Bind mechanics. healthBlue is a separate pool of additional masks.
    internal sealed class PlasmiumDebuff : IDisposable
    {
        private const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private readonly Plugin owner;
        private readonly PropertyInfo heroInstance, gameInstance, inTransition, inPlasmium;
        private readonly FieldInfo playerData, cState, dead;
        private readonly MethodInfo gameplay, canInput, setPlasmium, resetPlasmium, sendEvent;
        private readonly object[] charmRefresh, healthRefresh;
        private Component ownedHero;
        private object ownedData;
        private bool failed;
        private float nextCheck;

        internal PlasmiumDebuff(Plugin owner)
        {
            this.owner = owner;
            var hero = Type.GetType("HeroController, Assembly-CSharp", true);
            var game = Type.GetType("GameManager, Assembly-CSharp", true);
            var events = Type.GetType("EventRegisterEvents, Assembly-CSharp", true);
            var register = Type.GetType("EventRegister, Assembly-CSharp", true);

            heroInstance = hero.GetProperty("SilentInstance", Static);
            gameInstance = game.GetProperty("SilentInstance", Static);
            inTransition = game.GetProperty("IsInSceneTransition", Instance);
            inPlasmium = hero.GetProperty("IsInLifebloodState", Instance);
            setPlasmium = inPlasmium == null ? null : inPlasmium.GetSetMethod(true);
            resetPlasmium = hero.GetMethod("ResetLifebloodState", Instance, null, Type.EmptyTypes, null);
            gameplay = game.GetMethod("IsGameplayScene", Instance, null, Type.EmptyTypes, null);
            canInput = hero.GetMethod("CanInput", Instance, null, Type.EmptyTypes, null);
            playerData = hero.GetField("playerData", Instance);
            cState = hero.GetField("cState", Instance);
            dead = cState == null ? null : cState.FieldType.GetField("dead", Instance);
            sendEvent = register.GetMethod("SendEvent", Static, null, new[] { typeof(int), typeof(GameObject) }, null);
            var charm = events.GetField("CharmIndicatorCheck", Static);
            var health = events.GetField("HealthUpdate", Static);
            if (heroInstance == null || gameInstance == null || inTransition == null || inPlasmium == null ||
                setPlasmium == null || resetPlasmium == null || gameplay == null || canInput == null ||
                playerData == null || cState == null || dead == null || sendEvent == null || charm == null || health == null)
                throw new MissingMemberException("Native plasmification API");

            charmRefresh = new[] { charm.GetValue(null), null };
            healthRefresh = new[] { health.GetValue(null), null };
        }

        internal void Update(bool enabled)
        {
            if (failed || (!enabled && ownedHero == null)) return;
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.1f;
            try
            {
                var hero = heroInstance.GetValue(null, null) as Component;
                var game = gameInstance.GetValue(null, null) as Component;
                if (hero == null || game == null || !hero.gameObject.activeInHierarchy) return;
                var data = playerData.GetValue(hero);
                if (ownedHero != hero || !ReferenceEquals(ownedData, data))
                {
                    ownedHero = null;
                    ownedData = null;
                }
                if (data == null || !(bool)gameplay.Invoke(game, null) ||
                    (bool)inTransition.GetValue(game, null) || !(bool)canInput.Invoke(hero, null)) return;
                var state = cState.GetValue(hero);
                if (state == null || (bool)dead.GetValue(state)) return;

                if (!enabled)
                {
                    ClearOwned();
                    return;
                }
                if ((bool)inPlasmium.GetValue(hero, null)) return;
                // HitMaxBlueHealthBurst calls CharmUpdate, which refills health and
                // clears bonus masks. Only invoke the native setter and the HUD
                // events the original burst would send; no forced animation or
                // interruption of input/scene interactions.
                setPlasmium.Invoke(hero, new object[] { true });
                ownedHero = hero;
                ownedData = data;
                sendEvent.Invoke(null, charmRefresh);
                sendEvent.Invoke(null, healthRefresh);
                owner.Report("Debuff: native plasmified state enabled.");
            }
            catch (Exception e)
            {
                failed = true;
                owner.Warn("Plasmium debuff unavailable: " + e.GetBaseException().Message);
            }
        }

        private void ClearOwned()
        {
            var hero = ownedHero;
            var data = ownedData;
            ownedHero = null;
            ownedData = null;
            // Do not remove independently acquired plasmification or act on a
            // different save slot. Native reset does not refill or alter masks.
            if (hero == null || !ReferenceEquals(playerData.GetValue(hero), data) ||
                !(bool)inPlasmium.GetValue(hero, null)) return;
            resetPlasmium.Invoke(hero, null);
            sendEvent.Invoke(null, healthRefresh);
            owner.Report("Debuff: native plasmified state disabled.");
        }

        public void Dispose()
        {
            try { ClearOwned(); }
            catch (Exception e) { owner.Warn("Plasmium cleanup: " + e.GetBaseException().Message); }
        }
    }
}
