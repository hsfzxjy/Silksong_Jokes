using System;
using System.Collections;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JokesMod
{
    [BepInPlugin("local.hsfzxjy.silksong.jokes", "Jokes", BuildInfo.Version)]
    [BepInDependency("org.silksong-modding.assethelper", "1.3.2")]
    [BepInDependency("com.cometcake575.architect", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        private FortCannon cannon;
        private FishingMonsters fishing;
        private FishingBiteTimer bite;
        private JokesSettings settings;
        private SaltDebuff salt;
        private PlasmiumDebuff plasma;
        private CurseDebuff curse;
        private FrostDebuff frost;
        private DoctorTreatment treatment;
        private void Awake()
        {
            try
            {
                settings = new JokesSettings(Config);
                cannon = new FortCannon(this, settings);
                try { bite = new FishingBiteTimer(this, settings); }
                catch (Exception e) { Logger.LogWarning("Fishing bite timer unavailable: " + e.GetBaseException()); }
                try { fishing = new FishingMonsters(this, settings); }
                catch (Exception e) { Logger.LogWarning("Fishing monsters unavailable: " + e.GetBaseException()); }
                try { salt = new SaltDebuff(settings); }
                catch (Exception e) { Logger.LogWarning("Persistent salt unavailable: " + e.GetBaseException()); }
                try { plasma = new PlasmiumDebuff(this); }
                catch (Exception e) { Logger.LogWarning("Blue blood unavailable: " + e.GetBaseException()); }
                try { curse = new CurseDebuff(this); }
                catch (Exception e) { Logger.LogWarning("Cursed mode unavailable: " + e.GetBaseException()); }
                try { frost = new FrostDebuff(settings); }
                catch (Exception e) { Logger.LogWarning("Frozen mode unavailable: " + e.GetBaseException()); }
                try { treatment = new DoctorTreatment(this, settings); }
                catch (Exception e) { Logger.LogWarning("Doctor treatment unavailable: " + e.GetBaseException()); }
                Logger.LogInfo("Jokes ready. Settings: " + settings.OpenKey.Value + ".");
            }
            catch (Exception e) { Logger.LogError(e); }
        }

        private void Update()
        {
            if (bite != null) bite.Update();
            if (settings != null)
            {
                if (plasma != null) plasma.Update(settings.BlueBlood.Value);
                if (curse != null) curse.Update(settings.CursedMode.Value);
                if (settings.BlueGrantRequested)
                {
                    settings.BlueGrantRequested = false;
                    string result;
                    try { BlueBloodGrant.TryGrant(out result); }
                    catch (Exception e) { result = "Blue blood grant failed: " + e.GetBaseException().Message; }
                    settings.BlueGrantMessage = result;
                    Report(result);
                }
                if (settings.DoctorResetRequested)
                {
                    settings.DoctorResetRequested = false;
                    string result;
                    try { DoctorQuestReset.TryReset(out result); }
                    catch (Exception e) { result = "Doctor reset failed: " + e.GetBaseException().Message; }
                    settings.DoctorResetMessage = result;
                    Report(result);
                }
            }
            if (settings != null && settings.Update()) return;
            if (cannon != null) cannon.Update();
            if (fishing != null) fishing.Update();
        }
        private void LateUpdate()
        {
            if (settings != null) settings.MaintainCursor();
            if (cannon != null && !settings.IsOpen) cannon.Aim();
        }
        private void OnGUI() { if (settings != null) settings.Draw(); }
        private void OnDisable() { if (settings != null) settings.RestoreCursor(); if (cannon != null) cannon.Clear(); }
        private void OnDestroy() { if (treatment != null) treatment.Dispose(); if (frost != null) frost.Dispose(); if (salt != null) salt.Dispose(); if (plasma != null) plasma.Dispose(); if (curse != null) curse.Dispose(); if (bite != null) bite.Dispose(); if (fishing != null) fishing.Dispose(); if (cannon != null) cannon.Dispose(); }
        internal void Report(string s) { Logger.LogInfo(s); }
        internal void Warn(string s) { Logger.LogWarning(s); }
    }

    internal sealed class FortCannon
    {
        // This is the wheeled variant. The original cannon_control FSM, detector,
        // hit response, visuals, audio and Rigidbody2D are retained as supplied.
        const string SourceRoom = "Bay_Fort_11";
        const string SourceObject = "Pirate_Cannon_Cart Variant";
        const int Terrain = 1 << 8;
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        readonly SceneAsset<GameObject> asset;
        readonly Plugin owner;
        readonly JokesSettings settings;
        readonly FieldInfo heroInput, inputActions, moveVector, xMin, xMax;
        readonly PropertyInfo moveValue, fsmStates, stateName, stateActions, floatValue;
        readonly FieldInfo fireAnticAngle;
        readonly Type animateRotation;
        object anticAction, stockAnticAngle, manualAnticAngle;
        Component cartConstraint;
        Rigidbody2D cartBody;
        Transform barrelTransform;
        bool aimFailed, locked;
        readonly Type waterType, constrainType, fsmType;
        readonly PropertyInfo gameInstance, heroInstance, transitioning, waterHeight, fsmState, fsmName;
        readonly MethodInfo isGameplay, isPaused, isWaterHazard;
        readonly FieldInfo xClamp, yClamp, yMin, yMax, localSpace, cutVelocity;
        GameObject clone;
        Component cannonFsm;
        bool loading;
        int requestId;

        internal FortCannon(Plugin owner, JokesSettings settings)
        {
            this.owner = owner;
            this.settings = settings;
            asset = SceneAsset<GameObject>.FromScene(SourceRoom, SourceObject);
            var game = GameType("GameManager");
            var hero = GameType("HeroController");
            waterType = GameType("SurfaceWaterRegion");
            constrainType = GameType("ConstrainPosition");
            fsmType = Type.GetType("PlayMakerFSM, PlayMaker", true);
            gameInstance = Property(game, "SilentInstance");
            heroInstance = Property(hero, "SilentInstance");
            transitioning = Property(game, "IsInSceneTransition");
            waterHeight = Property(waterType, "HeroSurfaceY");
            fsmState = Property(fsmType, "ActiveStateName");
            fsmName = Property(fsmType, "FsmName");
            fsmStates = Property(fsmType, "FsmStates");
            var stateType = fsmStates.PropertyType.GetElementType();
            stateName = Property(stateType, "Name");
            stateActions = Property(stateType, "Actions");
            animateRotation = GameType("HutongGames.PlayMaker.Actions.AnimateRotationToV2");
            fireAnticAngle = Field(animateRotation, "toValue");
            floatValue = Property(fireAnticAngle.FieldType, "Value");
            heroInput = Field(hero, "inputHandler");
            inputActions = Field(heroInput.FieldType, "inputActions");
            moveVector = Field(inputActions.FieldType, "MoveVector");
            moveValue = Property(moveVector.FieldType, "Vector");
            isGameplay = game.GetMethod("IsGameplayScene", Flags);
            isPaused = game.GetMethod("IsGamePaused", Flags);
            isWaterHazard = Property(waterType, "IsFlowHazard").GetGetMethod(true);
            xClamp = Field(constrainType, "constrainX");
            xMin = Field(constrainType, "xMin");
            xMax = Field(constrainType, "xMax");
            yClamp = Field(constrainType, "constrainY");
            yMin = Field(constrainType, "yMin");
            yMax = Field(constrainType, "yMax");
            localSpace = Field(constrainType, "localSpace");
            cutVelocity = Field(constrainType, "cutVelocityOnConstrain");
            SceneManager.activeSceneChanged += SceneChanged;
        }

        internal void Update()
        {
            if (!Application.isFocused) return;
            bool spawnPressed = Input.GetKeyDown(settings.SpawnKey.Value);
            bool lockPressed = Input.GetKeyDown(settings.LockKey.Value);
            if (!spawnPressed && !lockPressed && (cartBody == null || locked == settings.FixedPosition.Value)) return;
            try
            {
                var hero = GameplayHero();
                if (hero == null) return;
                if (lockPressed)
                {
                    settings.SetFixed(!settings.FixedPosition.Value);
                    ApplyLock();
                    return;
                }
                if (cartBody != null && locked != settings.FixedPosition.Value) ApplyLock();
                if (!spawnPressed) return;
                if (clone != null)
                {
                    // Never destroy a native FSM while it is holding the player.
                    string state = (string)fsmState.GetValue(cannonFsm, null);
                    if (state == "Idle") Clear();
                    return;
                }
                if (!loading) owner.StartCoroutine(Place(SceneManager.GetActiveScene(), ++requestId));
            }
            catch (Exception ex) { owner.Warn(ex.GetBaseException().ToString()); }
        }

        internal void Aim()
        {
            if (cannonFsm == null || barrelTransform == null || aimFailed || !Application.isFocused) return;
            try
            {
                string state = (string)fsmState.GetValue(cannonFsm, null);
                if (state == "Idle") RestoreAntic();
                if (state != "Ready" || !settings.AimEnabled.Value) return;
                var hero = GameplayHero();
                if (hero == null) return;
                var input = heroInput.GetValue(hero);
                var actions = input == null ? null : inputActions.GetValue(input);
                var move = actions == null ? null : moveVector.GetValue(actions);
                if (move == null) return;
                float x = ((Vector2)moveValue.GetValue(move, null)).x;
                if (Mathf.Abs(x) < 0.15f) return;
                // Positive Z rotates an upward-facing muzzle to the left.
                float current = Mathf.DeltaAngle(0f, barrelTransform.localEulerAngles.z);
                float next = Mathf.Clamp(current - x * settings.AimSpeed.Value * Time.deltaTime, -65f, 65f);
                // Bind to the live Fire Antic action after the clone finished
                // initializing. A variable cached while the clone was inactive
                // is not a reliable handle to the value this action reads.
                SetAnticAngle(Mathf.Repeat(next, 360f));
                barrelTransform.localRotation = Quaternion.Euler(0f, 0f, next);
                // Native Fire uses the two markers under Barrel; no velocity
                // override or modification of the actual Fire state is needed.
            }
            catch (Exception e)
            {
                owner.Warn("Jokes could not aim: " + e.GetBaseException().Message);
                RestoreAntic();
                aimFailed = true; // Keep the stock cannon working on API mismatch.
            }
        }

        void SetAnticAngle(float angle)
        {
            if (anticAction == null)
            {
                var states = (Array)fsmStates.GetValue(cannonFsm, null);
                foreach (var state in states)
                {
                    if ((string)stateName.GetValue(state, null) != "Fire Antic") continue;
                    foreach (var action in (Array)stateActions.GetValue(state, null))
                    {
                        if (action == null || !animateRotation.IsInstanceOfType(action)) continue;
                        var original = fireAnticAngle.GetValue(action);
                        var manual = Activator.CreateInstance(fireAnticAngle.FieldType);
                        floatValue.SetValue(manual, angle, null);
                        fireAnticAngle.SetValue(action, manual);
                        anticAction = action;
                        stockAnticAngle = original;
                        manualAnticAngle = manual;
                        return;
                    }
                }
                throw new MissingMemberException("The original Fire Antic rotation action was not found.");
            }
            floatValue.SetValue(manualAnticAngle, angle, null);
        }

        void RestoreAntic()
        {
            if (anticAction != null) fireAnticAngle.SetValue(anticAction, stockAnticAngle);
            anticAction = stockAnticAngle = manualAnticAngle = null;
        }

        void ApplyLock()
        {
            if (cartBody == null || cartConstraint == null) return;
            bool freeze = settings.FixedPosition.Value;
            if (freeze)
            {
                float x = cartBody.position.x;
                xMin.SetValue(cartConstraint, x);
                xMax.SetValue(cartConstraint, x);
                cartBody.linearVelocity = Vector2.zero;
            }
            xClamp.SetValue(cartConstraint, freeze);
            if (freeze) cartBody.constraints |= RigidbodyConstraints2D.FreezePositionX;
            else
            {
                cartBody.constraints &= ~RigidbodyConstraints2D.FreezePositionX;
                cartBody.linearVelocity = Vector2.zero;
            }
            locked = freeze;
        }

        IEnumerator Place(Scene scene, int token)
        {
            loading = true;
            try
            {
                var handle = asset.Load();
                yield return handle;
                if (token != requestId || SceneManager.GetActiveScene() != scene) yield break;
                Exception error;
                var prefab = asset.Result(handle, out error);
                if (prefab == null)
                {
                    owner.Warn("Could not repack the original Fort cannon: " + error);
                    yield break;
                }
                Component hero = GameplayHero();
                if (hero == null) yield break;
                TryPlace(prefab, hero.transform.position, scene);
            }
            finally { loading = false; }
        }

        void TryPlace(GameObject prefab, Vector3 hero, Scene scene)
        {
            Vector3 point;
            bool floats;
            if (!SpawnPoint(scene, hero, out point, out floats))
            {
                owner.Warn("Jokes: no suitable floor or water surface near Hornet.");
                return;
            }
            var staging = new GameObject("Jokes staging");
            staging.SetActive(false);
            GameObject cart = null;
            try
            {
                // Instantiating under an inactive parent prevents native Awake/OnEnable
                // until all scene-specific position settings are replaced on this copy.
                cart = UnityEngine.Object.Instantiate(prefab, staging.transform, false);
                cart.SetActive(false);
                cart.transform.SetParent(null, false);
                SceneManager.MoveGameObjectToScene(cart, scene);
                cart.name = "Jokes | " + SourceObject;
                cart.transform.SetPositionAndRotation(point, Quaternion.identity);

                var body = cart.GetComponent<Rigidbody2D>();
                var constraint = cart.GetComponent(constrainType);
                var barrel = cart.transform.Find("Barrel");
                var detector = cart.transform.Find("Hero Detector");
                if (body == null || constraint == null || barrel == null || detector == null)
                    throw new InvalidOperationException("The original wheeled cannon topology changed.");
                Component control = null;
                foreach (var fsm in cart.GetComponents(fsmType))
                    if ((string)fsmName.GetValue(fsm, null) == "cannon_control") control = fsm;
                if (control == null) throw new InvalidOperationException("Original cannon_control FSM missing.");

                // Move the original cart rail to the new surface. Preserve velocity
                // on the horizontal axis; the base game's attack/collision moves it.
                xClamp.SetValue(constraint, false);
                yClamp.SetValue(constraint, true);
                yMin.SetValue(constraint, point.y);
                yMax.SetValue(constraint, point.y);
                localSpace.SetValue(constraint, false);
                cutVelocity.SetValue(constraint, false);
                body.position = point;
                body.gravityScale = 0f;
                body.constraints |= RigidbodyConstraints2D.FreezePositionY | RigidbodyConstraints2D.FreezeRotation;

                // Preserve the authored barrel angle: native Init reads it into
                // Fire Angle, then resets the barrel to upright while waiting.
                // Cannon Fall uses that saved angle when Hornet enters.
                clone = cart;
                cannonFsm = control;
                cartBody = body;
                cartConstraint = constraint;
                barrelTransform = barrel;
                aimFailed = false;
                locked = false;
                ApplyLock();
                cart.SetActive(true);
                owner.Report("Jokes: placed original Fort cannon/cart + cannon_control in " + scene.name +
                    (floats ? " at water surface " : " on floor ") + point + ".");
            }
            catch (Exception e)
            {
                if (cart != null) UnityEngine.Object.Destroy(cart);
                ForgetCart();
                owner.Warn(e.GetBaseException().ToString());
            }
            finally { UnityEngine.Object.Destroy(staging); }
        }

        bool SpawnPoint(Scene scene, Vector3 hero, out Vector3 point, out bool floats)
        {
            var waters = UnityEngine.Object.FindObjectsByType(waterType, FindObjectsSortMode.None);
            foreach (float offset in new[] { 3.25f, -3.25f, 2.4f, -2.4f })
            {
                float x = hero.x + offset;
                if (Physics2D.Linecast(hero, new Vector2(x, hero.y), Terrain).collider != null) continue;
                var ground = Physics2D.Raycast(new Vector2(x, hero.y + 0.7f), Vector2.down, 5.6f, Terrain);
                float y = ground.collider != null && ground.normal.y > 0.25f ?
                    ground.point.y + 0.57f : float.NegativeInfinity;
                bool water = false;
                foreach (var obj in waters)
                {
                    var region = obj as Behaviour;
                    if (region == null || !region.isActiveAndEnabled || region.gameObject.scene != scene ||
                        (isWaterHazard != null && (bool)isWaterHazard.Invoke(region, null))) continue;
                    var col = region.GetComponent<BoxCollider2D>();
                    if (col == null || !col.enabled) continue;
                    var b = col.bounds;
                    if (x < b.min.x + 0.35f || x > b.max.x - 0.35f) continue;
                    float surface = (float)waterHeight.GetValue(region, null);
                    if (surface > hero.y + 1.6f || surface < hero.y - 5f) continue;
                    if (surface + 0.35f >= y)
                    {
                        y = surface + 0.35f;
                        water = true;
                    }
                }
                if (float.IsNegativeInfinity(y)) continue;
                if (Physics2D.Linecast(new Vector2(x, y + 0.1f), new Vector2(x, y + 3.75f), Terrain).collider != null) continue;
                point = new Vector3(x, y, hero.z - 0.05f);
                floats = water;
                return true;
            }
            point = Vector3.zero;
            floats = false;
            return false;
        }

        Component GameplayHero()
        {
            var manager = gameInstance.GetValue(null, null) as Component;
            if (manager == null || !(bool)isGameplay.Invoke(manager, null) || (bool)isPaused.Invoke(manager, null) ||
                (bool)transitioning.GetValue(manager, null)) return null;
            return heroInstance.GetValue(null, null) as Component;
        }

        void SceneChanged(Scene oldScene, Scene newScene)
        {
            // Unity owns the clone's lifetime in the old room. Let the game's normal
            // transition remove it rather than interrupting its interaction FSM.
            ForgetCart();
            requestId++;
        }

        internal void Clear()
        {
            requestId++;
            if (clone != null) UnityEngine.Object.Destroy(clone);
            ForgetCart();
        }

        void ForgetCart()
        {
            clone = null;
            cannonFsm = null;
            cartBody = null;
            cartConstraint = null;
            barrelTransform = null;
            RestoreAntic();
            aimFailed = false;
            locked = false;
        }

        internal void Dispose()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            Clear();
            asset.Unload();
        }

        static Type GameType(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
        static PropertyInfo Property(Type type, string name)
        {
            var value = type.GetProperty(name, Flags);
            if (value == null) throw new MissingMemberException(type.FullName, name);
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
