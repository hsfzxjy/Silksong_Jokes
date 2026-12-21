using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JokesMod
{
    internal sealed class FishingMonsters
    {
        const int Terrain = 1 << 8;
        const int MaxAlive = 3;
        const string PatchId = "local.hsfzxjy.silksong.jokes.fishing";
        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        readonly Plugin plugin;
        readonly JokesSettings settings;
        readonly Harmony harmony = new Harmony(PatchId);
        readonly System.Random random = new System.Random();
        readonly List<Spawned> living = new List<Spawned>();
        sealed class Spawned
        {
            internal readonly GameObject Actor;
            internal readonly Entry Source;
            internal Spawned(GameObject actor, Entry source) { Actor = actor; Source = source; }
        }
        readonly Type reelbug, healthManager, constrainPosition;
        readonly PropertyInfo state, stateName, owner, heroInstance, gameInstance;
        readonly MethodInfo isGameplay;
        readonly List<Entry> entries = new List<Entry>();
        static FishingMonsters current;
        Coroutine pending;
        bool loading;
        int last = -1;

        sealed class Entry
        {
            internal readonly string Room, Name;
            internal SceneAsset<GameObject> Asset;
            internal GameObject Prefab;
            internal bool Unavailable;
            internal Entry(string room, string name) { Room = room; Name = name; }
        }

        internal FishingMonsters(Plugin plugin, JokesSettings settings)
        {
            this.plugin = plugin;
            this.settings = settings;
            reelbug = GameType("ReelbugEnemy");
            healthManager = GameType("HealthManager");
            constrainPosition = GameType("ConstrainPosition");
            heroInstance = GameType("HeroController").GetProperty("SilentInstance", Members);
            var game = GameType("GameManager");
            gameInstance = game.GetProperty("SilentInstance", Members);
            isGameplay = game.GetMethod("IsGameplayScene", Members);
            // The native reelbug template enters Catch only after the line has
            // finished reeling in. Its first action is this camera shake, also
            // used elsewhere, so additionally require Catch and ReelbugEnemy.
            var action = GameType("HutongGames.PlayMaker.Actions.DoCameraShakeV4");
            state = action.GetProperty("State", Members);
            stateName = state.PropertyType.GetProperty("Name", Members);
            owner = action.GetProperty("Owner", Members);
            if (stateName == null || owner == null || heroInstance == null || gameInstance == null || isGameplay == null)
                throw new MissingMemberException("Fishing catch hook is not compatible with this game version.");
            var method = action.GetMethod("OnEnter", Members | BindingFlags.DeclaredOnly,
                null, Type.EmptyTypes, null);
            if (method == null) throw new MissingMethodException(action.FullName, "OnEnter");
            var rows = FishingEnemyCatalog.Rows;
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                try
                {
                    var entry = new Entry(rows[i, 0], rows[i, 2]);
                    entry.Asset = SceneAsset<GameObject>.FromScene(entry.Room, rows[i, 1]);
                    entries.Add(entry);
                }
                catch (Exception ex) { plugin.Warn("Fishing monsters: " + rows[i, 2] + ": " + ex.GetBaseException().Message); }
            }
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(FishingMonsters).GetMethod("OnShake", Members)));
            current = this;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            plugin.Report("Fishing monsters: registered " + entries.Count + " original enemy candidates.");
        }

        static Type GameType(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }

        static void OnShake(object __instance)
        {
            var feature = current;
            if (feature == null || !feature.settings.FishingMonstersEnabled.Value || feature.loading) return;
            try { feature.OnCatch(__instance); }
            catch (Exception ex) { feature.plugin.Warn("Fishing monsters: " + ex.GetBaseException().Message); }
        }

        void OnCatch(object action)
        {
            var nativeState = state.GetValue(action, null);
            if (nativeState == null || !Equals(stateName.GetValue(nativeState, null), "Catch")) return;
            var fish = owner.GetValue(action, null) as GameObject;
            if (fish == null || fish.GetComponent(reelbug) == null) return;
            var scene = SceneManager.GetActiveScene();
            var manager = gameInstance.GetValue(null, null) as Component;
            if (manager == null || !(bool)isGameplay.Invoke(manager, null)) return;

            Reap();
            if (living.Count >= MaxAlive || random.Next(100) >= settings.FishingMonsterChance.Value) return;
            Vector3 selected;
            if (!TryFindBank(fish.transform.position, out selected)) return;
            int index = -1, seen = 0;
            for (int i = 0; i < entries.Count; i++)
                if (i != last && !entries[i].Unavailable && random.Next(++seen) == 0) index = i;
            if (index < 0 && last >= 0 && !entries[last].Unavailable) index = last;
            if (index < 0) return;
            var entry = entries[index];

            loading = true;
            pending = plugin.StartCoroutine(Spawn(scene, selected, entry, index));
        }

        bool TryFindBank(Vector3 near, out Vector3 point)
        {
            // Try solid terrain beside Hornet, never spawn in deep water
            // just because the fish was pulled from it.
            var hero = heroInstance.GetValue(null, null) as Component;
            if (hero == null) { point = default(Vector3); return false; }
            var p = hero.transform.position;
            float direction = near.x < p.x ? -1f : 1f;
            for (int i = 0; i < 6; i++)
            {
                float x = p.x + direction * (i % 2 == 0 ? 1f : -1f) * (2.3f + (i / 2) * 1.35f);
                if (Physics2D.Linecast(new Vector2(p.x, p.y + 0.8f), new Vector2(x, p.y + 0.8f), Terrain).collider) continue;
                var ground = Physics2D.Raycast(new Vector2(x, p.y + 1.25f), Vector2.down, 4f, Terrain);
                if (!ground.collider || ground.normal.y < 0.6f) continue;
                var center = ground.point + Vector2.up * 0.95f;
                if (Physics2D.OverlapBox(center, new Vector2(1.15f, 1.6f), 0f, Terrain)) continue;
                point = new Vector3(center.x, center.y, p.z);
                return true;
            }
            point = default(Vector3);
            return false;
        }

        IEnumerator Spawn(Scene scene, Vector3 point, Entry entry, int index)
        {
            try
            {
                // Wait until the game's catch FSM has completed its current step.
                yield return null;
                if (entry.Prefab == null)
                {
                    IEnumerator handle;
                    try { handle = entry.Asset.Load(); }
                    catch (Exception ex) { plugin.Warn("Fishing monsters: " + ex.GetBaseException().Message); yield break; }
                    yield return handle;
                    Exception error;
                    entry.Prefab = entry.Asset.Result(handle, out error);
                    if (entry.Prefab == null)
                    {
                        entry.Unavailable = true;
                        plugin.Warn("Fishing monsters: could not load " + entry.Name + " (" + error + ")");
                        yield break;
                    }
                }
                if (scene != SceneManager.GetActiveScene() || !settings.FishingMonstersEnabled.Value) yield break;
                try
                {
                    var prefab = entry.Prefab;
                    if (prefab.GetComponent(healthManager) == null)
                    {
                        entry.Unavailable = true;
                        plugin.Warn("Fishing monsters: invalid enemy " + entry.Name);
                        yield break;
                    }
                    var stage = new GameObject("Jokes fishing staging");
                    stage.SetActive(false);
                    GameObject enemy = null;
                    try
                    {
                        enemy = UnityEngine.Object.Instantiate(prefab, stage.transform, false);
                        enemy.SetActive(false);
                        enemy.transform.SetParent(null, false);
                        SceneManager.MoveGameObjectToScene(enemy, scene);
                        enemy.name = "Jokes Fishing | " + entry.Name;
                        enemy.transform.position = point;
                        // Strip room coordinates and prevent this clone from writing
                        // the serialized source enemy's persistent state.
                        foreach (var clamp in enemy.GetComponentsInChildren(constrainPosition, true))
                        {
                            var behaviour = clamp as Behaviour;
                            if (behaviour != null) behaviour.enabled = false;
                        }
                        foreach (var behaviour in enemy.GetComponentsInChildren<MonoBehaviour>(true))
                        {
                            if (behaviour == null) continue;
                            var t = behaviour.GetType();
                            if (t.GetField("itemData", Members) == null) continue;
                            var noSave = t.GetField("dontSave", Members);
                            if (noSave != null && noSave.FieldType == typeof(bool)) noSave.SetValue(behaviour, true);
                        }
                        var hp = enemy.GetComponent(healthManager);
                        var ignore = healthManager.GetField("ignorePersistence", Members);
                        if (ignore != null && ignore.FieldType == typeof(bool)) ignore.SetValue(hp, true);
                        enemy.SetActive(true);
                        living.Add(new Spawned(enemy, entry));
                        last = index;
                        plugin.Report("Fishing monsters: reeled in " + entry.Name + " in " + scene.name + ".");
                    }
                    catch { if (enemy != null) UnityEngine.Object.Destroy(enemy); throw; }
                    finally { UnityEngine.Object.Destroy(stage); }
                }
                catch (Exception ex) { plugin.Warn("Fishing monsters: " + ex.GetBaseException()); }
            }
            finally
            {
                loading = false;
                pending = null;
                if (!living.Exists(x => x.Source == entry))
                {
                    entry.Asset.Unload();
                    entry.Prefab = null;
                }
            }
        }

        void OnSceneUnloaded(Scene scene) { Reap(); }

        void Reap()
        {
            for (int i = living.Count - 1; i >= 0; i--)
            {
                var old = living[i];
                if (old.Actor != null && old.Actor.activeInHierarchy) continue;
                if (old.Actor != null) UnityEngine.Object.Destroy(old.Actor);
                living.RemoveAt(i);
                if (!living.Exists(x => x.Source == old.Source))
                {
                    old.Source.Asset.Unload();
                    old.Source.Prefab = null;
                }
            }
        }

        internal void Dispose()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            if (current == this) current = null;
            harmony.UnpatchSelf();
            if (pending != null) plugin.StopCoroutine(pending);
            foreach (var enemy in living) if (enemy.Actor != null) UnityEngine.Object.Destroy(enemy.Actor);
            foreach (var entry in entries) if (entry.Asset != null) entry.Asset.Unload();
            living.Clear();
        }
    }
}

