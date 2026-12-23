using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

// No game assembly is required: these signatures are the exact native
// and SilksongPrepatcher field-read forms the transpiler accepts.
internal class HeroController { public float GetTotalFrostSpeed() { return 0f; } }
internal class PlayerData { public bool hasDoubleJump; public bool GetBool(string name) { return hasDoubleJump; } }
namespace UnityEngine
{
    internal class GameObject { }
    internal static class Mathf
    {
        public static float Clamp01(float value) { return Math.Min(1f, Math.Max(0f, value)); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
    }
}
namespace JokesMod
{
    internal class FakeOption { public bool Value; }
    internal class JokesSettings { internal FakeOption NoFrostDamage = new FakeOption(); }
    internal static class TestFrostLayout
    {
        static readonly BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        static CodeInstruction Call(Type t, string name) { return new CodeInstruction(OpCodes.Call, t.GetMethod(name)); }
        static List<CodeInstruction> Build(bool prepatched, string name)
        {
            var instructions = new List<CodeInstruction>();
            instructions.Add(Call(typeof(HeroController), "GetTotalFrostSpeed"));
            if (prepatched)
            {
                instructions.Add(new CodeInstruction(OpCodes.Ldstr, name));
                instructions.Add(new CodeInstruction(OpCodes.Callvirt, typeof(PlayerData).GetMethod("GetBool")));
            }
            else instructions.Add(new CodeInstruction(OpCodes.Ldfld, typeof(PlayerData).GetField("hasDoubleJump")));
            instructions.Add(Call(typeof(UnityEngine.Mathf), "Clamp01"));
            return instructions;
        }
        static List<CodeInstruction> Patch(List<CodeInstruction> instructions)
        {
            return ((IEnumerable<CodeInstruction>)typeof(FrostDebuff).GetMethod("AdjustFrostTick", Static)
                .Invoke(null, new object[] { instructions })).ToList();
        }
        static void Check(bool prepatched)
        {
            var source = Build(prepatched, "hasDoubleJump");
            var patched = Patch(source);
            var helpers = patched.Select(x => x.operand as MethodInfo)
                .Where(m => m != null && m.DeclaringType == typeof(FrostDebuff)).Select(m => m.Name).ToArray();
            if (!helpers.SequenceEqual(new[]{"ForcedSpeed","EffectiveCloak","ForcedAmount"}) ||
                patched.Count != source.Count + 3)
                throw new Exception("Unexpected " + (prepatched ? "prepatched" : "native") + " layout");
        }
        static void Main()
        {
            Check(false); Check(true);
            try { Patch(Build(true, "hasDash")); throw new Exception("Unexpected field accepted"); }
            catch (TargetInvocationException e) { if (!(e.InnerException is InvalidOperationException)) throw; }
            Console.WriteLine("Frost layout PASS (native field, Prepatcher bool accessor, unrelated-field rejection)");
        }
    }
}
