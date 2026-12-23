using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JokesMod
{
    // The native doctor dialogue and Dust Shack merchant both address these
    // exact save records. This is an explicit quest replay, not a per-frame cheat.
    internal static class DoctorQuestReset
    {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        const string QuestName = "Doctor Curse Cure";
        const string ItemName = "Extractor Machine Pins";
        // The Act 3 Steel Spines pickup has a separate persisted scene bit.
        // PersistentItem.EnsureSetup derives both empty serialized IDs from
        // the native object name and the base scene name in Dust_Shack.unity.
        const string PinsScene = "Dust_Shack";
        const string PinsPickup = "Collectable Item Extractor Pins";
        static readonly string[] BooleanFields = {
            "MetBelltownDoctorDoor", "MetBelltownDoctorDoorAct3", "MetBelltownDoctor",
            "BelltownDoctorQuestOffered", "BelltownDoctorFixOffered", "BelltownDoctorMaggotSpoke",
            "BelltownDoctorLifebloodSpoke", "BelltownDoctorCuredCurse", "DustTradersOfferedPins"
        };

        internal static bool TryReset(out string message)
        {
            try
            {
                var gameType = GameType("GameManager");
                var heroType = GameType("HeroController");
                var game = RequireProperty(gameType, "SilentInstance").GetValue(null, null) as UnityEngine.Object;
                var hero = RequireProperty(heroType, "SilentInstance").GetValue(null, null) as UnityEngine.Object;
                if (game == null || hero == null ||
                    !(bool)RequireMethod(gameType, "IsGameplayScene", Type.EmptyTypes).Invoke(game, null) ||
                    (bool)RequireProperty(gameType, "IsInSceneTransition").GetValue(game, null) ||
                    !(bool)RequireMethod(heroType, "CanInput", Type.EmptyTypes).Invoke(hero, null))
                {
                    message = "Reset is available during normal gameplay, outside conversations or transitions.";
                    return false;
                }
                string scene = SceneManager.GetActiveScene().name;
                if (string.Equals(scene, "Belltown_room_doctor", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(scene, "Dust_Shack", StringComparison.OrdinalIgnoreCase))
                {
                    message = "Leave Yarnaby's clinic or the Dust Shack before resetting this quest.";
                    return false;
                }
                var data = RequireField(gameType, "playerData").GetValue(game);
                if (data == null) throw new InvalidOperationException("Player data not loaded.");
                var questVersion = RequireMethod(GameType("QuestManager"), "IncrementVersion", Type.EmptyTypes);
                var itemVersion = RequireMethod(GameType("CollectableItemManager"), "IncrementVersion", Type.EmptyTypes);
                var sceneData = RequireField(gameType, "sceneData").GetValue(game);
                var sceneSingleton = RequireProperty(GameType("SceneData"), "instance").GetValue(null, null);
                if (sceneData == null || !ReferenceEquals(sceneData, sceneSingleton))
                    throw new InvalidOperationException("Scene data not loaded.");
                ResetData(data, sceneData, delegate { questVersion.Invoke(null, null); itemVersion.Invoke(null, null); });
                message = "Doctor quest, related dialogues and Steel Spines reset. Reaccept Yarnaby's wish while cursed, then enter Dust Shack again. Existing Witch crest upgrades are preserved.";
                return true;
            }
            catch (Exception e)
            {
                message = "Doctor reset failed: " + e.GetBaseException().Message;
                return false;
            }
        }

        // Preflight all fields and named-list APIs before mutation. Roll back
        // just the affected values if an API call fails; leave other save data alone.
        internal static void ResetData(object data, object sceneData, Action invalidateUi)
        {
            var changes = new List<Change>();
            Type type = data.GetType();
            foreach (string name in BooleanFields) changes.Add(FieldChange(data, type, name, false));
            foreach (string name in DoctorDialogueResetData.BooleanFields) changes.Add(FieldChange(data, type, name, false));
            changes.Add(FieldChange(data, type, "BelltownDoctorConvo", 0));
            changes.Add(NamedChange(RequireField(type, "QuestCompletionData").GetValue(data), QuestName,
                new string[] { "HasBeenSeen", "IsAccepted", "CompletedCount" }));
            changes.Add(NamedChange(RequireField(type, "Collectables").GetValue(data), ItemName,
                new string[] { "Amount", "IsSeenMask", "AmountWhileHidden" }));
            changes.Add(NamedChange(RequireField(type, "MateriumCollected").GetValue(data), ItemName,
                new string[] { "IsCollected", "HasSeenInRelicBoard" }));
            changes.Add(PersistentPickupChange(sceneData));

            int applied = 0;
            try
            {
                for (; applied < changes.Count; ) changes[applied++].Apply();
                if (invalidateUi != null) invalidateUi();
            }
            catch
            {
                for (int i = applied - 1; i >= 0; --i) changes[i].Undo();
                throw;
            }
        }

        sealed class Change
        {
            internal Action Apply, Undo;
        }

        static Change FieldChange(object data, Type type, string name, object value)
        {
            var field = RequireField(type, name);
            if (field.FieldType != value.GetType() || field.IsInitOnly || field.IsStatic)
                throw new InvalidOperationException("Unexpected save field: " + name);
            object old = field.GetValue(data);
            return new Change { Apply = delegate { field.SetValue(data, value); }, Undo = delegate { field.SetValue(data, old); } };
        }

        static Change NamedChange(object list, string key, string[] expectedFields)
        {
            if (list == null) throw new InvalidOperationException("Missing save list: " + key);
            var get = RequireMethod(list.GetType(), "GetData", new Type[] { typeof(string) });
            Type record = get.ReturnType;
            if (!record.IsValueType) throw new InvalidOperationException("Unexpected save record: " + key);
            foreach (string field in expectedFields) RequireField(record, field);
            var set = RequireMethod(list.GetType(), "SetData", new Type[] { typeof(string), record });
            object old = get.Invoke(list, new object[] { key });
            object empty = Activator.CreateInstance(record);
            return new Change {
                Apply = delegate { set.Invoke(list, new object[] { key, empty }); },
                Undo = delegate { set.Invoke(list, new object[] { key, old }); }
            };
        }

        static Change PersistentPickupChange(object sceneData)
        {
            if (sceneData == null) throw new InvalidOperationException("Missing scene data.");
            var list = RequireProperty(sceneData.GetType(), "PersistentBools").GetValue(sceneData, null);
            if (list == null) throw new InvalidOperationException("Missing persistent boolean collection.");
            var type = list.GetType();
            MethodInfo get = null;
            foreach (var candidate in type.GetMethods(Flags))
            {
                var p = candidate.GetParameters();
                if (candidate.Name == "TryGetValue" && candidate.ReturnType == typeof(bool) &&
                    p.Length == 3 && p[0].ParameterType == typeof(string) && p[1].ParameterType == typeof(string) &&
                    p[2].ParameterType.IsByRef) { get = candidate; break; }
            }
            if (get == null) throw new MissingMethodException(type.FullName, "TryGetValue");
            var record = get.GetParameters()[2].ParameterType.GetElementType();
            var set = RequireMethod(type, "SetValue", new[] { record });
            var remove = RequireMethod(type, "Remove", new[] { typeof(string), typeof(string) });
            var args = new object[] { PinsScene, PinsPickup, null };
            bool had = (bool)get.Invoke(list, args);
            object old = args[2];
            return new Change {
                Apply = delegate {
                    if (had && !(bool)remove.Invoke(list, new object[] { PinsScene, PinsPickup }))
                        throw new InvalidOperationException("Steel Spines pickup record could not be cleared.");
                },
                Undo = delegate { if (had) set.Invoke(list, new[] { old }); }
            };
        }

        static Type GameType(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
        static FieldInfo RequireField(Type t, string n)
        {
            var f = t.GetField(n, Flags);
            if (f == null) throw new MissingFieldException(t.FullName, n);
            return f;
        }
        static PropertyInfo RequireProperty(Type t, string n)
        {
            var p = t.GetProperty(n, Flags);
            if (p == null) throw new MissingMemberException(t.FullName, n);
            return p;
        }
        static MethodInfo RequireMethod(Type t, string n, Type[] args)
        {
            var m = t.GetMethod(n, Flags, null, args, null);
            if (m == null) throw new MissingMethodException(t.FullName, n);
            return m;
        }
    }
}
