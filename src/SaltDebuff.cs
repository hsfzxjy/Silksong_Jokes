using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace JokesMod
{
    // Native salt removal is event-based: ClearSaltHit is shared by ground
    // landing and first wall contact, and OnFootstep handles walking.
    // Do not alter salt accumulation, salt damage, binding or respawn resets.
    internal sealed class SaltDebuff : IDisposable
    {
        readonly JokesSettings settings;
        readonly Harmony harmony = new Harmony("local.hsfzxjy.silksong.jokes.salt");
        static SaltDebuff current;

        internal SaltDebuff(JokesSettings settings)
        {
            this.settings = settings;
            var hero = Type.GetType("HeroController, Assembly-CSharp", true);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var land = hero.GetMethod("ClearSaltHit", flags, null, Type.EmptyTypes, null);
            var step = hero.GetMethod("OnFootstep", flags, null, Type.EmptyTypes, null);
            if (land == null || step == null || land.ReturnType != typeof(void) || step.ReturnType != typeof(void))
                throw new MissingMethodException("Native salt removal methods");
            var prefix = new HarmonyMethod(typeof(SaltDebuff).GetMethod("AllowRemoval", BindingFlags.Static | BindingFlags.NonPublic));
            try
            {
                harmony.Patch(land, prefix: prefix);
                harmony.Patch(step, prefix: prefix);
                current = this;
            }
            catch { harmony.UnpatchSelf(); throw; }
        }

        static bool AllowRemoval() { return current == null || !current.settings.PersistentSalt.Value; }

        public void Dispose()
        {
            if (current == this) current = null;
            harmony.UnpatchSelf();
        }
    }
}
