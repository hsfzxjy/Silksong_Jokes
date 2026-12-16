using System;
using System.Collections;
using JokesMod;

internal static class TestSceneAsset
{
    public enum State { None, Succeeded, Failed }

    public struct Handle : IEnumerator
    {
        public State Status { get; set; }
        public string Result { get; set; }
        public Exception OperationException { get; set; }
        public bool MoveNext() { return false; }
        public void Reset() { }
        public object Current { get { return null; } }
    }

    public sealed class FakeAsset
    {
        public Handle Next;
        public int Loads, Unloads;
        public Handle Load() { Loads++; return Next; }
        public void Unload() { Unloads++; }
    }

    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Main()
    {
        var fake = new FakeAsset();
        var asset = new SceneAsset<string>(fake);
        fake.Next = new Handle { Status = State.Succeeded, Result = "prefab" };
        Exception failure;
        Check(asset.Result(asset.Load(), out failure) == "prefab" && failure == null, "Success");
        var expected = new InvalidOperationException("unavailable source");
        fake.Next = new Handle { Status = State.Failed, OperationException = expected };
        Check(asset.Result(asset.Load(), out failure) == null && failure == expected, "Failure");
        asset.Unload();
        Check(fake.Loads == 2 && fake.Unloads == 1, "Lifecycle");
        Console.WriteLine("Passed: Scene asset handle success, failure and unload.");
    }
}
