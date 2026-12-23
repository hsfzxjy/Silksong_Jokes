using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace JokesMod
{
    // Each feature registers a section. Key bindings share validation and capture.
    internal sealed class JokesSettings
    {
        readonly ConfigFile config;
        readonly List<KeyBinding> bindings = new List<KeyBinding>();
        readonly List<Action> sections = new List<Action>();
        KeyBinding capturing;
        string error, toast;
        float toastUntil;
        Vector2 scroll;
        bool cursorOwned, previousCursorVisible;
        CursorLockMode previousCursorLock;
        internal ConfigEntry<KeyCode> OpenKey, SpawnKey, LockKey;
        internal ConfigEntry<bool> FixedPosition, AimEnabled;
        internal ConfigEntry<float> AimSpeed;
        internal ConfigEntry<bool> FishingMonstersEnabled, FishingBossesEnabled, FishingRegionOnly;
        internal ConfigEntry<int> FishingMonsterChance, MaxBiteWait, FishingBossPercent, FishingMaxPerCatch;
        internal bool IsOpen { get; private set; }
        internal int BossVerified;
        internal ConfigEntry<bool> BlueBlood, PersistentSalt, CursedMode, NoFrostDamage;
        internal bool DoctorResetRequested, BlueGrantRequested;
        bool confirmDoctorReset;
        internal string DoctorResetMessage, BlueGrantMessage;

        sealed class KeyBinding
        {
            internal readonly string Label;
            internal readonly ConfigEntry<KeyCode> Entry;
            internal KeyBinding(string label, ConfigEntry<KeyCode> entry) { Label = label; Entry = entry; }
        }

        internal JokesSettings(ConfigFile config)
        {
            this.config = config;
            var open = RegisterKey("General", "OpenSettings", "Open / close settings", KeyCode.F9);
            var spawn = RegisterKey("Fort cannon", "SpawnOrRemove", "Place / remove cannon", KeyCode.F10);
            var anchor = RegisterKey("Fort cannon", "ToggleFixedPosition", "Toggle fixed position", KeyCode.F11);
            OpenKey = open.Entry;
            SpawnKey = spawn.Entry;
            LockKey = anchor.Entry;
            FixedPosition = config.Bind("Fort cannon", "FixedPosition", false, "Lock the cart in place without locking the barrel.");
            AimEnabled = config.Bind("Fort cannon", "AimEnabled", true, "Aim with the game's horizontal movement while inside the cannon.");
            AimSpeed = config.Bind("Fort cannon", "AimSpeed", 85f, new ConfigDescription(
                "Aiming speed in degrees per second.", new AcceptableValueRange<float>(25f, 180f)));
            MaxBiteWait = config.Bind("Fishing", "MaxBiteWaitSeconds", 5,
                new ConfigDescription("Maximum seconds from valid bait waiting to an actual bite. Zero is vanilla.", new AcceptableValueRange<int>(0,60)));
            RegisterSection("Fishing", delegate {
                GUILayout.Label("Maximum bite wait: " + (MaxBiteWait.Value==0 ? "Vanilla" : MaxBiteWait.Value+" s"));
                int wait = Mathf.RoundToInt(GUILayout.HorizontalSlider(MaxBiteWait.Value,0,60));
                if(wait!=MaxBiteWait.Value)MaxBiteWait.Value=wait;
                GUILayout.Label("Does not change casting or reeling difficulty.");
            });
            FishingBossPercent = config.Bind("Fishing monsters","BossPercent",8,
                new ConfigDescription("Boss share of monster draws.",new AcceptableValueRange<int>(0,100)));
            FishingMaxPerCatch = config.Bind("Fishing monsters","MaxPerCatch",1,
                new ConfigDescription("Random count from 1 to this limit per catch.",new AcceptableValueRange<int>(1,10)));
            FishingMonstersEnabled = config.Bind("Fishing monsters", "Enabled", false,
                "Replace a successful catch with a random native enemy.");
            FishingBossesEnabled = config.Bind("Fishing monsters", "IncludeBosses", true, "Allow curated boss encounters.");
            FishingRegionOnly = config.Bind("Fishing monsters", "CurrentRegionOnly", false, "Catch only enemies native to the current map region.");
            FishingMonsterChance = config.Bind("Fishing monsters", "Chance", 100, new ConfigDescription(
                "Spawn chance per successful catch, in percent.", new AcceptableValueRange<int>(0, 100)));
            RegisterSection("Fishing monsters", delegate {
                bool enabled = GUILayout.Toggle(FishingMonstersEnabled.Value, "Reel in random monsters");
                if (enabled != FishingMonstersEnabled.Value) FishingMonstersEnabled.Value = enabled;
                if (!enabled) return;
                bool regional=GUILayout.Toggle(FishingRegionOnly.Value,"Current region only");
                if(regional!=FishingRegionOnly.Value)FishingRegionOnly.Value=regional;
                GUILayout.Label("Chance per successful catch: " + FishingMonsterChance.Value + "%");
                int chance = Mathf.RoundToInt(GUILayout.HorizontalSlider(FishingMonsterChance.Value, 0, 100));
                if (chance != FishingMonsterChance.Value) FishingMonsterChance.Value = chance;
                bool bosses = GUILayout.Toggle(FishingBossesEnabled.Value, "Include Boss encounters");
                if (bosses != FishingBossesEnabled.Value) FishingBossesEnabled.Value = bosses;
                if(bosses) {
                    GUILayout.Label("Verified Boss encounters: " + BossVerified + " / " + FishingBossCatalog.Rows.GetLength(0));
                    if(BossVerified<FishingBossCatalog.Rows.GetLength(0))GUILayout.Label("Full roster requires Architect 3.52.11 and its dependencies.");
                    GUILayout.Label("Boss " + FishingBossPercent.Value + "% / Normal " + (100-FishingBossPercent.Value) + "%");
                    int share=Mathf.RoundToInt(GUILayout.HorizontalSlider(FishingBossPercent.Value,0,100));
                    if(share!=FishingBossPercent.Value)FishingBossPercent.Value=share;
                }
                GUILayout.Label("Monsters per catch: 1 - " + FishingMaxPerCatch.Value);
                int max=Mathf.RoundToInt(GUILayout.HorizontalSlider(FishingMaxPerCatch.Value,1,10));
                if(max!=FishingMaxPerCatch.Value)FishingMaxPerCatch.Value=max;
                GUILayout.Label("AI activates only after landing.");
            });
            BlueBlood = config.Bind("Debuff", "BlueBlood", false, "Convert Hornet's health into native blue blood.");
            PersistentSalt = config.Bind("Debuff", "PersistentSalt", false, "Landing, wall contact and footsteps no longer remove salt.");
            CursedMode = config.Bind("Debuff", "CursedMode", false, "Enable native cursed mode.");
            NoFrostDamage = config.Bind("Debuff", "NoFrostDamage", false, "Keep Hornet frozen without frost damage.");
            RegisterSection("Debuff", delegate {
                BlueBlood.Value = GUILayout.Toggle(BlueBlood.Value, "Blue blood (plasmification)");
                BlueGrantRequested = GUILayout.Toggle(BlueGrantRequested, "Add 8 blue masks (once)");
                if (!string.IsNullOrEmpty(BlueGrantMessage)) GUILayout.Label(BlueGrantMessage);
                PersistentSalt.Value = GUILayout.Toggle(PersistentSalt.Value, "Keep salt on land and walls");
                CursedMode.Value = GUILayout.Toggle(CursedMode.Value, "Cursed mode");
                NoFrostDamage.Value = GUILayout.Toggle(NoFrostDamage.Value, "Frozen (no frost damage)");
                GUILayout.Label("These effects can be combined. Yarnaby's surgery clears them.");
                if (!confirmDoctorReset)
                {
                    if (GUILayout.Button("Reset Yarnaby's quest and items"))
                    {
                        confirmDoctorReset = true;
                        DoctorResetMessage = null;
                    }
                }
                else
                {
                    GUILayout.Label("Reset the doctor's progress in the loaded save?");
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Confirm reset"))
                    {
                        DoctorResetRequested = true;
                        confirmDoctorReset = false;
                    }
                    if (GUILayout.Button("Cancel")) confirmDoctorReset = false;
                    GUILayout.EndHorizontal();
                }
                if (!string.IsNullOrEmpty(DoctorResetMessage)) GUILayout.Label(DoctorResetMessage);
            });
            RegisterSection("General", delegate { DrawKey(open); });
            RegisterSection("Fort cannon", delegate {
                DrawKey(spawn);
                DrawKey(anchor);
                var fixedPosition = GUILayout.Toggle(FixedPosition.Value, "Fixed position (cannot be pushed)");
                if (fixedPosition != FixedPosition.Value) SetFixed(fixedPosition);
                var aim = GUILayout.Toggle(AimEnabled.Value, "Aim with the game's left / right movement");
                if (aim != AimEnabled.Value) { AimEnabled.Value = aim; config.Save(); }
                if (AimEnabled.Value)
                {
                    GUILayout.Label("Aim speed: " + Mathf.RoundToInt(AimSpeed.Value) + " deg/s");
                    float speed = Mathf.Round(GUILayout.HorizontalSlider(AimSpeed.Value, 25f, 180f));
                    if (speed != AimSpeed.Value) AimSpeed.Value = speed;
                }
                GUILayout.Label("Once the barrel settles, move left / right to aim. Attack still fires.");
            });
        }

        KeyBinding RegisterKey(string group, string name, string label, KeyCode defaultKey)
        {
            var binding = new KeyBinding(label, config.Bind(group, name, defaultKey, label));
            bindings.Add(binding);
            return binding;
        }

        void RegisterSection(string title, Action draw)
        {
            sections.Add(delegate {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(title);
                draw();
                GUILayout.EndVertical();
            });
        }

        internal bool Update()
        {
            if (!Application.isFocused) return IsOpen;
            if (capturing == null && Input.GetKeyDown(OpenKey.Value))
            {
                SetOpen(!IsOpen);
                return true;
            }
            return IsOpen;
        }

        void SetOpen(bool open)
        {
            IsOpen = open;
            error = null;
            if (open)
            {
                previousCursorVisible = Cursor.visible;
                previousCursorLock = Cursor.lockState;
                cursorOwned = true;
                MaintainCursor();
            }
            else
            {
                capturing = null;
                confirmDoctorReset = false;
                RestoreCursor();
                config.Save();
            }
        }

        // The game locks/hides the mouse during gameplay, and can do so again
        // when switching input devices or menus. Keep ownership only while our
        // settings are open, then return the exact state we borrowed.
        internal void MaintainCursor()
        {
            if (!IsOpen || !cursorOwned || !Application.isFocused) return;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        internal void RestoreCursor()
        {
            if (!cursorOwned) return;
            cursorOwned = false;
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
        }

        internal void SetFixed(bool value)
        {
            FixedPosition.Value = value;
            config.Save();
            toast = value ? "Jokes: cannon position locked" : "Jokes: cannon can move";
            toastUntil = Time.unscaledTime + 2.5f;
        }

        internal void Draw()
        {
            if (!IsOpen)
            {
                if (toast != null && Time.unscaledTime < toastUntil)
                    GUI.Box(new Rect((Screen.width - 310f) / 2f, 30f, 310f, 34f), toast);
                return;
            }
            MaintainCursor();
            var e = Event.current;
            if (capturing != null && e.type == EventType.KeyDown && e.keyCode != KeyCode.None)
            {
                KeyCode key = e.keyCode;
                e.Use();
                if (key == KeyCode.Escape) { capturing = null; error = null; }
                else if (key == KeyCode.LeftShift || key == KeyCode.RightShift ||
                         key == KeyCode.LeftControl || key == KeyCode.RightControl ||
                         key == KeyCode.LeftAlt || key == KeyCode.RightAlt)
                    error = "Choose a single key other than a modifier.";
                else
                {
                    var existing = bindings.Find(b => b != capturing && b.Entry.Value == key);
                    if (existing != null) error = key + " is already used by " + existing.Label + ".";
                    else
                    {
                        capturing.Entry.Value = key;
                        config.Save();
                        capturing = null;
                        error = null;
                    }
                }
            }

            float width = Mathf.Min(570f, Screen.width - 36f);
            float height = Mathf.Min(425f, Screen.height - 36f);
            var area = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            int previousDepth = GUI.depth;
            GUI.depth = -100;
            GUILayout.BeginArea(area, GUI.skin.window);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Jokes Settings");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", GUILayout.Width(85f)))
            {
                SetOpen(false);
            }
            GUILayout.EndHorizontal();
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var section in sections) section();
            GUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(error)) GUILayout.Label(error);
            GUILayout.EndArea();
            GUI.depth = previousDepth;
        }

        void DrawKey(KeyBinding binding)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(binding.Label);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(capturing == binding ? "Press key (Esc: cancel)" : binding.Entry.Value.ToString(), GUILayout.Width(164f)))
            {
                capturing = capturing == binding ? null : binding;
                error = null;
            }
            GUILayout.EndHorizontal();
        }
    }
}
