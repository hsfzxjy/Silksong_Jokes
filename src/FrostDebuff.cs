using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace JokesMod
{
    // Keep the original frost state machine, including all of its visual,
    // HUD, audio and safety gates. Only its three explicit inputs are changed
    // when the option is enabled; no global speed or cloak data is modified.
    internal sealed class FrostDebuff : IDisposable
    {
        readonly JokesSettings settings;
        readonly MethodInfo sendEvent;
        readonly object[] frostRefresh;
        readonly Harmony harmony = new Harmony("local.hsfzxjy.silksong.jokes.frost");
        static FrostDebuff current;

        internal FrostDebuff(JokesSettings settings)
        {
            this.settings = settings;
            var hero = Type.GetType("HeroController, Assembly-CSharp", true);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            // The HUD normally enters its frost jitter states when this
            // native event arrives. Keep a refresh available even though
            // the health-deduction branch itself is suppressed.
            var events = Type.GetType("EventRegisterEvents, Assembly-CSharp", true);
            var register = Type.GetType("EventRegister, Assembly-CSharp", true);
            sendEvent = register.GetMethod("SendEvent", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(int), typeof(GameObject) }, null);
            var frostEvent = events.GetField("FrostUpdateHealth", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (sendEvent == null || frostEvent == null) throw new MissingMemberException("Native frost HUD refresh event");
            frostRefresh = new[] { frostEvent.GetValue(null), null };
            var deathTypes = hero.GetNestedType("DeathTypes", BindingFlags.Public | BindingFlags.NonPublic);
            if (deathTypes == null || !deathTypes.IsEnum)
                throw new MissingMemberException("Native frost damage death type");
            var damage = hero.GetMethod("DoSpecialDamage", flags, null,
                new[] { typeof(int), typeof(bool), typeof(string), typeof(bool), typeof(bool), typeof(bool), deathTypes }, null);
            var tick = hero.GetMethod("TickFrostEffect", flags, null, new[] { typeof(bool) }, null);
            if (damage == null || damage.ReturnType != typeof(void) || tick == null || tick.ReturnType != typeof(void))
                throw new MissingMethodException("Native frost methods");
            try
            {
                harmony.Patch(tick, transpiler: new HarmonyMethod(Helper("AdjustFrostTick")));
                harmony.Patch(damage, prefix: new HarmonyMethod(Helper("AllowSpecialDamage")));
                current = this;
            }
            catch { harmony.UnpatchSelf(); throw; }
        }

        static MethodInfo Helper(string name)
        {
            return typeof(FrostDebuff).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
        }

        static bool Enabled
        {
            get { return current != null && current.settings.NoFrostDamage.Value; }
        }

        // Transform only the value read by this specific native frost tick:
        // 1. Treat the current location as a frost region.
        // 2. Don't let the Faydown Cloak's hasDoubleJump immunity prevent
        //    this explicitly requested visual effect. Actual ability remains.
        // 3. Reach the full frost effect immediately, after the native tick's
        //    hazard-respawn/binding guard. The remaining original IL handles
        //    state changes, particles, sound, threshold and damage timing.
        static IEnumerable<CodeInstruction> AdjustFrostTick(IEnumerable<CodeInstruction> instructions)
        {
            var result = new List<CodeInstruction>();
            int speed = 0, cloak = 0, amount = 0;
            CodeInstruction previous = null;
            foreach (var instruction in instructions)
            {
                result.Add(instruction);
                var method = instruction.operand as MethodInfo;
                var field = instruction.operand as FieldInfo;
                if (instruction.opcode == OpCodes.Call && method != null &&
                    method.DeclaringType.Name == "HeroController" && method.Name == "GetTotalFrostSpeed" &&
                    method.ReturnType == typeof(float) && method.GetParameters().Length == 0)
                {
                    speed++;
                    result.Add(new CodeInstruction(OpCodes.Call, Helper("ForcedSpeed")));
                }
                else if ((instruction.opcode == OpCodes.Ldfld && field != null &&
                    field.DeclaringType.Name == "PlayerData" && field.Name == "hasDoubleJump" &&
                    field.FieldType == typeof(bool)) ||
                    IsPrepatchedCloakRead(previous, instruction, method))
                {
                    cloak++;
                    result.Add(new CodeInstruction(OpCodes.Call, Helper("EffectiveCloak")));
                }
                else if (instruction.opcode == OpCodes.Call && method != null &&
                    method.DeclaringType == typeof(Mathf) && method.Name == "Clamp01" &&
                    method.ReturnType == typeof(float) && method.GetParameters().Length == 1)
                {
                    amount++;
                    result.Add(new CodeInstruction(OpCodes.Call, Helper("ForcedAmount")));
                }
                previous = instruction;
            }
            // If the game updates its implementation, do not guess which
            // branch should be changed; fail the isolated feature instead.
            if (speed != 1 || cloak != 1 || amount != 1)
                throw new InvalidOperationException("Unexpected native frost-tick layout (speed=" + speed + ", cloak=" + cloak + ", amount=" + amount + ")");
            return result;
        }

        // SilksongPrepatcher replaces public PlayerData field loads with
        // ldstr field-name + callvirt PlayerData.GetBool(string). Recognize
        // only this exact bool access and preserve the prepatcher's hooks.
        static bool IsPrepatchedCloakRead(CodeInstruction previous, CodeInstruction instruction, MethodInfo method)
        {
            if (previous == null || previous.opcode != OpCodes.Ldstr ||
                !string.Equals(previous.operand as string, "hasDoubleJump", StringComparison.Ordinal) ||
                (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt) ||
                method == null || method.IsStatic || method.DeclaringType.Name != "PlayerData" ||
                method.Name != "GetBool" || method.ReturnType != typeof(bool)) return false;
            var parameters = method.GetParameters();
            return parameters.Length == 1 && parameters[0].ParameterType == typeof(string);
        }

        static float ForcedSpeed(float nativeSpeed) { return Enabled ? Mathf.Max(nativeSpeed, 100f) : nativeSpeed; }
        static bool EffectiveCloak(bool nativeCloak) { return !Enabled && nativeCloak; }
        static float ForcedAmount(float nativeAmount) { return Enabled ? 1f : nativeAmount; }

        static bool AllowSpecialDamage(string __2)
        {
            // This is the unique label passed by native TakeFrostDamage.
            // Its own camera flash and tag cooldown still execute. Instead
            // of pretending damage was taken, refresh the original per-mask
            // frost FSM (Frosted Idle / Frosted Antic Idle). This also covers
            // cases where the HUD was still appearing on the first frost edge.
            var m = current;
            if (!Enabled || !string.Equals(__2, "FROST DAMAGE", StringComparison.Ordinal)) return true;
            m.sendEvent.Invoke(null, m.frostRefresh);
            return false;
        }

        public void Dispose()
        {
            if (current == this) current = null;
            harmony.UnpatchSelf();
        }
    }
}
