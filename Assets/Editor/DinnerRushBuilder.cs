using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinnerRush.EditorTools
{
    /// <summary>
    /// Builds the whole game from the imported Kenney assets:
    ///   materials, UI sprites, animator controller, prefabs, config assets and the DinnerRush scene.
    /// Run it from the menu:  Dinner Rush > Rebuild Everything.
    /// Everything it creates is a normal asset / scene object, so it can be tweaked by hand afterwards
    /// (but running the builder again overwrites the scene and the prefabs; config VALUES are kept).
    /// </summary>
    public static partial class DinnerRushBuilder
    {
        // ---------- paths ----------
        const string Kenney = "Assets/ThirdParty/Kenney/";
        const string ArtDir = "Assets/Art";
        const string MatDir = "Assets/Art/Materials";
        const string UIDir = "Assets/Art/UI";
        const string PrefabDir = "Assets/Prefabs";
        const string ConfigDir = "Assets/Config";
        const string ScenePath = "Assets/Scenes/DinnerRush.unity";

        // ---------- scale ----------
        const float S = 0.2f;            // Kenney furniture kit is modelled 5x too big for our world
        const float CharScale = 1.8f;    // mini characters end up about 1.2 m tall
        const float WallHeight = 0.85f;  // walls are squashed a little so they hide less from the camera

        // ---------- restaurant layout (metres) ----------
        const float XMin = -10f, XMax = 10f, ZMin = -6f, ZMax = 6f;
        const float DividerX = -4f;      // wall between kitchen (west) and dining room (east)

        static int obstacleLayer;
        static Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static RuntimeAnimatorController characterController;
        static GameConfig gameConfig;
        static RatingConfig ratingConfig;
        static Sprite starSprite, roundedSprite;
        static Font headingFont, bodyFont;

        [MenuItem("Dinner Rush/Rebuild Everything")]
        public static void BuildAll()
        {
            foreach (var d in new[] { ArtDir, MatDir, UIDir, PrefabDir, ConfigDir, "Assets/Art/Animations" })
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();

            obstacleLayer = EnsureLayer("Obstacle");
            BuildMaterials();
            BuildSprites();
            BuildAnimator();
            headingFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/kenvector_future.ttf");
            bodyFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/kenvector_future_thin.ttf");
            BuildConfigsAndPrefabs();
            BuildScene();
            AssetDatabase.SaveAssets();

            // Re-import the generated prefabs. Without this Unity can keep a stale imported copy in which
            // the reference to the freshly written animator controller is missing (characters would not animate).
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabDir }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            Debug.Log("Dinner Rush: build finished. Scene saved to " + ScenePath);
        }

        // =====================================================================
        //  PROJECT SETUP
        // =====================================================================

        /// <summary>Adds a physics layer if it does not exist yet and returns its index.</summary>
        static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            for (int i = 6; i < layers.arraySize; i++)
            {
                SerializedProperty p = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(p.stringValue)) continue;
                p.stringValue = name;
                tagManager.ApplyModifiedProperties();
                return i;
            }
            Debug.LogError("No free layer slot for " + name);
            return 0;
        }

        // =====================================================================
        //  MATERIALS
        // =====================================================================

        static Material Mat(string name, Color color, float smoothness = 0.15f)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        static void BuildMaterials()
        {
            Mat("FloorDining", new Color(0.72f, 0.52f, 0.36f));
            Mat("FloorDiningDark", new Color(0.66f, 0.47f, 0.32f));
            Mat("FloorKitchenLight", new Color(0.88f, 0.88f, 0.86f), 0.35f);
            Mat("FloorKitchenDark", new Color(0.55f, 0.6f, 0.64f), 0.35f);
            Mat("Sidewalk", new Color(0.5f, 0.5f, 0.52f));
            Mat("Ground", new Color(0.16f, 0.17f, 0.22f));
            Mat("Curb", new Color(0.25f, 0.2f, 0.2f));
            Mat("RatBody", new Color(0.42f, 0.4f, 0.4f));
            Mat("RatPink", new Color(0.95f, 0.6f, 0.65f));
            Mat("Black", new Color(0.04f, 0.04f, 0.05f));
            Mat("HoleRim", new Color(0.35f, 0.24f, 0.17f));
            Mat("Sauce", new Color(0.78f, 0.2f, 0.12f), 0.6f);
            Mat("SauceLight", new Color(0.93f, 0.62f, 0.2f), 0.6f);
            Mat("White", new Color(0.96f, 0.96f, 0.96f));
            Mat("Paper", new Color(0.95f, 0.93f, 0.85f));
            Mat("Cloth", new Color(0.78f, 0.22f, 0.2f));

            // Transparent unlit material for the inspector's view cone.
            string conePath = MatDir + "/ViewCone.mat";
            var cone = AssetDatabase.LoadAssetAtPath<Material>(conePath);
            if (cone == null)
            {
                cone = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(cone, conePath);
            }
            cone.SetFloat("_Surface", 1f);
            cone.SetFloat("_Blend", 0f);
            cone.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            cone.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            cone.SetFloat("_ZWrite", 0f);
            cone.SetFloat("_Cull", 0f);
            cone.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            cone.SetOverrideTag("RenderType", "Transparent");
            cone.renderQueue = (int)RenderQueue.Transparent;
            cone.SetColor("_BaseColor", new Color(1f, 0.9f, 0.2f, 0.22f));
            EditorUtility.SetDirty(cone);
            mats["ViewCone"] = cone;
        }

        // =====================================================================
        //  UI SPRITES (drawn in code so no extra art files are needed)
        // =====================================================================

        static void BuildSprites()
        {
            starSprite = SaveSprite("star", DrawStar(128), Vector4.zero);
            roundedSprite = SaveSprite("rounded", DrawRounded(64, 18f), new Vector4(24, 24, 24, 24));

            // Kenney food previews become the meal icons.
            foreach (var icon in new[] { "burger", "pizza", "turkey", "plate" })
                MakeSpriteImporter(Kenney + "Food/Icons/" + icon + ".png", Vector4.zero);
        }

        static Sprite SaveSprite(string name, Texture2D tex, Vector4 border)
        {
            string path = UIDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            MakeSpriteImporter(path, border);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void MakeSpriteImporter(string path, Vector4 border)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp == null) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.spriteBorder = border;
            imp.SaveAndReimport();
        }

        /// <summary>White five-pointed star with anti-aliased edges.</summary>
        static Texture2D DrawStar(int size)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0 ? 0.48f : 0.21f) * size;
                float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
                pts[i] = new Vector2(size / 2f + Mathf.Cos(a) * r, size / 2f - size * 0.02f + Mathf.Sin(a) * r);
            }
            return Rasterise(size, p => InPolygon(pts, p));
        }

        /// <summary>White rounded rectangle (used 9-sliced for panels, buttons and bubbles).</summary>
        static Texture2D DrawRounded(int size, float radius)
        {
            return Rasterise(size, p =>
            {
                float dx = Mathf.Max(Mathf.Abs(p.x - size / 2f) - (size / 2f - radius), 0f);
                float dy = Mathf.Max(Mathf.Abs(p.y - size / 2f) - (size / 2f - radius), 0f);
                return dx * dx + dy * dy <= radius * radius;
            });
        }

        static Texture2D Rasterise(int size, System.Func<Vector2, bool> inside)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            const int ss = 4;   // 4x4 supersampling for smooth edges
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                            if (inside(new Vector2(x + (sx + 0.5f) / ss, y + (sy + 0.5f) / ss))) hits++;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, hits / (float)(ss * ss)));
                }
            }
            tex.Apply();
            return tex;
        }

        static bool InPolygon(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        // =====================================================================
        //  ANIMATION
        // =====================================================================

        /// <summary>
        /// One Animator Controller shared by every character. All Kenney mini characters use the same
        /// skeleton, so the clips from one model drive all of them.
        /// </summary>
        static void BuildAnimator()
        {
            string source = Kenney + "Characters/character-male-a.fbx";
            string[] looping = { "idle", "walk", "sprint", "sit" };

            // Make the looping clips loop.
            var importer = (ModelImporter)AssetImporter.GetAtPath(source);
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (var c in clips) c.loopTime = looping.Contains(c.name);
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            // Reuse the existing controller asset when rebuilding so references to it stay valid.
            string path = "Assets/Art/Animations/Character.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState old in sm.states) sm.RemoveState(old.state);

            var all = AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name, c => c);
            foreach (string name in new[] { "idle", "walk", "sprint", "sit", "pick-up", "interact-right", "emote-yes", "emote-no", "holding-both" })
            {
                if (!all.ContainsKey(name)) { Debug.LogWarning("Missing clip " + name); continue; }
                AnimatorState state = sm.AddState(name);
                state.motion = all[name];
                if (name == "idle") sm.defaultState = state;
            }
            characterController = controller;

            // Write the controller to disk now: prefabs saved later must be able to resolve the reference.
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
        }

        // =====================================================================
        //  MODEL HELPERS
        // =====================================================================

        static GameObject LoadModel(string relativePath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + relativePath + ".fbx");
            if (go == null) Debug.LogError("Model not found: " + relativePath);
            return go;
        }

        static Bounds RenderBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// Places a Kenney model in the scene. The furniture models have their pivot far away from the mesh,
        /// so the model is wrapped in a clean root object whose pivot is at the bottom centre.
        /// </summary>
        static GameObject Prop(string model, Transform parent, Vector3 position, float yaw = 0f,
            Vector3? scaleMul = null, bool collider = true, string name = null, Material overrideMaterial = null,
            float baseScale = S)
        {
            GameObject asset = LoadModel(model);
            var root = new GameObject(name ?? Path.GetFileName(model));
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            inst.transform.SetParent(root.transform, false);
            inst.transform.localScale = Vector3.Scale(asset.transform.localScale * baseScale, scaleMul ?? Vector3.one);

            Bounds b = RenderBounds(inst);
            inst.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);

            if (overrideMaterial != null)
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                    r.sharedMaterials = Enumerable.Repeat(overrideMaterial, r.sharedMaterials.Length).ToArray();

            if (collider)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, b.size.y / 2f, 0f);
                box.size = b.size;
                root.layer = obstacleLayer;
            }

            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return root;
        }

        /// <summary>Food kit models already have a sensible pivot, so they are simply instantiated and scaled.</summary>
        static GameObject Food(string model, Transform parent, Vector3 localPos, float scale, float yaw = 0f)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel("Food/" + model));
            inst.transform.SetParent(parent, false);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = Vector3.one * scale;
            return inst;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale,
            Material mat, Vector3? euler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static Transform Marker(string name, Transform parent, Vector3 position, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        static GameObject SavePrefab(GameObject go, string name)
        {
            string path = PrefabDir + "/" + name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Creates a character: root object + animated Kenney model + a carry anchor in front of the chest.</summary>
        static GameObject MakeCharacter(string name, string model, out Transform carryAnchor)
        {
            var root = new GameObject(name);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel("Characters/" + model));
            inst.name = "Model";
            inst.transform.SetParent(root.transform, false);
            inst.transform.localScale = Vector3.one * CharScale;
            var animator = inst.GetComponent<Animator>();
            if (animator == null) animator = inst.AddComponent<Animator>();
            animator.runtimeAnimatorController = characterController;
            animator.applyRootMotion = false;

            carryAnchor = Marker("CarryAnchor", root.transform, new Vector3(0f, 0.62f, 0.42f));
            return root;
        }

        // =====================================================================
        //  CONFIGS + PREFABS
        // =====================================================================

        static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        static void BuildConfigsAndPrefabs()
        {
            bool created;
            ratingConfig = LoadOrCreate<RatingConfig>(ConfigDir + "/RatingConfig.asset", out created);
            gameConfig = LoadOrCreate<GameConfig>(ConfigDir + "/GameConfig.asset", out created);

            if (created || gameConfig.nights == null || gameConfig.nights.Length != 5 || gameConfig.nights[0] == null)
            {
                // Default difficulty curve: every night is a bit busier than the one before.
                gameConfig.nights = new[]
                {
                    new NightSettings { customerSpawnInterval = 13f,  maxCustomers = 3, patienceSeconds = 90f, ratPackInterval = 40f, ratPackSize = 2 },
                    new NightSettings { customerSpawnInterval = 11f,  maxCustomers = 4, patienceSeconds = 85f, ratPackInterval = 34f, ratPackSize = 2 },
                    new NightSettings { customerSpawnInterval = 9.5f, maxCustomers = 5, patienceSeconds = 80f, ratPackInterval = 28f, ratPackSize = 3 },
                    new NightSettings { customerSpawnInterval = 8f,   maxCustomers = 6, patienceSeconds = 75f, ratPackInterval = 24f, ratPackSize = 3 },
                    new NightSettings { customerSpawnInterval = 7f,   maxCustomers = 6, patienceSeconds = 70f, ratPackInterval = 20f, ratPackSize = 4 },
                };
            }
            if (created || gameConfig.meals == null || gameConfig.meals.Length != 3 || gameConfig.meals[0] == null)
            {
                gameConfig.meals = new[]
                {
                    new MealDefinition { type = MealType.A, displayName = "Burger", cookTime = 5f,  price = 12 },
                    new MealDefinition { type = MealType.B, displayName = "Pizza",  cookTime = 8f,  price = 18 },
                    new MealDefinition { type = MealType.C, displayName = "Roast",  cookTime = 12f, price = 25 },
                };
            }

            // ---- meals: finished plate, raw ingredient, icon ----
            string[] foodModel = { "burger", "pizza", "turkey" };
            float[] foodScale = { 0.95f, 0.55f, 0.5f };
            string[] rawModel = { "meat-patty", "cheese", "meat-raw" };
            float[] rawScale = { 1.1f, 0.8f, 0.8f };
            for (int i = 0; i < 3; i++)
            {
                var plate = new GameObject("Meal_" + (MealType)i);
                Food("plate", plate.transform, Vector3.zero, 0.6f);
                Food(foodModel[i], plate.transform, new Vector3(0f, 0.025f, 0f), foodScale[i]);
                gameConfig.meals[i].platePrefab = SavePrefab(plate, "Meal_" + (MealType)i);

                var raw = new GameObject("Ingredient_" + (MealType)i);
                Food(rawModel[i], raw.transform, Vector3.zero, rawScale[i]);
                gameConfig.meals[i].ingredientPrefab = SavePrefab(raw, "Ingredient_" + (MealType)i);

                gameConfig.meals[i].icon = AssetDatabase.LoadAssetAtPath<Sprite>(Kenney + "Food/Icons/" + foodModel[i] + ".png");
            }

            // ---- dirty plate ----
            {
                var go = new GameObject("DirtyPlate");
                Food("plate", go.transform, Vector3.zero, 0.6f);
                Food("fish-bones", go.transform, new Vector3(0f, 0.03f, 0f), 0.6f, 35f);
                var smell = go.AddComponent<SmellSource>();
                smell.baseRadius = 1.5f; smell.growthPerSecond = 0.08f; smell.maxRadius = 5f;
                smell.strength = 1f; smell.eatRange = 1.5f; smell.gizmoColor = new Color(1f, 0.9f, 0.3f);
                go.AddComponent<DirtyPlate>();
                gameConfig.dirtyPlatePrefab = SavePrefab(go, "DirtyPlate");
            }

            // ---- food spill (mess on the floor) ----
            {
                var go = new GameObject("Spill");
                Primitive(PrimitiveType.Sphere, "Puddle", go.transform, new Vector3(0f, 0.005f, 0f), new Vector3(0.95f, 0.03f, 0.8f), mats["Sauce"]);
                Primitive(PrimitiveType.Sphere, "Puddle2", go.transform, new Vector3(0.35f, 0.006f, 0.25f), new Vector3(0.45f, 0.03f, 0.4f), mats["Sauce"]);
                Primitive(PrimitiveType.Sphere, "Puddle3", go.transform, new Vector3(-0.3f, 0.007f, -0.3f), new Vector3(0.4f, 0.03f, 0.35f), mats["SauceLight"]);
                Primitive(PrimitiveType.Sphere, "Drop", go.transform, new Vector3(-0.45f, 0.006f, 0.3f), new Vector3(0.16f, 0.025f, 0.16f), mats["Sauce"]);
                Primitive(PrimitiveType.Sphere, "Drop2", go.transform, new Vector3(0.5f, 0.006f, -0.25f), new Vector3(0.13f, 0.025f, 0.13f), mats["SauceLight"]);
                Food("plate-broken", go.transform, new Vector3(0.05f, 0.01f, 0f), 0.6f, 20f);
                Food("tomato-slice", go.transform, new Vector3(-0.2f, 0.02f, 0.15f), 0.8f);
                var smell = go.AddComponent<SmellSource>();
                smell.baseRadius = 2.5f; smell.growthPerSecond = 0.2f; smell.maxRadius = 9f;
                smell.strength = 4f; smell.eatRange = 0.7f; smell.gizmoColor = new Color(1f, 0.5f, 0.1f);
                go.AddComponent<Spill>();
                gameConfig.spillPrefab = SavePrefab(go, "Spill");
            }

            // ---- rat (built from primitives in the same chunky low-poly style) ----
            {
                var go = new GameObject("Rat");
                var model = new GameObject("Model").transform;
                model.SetParent(go.transform, false);
                Material body = mats["RatBody"], pink = mats["RatPink"], black = mats["Black"];
                Primitive(PrimitiveType.Sphere, "Body", model, new Vector3(0f, 0.11f, -0.02f), new Vector3(0.24f, 0.2f, 0.4f), body);
                Primitive(PrimitiveType.Sphere, "Head", model, new Vector3(0f, 0.12f, 0.2f), new Vector3(0.17f, 0.15f, 0.2f), body);
                Primitive(PrimitiveType.Sphere, "Nose", model, new Vector3(0f, 0.11f, 0.31f), new Vector3(0.05f, 0.05f, 0.05f), pink);
                Primitive(PrimitiveType.Sphere, "EarL", model, new Vector3(-0.07f, 0.2f, 0.17f), new Vector3(0.09f, 0.09f, 0.03f), pink);
                Primitive(PrimitiveType.Sphere, "EarR", model, new Vector3(0.07f, 0.2f, 0.17f), new Vector3(0.09f, 0.09f, 0.03f), pink);
                Primitive(PrimitiveType.Sphere, "EyeL", model, new Vector3(-0.05f, 0.15f, 0.27f), Vector3.one * 0.03f, black);
                Primitive(PrimitiveType.Sphere, "EyeR", model, new Vector3(0.05f, 0.15f, 0.27f), Vector3.one * 0.03f, black);
                Primitive(PrimitiveType.Capsule, "Tail", model, new Vector3(0f, 0.06f, -0.38f), new Vector3(0.03f, 0.2f, 0.03f), pink, new Vector3(80f, 0f, 0f));
                var rat = go.AddComponent<RatAI>();
                rat.model = model;
                rat.labelHeight = 0.6f;
                gameConfig.ratPrefab = SavePrefab(go, "Rat");
            }

            // ---- customers: one prefab per character model ----
            string[] customerModels =
            {
                "character-male-a", "character-male-b", "character-male-f", "character-male-g",
                "character-female-a", "character-female-b", "character-female-c", "character-female-f", "character-worker"
            };
            var customers = new List<GameObject>();
            foreach (string m in customerModels)
            {
                Transform anchor;
                GameObject go = MakeCharacter("Customer_" + m.Replace("character-", ""), m, out anchor);
                var agent = go.AddComponent<PathAgent>();
                agent.speed = 2.5f;
                agent.gizmoColor = Color.green;
                go.AddComponent<CharacterAnimator>();
                go.AddComponent<CustomerAI>().config = gameConfig;
                customers.Add(SavePrefab(go, go.name));
            }
            gameConfig.customerPrefabs = customers.ToArray();

            EditorUtility.SetDirty(gameConfig);
            EditorUtility.SetDirty(ratingConfig);
        }
    }
}
