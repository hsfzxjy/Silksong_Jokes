using System;
using System.Collections;
using System.Reflection;

namespace JokesMod
{
    // Keep AssetHelper and Unity Addressables runtime-only; CI can compile
    // without the game's managed assemblies. Preserve the native yield handle.
    internal sealed class SceneAsset<T> where T : class
    {
        readonly object asset;
        readonly MethodInfo load, unload;
        readonly PropertyInfo status, result, error;
        readonly object succeeded;

        internal static SceneAsset<T> FromScene(string scene, string path)
        {
            var type = Type.GetType("Silksong.AssetHelper.ManagedAssets.ManagedAsset`1, AssetHelper", true)
                .MakeGenericType(typeof(T));
            var factory = type.GetMethod("FromSceneAsset", new[] { typeof(string), typeof(string) });
            if (factory == null) throw new MissingMethodException(type.FullName, "FromSceneAsset");
            return new SceneAsset<T>(factory.Invoke(null, new object[] { scene, path }));
        }

        internal SceneAsset(object asset)
        {
            if (asset == null) throw new ArgumentNullException("asset");
            this.asset = asset;
            Type t = asset.GetType();
            load = t.GetMethod("Load", Type.EmptyTypes);
            unload = t.GetMethod("Unload", Type.EmptyTypes);
            if (load == null || unload == null) throw new MissingMethodException(t.FullName, "Load/Unload");
            Type handle = load.ReturnType;
            status = handle.GetProperty("Status");
            result = handle.GetProperty("Result");
            error = handle.GetProperty("OperationException");
            if (status == null || result == null || error == null || !typeof(IEnumerator).IsAssignableFrom(handle))
                throw new InvalidOperationException("Unsupported AssetHelper scene handle: " + handle.FullName);
            succeeded = Enum.Parse(status.PropertyType, "Succeeded");
        }

        internal IEnumerator Load() { return (IEnumerator)load.Invoke(asset, null); }

        internal T Result(IEnumerator handle, out Exception failure)
        {
            if (Equals(status.GetValue(handle, null), succeeded))
            {
                failure = null;
                return result.GetValue(handle, null) as T;
            }
            failure = error.GetValue(handle, null) as Exception;
            return null;
        }

        internal void Unload() { unload.Invoke(asset, null); }
    }
}
