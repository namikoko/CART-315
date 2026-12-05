using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cart315.FirstPerson;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PinkBackrooms.EditorTools
{
    /// Upstairs after the kitchen, the long way to your door:
    /// kitchen going on forever (food) -> Ozempic and scales -> screens (red carpet) -> the ward (beds, girls) -> the morgue -> your door.
    public static partial class BathroomBuilder
    {
        const float CW = 3.4f, CH = 2.8f;
        const float ZK = 22f, ZO = 38f, ZT = 52f, ZW = 70f, ZEnd = 86f;
        static readonly float[] KitchenJumps = { 6.3f, 15.3f };
        const float OzJump = ZK + 5.6f, TvJump = ZO + 8.8f;

        [MenuItem("My Ana/5. Build Hallway Scene", priority = 5)]
        public static void BuildHallway()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LookSetup.ImportTextures();
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();
            _mats = new Dictionary<string, Material>();
            _bodyLayer = EnsureLayer(BodyLayerName);
            ImportProps();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Environment(LookSetup.CreateOrUpdateProfile());
            RenderSettings.fogDensity = 0.06f;
            RenderSettings.ambientLight = new Color(0.14f, 0.1f, 0.12f);

            var hud = BuildHUD();
            var player = Player(hud, out var interactor, out var cam);
            player.position = new Vector3(0, 0.05f, 0.8f);
            player.rotation = Quaternion.identity;
            var so = new SerializedObject(player.GetComponent<FPController>());
            var sp = so.FindProperty("_movementSpeed"); if (sp != null) sp.floatValue = 3.4f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var root = new GameObject("The Way To Your Room").transform;
            var black = Mat("Black", null, Color.black, Vector2.one);

            // one long solid corridor (the looks change per part; where you can walk doesn't)
            var solid = Group("Solid", root, Vector3.zero);
            AddBoxCollider(solid, new Vector3(0, -0.05f, (ZEnd - 7f) / 2f), new Vector3(CW, 0.1f, ZEnd + 7f));
            AddBoxCollider(solid, new Vector3(-CW / 2 - 0.05f, CH / 2, (ZEnd - 7f) / 2f), new Vector3(0.1f, CH, ZEnd + 7f));
            AddBoxCollider(solid, new Vector3(CW / 2 + 0.05f, CH / 2, (ZEnd - 7f) / 2f), new Vector3(0.1f, CH, ZEnd + 7f));
            AddBoxCollider(solid, new Vector3(0, CH / 2, -7.05f), new Vector3(CW, CH, 0.1f));
            var push = new GameObject("Push Wall"); push.transform.SetParent(root, false);
            push.transform.position = new Vector3(0, CH / 2, -0.6f);
            push.AddComponent<BoxCollider>().size = new Vector3(CW, CH, 0.2f);

            var falling = new List<GameObject>();
            var chewLoop = Clip("mukbang_loop.wav");
            KitchenPart(root, -7f, ZK, falling, chewLoop);
            OzempicPart(root, ZK, ZO);
            var affirm = ScreensPart(root, ZO, ZT);
            var spots = WardPart(root, ZT, ZW);
            var bodies = MorguePart(root, ZW, ZEnd, out var deadEye, out var deadSheet);
            var door = HeartDoor(root, ZEnd, out var doorLight, out var doorIt);

            var dirGo = new GameObject("Chase Route");
            var r = dirGo.AddComponent<ChaseRoute>();
            r.hud = hud; r.player = player;
            r.anaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AnaChaserPrefab);
            r.patientPrefabs = BuildPatientPrefabs().ToArray();
            r.drainedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DrainedPrefab) ?? BuildDrainedPrefab();
            r.deadPrefab = BuildPatientPrefabs("Ending", "Ending ").FirstOrDefault(p => p.name.Contains("dead"));
            r.kitchenEnd = ZK; r.ozempicEnd = ZO; r.screensEnd = ZT; r.wardEnd = ZW; r.endZ = ZEnd;
            Hook(doorIt, r.OpenTheDoor);
            r.pushWall = push.transform; r.doorHinge = door; r.doorLight = doorLight;
            r.girlSpots = spots.ToArray(); r.bodies = bodies.ToArray(); r.fallingFood = falling.ToArray();
            r.jumpAt = new[] { KitchenJumps[0], KitchenJumps[1], OzJump, TvJump };
            r.affirmations = affirm; r.deadEye = deadEye; r.deadSheet = deadSheet;
            AudioClip A(string f) => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Bathroom/" + f);
            AudioClip K(string f) => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Kitchen/" + f);
            r.chaseMusic = A("chase_loop.wav"); r.grab = A("grab.wav"); r.scream = A("scare.wav"); r.sting = A("scare_sting.wav");
            r.heartbeat = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/heartbeat.wav");
            r.herStep = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/step_wood_03.wav");
            r.earRing = A("ear_ring.wav"); r.breath = K("breath_heavy.wav"); r.doorOpen = A("door_creak.wav");
            r.slam = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/thud.wav");
            r.splat = A("splat.wav"); r.sheetLift = K("bag_rustle.wav"); r.morgueHum = K("fridge_hum.wav");
            r.whispers = new[] { A("whisper_0.wav"), A("whisper_1.wav"), A("whisper_2.wav"), A("whisper_3.wav") }.Where(c => c).ToArray();
            r.chews = new[] { K("chew_wet_0.wav"), K("chew_wet_1.wav"), K("chew_wet_2.wav"), K("chew_wet_3.wav"), K("slurp_0.wav"), K("slurp_1.wav"), K("swallow_0.wav"), K("swallow_1.wav"), K("stomach_1.wav") }.Where(c => c).ToArray();

            EditorSceneManager.SaveScene(scene, HallPath);
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[My Ana] The way to your room built: " + HallPath);
        }

        // ---------------------------------------------------------------- the girls in the ward (Meshy models in Models/Patients)
        public static List<GameObject> BuildPatientPrefabs() => BuildPatientPrefabs("Patients", "Patient ");
        /// Meshy models in Models/<folder> (fbx + <name>.png + <name>_normal.png) -> standing prefabs, feet on the floor, 1.62 m.
        public static List<GameObject> BuildPatientPrefabs(string folder, string prefix)
        {
            var list = new List<GameObject>();
            Directory.CreateDirectory(Root + "/Prefabs");
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models/" + folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset) continue;
                var root = new GameObject(prefix + Path.GetFileNameWithoutExtension(path));
                var body = (GameObject)Object.Instantiate(asset);
                body.name = "Body";
                body.transform.SetParent(root.transform, false);
                var bones = body.GetComponentsInChildren<Transform>(true);
                Transform B(string n) => bones.FirstOrDefault(t => t.name == n || t.name.EndsWith(":" + n) || t.name == n.Replace("mixamorig:", ""));
                var head = B("mixamorig:Head"); var hips = B("mixamorig:Hips");
                var lleg = B("mixamorig:LeftUpLeg"); var rleg = B("mixamorig:RightUpLeg");
                if (head && hips)
                {
                    Vector3 up = (head.position - hips.position).normalized;
                    body.transform.rotation = Quaternion.FromToRotation(up, Vector3.up) * body.transform.rotation;
                }
                if (lleg && rleg)
                {
                    Vector3 right = rleg.position - lleg.position; right.y = 0;
                    if (right.sqrMagnitude > 1e-6f)
                    {
                        Vector3 fwd = Vector3.Cross(right.normalized, Vector3.up);
                        body.transform.rotation = Quaternion.FromToRotation(fwd, Vector3.forward) * body.transform.rotation;
                    }
                }
                var rs = body.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var rd in rs) b.Encapsulate(rd.bounds);
                    body.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
                    // the same height as Ana
                    float h = b.size.y;
                    if (h > 0.5f) root.transform.localScale = Vector3.one * (1.62f / h);
                }
                // her texture (Meshy gives it as a png next to the model)
                string baseName = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path)).Replace('\\', '/');
                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(baseName + ".png");
                var npath = baseName + "_normal.png";
                if (AssetImporter.GetAtPath(npath) is TextureImporter nti && nti.textureType != TextureImporterType.NormalMap) { nti.textureType = TextureImporterType.NormalMap; nti.SaveAndReimport(); }
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(npath);
                var matPath = MatDir + "/" + prefix + Path.GetFileNameWithoutExtension(path) + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
                if (albedo) mat.SetTexture("_BaseMap", albedo);
                if (normal) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
                mat.SetFloat("_Smoothness", 0.25f);
                EditorUtility.SetDirty(mat);
                foreach (var rd in rs) { rd.sharedMaterial = mat; rd.shadowCastingMode = ShadowCastingMode.Off; if (rd is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true; }
                foreach (var an in body.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(an);
                var ch = root.AddComponent<AnaChaser>(); ch.enabled = false;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + root.name + ".prefab");
                Object.DestroyImmediate(root);
                if (prefab) list.Add(prefab);
            }
            Debug.Log("[My Ana] patients: " + list.Count);
            return list;
        }

        // ---------------------------------------------------------------- shared bits
        static GameObject KProp(string model, Transform parent, Vector3 pos, float yaw, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/Kitchen/" + model + ".fbx");
            var go = asset ? (GameObject)Object.Instantiate(asset) : new GameObject(model);
            go.name = model;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, yaw + 180f, 0);
            go.transform.localScale = Vector3.one * scale;
            foreach (var rd in go.GetComponentsInChildren<Renderer>(true)) { rd.sharedMaterial = PropMat(rd.name); rd.shadowCastingMode = ShadowCastingMode.Off; }
            return go;
        }
        /// A box collider around whatever this is, so you have to go round it.
        static void Solidify(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var rd in rs) b.Encapsulate(rd.bounds);
            var c = new GameObject("Solid"); c.transform.SetParent(go.transform, true);
            c.transform.position = b.center; c.transform.rotation = Quaternion.identity;
            var bc = c.AddComponent<BoxCollider>();
            var ls = c.transform.lossyScale;
            bc.size = new Vector3(b.size.x / Mathf.Max(1e-4f, ls.x), b.size.y / Mathf.Max(1e-4f, ls.y), b.size.z / Mathf.Max(1e-4f, ls.z));
        }
        static void Shell(Transform parent, float z0, float z1, Material wall, Material floor, Material ceil)
        {
            float L = z1 - z0, zc = (z0 + z1) / 2f;
            Box("Floor", parent, new Vector3(0, -0.05f, zc), new Vector3(CW, 0.1f, L), floor);
            Box("Wall W", parent, new Vector3(-CW / 2 - 0.05f, CH / 2, zc), new Vector3(0.1f, CH, L), wall);
            Box("Wall E", parent, new Vector3(CW / 2 + 0.05f, CH / 2, zc), new Vector3(0.1f, CH, L), wall);
            Box("Ceiling", parent, new Vector3(0, CH + 0.05f, zc), new Vector3(CW, 0.1f, L), ceil);
        }
        static Light Lamp(Transform parent, Vector3 pos, Color c, float intensity, float range, FlickerLight.Mode mode, Material bulbMat)
        {
            var bulb = Box("Lamp", parent, pos + Vector3.up * 0.12f, new Vector3(0.5f, 0.03f, 0.5f), bulbMat, castShadows: false);
            var l = Point(parent, "Light", pos, c, intensity, range, false);
            var f = l.gameObject.AddComponent<FlickerLight>();
            f.lights = new[] { l }; f.bulbs = new[] { bulb.GetComponent<Renderer>() }; f.bulbColor = c * 2.2f; f.mode = mode;
            return l;
        }

        // ---------------------------------------------------------------- 1. the kitchen, going on and on
        static void KitchenPart(Transform root, float z0, float z1, List<GameObject> falling, AudioClip chewLoop)
        {
            var g = Group("Kitchen (forever)", root, Vector3.zero);
            var wall = Mat("K Forever Wall", "wallpaper_floral", new Color(1f, 0.78f, 0.84f), new Vector2((z1 - z0) / 1.2f, 2f));
            var floor = Mat("K Forever Floor", "b_mosaic", new Color(1f, 0.85f, 0.9f), new Vector2(CW / 0.5f, (z1 - z0) / 0.5f), null, 0.5f);
            var ceil = Mat("K Forever Ceiling", "ceiling", new Color(1f, 0.9f, 0.92f), new Vector2(2, (z1 - z0) / 2f));
            Shell(g, z0, z1, wall, floor, ceil);
            var counter = Mat("K Forever Counter", "paint_white", new Color(1f, 0.82f, 0.88f), Vector2.one, null, 0.4f);
            var top = Mat("K Forever Top", null, new Color(0.96f, 0.92f, 0.94f), Vector2.one, null, 0.6f);
            var bulb = Mat("K Forever Bulb", null, Color.white, Vector2.one, new Color(1f, 0.85f, 0.9f) * 2f);
            string[] foods = { "ramen", "taco", "popcorn", "pizza", "hotdog", "sushi", "cake", "spaghetti", "chips_bag", "fries", "donut", "nuggets", "poutine", "icecream", "mcflurry", "cookie", "candy_bar", "boba", "sodacup", "burger", "trash_wrapper", "can_cola" };
            var rnd = new System.Random(11);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // counters down both walls, food piled on them
            for (float z = 0.5f; z < z1 - 1f; z += 2.6f)
                foreach (var side in new[] { -1f, 1f })
                {
                    var c = Box("Counter", g, new Vector3(side * (CW / 2 - 0.32f), 0.45f, z + 1.1f), new Vector3(0.6f, 0.9f, 2.2f), counter, collider: true);
                    Box("Top", g, new Vector3(side * (CW / 2 - 0.32f), 0.92f, z + 1.1f), new Vector3(0.64f, 0.04f, 2.24f), top);
                    for (int k = 0; k < 4; k++) KProp(foods[rnd.Next(foods.Length)], g, new Vector3(side * (CW / 2 - R(0.2f, 0.45f)), 0.94f, z + R(0.2f, 2f)), R(0, 360), R(1.2f, 2.2f));
                }
            // islands in the way: go round them
            float[] iz = { 4f, 8.5f, 13f, 17.5f };
            float[] ix = { -0.55f, 0.6f, -0.2f, 0.55f };
            for (int i = 0; i < iz.Length; i++)
            {
                Box("Island", g, new Vector3(ix[i], 0.45f, iz[i]), new Vector3(1.3f, 0.9f, 0.9f), counter, collider: true);
                Box("Island Top", g, new Vector3(ix[i], 0.92f, iz[i]), new Vector3(1.34f, 0.04f, 0.94f), top);
                for (int k = 0; k < 6; k++) KProp(foods[rnd.Next(foods.Length)], g, new Vector3(ix[i] + R(-0.55f, 0.55f), 0.94f, iz[i] + R(-0.35f, 0.35f)), R(0, 360), R(1.4f, 2.4f));
            }
            // counters fallen right across the way, food spilling off: jump them
            foreach (var jz in KitchenJumps)
            {
                Box("Fallen Counter", g, new Vector3(0, 0.25f, jz), new Vector3(CW, 0.5f, 0.45f), counter, new Vector3(0, 0, 0), collider: true);
                Box("Fallen Top", g, new Vector3(0, 0.51f, jz), new Vector3(CW, 0.03f, 0.5f), top);
                for (int k = 0; k < 9; k++) KProp(foods[rnd.Next(foods.Length)], g, new Vector3(R(-1.5f, 1.5f), 0.53f, jz + R(-0.15f, 0.15f)), R(0, 360), R(1.4f, 2.2f));
            }
            // and all over the floor
            for (int k = 0; k < 40; k++) KProp(foods[rnd.Next(foods.Length)], g, new Vector3(R(-1.3f, 1.3f), 0.01f, R(0.5f, z1 - 0.5f)), R(0, 360), R(1.2f, 2.5f));
            // what comes down on you
            var fall = Group("Falling Food (copies)", g, Vector3.zero);
            foreach (var f in new[] { "ramen", "taco", "popcorn", "pizza", "hotdog", "spaghetti", "cake", "chips_bag", "donut", "fries", "icecream", "sushi" })
            {
                var fp = KProp(f, fall, Vector3.zero, 0, 2.6f); fp.SetActive(false); falling.Add(fp);
            }
            for (float z = 1.5f; z < z1; z += 4f) Lamp(g, new Vector3(0, CH - 0.2f, z), new Color(1f, 0.75f, 0.82f), 1.1f, 6f, z > 14f ? FlickerLight.Mode.Dying : FlickerLight.Mode.Flicker, bulb);
            // the chewing that never stops
            if (chewLoop)
                for (float z = 3f; z < z1; z += 7f)
                {
                    var a = new GameObject("Chewing").AddComponent<AudioSource>();
                    a.transform.SetParent(g, false); a.transform.position = new Vector3(0, 1.8f, z);
                    a.clip = chewLoop; a.loop = true; a.playOnAwake = true; a.volume = 0.6f; a.spatialBlend = 1f; a.minDistance = 1f; a.maxDistance = 9f; a.rolloffMode = AudioRolloffMode.Linear;
                }
        }

        // ---------------------------------------------------------------- 2. Ozempic, and scales everywhere
        static void OzempicPart(Transform root, float z0, float z1)
        {
            var g = Group("Ozempic", root, Vector3.zero);
            var wall = Mat("Oz Wall", "b_wall", new Color(0.92f, 0.95f, 1f), new Vector2((z1 - z0) / 0.3f, CH / 0.3f), null, 0.6f);
            var floor = Mat("Oz Floor", null, new Color(0.88f, 0.9f, 0.95f), Vector2.one, null, 0.7f);
            var ceil = Mat("Oz Ceiling", null, new Color(0.95f, 0.96f, 1f), Vector2.one);
            Shell(g, z0, z1, wall, floor, ceil);
            var bulb = Mat("Oz Bulb", null, Color.white, Vector2.one, new Color(0.85f, 0.95f, 1f) * 2.4f);
            var box = Mat("Ozempic Box", "ozempic_box", Color.white, Vector2.one, null, 0.3f);
            var rnd = new System.Random(5);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // giant pens lying across the floor
            float[] pz = { z0 + 2.5f, z0 + 7f, z0 + 11.5f };
            float[] px = { -0.6f, 0.7f, -0.4f };
            for (int i = 0; i < pz.Length; i++)
            {
                var pen = KProp("ozempic", g, new Vector3(px[i], 0.25f, pz[i]), R(60, 120), 9f);
                pen.transform.localRotation = Quaternion.Euler(0, R(70, 110), 90) ;
                Solidify(pen);
            }
            // boxes stacked up
            for (int k = 0; k < 9; k++)
            {
                float x = k % 2 == 0 ? R(-1.4f, -0.6f) : R(0.6f, 1.4f), z = R(z0 + 1f, z1 - 1f);
                int h = rnd.Next(1, 4);
                for (int j = 0; j < h; j++)
                    Box("Ozempic Box", g, new Vector3(x + R(-0.04f, 0.04f), 0.22f + j * 0.44f, z), new Vector3(0.75f, 0.44f, 0.3f), box, new Vector3(0, R(-15, 15), 0), collider: true);
            }
            // a low wall of Ozempic boxes right across: jump it
            for (float x = -CW / 2 + 0.38f; x < CW / 2; x += 0.76f)
                Box("Ozempic Box (jump)", g, new Vector3(x, 0.22f, OzJump), new Vector3(0.75f, 0.44f, 0.3f), box, new Vector3(0, R(-4, 4), 0), collider: true);
            // scales: little ones everywhere, big ones you have to go round
            for (int k = 0; k < 16; k++)
            {
                var sc = Prop("scale", g, new Vector3(R(-1.4f, 1.4f), 0.0f, R(z0 + 0.5f, z1 - 0.5f)), R(0, 360), 1f, false);
                Solidify(sc);
            }
            foreach (var (x, z) in new[] { (0.5f, z0 + 4.5f), (-0.7f, z0 + 9.3f), (0.4f, z0 + 13.8f) })
            {
                var big = Prop("scale", g, new Vector3(x, 0f, z), R(0, 360), 3.2f, true);
                Solidify(big);
            }
            for (float z = z0 + 2f; z < z1; z += 4f) Lamp(g, new Vector3(0, CH - 0.2f, z), new Color(0.88f, 0.95f, 1f), 1.2f, 6f, FlickerLight.Mode.Flicker, bulb);
        }

        // ---------------------------------------------------------------- 3. the screens: thin girls on red carpets
        static AudioSource ScreensPart(Transform root, float z0, float z1)
        {
            var g = Group("Screens", root, Vector3.zero);
            var wall = Mat("Tv Wall", null, new Color(0.08f, 0.05f, 0.07f), Vector2.one);
            var floor = Mat("Tv Floor", null, new Color(0.1f, 0.07f, 0.08f), Vector2.one, null, 0.6f);
            Shell(g, z0, z1, wall, floor, wall);
            var carpet = Mat("Red Carpet", "fabric_pink_knit", new Color(0.75f, 0.05f, 0.1f), new Vector2(1, (z1 - z0) / 1f));
            Box("Red Carpet", g, new Vector3(0, 0.005f, (z0 + z1) / 2f), new Vector3(1.4f, 0.01f, z1 - z0), carpet);
            var tvBody = Mat("Tv Body", null, new Color(0.06f, 0.06f, 0.07f), Vector2.one, null, 0.6f);
            var frames = new[] { Tex("tv_carpet_0"), Tex("tv_carpet_1"), Tex("tv_carpet_2") };
            var rnd = new System.Random(9);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            void TV(Vector3 pos, float yaw, float scale, bool solid)
            {
                var t = Group("TV", g, pos); t.localEulerAngles = new Vector3(0, yaw, 0); t.localScale = Vector3.one * scale;
                Box("Body", t, new Vector3(0, 0, 0.12f), new Vector3(0.9f, 0.62f, 0.4f), tvBody, collider: solid);
                var scr = Mat("Tv Screen " + rnd.Next(1000), "tv_carpet_0", Color.white, Vector2.one, Color.white * 1.3f);
                var q = Quad("Screen", t, new Vector3(0, 0, -0.085f), new Vector2(0.8f, 0.54f), scr, Vector3.zero);
                var tv = q.AddComponent<TVScreen>(); tv.frames = frames; tv.every = R(1.2f, 2.4f);
            }
            // walls of TVs both sides, stacked
            for (float z = z0 + 0.6f; z < z1 - 0.5f; z += 1.0f)
                for (int j = 0; j < 3; j++)
                {
                    TV(new Vector3(-CW / 2 + 0.3f, 0.35f + j * 0.66f, z), -90f, 1f, true);
                    TV(new Vector3(CW / 2 - 0.3f, 0.35f + j * 0.66f, z), 90f, 1f, true);
                }
            // stacks of them in the way, facing you
            foreach (var (x, z) in new[] { (-0.5f, z0 + 3f), (0.55f, z0 + 6.5f), (-0.3f, z0 + 10f), (0.5f, z0 + 12.6f) })
                for (int j = 0; j < 2; j++) TV(new Vector3(x, 0.32f + j * 0.64f, z), R(-12, 12), 1f, true);
            // a row of TVs knocked over right across, still playing: jump them
            for (float x = -CW / 2 + 0.45f; x < CW / 2; x += 0.85f)
            {
                var t = Group("TV (jump)", g, new Vector3(x, 0.2f, TvJump)); t.localEulerAngles = new Vector3(-90f, 0, 0);
                Box("Body", t, new Vector3(0, 0, 0.12f), new Vector3(0.84f, 0.5f, 0.4f), tvBody);
                var scr = Mat("Tv Screen " + rnd.Next(1000), "tv_carpet_0", Color.white, Vector2.one, Color.white * 1.3f);
                var q = Quad("Screen", t, new Vector3(0, 0, -0.085f), new Vector2(0.76f, 0.44f), scr, Vector3.zero);
                var tv = q.AddComponent<TVScreen>(); tv.frames = frames; tv.every = R(1.2f, 2.4f);
            }
            AddBoxCollider(g, new Vector3(0, 0.25f, TvJump), new Vector3(CW, 0.5f, 0.5f));
            // velvet ropes
            var brass = Mat("Brass", null, new Color(0.8f, 0.65f, 0.3f), Vector2.one, null, 0.8f, metallic: 0.8f);
            var rope = Mat("Velvet", null, new Color(0.5f, 0.02f, 0.08f), Vector2.one, null, 0.2f);
            for (float z = z0 + 1.5f; z < z1; z += 2.2f)
                if (Mathf.Abs(z - TvJump) > 0.5f && Mathf.Abs(z + 1.1f - TvJump) > 1.2f)
                foreach (var x in new[] { -0.75f, 0.75f })
                {
                    Prim(PrimitiveType.Cylinder, "Post", g, new Vector3(x, 0.45f, z), new Vector3(0.06f, 0.45f, 0.06f), brass, collider: true);
                    Prim(PrimitiveType.Cylinder, "Rope", g, new Vector3(x, 0.8f, z + 1.1f), new Vector3(0.025f, 1.1f, 0.025f), rope, new Vector3(90, 0, 0), castShadows: false);
                }
            // camera flashes going off
            for (float z = z0 + 2f; z < z1; z += 3f)
            {
                var l = Point(g, "Flash", new Vector3(R(-1f, 1f), 2.1f, z), Color.white, 2.5f, 5f, false);
                var f = l.gameObject.AddComponent<FlickerLight>(); f.lights = new[] { l }; f.mode = FlickerLight.Mode.Flicker; f.eventRate = 3f;
            }
            var aff = new GameObject("Affirmations").AddComponent<AudioSource>();
            aff.transform.SetParent(g, false);
            aff.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/affirmations_speaker.ogg");
            aff.loop = true; aff.playOnAwake = false; aff.spatialBlend = 0f; aff.volume = 0f;
            return aff;
        }

        // ---------------------------------------------------------------- 4. the ward: beds everywhere, girls being fed
        static List<Transform> WardPart(Transform root, float z0, float z1)
        {
            var spots = new List<Transform>();
            var g = Group("Ward", root, Vector3.zero);
            var tile = Mat("Ward Tile", "b_wall", new Color(1f, 0.8f, 0.88f), new Vector2((z1 - z0) / 0.3f, CH / 0.3f), null, 0.6f);
            var lino = Mat("Ward Lino", null, new Color(0.9f, 0.7f, 0.78f), Vector2.one, null, 0.7f);
            var panel = Mat("Ward Ceiling", null, new Color(1f, 0.88f, 0.92f), Vector2.one);
            Shell(g, z0, z1, tile, lino, panel);
            var tubeOn = Mat("Fluorescent", null, Color.white, Vector2.one, new Color(1f, 0.92f, 0.95f) * 2.5f);
            var steel = Mat("Steel", null, new Color(0.7f, 0.72f, 0.74f), Vector2.one, null, 0.8f, metallic: 0.8f);
            var sheet = Mat("Bed Sheet", "fabric_white", new Color(0.95f, 0.96f, 0.97f), Vector2.one, null, 0.1f);
            var curtain = Mat("Ward Curtain", null, new Color(0.95f, 0.75f, 0.82f), Vector2.one, null, 0.1f, doubleSided: true);
            var bag = Mat("Feed Bag", null, new Color(0.95f, 0.92f, 0.78f), Vector2.one, null, 0.8f);
            var rnd = new System.Random(3);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            int row = 0;
            for (float z = z0 + 3f; z < z1 - 3f; z += 5f, row++)
            {
                // three beds, each sticking out from the wall into the way (sides alternate, a gap always left)
                float side = row % 2 == 0 ? -1f : 1f;
                var placements = new[] { (new Vector3(side * (CW / 2 - 0.98f), 0, z), 90f * side + R(-8, 8)) };
                foreach (var (bp, byaw) in placements)
                {
                    var bed = Group("Bed", g, bp);
                    bed.localEulerAngles = new Vector3(0, byaw, 0);
                    Box("Mattress", bed, new Vector3(0, 0.6f, 0), new Vector3(0.85f, 0.14f, 1.9f), sheet, collider: true);
                    Box("Frame", bed, new Vector3(0, 0.5f, 0), new Vector3(0.88f, 0.06f, 1.95f), steel);
                    Box("Head", bed, new Vector3(0, 0.8f, -0.97f), new Vector3(0.88f, 0.6f, 0.04f), steel);
                    Box("Pillow", bed, new Vector3(0, 0.72f, -0.75f), new Vector3(0.55f, 0.1f, 0.3f), sheet);
                    foreach (var zz in new[] { -0.85f, 0.85f }) foreach (var xx in new[] { -0.38f, 0.38f }) Box("Leg", bed, new Vector3(xx, 0.25f, zz), new Vector3(0.04f, 0.5f, 0.04f), steel);
                    Prim(PrimitiveType.Cylinder, "Drip Pole", bed, new Vector3(0.5f, 0.95f, -0.8f), new Vector3(0.025f, 0.95f, 0.025f), steel);
                    Box("Feed Bag", bed, new Vector3(0.5f, 1.75f, -0.8f), new Vector3(0.14f, 0.22f, 0.05f), bag, castShadows: false);
                    Prim(PrimitiveType.Cylinder, "Feed Line", bed, new Vector3(0.28f, 1.15f, -0.78f), new Vector3(0.006f, 0.5f, 0.006f), bag, new Vector3(0, 0, 50f), castShadows: false);
                    spots.Add(Group("Girl Spot", bed, new Vector3(0, 0.69f, 0.85f)));
                }
                if (true)
                {
                    var tube = Box("Fluorescent Tube", g, new Vector3(0, CH - 0.02f, z), new Vector3(0.18f, 0.03f, 1.3f), tubeOn, castShadows: false);
                    var l = Point(g, "Fluorescent", new Vector3(0, CH - 0.25f, z), new Color(1f, 0.88f, 0.93f), 1.3f, 6f, false);
                    var f = l.gameObject.AddComponent<FlickerLight>(); f.lights = new[] { l }; f.bulbs = new[] { tube.GetComponent<Renderer>() }; f.bulbColor = new Color(1f, 0.92f, 0.95f) * 2.5f; f.mode = row % 4 == 2 ? FlickerLight.Mode.Dying : FlickerLight.Mode.Flicker;
                }
            }
            // order: the ones nearest the way in first
            return spots.OrderBy(s => s.position.z).ToList();
        }

        // ---------------------------------------------------------------- 5. the morgue: lift the sheets
        static List<MorgueBody> MorguePart(Transform root, float z0, float z1, out Transform deadEye, out GameObject deadSheet)
        {
            var list = new List<MorgueBody>();
            var g = Group("Morgue", root, Vector3.zero);
            var tile = Mat("Morgue Tile", "b_wall", new Color(0.82f, 0.88f, 0.92f), new Vector2((z1 - z0) / 0.3f, CH / 0.3f), null, 0.7f);
            var floor = Mat("Morgue Floor", null, new Color(0.55f, 0.6f, 0.64f), Vector2.one, null, 0.8f);
            var ceil = Mat("Morgue Ceiling", null, new Color(0.8f, 0.85f, 0.88f), Vector2.one);
            Shell(g, z0, z1, tile, floor, ceil);
            var steel = Mat("Morgue Steel", null, new Color(0.72f, 0.75f, 0.78f), Vector2.one, null, 0.85f, metallic: 0.9f);
            var sheetM = Mat("Morgue Sheet", "fabric_white", new Color(0.9f, 0.92f, 0.95f), Vector2.one, null, 0.1f, doubleSided: true);
            var tubeOn = Mat("Morgue Light", null, Color.white, Vector2.one, new Color(0.85f, 0.92f, 1f) * 2.6f);
            var tag = Mat("Toe Tag Dead", "toetag_dead", Color.white, Vector2.one, null, 0.2f, clip: true, doubleSided: true);
            // drawers in the walls
            for (float z = z0 + 0.6f; z < z1 - 0.4f; z += 0.8f)
                for (int j = 0; j < 3; j++)
                    foreach (var side in new[] { -1f, 1f })
                    {
                        Box("Drawer", g, new Vector3(side * (CW / 2 - 0.02f), 0.45f + j * 0.75f, z), new Vector3(0.04f, 0.66f, 0.7f), steel);
                        Box("Handle", g, new Vector3(side * (CW / 2 - 0.06f), 0.6f + j * 0.75f, z), new Vector3(0.03f, 0.04f, 0.3f), steel);
                    }
            // tables in the way, a body on each
            var at = new[] { (-0.5f, z0 + 3.5f, 8f), (0.55f, z0 + 8f, -10f), (-0.4f, z0 + 12.5f, 6f) };
            deadEye = null; deadSheet = null;
            int i = 0;
            foreach (var (x, z, yaw) in at)
            {
                var t = Group("Table", g, new Vector3(x, 0, z));
                t.localEulerAngles = new Vector3(0, 90f + yaw, 0);
                Box("Top", t, new Vector3(0, 0.85f, 0), new Vector3(0.8f, 0.05f, 2.0f), steel, collider: true);
                Box("Stand", t, new Vector3(0, 0.42f, 0), new Vector3(0.25f, 0.84f, 0.6f), steel, collider: true);
                GameObject shape = null;
                var sheet = new GameObject("Tarp (body under it)");
                sheet.transform.SetParent(t, false);
                sheet.transform.localPosition = new Vector3(0, 0.875f, 0);
                sheet.AddComponent<MeshFilter>().sharedMesh = i == 0 ? TarpMesh(true) : TarpMesh();
                if (i == 0) sheet.transform.localScale = new Vector3(1.05f, 1.1f, 1f);   // your table: just over you
                var tr = sheet.AddComponent<MeshRenderer>(); tr.sharedMaterial = sheetM; tr.shadowCastingMode = ShadowCastingMode.On;
                Quad("Toe Tag", t, new Vector3(0.12f, 0.88f, 1.02f), new Vector2(0.06f, 0.1f), tag, new Vector3(0, 0, 0));
                var anchor = Group("Body Anchor", t, new Vector3(0, 0.88f, 0.95f));
                var mb = t.gameObject.AddComponent<MorgueBody>();
                mb.sheet = sheet.transform; mb.anchor = anchor; mb.shape = shape;
                var it = InteractBox(t, new Vector3(0, 1.0f, 0), new Vector3(0.9f, 0.5f, 2.1f), "lift the sheet");
                Hook(it, mb.Lift);
                list.Add(mb);
                if (i == 0)
                {
                    // the table you end on: lying on it, looking up at the light, the sheet over your eyes' edge
                    var eye = Group("Dead Eye", t, new Vector3(0, 1.05f, -0.75f));
                    eye.localRotation = Quaternion.Euler(-88f, 0, 0) ;
                    deadEye = eye;
                    var ds = Quad("Dead Sheet", eye, new Vector3(0, -0.06f, 0.09f), new Vector2(0.5f, 0.12f), sheetM, new Vector3(20f, 180f, 0));
                    deadSheet = ds; ds.SetActive(false);
                }
                i++;
            }
            for (float z = z0 + 1.5f; z < z1; z += 3.2f)
            {
                var tube = Box("Morgue Tube", g, new Vector3(0, CH - 0.02f, z), new Vector3(0.2f, 0.03f, 1.4f), tubeOn, castShadows: false);
                var l = Point(g, "Morgue Light", new Vector3(0, CH - 0.3f, z), new Color(0.8f, 0.9f, 1f), 1.3f, 6f, false);
                var f = l.gameObject.AddComponent<FlickerLight>(); f.lights = new[] { l }; f.bulbs = new[] { tube.GetComponent<Renderer>() }; f.bulbColor = new Color(0.85f, 0.92f, 1f) * 2.6f; f.mode = FlickerLight.Mode.Flicker; f.eventRate = 0.4f;
            }
            return list;
        }

        /// A sheet over a body lying on its back (head at -z): head, chest, hips, two legs, feet pointing up; it hangs down over the table edges.
        static Mesh _tarp, _tarpShort;
        static Mesh TarpMesh(bool shortForYou = false)
        {
            string path = Root + (shortForYou ? "/Models/Generated/MorgueTarpShort.asset" : "/Models/Generated/MorgueTarp.asset");
            if (!shortForYou && _tarp) return _tarp;
            if (shortForYou && _tarpShort) return _tarpShort;
            float zEnd = shortForYou ? 0.6f : 99f;
            Directory.CreateDirectory(Root + "/Models/Generated");
            int nx = 40, nz = 90; float hx = 0.56f, hz = 1.12f, tx = 0.4f, tz = 1.0f;
            float Bump(float x, float z, float cx, float cz, float rx, float rz, float h)
            { float d = 1f - Mathf.Pow((x - cx) / rx, 2) - Mathf.Pow((z - cz) / rz, 2); return d > 0 ? h * Mathf.Sqrt(d) : 0f; }
            var hgt = new float[nx + 1, nz + 1];
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++)
            {
                float x = -hx + 2 * hx * i / nx, z = -hz + 2 * hz * j / nz, h = 0.02f;
                h = Mathf.Max(h, Bump(x, z, 0, -0.8f, 0.12f, 0.14f, 0.3f));     // head
                h = Mathf.Max(h, Bump(x, z, 0, -0.63f, 0.07f, 0.07f, 0.17f));     // neck
                h = Mathf.Max(h, Bump(x, z, 0, -0.36f, 0.2f, 0.25f, 0.26f));    // chest
                h = Mathf.Max(h, Bump(x, z, 0, -0.04f, 0.17f, 0.18f, 0.2f));     // belly, hips
                foreach (var s in new[] { -1f, 1f })
                {
                    h = Mathf.Max(h, Bump(x, z, s * 0.25f, -0.28f, 0.055f, 0.3f, 0.13f));    // arms at the sides
                    h = Mathf.Max(h, Bump(x, z, s * 0.09f, 0.4f, 0.075f, 0.44f, 0.15f));   // legs
                    if (!shortForYou) h = Mathf.Max(h, Bump(x, z, s * 0.1f, 0.87f, 0.05f, 0.05f, 0.26f));   // feet, toes up
                }
                hgt[i, j] = h;
            }
            // let it settle: soften, but never below what's under it
            for (int pass = 0; pass < 2; pass++)
            {
                var o = (float[,])hgt.Clone();
                for (int j = 1; j < nz; j++) for (int i = 1; i < nx; i++)
                    hgt[i, j] = Mathf.Max(o[i, j], (o[i - 1, j] + o[i + 1, j] + o[i, j - 1] + o[i, j + 1]) / 4f);
            }
            var v = new Vector3[(nx + 1) * (nz + 1)]; var uv = new Vector2[v.Length];
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++)
            {
                float x = -hx + 2 * hx * i / nx, z = -hz + 2 * hz * j / nz;
                float over = Mathf.Max(Mathf.Abs(x) - tx, 0) + Mathf.Max(Mathf.Abs(z) - tz, 0) + Mathf.Max(z - zEnd, 0);
                float y = over > 0 ? -over * 3.2f + 0.01f : hgt[i, j];
                // the edge hangs straight down instead of sticking out
                float xx = Mathf.Abs(x) > tx ? Mathf.Sign(x) * (tx + 0.02f) : x, zz = Mathf.Abs(z) > tz ? Mathf.Sign(z) * (tz + 0.02f) : z;
                if (z > zEnd) zz = zEnd + 0.02f;
                v[j * (nx + 1) + i] = new Vector3(xx, y, zz);
                uv[j * (nx + 1) + i] = new Vector2(i / (float)nx * 2f, j / (float)nz * 4f);
            }
            var tri = new List<int>();
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                tri.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = new Mesh { name = "Morgue Tarp", vertices = v, uv = uv, triangles = tri.ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            if (shortForYou) _tarpShort = m; else _tarp = m;
            return m;
        }

        // ---------------------------------------------------------------- 6. your door
        static Transform HeartDoor(Transform root, float z, out Light doorLight, out Interactable doorIt)
        {
            var end = Group("Your Door", root, new Vector3(0, 0, z));
            var pinkWall = Mat("Door Wall", "wallpaper_floral", new Color(1f, 0.78f, 0.88f), new Vector2(1.5f, 1.6f));
            var heart = Mat("Heart", null, new Color(1f, 0.25f, 0.5f), Vector2.one, new Color(1f, 0.2f, 0.45f) * 1.2f, 0.7f);
            var doorPink = Mat("Heart Door", null, new Color(1f, 0.6f, 0.78f), Vector2.one, new Color(0.35f, 0.08f, 0.18f), 0.6f);
            var trim = Mat("Hall Trim", "paint_white", new Color(0.98f, 0.9f, 0.93f), Vector2.one, null, 0.4f);
            float side = (CW - 0.9f) / 2f;
            Box("End Wall L", end, new Vector3(-(0.45f + side / 2), CH / 2, 0.05f), new Vector3(side, CH, 0.1f), pinkWall, collider: true);
            Box("End Wall R", end, new Vector3(0.45f + side / 2, CH / 2, 0.05f), new Vector3(side, CH, 0.1f), pinkWall, collider: true);
            Box("End Wall Top", end, new Vector3(0, 2.05f + (CH - 2.05f) / 2, 0.05f), new Vector3(0.9f, CH - 2.05f, 0.1f), pinkWall, collider: true);
            // through the door: your room (the real one: opening it takes you straight there)
            Box("Beyond Door", end, new Vector3(0, CH / 2, 0.9f), new Vector3(CW, CH, 0.1f), Mat("Room Glow", null, new Color(1f, 0.6f, 0.75f), Vector2.one, new Color(1f, 0.55f, 0.72f) * 1.2f));
            var hinge = Group("Hinge", end, new Vector3(-0.45f, 0, -0.02f));
            Box("Door", hinge, new Vector3(0.45f, 1.0f, 0), new Vector3(0.9f, 2.0f, 0.05f), doorPink, collider: true);
            Prim(PrimitiveType.Cylinder, "Heart L", hinge, new Vector3(0.365f, 1.38f, -0.035f), new Vector3(0.2f, 0.01f, 0.2f), heart, new Vector3(90, 0, 0), castShadows: false);
            Prim(PrimitiveType.Cylinder, "Heart R", hinge, new Vector3(0.535f, 1.38f, -0.035f), new Vector3(0.2f, 0.01f, 0.2f), heart, new Vector3(90, 0, 0), castShadows: false);
            Box("Heart Point", hinge, new Vector3(0.45f, 1.3f, -0.034f), new Vector3(0.2f, 0.2f, 0.02f), heart, new Vector3(0, 0, 45), castShadows: false);
            Box("Door Frame Top", end, new Vector3(0, 2.05f, -0.03f), new Vector3(1.04f, 0.08f, 0.06f), trim);
            var fairy = Mat("Fairy Light", null, Color.white, Vector2.one, new Color(1f, 0.75f, 0.85f) * 3f);
            for (int k = 0; k < 22; k++)
            {
                float t = k / 21f;
                Vector3 p = t < 0.35f ? new Vector3(-0.56f, Mathf.Lerp(0.3f, 2.12f, t / 0.35f), -0.06f)
                          : t < 0.65f ? new Vector3(Mathf.Lerp(-0.56f, 0.56f, (t - 0.35f) / 0.3f), 2.14f, -0.06f)
                          : new Vector3(0.56f, Mathf.Lerp(2.12f, 0.3f, (t - 0.65f) / 0.35f), -0.06f);
                Prim(PrimitiveType.Sphere, "Fairy", end, p, Vector3.one * 0.03f, fairy, castShadows: false);
            }
            doorLight = Point(end, "Door Light", new Vector3(0, 1.6f, z - 0.8f), new Color(1f, 0.45f, 0.7f), 0.4f, 6f, false);
            doorIt = InteractBox(end, new Vector3(0, 1.0f, -0.2f), new Vector3(1.0f, 2.0f, 0.4f), "open the door");
            return hinge;
        }
    }
}
