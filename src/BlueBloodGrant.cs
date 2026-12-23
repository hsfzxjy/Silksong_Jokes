using System;
using System.Reflection;
using UnityEngine;

namespace JokesMod
{
    // Treat this one-shot as eight ordinary pickups. The game's queued
    // blue-health API already drives the HUD and uses the same nine-mask
    // threshold as naturally acquired blue blood; never write healthBlue
    // or IsInLifebloodState directly.
    internal static class BlueBloodGrant
    {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        internal const int MaskCount = 8;

        internal static bool TryGrant(out string message)
        {
            int granted = 0;
            try
            {
                var gameType = GameType("GameManager");
                var heroType = GameType("HeroController");
                var game = Property(gameType, "SilentInstance").GetValue(null, null) as UnityEngine.Object;
                var hero = Property(heroType, "SilentInstance").GetValue(null, null) as Component;
                if (game == null || hero == null || !hero.gameObject.activeInHierarchy ||
                    !(bool)Method(gameType, "IsGameplayScene").Invoke(game, null) ||
                    (bool)Property(gameType, "IsInSceneTransition").GetValue(game, null) ||
                    !(bool)Method(heroType, "CanInput").Invoke(hero, null))
                {
                    message = "Grant blue blood during normal gameplay, outside conversations or transitions.";
                    return false;
                }
                var data = Field(heroType, "playerData").GetValue(hero);
                var state = Field(heroType, "cState").GetValue(hero);
                if (data == null || state == null || (bool)Field(state.GetType(), "dead").GetValue(state))
                {
                    message = "Grant blue blood only while the current Hornet is alive.";
                    return false;
                }
                if (!ReferenceEquals(data, Field(gameType, "playerData").GetValue(game)) ||
                    !ReferenceEquals(hero, Property(gameType, "hero_ctrl").GetValue(game, null)))
                    throw new InvalidOperationException("The current hero and save data do not match.");

                // These are additive masks, distinct from the all-blue
                // plasmified state. Native pickup behavior differs while
                // already plasmified; reject that case rather than refill.
                if ((bool)Property(heroType, "IsInLifebloodState").GetValue(hero, null))
                {
                    message = "Already plasmified; leave that state before granting extra blue masks.";
                    return false;
                }
                var add = Method(gameType, "AddBlueHealthQueued");
                for (; granted < MaskCount; ++granted)
                    add.Invoke(game, null);
                message = "Granted 8 blue masks. The original nine-mask plasmification threshold still applies.";
                return true;
            }
            catch (Exception e)
            {
                message = "Blue blood grant failed after " + granted + " native pickup calls: " + e.GetBaseException().Message;
                return false;
            }
        }

        static Type GameType(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
        static PropertyInfo Property(Type type, string name)
        {
            var value = type.GetProperty(name, Flags);
            if (value == null) throw new MissingMemberException(type.FullName, name);
            return value;
        }
        static MethodInfo Method(Type type, string name)
        {
            var value = type.GetMethod(name, Flags, null, Type.EmptyTypes, null);
            if (value == null) throw new MissingMethodException(type.FullName, name);
            return value;
        }
        static FieldInfo Field(Type type, string name)
        {
            var value = type.GetField(name, Flags);
            if (value == null) throw new MissingFieldException(type.FullName, name);
            return value;
        }
    }
}
