using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DinnerRush.EditorTools
{
    /// <summary>Second half of the builder: lays out the restaurant scene and places the characters.</summary>
    public static partial class DinnerRushBuilder
    {
        // Rotation that makes a Kenney furniture model face south (towards the camera).
        const float FaceSouth = 0f;
        const float FaceNorth = 180f;
        const float FaceEast = 270f;
        const float FaceWest = 90f;

        static Transform environment;

        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();
            environment = new GameObject("Environment").transform;
            BuildFloor();
            BuildWalls();
            Kitchen kitchen = BuildKitchen();
            BuildDiningRoom();
            Transform[] holes = BuildRatHoles();
            BuildDecor();

            // ---- markers ----
            var markers = new GameObject("Markers").transform;
            Transform spawn = Marker("CustomerSpawnPoint", markers, new Vector3(12.6f, 0f, -3.2f), 270f);
            Transform playerStart = Marker("PlayerStart", markers, new Vector3(1f, 0f, -4.2f), 0f);
            Transform inspectorStart = Marker("InspectorStart", markers, new Vector3(12.6f, 0f, -2.7f), 270f);
            Transform waiterIdle1 = Marker("WaiterIdle1", markers, new Vector3(-3.1f, 0f, 3.6f), 135f);
            Transform waiterIdle2 = Marker("WaiterIdle2", markers, new Vector3(-3.1f, 0f, -0.4f), 90f);

            // Inspector patrol loop: dining south aisle -> kitchen -> dining middle aisle -> dining north aisle.
            Vector2[] patrol =
            {
                new Vector2(8.8f, -4f), new Vector2(5f, -4.2f), new Vector2(1f, -4.2f), new Vector2(-2.8f, -3.6f),
                new Vector2(-5.2f, -2f), new Vector2(-7.5f, -4f), new Vector2(-8.8f, -1.5f), new Vector2(-8.6f, 3.6f),
                new Vector2(-5.6f, 3.4f), new Vector2(-5.2f, -0.2f), new Vector2(-2.8f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(5f, 0.5f), new Vector2(8.9f, 0.5f), new Vector2(8.9f, 4.7f), new Vector2(5f, 4.7f),
                new Vector2(1f, 4.7f), new Vector2(-2.8f, 4.6f)
            };
            var patrolRoot = new GameObject("PatrolPoints").transform;
            patrolRoot.SetParent(markers, false);
            var patrolPoints = new List<Transform>();
            for (int i = 0; i < patrol.Length; i++)
                patrolPoints.Add(Marker("Patrol " + i, patrolRoot, new Vector3(patrol[i].x, 0f, patrol[i].y)));

            // ---- restaurant-wide components ----
            var restaurantGo = new GameObject("Restaurant");
            var restaurant = restaurantGo.AddComponent<Restaurant>();
            restaurant.customerSpawnPoint = spawn;
            restaurant.playerStart = playerStart;
            restaurant.inspectorStart = inspectorStart;
            restaurant.patrolPoints = patrolPoints.ToArray();

            var grid = restaurantGo.AddComponent<PathGrid>();
            grid.worldMin = new Vector2(XMin, ZMin);
            grid.worldMax = new Vector2(13.5f, ZMax);
            grid.cellSize = 0.5f;
            grid.obstacleMask = 1 << obstacleLayer;
            grid.floorAreas = new[]
            {
                new Rect(XMin, ZMin, XMax - XMin, ZMax - ZMin),   // inside the restaurant
                new Rect(XMax, -4f, 3.5f, 2f)                      // pavement outside the front door
            };

            // ---- managers ----
            var managers = new GameObject("GameManager");
            managers.AddComponent<GameManager>().config = gameConfig;
            managers.AddComponent<RatingManager>().config = ratingConfig;
            managers.AddComponent<OrderManager>();
            managers.AddComponent<CustomerSpawner>().config = gameConfig;
            managers.AddComponent<RatManager>().config = gameConfig;
            managers.AddComponent<DirectorAI>();
            managers.AddComponent<DebugOverlay>();

            // ---- characters ----
            var characters = new GameObject("Characters").transform;
            GameObject player = BuildPlayer(characters, playerStart);
            BuildChef(characters, kitchen);
            BuildWaiter(characters, "Waiter 1", "character-female-d", waiterIdle1, new Vector3(0f, 0f, 0.5f));
            BuildWaiter(characters, "Waiter 2", "character-female-e", waiterIdle2, new Vector3(0f, 0f, -0.5f));
            BuildInspector(characters, inspectorStart);

            BuildCamera(player.transform);
            BuildUI();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // =====================================================================
        //  LIGHTING
        // =====================================================================

        static void BuildLighting()
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.86f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.6f;
            lightGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

            // Soft fill light from the other side so walls facing away from the sun are not grey.
            var fillGo = new GameObject("Fill Light");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.8f, 0.86f, 1f);
            fill.intensity = 0.45f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(40f, 120f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.64f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.52f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.28f, 0.26f);
            RenderSettings.skybox = null;

            // Reuse the project's default post-processing profile (tonemapping, bloom, vignette).
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (profile != null)
            {
                var volume = new GameObject("Global Volume").AddComponent<Volume>();
                volume.isGlobal = true;
                volume.sharedProfile = profile;
            }
        }

        // =====================================================================
        //  FLOOR
        // =====================================================================

        static void BuildFloor()
        {
            var floor = new GameObject("Floor").transform;
            floor.SetParent(environment, false);

            // 2 m x 2 m tiles: checkerboard tiles in the kitchen, wood in the dining room.
            for (float x = XMin; x < XMax; x += 2f)
            {
                for (float z = ZMin; z < ZMax; z += 2f)
                {
                    bool kitchenTile = x < DividerX;
                    bool odd = (Mathf.RoundToInt(x / 2f) + Mathf.RoundToInt(z / 2f)) % 2 != 0;
                    Material m = kitchenTile ? (odd ? mats["FloorKitchenDark"] : mats["FloorKitchenLight"])
                                             : (odd ? mats["FloorDiningDark"] : mats["FloorDining"]);
                    Prop("Furniture/floorFull", floor, new Vector3(x + 1f, -0.1f, z + 1f), 0f, null, false, "Tile", m);
                }
            }
            // Pavement outside the front door.
            Prop("Furniture/floorFull", floor, new Vector3(11.75f, -0.1f, -3f), 0f, new Vector3(1.75f, 1f, 1.5f), false, "Pavement", mats["Sidewalk"]);

            // Dark ground under everything.
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.name = "Ground";
            ground.transform.SetParent(floor, false);
            ground.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            ground.transform.localScale = new Vector3(8f, 1f, 6f);
            ground.GetComponent<Renderer>().sharedMaterial = mats["Ground"];

            // Physics floor for the player's CharacterController.
            var floorCollider = new GameObject("FloorCollider").AddComponent<BoxCollider>();
            floorCollider.transform.SetParent(floor, false);
            floorCollider.center = new Vector3(1.5f, -0.5f, 0f);
            floorCollider.size = new Vector3(30f, 1f, 16f);

            // The south side is open so the camera can look in. A low curb marks the edge and
            // invisible walls keep the player inside (and on the pavement).
            Primitive(PrimitiveType.Cube, "Curb", floor, new Vector3(0f, 0.04f, ZMin - 0.08f), new Vector3(XMax - XMin + 0.3f, 0.12f, 0.16f), mats["Curb"]);
            InvisibleWall(floor, "SouthEdge", new Vector3(0f, 1f, ZMin - 0.3f), new Vector3(XMax - XMin, 2f, 0.4f));
            InvisibleWall(floor, "PavementNorth", new Vector3(11.75f, 1f, -1.3f), new Vector3(3.5f, 2f, 0.4f));
            InvisibleWall(floor, "PavementSouth", new Vector3(11.75f, 1f, -4.7f), new Vector3(3.5f, 2f, 0.4f));
            InvisibleWall(floor, "PavementEast", new Vector3(13.7f, 1f, -3f), new Vector3(0.4f, 2f, 3.8f));
        }

        /// <summary>Swaps one named material on a placed model (e.g. give the tables a red cloth).</summary>
        static GameObject Recolour(GameObject go, string materialName, Material replacement)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] != null && ms[i].name == materialName) ms[i] = replacement;
                r.sharedMaterials = ms;
            }
            return go;
        }

        static void InvisibleWall(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var box = new GameObject(name).AddComponent<BoxCollider>();
            box.transform.SetParent(parent, false);
            box.transform.localPosition = centre;
            box.size = size;
        }

        // =====================================================================
        //  WALLS
        // =====================================================================

        static void BuildWalls()
        {
            var walls = new GameObject("Walls").transform;
            walls.SetParent(environment, false);
            Vector3 h = new Vector3(1f, WallHeight, 1f);

            // North wall (a few windows over the dining room).
            for (float x = XMin + 1f; x < XMax; x += 2f)
            {
                bool window = x > DividerX && Mathf.RoundToInt((x - 1f) / 2f) % 2 == 0;
                Prop(window ? "Furniture/wallWindow" : "Furniture/wall", walls, new Vector3(x, 0f, ZMax + 0.05f), 0f, h);
            }
            // West wall.
            for (float z = ZMin + 1f; z < ZMax; z += 2f)
                Prop("Furniture/wall", walls, new Vector3(XMin - 0.05f, 0f, z), 270f, h);
            // East wall with the front door at z = -3 (segment from z = -4 to z = -2).
            for (float z = ZMin + 1f; z < ZMax; z += 2f)
            {
                if (Mathf.Approximately(z, -3f)) Doorway(walls, new Vector3(XMax + 0.05f, 0f, z), 90f, "FrontDoor");
                else Prop("Furniture/wall", walls, new Vector3(XMax + 0.05f, 0f, z), 90f, h);
            }

            // Divider between kitchen and dining room (north to south):
            //   wall | half wall | PASS (open, counters) | half wall | kitchen door | wall | half wall
            Prop("Furniture/wall", walls, new Vector3(DividerX, 0f, 5f), 270f, h);
            Prop("Furniture/wallHalf", walls, new Vector3(DividerX, 0f, 3.5f), 270f, h);
            Prop("Furniture/wallHalf", walls, new Vector3(DividerX, 0f, -0.5f), 270f, h);
            Doorway(walls, new Vector3(DividerX, 0f, -2f), 270f, "KitchenDoor");
            Prop("Furniture/wall", walls, new Vector3(DividerX, 0f, -4f), 270f, h);
            Prop("Furniture/wallHalf", walls, new Vector3(DividerX, 0f, -5.5f), 270f, h);
        }

        /// <summary>A 2 m wall segment with a wide opening. Only the two door posts block movement.</summary>
        static void Doorway(Transform parent, Vector3 position, float yaw, string name)
        {
            GameObject go = Prop("Furniture/wallDoorwayWide", parent, position, yaw, new Vector3(1f, WallHeight, 1f), false, name);
            foreach (float side in new[] { -0.875f, 0.875f })
            {
                var post = new GameObject("Post").AddComponent<BoxCollider>();
                post.gameObject.layer = obstacleLayer;
                post.transform.SetParent(go.transform, false);
                post.transform.localPosition = new Vector3(side, 1.1f, 0f);
                post.size = new Vector3(0.25f, 2.2f, 0.2f);
            }
        }

        // =====================================================================
        //  KITCHEN
        // =====================================================================

        static Kitchen BuildKitchen()
        {
            var root = new GameObject("Kitchen").transform;
            root.SetParent(environment, false);
            var kitchen = root.gameObject.AddComponent<Kitchen>();
            kitchen.config = gameConfig;

            // ---- counter run along the north wall: fridge, cabinet, 2 stoves, sink, drawers ----
            float z = ZMax - 0.5f;
            Prop("Furniture/kitchenFridge", root, new Vector3(-9.5f, 0f, ZMax - 0.33f), FaceSouth);
            Prop("Furniture/kitchenCabinet", root, new Vector3(-8.6f, 0f, z), FaceSouth);
            Prop("Furniture/kitchenStove", root, new Vector3(-7.7f, 0f, z), FaceSouth, null, true, "Stove 1");
            Prop("Furniture/kitchenStoveElectric", root, new Vector3(-6.8f, 0f, z), FaceSouth, null, true, "Stove 2");
            Prop("Furniture/kitchenSink", root, new Vector3(-5.9f, 0f, z), FaceSouth);
            Prop("Furniture/kitchenCabinetDrawer", root, new Vector3(-5f, 0f, z), FaceSouth);

            // One burner (with a pan) on each stove.
            var burners = new List<Transform>();
            foreach (float bx in new[] { -7.7f, -6.8f })
            {
                Transform anchor = Marker("Burner", root, new Vector3(bx, 0.93f, z - 0.02f));
                Food("frying-pan", anchor, new Vector3(0f, 0f, 0f), 0.8f, 200f);
                Transform foodAnchor = Marker("FoodAnchor", anchor, new Vector3(0f, 0.04f, 0f));
                burners.Add(foodAnchor);
            }
            kitchen.burnerAnchors = burners.ToArray();
            kitchen.stovePoint = Marker("StovePoint", root, new Vector3(-7.25f, 0f, 4.55f), 0f);

            // ---- ingredient shelf on the west wall ----
            foreach (float sz in new[] { 0.45f, -0.45f })
                Prop("Furniture/bookcaseOpen", root, new Vector3(XMin + 0.32f, 0f, sz), FaceEast, null, true, "IngredientShelf");
            string[] shelfFood = { "tomato", "cheese", "bread", "carrot", "onion", "meat-raw", "cabbage", "paprika", "egg", "mushroom", "loaf", "meat-patty" };
            float[] shelfHeights = { 0.5f, 0.92f, 1.34f };
            int f = 0;
            foreach (float sh in shelfHeights)
                foreach (float sz in new[] { 0.65f, 0.25f, -0.25f, -0.65f })
                    Food(shelfFood[f++ % shelfFood.Length], root, new Vector3(XMin + 0.32f, sh, sz), 0.75f, 90f);
            Prop("Furniture/cardboardBoxClosed", root, new Vector3(XMin + 0.4f, 0f, -1.4f), 80f);
            kitchen.shelfPoint = Marker("ShelfPoint", root, new Vector3(XMin + 1.05f, 0f, 0f), 270f);

            // ---- prep island in the middle (also a nice obstacle for A*) ----
            Prop("Furniture/kitchenBar", root, new Vector3(-7.43f, 0f, 1.6f), FaceSouth);
            Prop("Furniture/kitchenBar", root, new Vector3(-6.57f, 0f, 1.6f), FaceSouth);
            Food("cutting-board", root, new Vector3(-7.3f, 0.85f, 1.6f), 0.8f, 10f);
            Food("tomato", root, new Vector3(-7.35f, 0.87f, 1.62f), 0.7f);
            Food("pot-stew", root, new Vector3(-6.6f, 0.85f, 1.6f), 0.7f);
            Food("bottle-oil", root, new Vector3(-6.95f, 0.85f, 1.7f), 0.8f);

            // ---- the pass: three counters filling the opening in the divider wall ----
            var passAnchors = new List<Transform>();
            foreach (float pz in new[] { 2.5f, 1.5f, 0.5f })
            {
                Prop("Furniture/kitchenBar", root, new Vector3(DividerX, 0f, pz), 90f, new Vector3(1.163f, 1f, 1.5f), true, "PassCounter");
                passAnchors.Add(Marker("PassSlot", root, new Vector3(DividerX, 0.86f, pz)));
            }
            kitchen.passAnchors = passAnchors.ToArray();
            kitchen.passChefPoint = Marker("PassChefPoint", root, new Vector3(DividerX - 0.8f, 0f, 1.5f), 90f);
            kitchen.passWaiterPoint = Marker("PassWaiterPoint", root, new Vector3(DividerX + 0.8f, 0f, 1.5f), 270f);
            kitchen.handInPoint = Marker("HandInPoint", root, new Vector3(DividerX + 0.8f, 0f, 1.5f), 270f);
            kitchen.chefIdlePoint = Marker("ChefIdlePoint", root, new Vector3(-5.6f, 0f, 2.6f), 90f);

            Prop("Furniture/trashcan", root, new Vector3(DividerX - 0.45f, 0f, -5.5f), 0f);
            Prop("Furniture/kitchenCabinet", root, new Vector3(XMin + 0.5f, 0f, -5.4f), FaceEast);
            Prop("Furniture/kitchenCabinetDrawer", root, new Vector3(XMin + 0.5f, 0f, -4.5f), FaceEast);
            return kitchen;
        }

        // =====================================================================
        //  DINING ROOM
        // =====================================================================

        static void BuildDiningRoom()
        {
            var root = new GameObject("DiningRoom").transform;
            root.SetParent(environment, false);

            int number = 1;
            foreach (float tz in new[] { 2.5f, -1.5f })
            {
                foreach (float tx in new[] { -1f, 3f, 7f })
                {
                    var tableRoot = new GameObject("Table " + number).transform;
                    tableRoot.SetParent(root, false);
                    tableRoot.localPosition = new Vector3(tx, 0f, tz);

                    Prop("Furniture/rugRectangle", tableRoot, new Vector3(0f, 0.002f, 0f), 0f, new Vector3(0.85f, 1f, 1.35f), false, "Rug");
                    Recolour(Prop("Furniture/tableCloth", tableRoot, Vector3.zero, 0f), "carpet", mats["Cloth"]);
                    Prop("Furniture/chairCushion", tableRoot, new Vector3(0f, 0f, 0.78f), FaceSouth, null, true, "Chair (customer)");
                    Prop("Furniture/chairCushion", tableRoot, new Vector3(0f, 0f, -0.78f), FaceNorth, null, true, "Chair");

                    var table = tableRoot.gameObject.AddComponent<Table>();
                    table.number = number++;
                    // The customer sits on the north chair, facing south (towards the camera).
                    table.seatPoint = Marker("SeatPoint", tableRoot, new Vector3(0f, 0.3f, 0.72f), 180f);
                    table.plateAnchor = Marker("PlateAnchor", tableRoot, new Vector3(0f, 0.665f, 0.12f));
                    table.servicePoint = Marker("ServicePoint", tableRoot, new Vector3(-1.25f, 0f, 0.25f), 90f);
                }
            }
        }

        // =====================================================================
        //  RAT HOLES
        // =====================================================================

        static Transform[] BuildRatHoles()
        {
            var root = new GameObject("RatHoles").transform;
            root.SetParent(environment, false);
            return new[]
            {
                RatHoleAt(root, "RatHole North", new Vector3(1f, 0f, ZMax - 0.01f), 180f, "Furniture/bench", 1f, FaceSouth),
                RatHoleAt(root, "RatHole East", new Vector3(XMax - 0.01f, 0f, 0.5f), 270f, "Furniture/pottedPlant", 1.3f),
                RatHoleAt(root, "RatHole Kitchen", new Vector3(XMin + 0.01f, 0f, -3f), 90f, "Furniture/cardboardBoxClosed", 1.5f),
            };
        }

        /// <summary>
        /// A dark arch at the bottom of a wall, hidden behind a prop so the player has to learn where the rats come from.
        /// yaw points out of the wall into the room. The cover has no path-grid obstacle (rats run underneath it)
        /// but keeps a small collider on the default layer so the player still bumps into it.
        /// </summary>
        static Transform RatHoleAt(Transform parent, string name, Vector3 position, float yaw, string cover, float coverScale, float coverYaw = 25f)
        {
            Transform t = Marker(name, parent, position, yaw);
            // Discs standing upright against the wall; the lower half is below the floor, leaving an arch.
            Primitive(PrimitiveType.Cylinder, "Rim", t, new Vector3(0f, 0f, 0.012f), new Vector3(0.78f, 0.006f, 0.78f), mats["HoleRim"], new Vector3(90f, 0f, 0f));
            Primitive(PrimitiveType.Cylinder, "Hole", t, new Vector3(0f, 0f, 0.02f), new Vector3(0.62f, 0.006f, 0.62f), mats["Black"], new Vector3(90f, 0f, 0f));
            var hole = t.gameObject.AddComponent<RatHole>();
            hole.mouth = Marker("Mouth", t, new Vector3(0f, 0f, 0.6f));

            // The camera follows the player but always looks from the south, so the cover sits between the
            // hole and that side: out of the wall, biased southwards.
            Vector3 towardsCamera = (t.forward + Vector3.back * 1.5f).normalized;
            GameObject prop = Prop(cover, t, Vector3.zero, coverYaw, Vector3.one * coverScale, false, "Cover");
            prop.transform.position = t.position + towardsCamera * 0.45f;
            Bounds b = RenderBounds(prop);
            var box = prop.AddComponent<BoxCollider>();
            box.center = prop.transform.InverseTransformPoint(b.center);
            box.size = Vector3.Min(b.size, new Vector3(1f, 0.6f, 1f));   // only the base: rats run under the leaves / seat
            return t;
        }

        // =====================================================================
        //  DECORATION
        // =====================================================================

        static void BuildDecor()
        {
            var root = new GameObject("Decor").transform;
            root.SetParent(environment, false);
            Prop("Furniture/pottedPlant", root, new Vector3(XMax - 0.55f, 0f, ZMax - 0.55f), 0f);
            Prop("Furniture/pottedPlant", root, new Vector3(DividerX + 0.55f, 0f, ZMax - 0.55f), 0f);
            Prop("Furniture/pottedPlant", root, new Vector3(XMax - 0.55f, 0f, -5.45f), 0f);
            Prop("Furniture/coatRackStanding", root, new Vector3(XMax - 0.45f, 0f, -1.3f), 0f);
            Prop("Furniture/lampRoundFloor", root, new Vector3(DividerX + 0.5f, 0f, -5.5f), 0f);
            Prop("Furniture/plantSmall1", root, new Vector3(DividerX, 0.86f, 0.12f), 0f, null, false);
        }

        // =====================================================================
        //  CHARACTERS
        // =====================================================================

        static GameObject BuildPlayer(Transform parent, Transform start)
        {
            Transform anchor;
            GameObject go = MakeCharacter("Player (Manager)", "character-male-d", out anchor);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(start.position, start.rotation);

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.3f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.66f, 0f);
            cc.stepOffset = 0.2f;
            cc.skinWidth = 0.03f;

            var anim = go.AddComponent<CharacterAnimator>();
            anim.moveState = "sprint";
            go.AddComponent<PlayerController>();
            go.AddComponent<PlayerInteraction>().config = gameConfig;
            return go;
        }

        static void BuildChef(Transform parent, Kitchen kitchen)
        {
            Transform anchor;
            GameObject go = MakeCharacter("Chef", "character-male-e", out anchor);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(kitchen.chefIdlePoint.position, kitchen.chefIdlePoint.rotation);

            // Chef's hat.
            Primitive(PrimitiveType.Cylinder, "Hat", go.transform, new Vector3(0f, 1.26f, 0f), new Vector3(0.36f, 0.09f, 0.36f), mats["White"]);
            Primitive(PrimitiveType.Sphere, "HatTop", go.transform, new Vector3(0f, 1.4f, 0f), new Vector3(0.46f, 0.26f, 0.46f), mats["White"]);

            var agent = go.AddComponent<PathAgent>();
            agent.speed = 3.4f;
            agent.gizmoColor = new Color(1f, 0.85f, 0.4f);
            go.AddComponent<CharacterAnimator>();
            var chef = go.AddComponent<ChefAI>();
            chef.config = gameConfig;
            chef.carryAnchor = anchor;
            chef.labelHeight = 2.2f;
        }

        static void BuildWaiter(Transform parent, string name, string model, Transform idlePoint, Vector3 passOffset)
        {
            Transform anchor;
            GameObject go = MakeCharacter(name, model, out anchor);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(idlePoint.position, idlePoint.rotation);

            var agent = go.AddComponent<PathAgent>();
            agent.speed = 3.1f;
            agent.gizmoColor = new Color(0.4f, 0.8f, 1f);
            go.AddComponent<CharacterAnimator>();
            var waiter = go.AddComponent<WaiterAI>();
            waiter.config = gameConfig;
            waiter.idlePoint = idlePoint;
            waiter.carryAnchor = anchor;
            waiter.passStandOffset = passOffset;
        }

        static void BuildInspector(Transform parent, Transform start)
        {
            Transform anchor;
            GameObject go = MakeCharacter("Health Inspector", "character-male-c", out anchor);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(start.position, start.rotation);
            Transform model = go.transform.Find("Model");

            // Clipboard.
            Primitive(PrimitiveType.Cube, "Clipboard", model, new Vector3(0.13f, 0.33f, 0.16f), new Vector3(0.13f, 0.17f, 0.02f), mats["Paper"], new Vector3(-25f, 0f, 0f));

            var agent = go.AddComponent<PathAgent>();
            agent.speed = 2.1f;
            agent.gizmoColor = new Color(1f, 0.4f, 0.4f);
            go.AddComponent<CharacterAnimator>();
            var ai = go.AddComponent<InspectorAI>();
            ai.config = gameConfig;
            ai.sightBlockers = 1 << obstacleLayer;
            ai.visualRoot = model.gameObject;
        }

        // =====================================================================
        //  CAMERA
        // =====================================================================

        static void BuildCamera(Transform target)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 38f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.1f, 0.14f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80f;
            go.AddComponent<AudioListener>();

            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;

            var follow = go.AddComponent<CameraFollow>();
            follow.target = target;
            follow.offset = new Vector3(0f, 17f, -10.5f);
            follow.minFocus = new Vector2(-4f, -1.2f);
            follow.maxFocus = new Vector2(4f, 1f);
            go.transform.position = target.position + follow.offset;
            go.transform.rotation = Quaternion.LookRotation(-follow.offset.normalized + Vector3.up * 0.08f);
        }
    }
}
