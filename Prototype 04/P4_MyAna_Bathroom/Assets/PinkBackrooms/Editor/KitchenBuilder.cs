using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cart315.FirstPerson;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PinkBackrooms.EditorTools
{
    /// Builds level 02, the kitchen, out of Unity primitives in one click (same approach as the bedroom).
    /// Running it again rebuilds the scene from scratch, so hand edits to Kitchen.unity would be lost.
    [InitializeOnLoad]
    public static class KitchenBuilder
    {
        const string Root = LookSetup.Root;
        public const string ScenePath = Root + "/Scenes/Kitchen.unity";
        const string BedroomPath = Root + "/Scenes/Bedroom.unity";
        const string MatDir = Root + "/Materials/Kitchen";
        const string BodyLayerName = "Her Reflection";

        // Room in metres. x: west(-) to east(+), z: south(-) to north(+).
        const float W = 6f, D = 5f, H = 2.6f;
        const float HX = W / 2f, HZ = D / 2f;
        const float CounterTop = 0.92f;

        // the fridge: against the north wall, at the east end of the counters
        const float FX = 1.95f, FW = 0.9f, FD = 0.74f, FH = 2.0f;
        const float FFront = HZ - FD;

        static Dictionary<string, Material> _mats;
        static int _bodyLayer;
        static Transform _cam, _litter;

        static KitchenBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || File.Exists(ScenePath) || SessionState.GetBool("kitchen_autobuilt", false)) return;
                SessionState.SetBool("kitchen_autobuilt", true);
                Build();
            };
        }

        /// Bedroom first (it's where the game starts), then the kitchen.
        public static void SetBuildScenes()
        {
            var list = new List<EditorBuildSettingsScene>();
            if (File.Exists(BedroomPath)) list.Add(new EditorBuildSettingsScene(BedroomPath, true));
            if (File.Exists(ScenePath)) list.Add(new EditorBuildSettingsScene(ScenePath, true));
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != BedroomPath && s.path != ScenePath) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
        }

        [MenuItem("My Ana/3. Build Kitchen Scene", priority = 3)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LookSetup.ImportTextures();
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();
            ImportProps();
            _mats = new Dictionary<string, Material>();
            _bodyLayer = EnsureLayer(BodyLayerName);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var profile = LookSetup.CreateOrUpdateProfile();
            var volume = Environment(profile);

            var room = new GameObject("Room").transform;
            var props = new GameObject("Props").transform;
            var lights = new GameObject("Lights").transform;
            var audio = new GameObject("Audio").transform;
            var routineOnly = new List<Behaviour>();
            var reflections = new List<FakeReflection>();

            var hud = BuildHUD();
            var player = Player(hud, out var interactor, out var cam);
            _cam = cam.transform;
            _litter = Litter(props);
            var body = Body(props);

            Shell(room);
            Stairwell(room);
            var ceiling = CeilingLights(lights, audio);
            Counters(props, lights, routineOnly, reflections, out var kettle, out var pen, cam);
            var fridge = Fridge(props, audio, routineOnly, out var notes, out var exit);
            Pantry(props, routineOnly, out var pantryStock, out var pantryJunk);
            var mirror = ArrivalMirror(props, reflections);
            var door = Door(room, props, lights, audio);
            var clock = Clock(room);
            var seat = Table(props, lights, routineOnly, out var mukbang, out var foodPieces, out var wrappers, out var bags, out var phone);
            Decor(props);


            foreach (var r in reflections) r.body = body;

            // ---- director
            var dirGo = new GameObject("Kitchen Director");
            var dir = dirGo.AddComponent<KitchenDirector>();
            dir.hud = hud;
            dir.player = player;
            dir.interactor = interactor;
            dir.spawnPosition = new Vector3(-HX + 0.75f, 0.05f, -1.7f);
            dir.spawnYaw = 90f;
            dir.phone = phone;
            dir.door = door;
            dir.bags = bags;
            dir.fridge = fridge;
            dir.clock = clock;
            dir.notes = notes;
            dir.mukbang = mukbang;
            dir.body = body;
            dir.keepsEatingReflection = reflections.First(r => r.name == "Microwave Glass");
            dir.exit = exit;

            // ---- the chase: only when you come back through the fridge with Ana behind you
            var chase = dirGo.AddComponent<KitchenChase>();
            dir.chase = chase;
            chase.hud = hud;
            chase.player = player;
            chase.fridge = fridge;
            chase.fridgeDoor = fridge.door;
            chase.tunnelDeep = exit.transform;
            chase.anaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/AnaChaser.prefab");
            if (!chase.anaPrefab) Debug.LogWarning("[My Ana] Build the Bathroom first: no Ana chaser prefab yet.");
            var stairs = room.Find("Stairwell");
            chase.stairsBlocker = stairs ? stairs.Find("Blocker")?.GetComponent<Collider>() : null;
            if (stairs)
            {
                var entry = new GameObject("Stairs Entry").transform;
                entry.SetParent(stairs, false);
                entry.localPosition = new Vector3(0.35f, 0, 0);
                chase.stairsEntry = entry;
            }
            AudioClip B(string f) => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Bathroom/" + f);
            chase.chaseMusic = B("chase_loop.wav");
            chase.smash = Clip("thud.wav");
            chase.crash = B("glass_crack.wav");
            chase.scream = B("scare.wav");
            chase.sting = B("scare_sting.wav");
            chase.heartbeat = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/heartbeat.wav");
            chase.earRing = B("ear_ring.wav");
            chase.grab = B("grab.wav");
            chase.breath = Clip("breath_heavy.wav");
            chase.herStep = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/step_wood_03.wav");
            chase.whispers = new[] { B("whisper_0.wav"), B("whisper_1.wav"), B("whisper_2.wav"), B("whisper_3.wav") }.Where(c => c).ToArray();
            dir.foodPieces = foodPieces;
            dir.bites = foodPieces.Length;
            dir.wrappers = wrappers;
            dir.routineOnly = routineOnly.ToArray();
            dir.pantryStock = pantryStock;
            dir.pantryJunk = pantryJunk;
            dir.breathing = Audio(dirGo.transform, "Breathing (after)", Vector3.zero, "breath_heavy.wav", 0.45f, true, false);
            dir.breathing.playOnAwake = false;
            dir.fullGroans = new[] { Clip("full_0.wav"), Clip("full_1.wav") };
            dir.heaves = new[] { Clip("heave_0.wav"), Clip("heave_1.wav") };
            dir.lightsRoot = lights;
            var after = Point(props, "Aftermath Light", new Vector3(1.0f, 2.3f, -0.2f), new Color(0.65f, 0.75f, 1f), 0.7f, 5.5f, true);
            var afterFlicker = after.gameObject.AddComponent<FlickerLight>();
            afterFlicker.lights = new[] { after }; afterFlicker.mode = FlickerLight.Mode.Flicker; afterFlicker.eventRate = 0.5f;
            dir.aftermathLights = new[] { after };
            dir.sfx = dirGo.AddComponent<AudioSource>();
            dir.sfx.playOnAwake = false;
            dir.heartbeat = Audio(dirGo.transform, "Heartbeat", Vector3.zero, "heartbeat.wav", 0.14f, true, false);
            var drone = Audio(audio, "Room Drone", Vector3.up * 1.5f, "room_drone.ogg", 0.12f, true, false);
            dir.ambience = new[] { drone, fridge.hum, ceiling };
            dir.chews = Enumerable.Range(0, 5).Select(i => Clip($"chew_{i}.wav")).Concat(new[] { Clip("bite.wav") }).ToArray();
            dir.lightsOutSound = Clip("lights_out.wav");
            dir.headRushSound = Clip("ear_ring.wav");
            dir.bingeChews = Enumerable.Range(0, 4).Select(i => Clip($"chew_wet_{i}.wav")).ToArray();
            dir.swallows = new[] { Clip("swallow_0.wav"), Clip("swallow_1.wav") };
            dir.slurps = new[] { Clip("slurp_0.wav"), Clip("slurp_1.wav") };
            dir.crinkles = new[] { Clip("crinkle_0.wav"), Clip("crinkle_1.wav") };
            dir.gasps = new[] { Clip("gasp_0.wav"), Clip("gasp_1.wav") };
            dir.zapSound = Clip("zap.wav");
            dir.staticSound = Clip("static_cut.wav");
            dir.stomach = new[] { Clip("stomach_0.wav"), Clip("stomach_1.wav"), Clip("stomach_2.wav") };

            var mood = dirGo.AddComponent<KitchenMood>();
            mood.volume = volume;
            mood.cam = cam.transform;
            var listener = player.GetComponentInChildren<AudioListener>();
            mood.earMuffle = (listener ? listener.gameObject : cam.gameObject).AddComponent<AudioLowPassFilter>();
            mood.earMuffle.cutoffFrequency = 22000f;
            dir.mood = mood;
            pen.exhale = Exhale(cam.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[My Ana] Kitchen built: " + ScenePath + ". Play from the Bedroom scene to come through the mirror, or press Play here.");
        }

        // ------------------------------------------------------------------ environment

        static Volume Environment(VolumeProfile profile)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.085f, 0.06f, 0.07f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.05f, 0.032f, 0.042f);
            RenderSettings.fogDensity = 0.09f;
            RenderSettings.reflectionIntensity = 0.3f;

            var go = new GameObject("Post Processing (Look)");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return volume;
        }

        // ------------------------------------------------------------------ room

        static void Shell(Transform room)
        {
            Box("Floor", room, new Vector3(0, -0.05f, 0), new Vector3(W, 0.1f, D),
                Mat("Kitchen Tile", "k_tile", Color.white, new Vector2(W / 1.2f, D / 1.2f)), collider: true);
            Box("Ceiling", room, new Vector3(0, H + 0.05f, 0), new Vector3(W, 0.1f, D),
                Mat("Kitchen Ceiling", "ceiling", new Color(0.88f, 0.82f, 0.84f), new Vector2(W / 2f, D / 2f)), collider: true);

            // north wall has a hole behind the fridge (the back of the fridge fills it, until it doesn't)
            float hl = FX - FW / 2f + 0.05f, hr = FX + FW / 2f - 0.05f, hh = FH - 0.05f;
            WallX(room, "Wall North (west)", HZ + 0.1f, -HX - 0.2f, hl, 0, H);
            WallX(room, "Wall North (east)", HZ + 0.1f, hr, HX + 0.2f, 0, H);
            WallX(room, "Wall North (over fridge)", HZ + 0.1f, hl, hr, hh, H);
            WallX(room, "Wall South (west)", -HZ - 0.1f, -HX - 0.2f, -1.45f, 0, H);
            WallX(room, "Wall South (east)", -HZ - 0.1f, -0.55f, HX + 0.2f, 0, H);
            WallX(room, "Wall South (over door)", -HZ - 0.1f, -1.45f, -0.55f, 2.12f, H);
            WallZ(room, "Wall West", -HX - 0.1f, -HZ, HZ, 0, H);
            // east wall: an open archway near the north end with stairs going up into nothing
            WallZ(room, "Wall East (south)", HX + 0.1f, -HZ, 0.85f, 0, H);
            WallZ(room, "Wall East (north)", HX + 0.1f, 1.85f, HZ, 0, H);
            WallZ(room, "Wall East (over arch)", HX + 0.1f, 0.85f, 1.85f, 2.15f, H);

            var white = Mat("Kitchen Trim", "paint_white", new Color(0.93f, 0.88f, 0.88f), Vector2.one);
            var t = Group("Trim", room, Vector3.zero);
            Box("Base N", t, new Vector3(0, 0.05f, HZ - 0.01f), new Vector3(W, 0.1f, 0.02f), white);
            Box("Base S", t, new Vector3(0, 0.05f, -HZ + 0.01f), new Vector3(W, 0.1f, 0.02f), white);
            Box("Base W", t, new Vector3(-HX + 0.01f, 0.05f, 0), new Vector3(0.02f, 0.1f, D), white);
            Box("Base E", t, new Vector3(HX - 0.01f, 0.05f, 0), new Vector3(0.02f, 0.1f, D), white);
        }

        static Material Wallpaper(float width, float height) =>
            Mat("Kitchen Wallpaper", "k_wallpaper", Color.white, new Vector2(Mathf.Max(0.1f, width / 0.7f), Mathf.Max(0.1f, height / 0.7f)));

        /// A wall running along x, from x0 to x1, between heights y0 and y1, centred on z.
        static GameObject WallX(Transform p, string name, float z, float x0, float x1, float y0, float y1)
            => Box(name, p, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, z), new Vector3(x1 - x0, y1 - y0, 0.2f), Wallpaper(x1 - x0, y1 - y0), collider: true);

        static GameObject WallZ(Transform p, string name, float x, float z0, float z1, float y0, float y1)
            => Box(name, p, new Vector3(x, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(0.2f, y1 - y0, z1 - z0), Wallpaper(z1 - z0, y1 - y0), collider: true);

        /// The dark archway with stairs up into black. You can't go in.
        static void Stairwell(Transform room)
        {
            var g = Group("Stairwell", room, new Vector3(HX + 0.2f, 0, 1.35f));
            var dark = Mat("Stair Dark", "plank", new Color(0.18f, 0.12f, 0.14f), new Vector2(1, 1));
            var wall = Mat("Stair Wall", "wallpaper_dirty", new Color(0.35f, 0.25f, 0.3f), new Vector2(2, 2));
            Box("Floor", g, new Vector3(0.6f, -0.05f, 0), new Vector3(1.3f, 0.1f, 1.1f), dark);
            Box("Side N", g, new Vector3(0.9f, 1.6f, 0.6f), new Vector3(2.0f, 3.2f, 0.1f), wall);
            Box("Side S", g, new Vector3(0.9f, 1.6f, -0.6f), new Vector3(2.0f, 3.2f, 0.1f), wall);
            Box("Back", g, new Vector3(1.9f, 1.6f, 0), new Vector3(0.1f, 3.2f, 1.2f), Mat("Black", null, Color.black, Vector2.one));
            for (int i = 0; i < 8; i++)
                Box("Step", g, new Vector3(0.45f + i * 0.2f, 0.09f + i * 0.18f, 0.05f), new Vector3(0.22f, 0.18f + i * 0.36f, 1.0f), dark);
            // invisible wall: it only looks like a way out
            var block = new GameObject("Blocker");
            block.transform.SetParent(g, false);
            block.transform.localPosition = new Vector3(-0.05f, 1.1f, 0);
            block.AddComponent<BoxCollider>().size = new Vector3(0.1f, 2.2f, 1.0f);
            Box("Arch Frame", g, new Vector3(-0.3f, 2.13f, 0), new Vector3(0.22f, 0.06f, 1.04f), Mat("Kitchen Trim", "paint_white", new Color(0.93f, 0.88f, 0.88f), Vector2.one));
        }

        static AudioSource CeilingLights(Transform lights, Transform audio)
        {
            var bulb = Mat("Downlight", null, new Color(1f, 0.95f, 0.95f), Vector2.one, new Color(1f, 0.85f, 0.9f) * 2.2f);
            foreach (var (x, z, i) in new[] { (-1.9f, 1.1f, 0), (0.1f, 1.1f, 1), (-1.6f, -1.1f, 2), (1.9f, 1.4f, 3) })
            {
                var p = new Vector3(x, H - 0.005f, z);
                var disc = Prim(PrimitiveType.Cylinder, "Downlight", lights, p, new Vector3(0.16f, 0.004f, 0.16f), bulb, castShadows: false);
                var l = Point(lights, "Downlight Light", p - Vector3.up * 0.3f, new Color(1f, 0.82f, 0.88f), 0.9f, 4.2f, i == 1);
                var f = l.gameObject.AddComponent<FlickerLight>();
                f.lights = new[] { l }; f.bulbs = new[] { disc.GetComponent<Renderer>() };
                f.bulbColor = new Color(1f, 0.85f, 0.9f) * 2.2f;
                f.mode = i == 2 ? FlickerLight.Mode.Dying : FlickerLight.Mode.Flicker;
                f.eventRate = i == 2 ? 0.3f : 0.12f;
            }

            // a cheap crystal chandelier over the table, like in the reference
            var ch = Group("Chandelier", lights, new Vector3(1.2f, H, -0.6f));
            var chain = Mat("Chrome", null, new Color(0.75f, 0.74f, 0.76f), Vector2.one, null, 0.85f, metallic: 1f);
            Prim(PrimitiveType.Cylinder, "Chain", ch, new Vector3(0, -0.2f, 0), new Vector3(0.012f, 0.2f, 0.012f), chain);
            Prim(PrimitiveType.Cylinder, "Ring", ch, new Vector3(0, -0.42f, 0), new Vector3(0.36f, 0.01f, 0.36f), chain);
            var crystal = Mat("Crystal", null, new Color(1f, 0.85f, 0.92f), Vector2.one, new Color(1f, 0.6f, 0.8f) * 1.6f, 0.9f);
            var bulbs = new List<Renderer>();
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2 / 14;
                for (int k = 0; k < 3; k++)
                {
                    var c = Prim(PrimitiveType.Sphere, "Crystal", ch, new Vector3(Mathf.Cos(a) * 0.17f, -0.46f - k * 0.07f, Mathf.Sin(a) * 0.17f),
                        new Vector3(0.025f, 0.045f, 0.025f), crystal, castShadows: false);
                    bulbs.Add(c.GetComponent<Renderer>());
                }
            }
            var cl = Point(lights, "Chandelier Light", ch.TransformPoint(new Vector3(0, -0.55f, 0)), new Color(1f, 0.6f, 0.78f), 1.1f, 3.6f, true);
            var cf = ch.gameObject.AddComponent<FlickerLight>();
            cf.lights = new[] { cl }; cf.bulbs = bulbs.ToArray(); cf.bulbColor = new Color(1f, 0.6f, 0.8f) * 1.6f;
            cf.mode = FlickerLight.Mode.Flicker; cf.eventRate = 0.25f;
            var buzz = Audio(audio, "Light Buzz", ch.TransformPoint(new Vector3(0, -0.5f, 0)), "light_buzz.wav", 0.18f, true, true, 5f);
            cf.buzz = buzz;
            return buzz;
        }

        // ------------------------------------------------------------------ counters, stove, microwave, sink

        static void Counters(Transform props, Transform lights, List<Behaviour> routineOnly, List<FakeReflection> reflections,
            out KitchenKettle kettle, out KitchenPen pen, Camera cam)
        {
            var cab = Mat("Cabinet White", "paint_white", new Color(0.95f, 0.92f, 0.9f), Vector2.one);
            var top = Mat("Counter Top", "k_counter", Color.white, new Vector2(4, 1));
            var line = Mat("Cabinet Line", null, new Color(0.55f, 0.48f, 0.5f), Vector2.one);
            var knob = Mat("Cabinet Knob", null, new Color(0.95f, 0.75f, 0.82f), Vector2.one, null, 0.4f);
            var splash = Mat("Backsplash", "k_tile", new Color(1f, 0.96f, 0.97f), new Vector2(4, 0.5f));
            var g = Group("Counters", props, Vector3.zero);

            const float depth = 0.62f, z = HZ - depth / 2f;
            const float stoveL = -0.78f, stoveR = -0.02f;
            const float runEnd = FX - FW / 2f - 0.01f;
            void Run(string name, float x0, float x1)
            {
                Box(name + " Base", g, new Vector3((x0 + x1) / 2, (CounterTop - 0.04f) / 2, z + 0.02f), new Vector3(x1 - x0, CounterTop - 0.04f, depth - 0.04f), cab, collider: true);
                Box(name + " Top", g, new Vector3((x0 + x1) / 2, CounterTop - 0.02f, z), new Vector3(x1 - x0, 0.04f, depth), top, collider: true);
                Box(name + " Toe Kick", g, new Vector3((x0 + x1) / 2, 0.05f, HZ - depth + 0.03f), new Vector3(x1 - x0, 0.1f, 0.01f), line);
                int doors = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 0.5f));
                float dw = (x1 - x0) / doors;
                for (int i = 0; i <= doors; i++)
                    Box("Door Line", g, new Vector3(x0 + i * dw, 0.47f, HZ - 0.583f), new Vector3(0.006f, 0.74f, 0.006f), line);
                Box("Drawer Line", g, new Vector3((x0 + x1) / 2, 0.72f, HZ - 0.583f), new Vector3(x1 - x0, 0.006f, 0.006f), line);
                for (int i = 0; i < doors; i++)
                    Prim(PrimitiveType.Sphere, "Knob", g, new Vector3(x0 + (i + 0.5f) * dw + (i % 2 == 0 ? 0.35f : -0.35f) * dw, 0.6f, HZ - 0.592f), Vector3.one * 0.03f, knob);
                Box(name + " Backsplash", g, new Vector3((x0 + x1) / 2, CounterTop + 0.3f, HZ - 0.005f), new Vector3(x1 - x0, 0.6f, 0.01f), splash);
            }
            Run("Counter West", -HX, stoveL);
            Run("Counter East", stoveR, runEnd);

            // upper cabinets, skipping the window over the sink
            void Upper(string name, float x0, float x1, float y0)
            {
                Box(name, g, new Vector3((x0 + x1) / 2, (y0 + 2.32f) / 2, HZ - 0.18f), new Vector3(x1 - x0, 2.32f - y0, 0.36f), cab, collider: true);
                int doors = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 0.45f));
                float dw = (x1 - x0) / doors;
                for (int i = 0; i <= doors; i++)
                    Box("Door Line", g, new Vector3(x0 + i * dw, (y0 + 2.32f) / 2, HZ - 0.365f), new Vector3(0.006f, 2.3f - y0, 0.006f), line);
            }
            Upper("Upper West", -HX, -2.75f, 1.52f);
            Upper("Upper Mid", -1.65f, stoveL, 1.52f);
            Upper("Upper Over Microwave", stoveL, stoveR, 1.92f);
            Upper("Upper East", stoveR, runEnd, 1.52f);

            // sink + the window over it (night outside, so it's mostly a mirror)
            var steel = Mat("Steel", "k_metal", Color.white, Vector2.one, null, 0.6f, metallic: 0.7f);
            Box("Sink Basin", g, new Vector3(-2.2f, CounterTop + 0.002f, z - 0.02f), new Vector3(0.6f, 0.004f, 0.4f), Mat("Sink Dark", "k_metal", new Color(0.4f, 0.4f, 0.42f), Vector2.one, null, 0.5f, metallic: 0.6f));
            Prim(PrimitiveType.Cylinder, "Faucet", g, new Vector3(-2.2f, CounterTop + 0.15f, HZ - 0.08f), new Vector3(0.025f, 0.15f, 0.025f), steel);
            Box("Spout", g, new Vector3(-2.2f, CounterTop + 0.29f, HZ - 0.15f), new Vector3(0.025f, 0.025f, 0.16f), steel);
            var frame = Mat("Window Frame", "paint_white", new Color(0.95f, 0.92f, 0.92f), Vector2.one);
            const float wy = 1.58f, ww = 0.9f, wh = 0.78f;
            Box("Window Sill", g, new Vector3(-2.2f, wy - wh / 2 - 0.03f, HZ - 0.05f), new Vector3(ww + 0.12f, 0.04f, 0.1f), frame);
            Box("Window Frame T", g, new Vector3(-2.2f, wy + wh / 2 + 0.03f, HZ - 0.02f), new Vector3(ww + 0.12f, 0.06f, 0.04f), frame);
            Box("Window Frame L", g, new Vector3(-2.2f - ww / 2 - 0.03f, wy, HZ - 0.02f), new Vector3(0.06f, wh + 0.1f, 0.04f), frame);
            Box("Window Frame R", g, new Vector3(-2.2f + ww / 2 + 0.03f, wy, HZ - 0.02f), new Vector3(0.06f, wh + 0.1f, 0.04f), frame);
            Box("Window Mullion", g, new Vector3(-2.2f, wy, HZ - 0.025f), new Vector3(0.03f, wh, 0.02f), frame);
            reflections.Add(Glass(g, "Window Glass", new Vector3(-2.2f, wy, HZ - 0.012f), new Vector2(ww, wh), 0f, 1.3f, 0.2f, 0.18f, 0.32f));

            // the stove
            var app = Mat("Appliance White", "k_appliance", Color.white, Vector2.one, null, 0.35f);
            var black = Mat("Appliance Black", null, new Color(0.05f, 0.05f, 0.06f), Vector2.one, null, 0.5f);
            var st = Group("Stove", g, new Vector3((stoveL + stoveR) / 2, 0, HZ - 0.33f));
            Box("Body", st, new Vector3(0, 0.45f, 0), new Vector3(0.76f, 0.9f, 0.64f), app, collider: true);
            Box("Top", st, new Vector3(0, 0.905f, 0), new Vector3(0.76f, 0.01f, 0.64f), Mat("Stove Top", null, new Color(0.9f, 0.88f, 0.88f), Vector2.one, null, 0.6f));
            Box("Back Panel", st, new Vector3(0, 1.0f, 0.29f), new Vector3(0.76f, 0.2f, 0.06f), app);
            foreach (var (bx, bz) in new[] { (-0.19f, -0.13f), (0.19f, -0.13f), (-0.19f, 0.15f), (0.19f, 0.15f) })
                Prim(PrimitiveType.Cylinder, "Burner", st, new Vector3(bx, 0.915f, bz), new Vector3(0.18f, 0.006f, 0.18f), black);
            Box("Oven Door", st, new Vector3(0, 0.44f, -0.33f), new Vector3(0.7f, 0.56f, 0.03f), app);
            Box("Oven Handle", st, new Vector3(0, 0.76f, -0.37f), new Vector3(0.56f, 0.025f, 0.025f), steel);
            Box("Drawer", st, new Vector3(0, 0.08f, -0.33f), new Vector3(0.7f, 0.12f, 0.03f), app);
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, "Knob", st, new Vector3(-0.27f + i * 0.18f, 1.0f, 0.255f), new Vector3(0.04f, 0.012f, 0.04f), black, new Vector3(90, 0, 0));
            reflections.Add(Glass(st, "Oven Glass", new Vector3(0, 0.45f, -0.3465f), new Vector2(0.5f, 0.26f), 0f, 0.6f, 0.05f, 0.3f, 0.35f));

            // microwave over the stove. her reflection in this one keeps eating.
            var mw = Group("Microwave", g, new Vector3((stoveL + stoveR) / 2, 1.52f, HZ - 0.2f));
            Box("Body", mw, new Vector3(0, 0.19f, 0), new Vector3(0.76f, 0.38f, 0.4f), app, collider: true);
            Box("Door Frame", mw, new Vector3(-0.08f, 0.19f, -0.205f), new Vector3(0.56f, 0.34f, 0.01f), black);
            Box("Panel", mw, new Vector3(0.28f, 0.19f, -0.205f), new Vector3(0.18f, 0.34f, 0.01f), app);
            Quad("Clock", mw, new Vector3(0.28f, 0.29f, -0.212f), new Vector2(0.12f, 0.06f),
                Mat("Microwave Clock", "microwave_clock", Color.black, Vector2.one, Color.white * 1.4f), Vector3.zero);
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    Box("Button", mw, new Vector3(0.24f + c * 0.04f, 0.09f + r * 0.04f, -0.212f), new Vector3(0.028f, 0.028f, 0.006f), Mat("Button", null, new Color(0.85f, 0.8f, 0.82f), Vector2.one));
            reflections.Add(Glass(mw, "Microwave Glass", new Vector3(-0.08f, 0.19f, -0.2115f), new Vector2(0.46f, 0.26f), 0f, 1.6f, 0.1f, 0.5f, 0.4f));

            // the kettle, on the counter next to the stove
            var k = Group("Kettle", g, new Vector3(0.32f, CounterTop, HZ - 0.3f));
            Prop("kettle", k, Vector3.zero);
            var it = Interact(k, "make tea", 0.05f);
            kettle = k.gameObject.AddComponent<KitchenKettle>();
            kettle.boil = Audio(k, "Boil", Vector3.up * 0.15f, "kettle_boil.wav", 0.5f, false, true, 6f);
            kettle.boil.playOnAwake = false;
            kettle.whistle = Clip("kettle_whistle.wav");
            kettle.pour = Clip("pour.wav");
            kettle.steam = Steam(k, new Vector3(0, 0.17f, -0.16f));
            Hook(it, kettle.Use);
            routineOnly.Add(it);

            // tea boxes lined up behind the kettle
            var teas = new[] { "lbl_tea_detox", "lbl_tea_slim", "lbl_tea_green", "lbl_tea_detox", "lbl_tea_slim" };
            for (int i = 0; i < teas.Length; i++)
                Box("Tea Box", g, new Vector3(0.55f + i * 0.11f, CounterTop + 0.07f, HZ - 0.12f), new Vector3(0.1f, 0.14f, 0.07f),
                    Mat("Tea " + teas[i], teas[i], Color.white, Vector2.one), new Vector3(0, Random.Range(-6f, 6f), 0));


            // the pen, on the west counter
            var pn = Group("Pen", g, new Vector3(-1.25f, CounterTop + 0.008f, HZ - 0.4f));
            pn.localEulerAngles = new Vector3(0, 35, 0);
            Prim(PrimitiveType.Cylinder, "Body", pn, Vector3.zero, new Vector3(0.016f, 0.05f, 0.016f), Mat("Pen Pink", null, new Color(0.95f, 0.6f, 0.75f), Vector2.one, null, 0.6f), new Vector3(90, 0, 0));
            var led = Prim(PrimitiveType.Sphere, "LED", pn, new Vector3(0, 0, 0.05f), Vector3.one * 0.008f, Mat("Pen LED", null, Color.white, Vector2.one, new Color(1f, 0.4f, 0.7f) * 3f), castShadows: false);
            var pit2 = Interact(pn, "hit the pen", 0.08f);
            pen = pn.gameObject.AddComponent<KitchenPen>();
            pen.inhale = Clip("hit_pen.wav"); pen.cough = Clip("cough.wav"); pen.empty = Clip("pen_empty.wav");
            pen.glow = Point(pn, "Pen Glow", led.transform.position + Vector3.up * 0.02f, new Color(1f, 0.4f, 0.7f), 0.15f, 0.5f, false);
            Hook(pit2, pen.Hit);

            // a few things left out on the counter
            Prop("mug", g, new Vector3(-1.5f, CounterTop, HZ - 0.25f), 140f);
            Box("Toaster", g, new Vector3(-2.75f, CounterTop + 0.1f, HZ - 0.25f), new Vector3(0.28f, 0.2f, 0.16f), steel, collider: true);
            for (int i = 0; i < 3; i++)
                Can(g, new Vector3(-0.95f - i * 0.07f, CounterTop, HZ - 0.15f - (i % 2) * 0.06f), "lbl_diet", 0.12f);
        }

        /// A reflective glass pane: a Quad facing into the room (yaw = which way the wall faces into the room, 0 = -z).
        static FakeReflection Glass(Transform parent, string name, Vector3 localPos, Vector2 size, float yaw, float width, float wobble, float wobbleSpeed, float brightness)
        {
            var mat = Mat(name + " Mat", null, new Color(0.15f, 0.15f, 0.15f), Vector2.one, Color.white * brightness, 0.9f);
            var q = Quad(name, parent, localPos, size, mat, new Vector3(0, yaw, 0));
            var r = q.AddComponent<FakeReflection>();
            r.glass = q.GetComponent<Renderer>();
            r.size = size;
            float aspect = size.x / size.y;
            r.resolution = new Vector2Int(Mathf.RoundToInt(64 * Mathf.Max(1, aspect)), Mathf.RoundToInt(64 * Mathf.Max(1, 1 / aspect)));
            r.width = width; r.wobble = wobble; r.wobbleSpeed = wobbleSpeed; r.brightness = brightness;
            return r;
        }

        // ------------------------------------------------------------------ fridge

        static KitchenFridge Fridge(Transform props, Transform audio, List<Behaviour> routineOnly, out StickyNotes notes, out KitchenExit exit)
        {
            var app = Mat("Appliance White", "k_appliance", Color.white, Vector2.one, null, 0.35f);
            var inside = Mat("Fridge Inside", "k_fridge_inside", Color.white, Vector2.one, null, 0.3f);
            var g = Group("Fridge", props, new Vector3(FX, 0, FFront + FD / 2f));
            float hw = FW / 2f, hd = FD / 2f;
            Box("Side W", g, new Vector3(-hw + 0.02f, FH / 2, 0), new Vector3(0.04f, FH, FD), app, collider: true);
            Box("Side E", g, new Vector3(hw - 0.02f, FH / 2, 0), new Vector3(0.04f, FH, FD), app, collider: true);
            Box("Top", g, new Vector3(0, FH - 0.02f, 0), new Vector3(FW, 0.04f, FD), app, collider: true);
            Box("Bottom", g, new Vector3(0, 0.03f, 0), new Vector3(FW, 0.06f, FD), inside, collider: true);
            var back = Box("Back", g, new Vector3(0, FH / 2, hd - 0.02f), new Vector3(FW - 0.08f, FH - 0.08f, 0.04f), inside, collider: true);
            var wallBehind = Box("Wall Behind Fridge", g, new Vector3(0, (FH - 0.05f) / 2f, hd + 0.1f), new Vector3(FW - 0.1f, FH - 0.05f, 0.2f), Wallpaper(FW, FH), collider: true);
            Box("Inner Side W", g, new Vector3(-hw + 0.045f, FH / 2, 0), new Vector3(0.01f, FH - 0.08f, FD - 0.05f), inside);
            Box("Inner Side E", g, new Vector3(hw - 0.045f, FH / 2, 0), new Vector3(0.01f, FH - 0.08f, FD - 0.05f), inside);
            Box("Inner Top", g, new Vector3(0, FH - 0.045f, 0), new Vector3(FW - 0.08f, 0.01f, FD - 0.05f), inside);

            var shelves = Group("Shelves", g, Vector3.zero);
            var glassShelf = Mat("Fridge Shelf", null, new Color(0.85f, 0.92f, 0.95f), Vector2.one, null, 0.8f);
            float[] ys = { 0.5f, 0.95f, 1.4f };
            foreach (var y in ys) Box("Shelf", shelves, new Vector3(0, y, 0.03f), new Vector3(FW - 0.1f, 0.012f, FD - 0.12f), glassShelf);

            // stock: way too much of the same three things, lined up perfectly
            var stock = Group("Stock", g, Vector3.zero);
            Row(stock, routineOnly, "Diet Soda", "lbl_diet", 0.12f, 0.066f, new Vector3(0, ys[2] + 0.006f, 0), "drink a diet soda", "diet soda", "can_open.wav", "sip.wav");
            Row(stock, routineOnly, "Water", "lbl_water", 0.24f, 0.07f, new Vector3(0, ys[1] + 0.006f, 0), "drink some water", "water", "sip.wav");
            Row(stock, routineOnly, "Black Coffee", "lbl_coffee", 0.14f, 0.066f, new Vector3(0, ys[0] + 0.006f, 0), "drink a black coffee", "black coffee", "can_open.wav", "sip.wav");
            // bottom: egg whites, and a box of ozempic
            var eggs = Group("Egg Whites", stock, new Vector3(0, 0.065f, 0));
            var eggsFront = Group("Front Row", eggs, Vector3.zero);
            for (int i = 0; i < 4; i++)
                Prop("eggwhites", i == 0 ? eggsFront : eggs, new Vector3(-0.31f + i * 0.08f, 0, -0.2f + (i % 2) * 0.05f), (i % 2) * 6f, 1f, false);
            var eit = Interact(eggs, "drink egg whites", 0.02f);
            var ec = eggs.gameObject.AddComponent<KitchenConsume>();
            ec.ritualId = "egg whites"; ec.sounds = new[] { Clip("can_open.wav"), Clip("sip.wav") }; ec.stock = eggsFront;
            ec.held = Held("eggwhites_open", 0.85f); ec.drink = true; ec.litter = _litter;
            Hook(eit, ec.Use);
            routineOnly.Add(eit);
            Prop("ozempic", stock, new Vector3(0.2f, 0.065f, -0.12f), -8f, 1f, false);

            // after: stuffed with junk food
            var junk = Group("Junk", g, Vector3.zero);
            for (int i = 0; i < 8; i++) Prop("can_cola", junk, new Vector3(-0.32f + i * 0.09f, ys[2] + 0.006f, -0.24f), i * 33f, 1f, false);
            Prop("donut", junk, new Vector3(-0.2f, ys[2] + 0.006f, 0.02f), 10f, 1f, false);
            Prop("donut", junk, new Vector3(-0.08f, ys[2] + 0.04f, 0.05f), 60f, 1f, false);
            Prop("icecream", junk, new Vector3(0.18f, ys[2] + 0.006f, 0.05f), 30f, 1f, false);
            Prop("burger", junk, new Vector3(-0.25f, ys[1] + 0.006f, -0.16f), 10f, 1f, false);
            Prop("burger", junk, new Vector3(0.02f, ys[1] + 0.006f, -0.18f), -20f, 1f, false);
            Prop("burger", junk, new Vector3(0.27f, ys[1] + 0.006f, -0.15f), 35f, 1f, false);
            Prop("fries", junk, new Vector3(-0.22f, ys[1] + 0.006f, 0.12f), 0f, 1f, false);
            Prop("fries", junk, new Vector3(0.05f, ys[1] + 0.006f, 0.14f), 15f, 1f, false);
            Prop("nuggets", junk, new Vector3(0.25f, ys[1] + 0.006f, 0.12f), -10f, 1f, false);
            Prop("poutine", junk, new Vector3(-0.2f, ys[0] + 0.006f, -0.12f), 5f, 1f, false);
            Prop("icecream", junk, new Vector3(0.12f, ys[0] + 0.006f, -0.14f), -40f, 1f, false);
            Prop("candy_bar", junk, new Vector3(0.28f, ys[0] + 0.006f, 0.1f), 80f, 1f, false);
            Prop("candy_bar", junk, new Vector3(0.28f, ys[0] + 0.019f, 0.1f), 95f, 1f, false);
            Prop("sodacup", junk, new Vector3(-0.25f, 0.065f, -0.15f), 0f, 1f, false);
            Prop("sodacup", junk, new Vector3(-0.1f, 0.065f, -0.18f), 0f, 1f, false);
            Prop("chips_bag", junk, new Vector3(0.12f, 0.065f, -0.12f), 0f, 1f, false);
            Prop("chips_bag", junk, new Vector3(0.28f, 0.065f, -0.05f), -15f, 0.95f, false);

            // the door, hinged on the east side, swinging out into the room
            var hinge = Group("Door Hinge", g, new Vector3(hw, 0, -hd));
            var slab = Group("Door", hinge, Vector3.zero);
            Box("Door Slab", slab, new Vector3(-hw, FH / 2 + 0.01f, -0.035f), new Vector3(FW, FH - 0.02f, 0.07f), app, collider: true);
            Box("Door Gasket", slab, new Vector3(-hw, FH / 2 + 0.01f, 0.002f), new Vector3(FW - 0.04f, FH - 0.06f, 0.004f), Mat("Gasket", null, new Color(0.7f, 0.68f, 0.7f), Vector2.one));
            Box("Handle", slab, new Vector3(-FW + 0.08f, 1.15f, -0.1f), new Vector3(0.025f, 0.5f, 0.03f), Mat("Steel", "k_metal", Color.white, Vector2.one, null, 0.6f, metallic: 0.7f));
            // door shelves on the inside: more soda
            for (int r = 0; r < 3; r++)
            {
                Box("Door Shelf", slab, new Vector3(-hw, 0.45f + r * 0.5f, 0.06f), new Vector3(FW - 0.12f, 0.1f, 0.07f), inside);
                for (int i = 0; i < 9; i++) Can(slab, new Vector3(-FW + 0.12f + i * 0.08f, 0.4f + r * 0.5f + 0.05f, 0.06f), r == 1 ? "lbl_water" : "lbl_diet", 0.12f);
            }

            // sticky notes on the front. they change while you're not looking.
            var noteRoot = Group("Sticky Notes", slab, Vector3.zero);
            var spots = new List<Vector3>();
            var nr = new System.Random(3);
            for (int row = 0; row < 9; row++)
                for (int col = 0; col < 4; col++)
                    spots.Add(new Vector3(-FW + 0.13f + col * 0.21f + ((float)nr.NextDouble() - 0.5f) * 0.025f, 0.28f + row * 0.19f + ((float)nr.NextDouble() - 0.5f) * 0.025f, 0));
            var eye = new Vector3(-hw, 1.45f, 0);
            spots = spots.OrderBy(s => (s - eye).sqrMagnitude).Take(24).ToList();
            var noteRs = new List<Renderer>();
            for (int i = 0; i < spots.Count; i++)
            {
                // the curled post-it from Blender, big enough to read
                var q = Prop("note", noteRoot, spots[i] + new Vector3(0, 0, -0.074f - i * 0.0004f), 0f, 0.16f, false);
                q.name = "Note " + i;
                q.transform.localEulerAngles = new Vector3(0, 180f, (float)(nr.NextDouble() - 0.5) * 14f);
                var face = q.GetComponentsInChildren<Renderer>(true).First(x => x.name.StartsWith("Note--"));
                foreach (var r in q.GetComponentsInChildren<Renderer>(true))
                    if (r != face) r.transform.SetParent(face.transform, true);   // hiding the note hides its back too
                noteRs.Add(face);
            }
            notes = noteRoot.gameObject.AddComponent<StickyNotes>();
            notes.notes = noteRs.ToArray();
            notes.stage0 = Enumerable.Range(0, 6).Select(i => (Texture)Tex("note_a" + i)).ToArray();
            notes.stage1 = Enumerable.Range(0, 6).Select(i => (Texture)Tex("note_b" + i)).ToArray();
            notes.stage2 = Enumerable.Range(0, 10).Select(i => (Texture)Tex("note_c" + i)).ToArray();
            notes.stage3 = Enumerable.Range(0, 10).Select(i => (Texture)Tex("note_d" + i)).ToArray();
            // a couple of cute stickers too
            var bow = Mat("Sticker Bow", "sticker_bow", Color.white, Vector2.one, clip: true);
            Quad("Sticker", slab, new Vector3(-0.2f, 1.88f, -0.0715f), new Vector2(0.09f, 0.09f), bow, new Vector3(0, 0, 12));
            Quad("Sticker", slab, new Vector3(-0.72f, 0.2f, -0.0715f), new Vector2(0.08f, 0.08f), Mat("Sticker Strawberry", "sticker_strawberry", Color.white, Vector2.one, clip: true), Vector3.zero);

            var fl = Point(g, "Fridge Bulb", g.TransformPoint(new Vector3(0, FH - 0.2f, 0)), new Color(0.9f, 0.96f, 1f), 1.4f, 3.2f, true);
            var dit = Interact(slab, "open the fridge", 0.02f);
            var swing = slab.gameObject.AddComponent<KitchenSwing>();
            swing.hinge = hinge;
            swing.openAngle = -105f;
            swing.openVerb = "open the fridge"; swing.closeVerb = "close the fridge";
            swing.openSound = Clip("fridge_open.wav"); swing.closeSound = Clip("thud.wav");
            swing.insideLight = fl;
            swing.ritualId = "fridge";
            Hook(dit, swing.Use);
            // the door's own trigger box must follow it when it swings: it does, it's on the slab

            // the tunnel: the fridge with no back, going on much too far
            var tunnel = Group("Tunnel", g, Vector3.zero);
            const float len = 11f;
            var pinkShelf = Mat("Tunnel Shelf", null, new Color(1f, 0.78f, 0.88f), Vector2.one, null, 0.8f);
            float tw = FW - 0.1f, th = FH - 0.08f;
            Box("Tunnel Floor", tunnel, new Vector3(0, 0.03f, hd + len / 2), new Vector3(tw, 0.06f, len), Mat("Tunnel Inside", "k_fridge_inside", new Color(1f, 0.7f, 0.84f), new Vector2(1, len / 0.5f), null, 0.3f), collider: true);
            Box("Tunnel Ceiling", tunnel, new Vector3(0, th + 0.02f, hd + len / 2), new Vector3(tw, 0.04f, len), Mat("Tunnel Inside", "k_fridge_inside", new Color(1f, 0.7f, 0.84f), new Vector2(1, len / 0.5f), null, 0.3f), collider: true);
            Box("Tunnel Wall W", tunnel, new Vector3(-tw / 2 - 0.02f, th / 2, hd + len / 2), new Vector3(0.04f, th, len), Mat("Tunnel Inside", "k_fridge_inside", new Color(1f, 0.7f, 0.84f), new Vector2(len / 0.5f, 4), null, 0.3f), collider: true);
            Box("Tunnel Wall E", tunnel, new Vector3(tw / 2 + 0.02f, th / 2, hd + len / 2), new Vector3(0.04f, th, len), Mat("Tunnel Inside", "k_fridge_inside", new Color(1f, 0.7f, 0.84f), new Vector2(len / 0.5f, 4), null, 0.3f), collider: true);
            Box("Tunnel End", tunnel, new Vector3(0, th / 2, hd + len + 0.02f), new Vector3(tw, th, 0.04f), Mat("Black", null, Color.black, Vector2.one), collider: true);
            for (float d = 0.5f; d < len; d += 0.6f)
                foreach (var y in ys)
                {
                    Box("Shelf Edge", tunnel, new Vector3(-tw / 2 + 0.03f, y, hd + d), new Vector3(0.06f, 0.012f, 0.5f), pinkShelf);
                    Box("Shelf Edge", tunnel, new Vector3(tw / 2 - 0.03f, y, hd + d), new Vector3(0.06f, 0.012f, 0.5f), pinkShelf);
                }
            for (int i = 0; i < 3; i++)
            {
                var tl = Point(tunnel, "Tunnel Light", g.TransformPoint(new Vector3(0, th - 0.1f, hd + 2.5f + i * 3.5f)), new Color(1f, 0.6f, 0.8f), 1.1f - i * 0.25f, 3.5f, false);
                if (i == 2) { var tf = tl.gameObject.AddComponent<FlickerLight>(); tf.lights = new[] { tl }; tf.mode = FlickerLight.Mode.Dying; tf.eventRate = 0.5f; }
            }
            var ex = Group("Exit", tunnel, new Vector3(0, 0, hd + len - 1.2f));
            exit = ex.gameObject.AddComponent<KitchenExit>();
            exit.radius = 1.0f;

            var fridge = g.gameObject.AddComponent<KitchenFridge>();
            fridge.door = swing;
            fridge.stock = stock.gameObject;
            fridge.junk = junk.gameObject;
            fridge.tunnel = tunnel.gameObject;
            fridge.backWall = new[] { back, wallBehind, shelves.gameObject };
            fridge.hum = Audio(audio, "Fridge Hum", g.TransformPoint(new Vector3(0, 1.0f, 0)), "fridge_hum.wav", 0.35f, true, true, 7f);
            fridge.tunnelHum = Audio(g, "Tunnel Hum", new Vector3(0, 1.2f, hd + 0.6f), "fan_hum.wav", 0.5f, true, true, 9f);
            fridge.tunnelHum.playOnAwake = false;
            fridge.emptySound = Clip("fridge_open.wav");
            fridge.slamSound = Clip("thud.wav");
            fridge.creakSound = Clip("cupboard.wav");

            // after the binge: cold light leaking out around the closed door. the way out.
            var seam = Group("Seam Glow", g, Vector3.zero);
            var seamMat = Mat("Fridge Seam Light", null, Color.black, Vector2.one, new Color(0.85f, 0.95f, 1f) * 3f);
            float fz = -hd - 0.004f;
            Box("Seam Top", seam, new Vector3(0, FH - 0.01f, fz), new Vector3(FW, 0.012f, 0.006f), seamMat, castShadows: false);
            Box("Seam Bottom", seam, new Vector3(0, 0.02f, fz), new Vector3(FW, 0.012f, 0.006f), seamMat, castShadows: false);
            Box("Seam W", seam, new Vector3(-hw + 0.005f, FH / 2, fz), new Vector3(0.012f, FH - 0.04f, 0.006f), seamMat, castShadows: false);
            Box("Seam E", seam, new Vector3(hw - 0.005f, FH / 2, fz), new Vector3(0.012f, FH - 0.04f, 0.006f), seamMat, castShadows: false);
            fridge.seamGlow = seam.gameObject;
            fridge.notes = notes;
            fridge.seamLight = Point(g, "Seam Light", g.TransformPoint(new Vector3(0, 1.0f, -hd - 0.35f)), new Color(0.85f, 0.95f, 1f), 0.5f, 3.5f, false);
            return fridge;
        }

        /// A tight row of cans or bottles on a shelf. The front row is what one "drink" takes from.
        static Interactable Row(Transform parent, List<Behaviour> routineOnly, string name, string label, float height, float dia, Vector3 shelf,
            string verb, string ritual, params string[] sounds)
        {
            var g = Group(name, parent, shelf);
            var front = Group("Front Row", g, Vector3.zero);
            int across = Mathf.FloorToInt((FW - 0.14f) / (dia + 0.008f));
            for (int deep = 0; deep < 5; deep++)
                for (int i = 0; i < across; i++)
                {
                    var p = new Vector3(-(across - 1) * (dia + 0.008f) / 2f + i * (dia + 0.008f), 0, -FD / 2f + 0.1f + deep * (dia + 0.012f));
                    Can(deep == 0 ? front : g, p, label, height, dia);
                }
            if (verb == null) return null;
            var it = Interact(g, verb, 0.02f);
            var c = g.gameObject.AddComponent<KitchenConsume>();
            c.ritualId = ritual;
            c.sounds = sounds.Select(Clip).ToArray();
            c.stock = front;
            c.held = Held(LabelModel(label) + "_open", label == "lbl_water" ? 0.85f : 1f);   // opened: no cap when she drinks
            c.drink = true;
            c.litter = _litter;
            Hook(it, c.Use);
            routineOnly.Add(it);
            return it;
        }

        static GameObject Can(Transform parent, Vector3 localBase, string label, float height, float dia = 0.066f)
        {
            return Prop(LabelModel(label), parent, localBase, Random.Range(-25f, 25f), 1f, false);
        }

        // ------------------------------------------------------------------ pantry

        static void Pantry(Transform props, List<Behaviour> routineOnly, out GameObject pantryStock, out GameObject pantryJunk)
        {
            var cab = Mat("Cabinet White", "paint_white", new Color(0.95f, 0.92f, 0.9f), Vector2.one);
            var inside = Mat("Pantry Inside", "paint_white", new Color(0.8f, 0.74f, 0.74f), Vector2.one);
            const float pw = 1.0f, pd = 0.55f, ph = 2.1f, pz = -0.2f;
            var g = Group("Pantry", props, new Vector3(-HX + pd / 2f, 0, pz));
            Box("Side S", g, new Vector3(0, ph / 2, -pw / 2 + 0.02f), new Vector3(pd, ph, 0.04f), cab, collider: true);
            Box("Side N", g, new Vector3(0, ph / 2, pw / 2 - 0.02f), new Vector3(pd, ph, 0.04f), cab, collider: true);
            Box("Top", g, new Vector3(0, ph - 0.02f, 0), new Vector3(pd, 0.04f, pw), cab, collider: true);
            Box("Bottom", g, new Vector3(0, 0.04f, 0), new Vector3(pd, 0.08f, pw), cab, collider: true);
            Box("Back", g, new Vector3(-pd / 2 + 0.01f, ph / 2, 0), new Vector3(0.02f, ph, pw), inside);
            float[] ys = { 0.5f, 0.95f, 1.4f, 1.8f };
            foreach (var y in ys) Box("Shelf", g, new Vector3(0, y, 0), new Vector3(pd - 0.04f, 0.02f, pw - 0.08f), inside);

            // rice cakes: stacked sleeves
            var stockG = Group("Stock", g, Vector3.zero);
            var rc = Group("Rice Cakes", stockG, new Vector3(0, ys[1] + 0.01f, 0));
            var rcFront = Group("Front Row", rc, Vector3.zero);
            var rcMat = Mat("Rice Cake Bag", "lbl_ricecake", Color.white, Vector2.one, null, 0.5f);
            for (int i = 0; i < 8; i++)
                for (int d = 0; d < 3; d++)
                    Prop("ricecake", d == 0 ? rcFront : rc, new Vector3(0.16f - d * 0.13f, 0f, -0.4f + i * 0.11f), i * 37f, 1f, false);
            var rit = Interact(rc, "eat a rice cake", 0.03f);
            var rcc = rc.gameObject.AddComponent<KitchenConsume>();
            rcc.ritualId = "rice cake"; rcc.sounds = new[] { Clip("bag_rustle.wav"), Clip("crunch_dry.wav") }; rcc.stock = rcFront;
            rcc.held = Held("ricecake_eat"); rcc.drink = false; rcc.litter = _litter; rcc.leaveEmpty = false; rcc.holdTilt = 70f;
            Hook(rit, rcc.Use);
            routineOnly.Add(rit);

            // zero calorie jello cups, a wall of them
            var je = Group("Jello", stockG, new Vector3(0, ys[2] + 0.01f, 0));
            var jeFront = Group("Front Row", je, Vector3.zero);
            var cup = Mat("Jello Cup", null, new Color(0.98f, 0.45f, 0.6f), Vector2.one, null, 0.7f);
            var lid = Mat("Jello Lid", "lbl_jello", Color.white, Vector2.one);
            for (int i = 0; i < 11; i++)
                for (int d = 0; d < 4; d++)
                {
                    Prop("jello", d == 0 ? jeFront : je, new Vector3(0.18f - d * 0.09f, 0f, -0.43f + i * 0.085f), 0f, 1f, false);
                }
            var jit = Interact(je, "eat a jello", 0.03f);
            var jc = je.gameObject.AddComponent<KitchenConsume>();
            jc.ritualId = "jello"; jc.sounds = new[] { Clip("can_open.wav"), Clip("sip.wav") }; jc.stock = jeFront;
            jc.held = Held("jello_eat"); jc.drink = false; jc.litter = _litter; jc.holdTilt = 40f;
            Hook(jit, jc.Use);
            routineOnly.Add(jit);

            // teas and more teas
            var teaNames = new[] { "lbl_tea_detox", "lbl_tea_slim", "lbl_tea_green" };
            for (int i = 0; i < 8; i++)
                Box("Tea", stockG, new Vector3(0.1f, ys[0] + 0.08f, -0.4f + i * 0.11f), new Vector3(0.08f, 0.14f, 0.1f), Mat("Tea " + teaNames[i % 3], teaNames[i % 3], Color.white, Vector2.one));
            for (int i = 0; i < 7; i++)
                Box("Tea", stockG, new Vector3(0.1f, ys[3] + 0.08f, -0.38f + i * 0.12f), new Vector3(0.08f, 0.14f, 0.1f), Mat("Tea " + teaNames[(i + 1) % 3], teaNames[(i + 1) % 3], Color.white, Vector2.one));
            for (int i = 0; i < 5; i++)
                Box("Rice Cake Sleeve", stockG, new Vector3(0.05f, 0.14f, -0.35f + i * 0.17f), new Vector3(0.12f, 0.12f, 0.12f), rcMat);
            pantryStock = stockG.gameObject;

            // after the binge: the pantry is junk food too
            var junkG = Group("Junk", g, Vector3.zero);
            for (int i = 0; i < 6; i++) Prop("chips_bag", junkG, new Vector3(0.08f, ys[1] + 0.01f, -0.4f + i * 0.16f), -90f + (i % 2) * 8f, 0.95f, false);
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 3; k++) Prop("candy_bar", junkG, new Vector3(0.12f, ys[2] + 0.01f + k * 0.013f, -0.38f + i * 0.25f), -90f + k * 9f, 1f, false);
            for (int i = 0; i < 5; i++) Prop("donut", junkG, new Vector3(0.12f, ys[0] + 0.01f, -0.38f + i * 0.19f), i * 40f, 1f, false);
            for (int i = 0; i < 6; i++) Prop("cookie", junkG, new Vector3(0.12f, ys[3] + 0.01f + (i % 2) * 0.01f, -0.36f + (i / 2) * 0.3f + (i % 2) * 0.05f), i * 50f, 1.2f, false);
            for (int i = 0; i < 5; i++) Prop("can_cola", junkG, new Vector3(0.12f, 0.08f, -0.36f + i * 0.17f), i * 30f, 1f, false);
            junkG.gameObject.SetActive(false);
            pantryJunk = junkG.gameObject;

            // the door: hinged on the south edge, swinging out into the room
            var hinge = Group("Pantry Hinge", g, new Vector3(pd / 2, 0, -pw / 2));
            var slab = Group("Pantry Door", hinge, Vector3.zero);
            var line = Mat("Cabinet Line", null, new Color(0.55f, 0.48f, 0.5f), Vector2.one);
            Box("Door Slab", slab, new Vector3(0.015f, ph / 2, pw / 2), new Vector3(0.03f, ph - 0.04f, pw), cab, collider: true);
            Box("Panel", slab, new Vector3(0.032f, 1.45f, pw / 2), new Vector3(0.004f, 0.8f, pw - 0.2f), line);
            Box("Panel", slab, new Vector3(0.032f, 0.55f, pw / 2), new Vector3(0.004f, 0.7f, pw - 0.2f), line);
            Prim(PrimitiveType.Sphere, "Knob", slab, new Vector3(0.05f, 1.0f, pw - 0.1f), Vector3.one * 0.04f, Mat("Cabinet Knob", null, new Color(0.95f, 0.75f, 0.82f), Vector2.one, null, 0.4f));
            Quad("Sticker", slab, new Vector3(0.0315f, 1.7f, pw / 2 + 0.2f), new Vector2(0.1f, 0.1f), Mat("Sticker Bow", "sticker_bow", Color.white, Vector2.one, clip: true), new Vector3(0, -90, 8));
            var it = Interact(slab, "open the pantry", 0.02f);
            var sw = slab.gameObject.AddComponent<KitchenSwing>();
            sw.hinge = hinge; sw.openAngle = 100f;
            sw.openVerb = "open the pantry"; sw.closeVerb = "close the pantry";
            sw.openSound = Clip("cupboard.wav"); sw.closeSound = Clip("cupboard.wav");
            Hook(it, sw.Use);
        }

        // ------------------------------------------------------------------ mirror she came through

        static FakeReflection ArrivalMirror(Transform props, List<FakeReflection> reflections)
        {
            var g = Group("Mirror", props, new Vector3(-HX + 0.02f, 0, -1.7f));
            g.localEulerAngles = new Vector3(0, -90, 0);   // local -z faces into the room (+x)
            var frame = Mat("Mirror Frame", "paint_white", new Color(0.98f, 0.8f, 0.88f), Vector2.one, null, 0.4f);
            Box("Frame", g, new Vector3(0, 1.45f, 0), new Vector3(0.72f, 1.02f, 0.03f), frame);
            Box("Frame Top Bow", g, new Vector3(0, 2.0f, -0.01f), new Vector3(0.2f, 0.08f, 0.02f), frame);
            var r = Glass(g, "Mirror Glass", new Vector3(0, 1.45f, -0.017f), new Vector2(0.6f, 0.9f), 0f, 1.05f, 0.35f, 0.45f, 0.6f);
            reflections.Add(r);
            return r;
        }

        // ------------------------------------------------------------------ the front door and the hallway

        static KitchenDoor Door(Transform room, Transform props, Transform lights, Transform audio)
        {
            var g = Group("Front Door", room, new Vector3(-1.0f, 0, -HZ));
            var door = Mat("Door", "paint_white", new Color(0.9f, 0.84f, 0.86f), new Vector2(1, 2));
            var trim = Mat("Kitchen Trim", "paint_white", new Color(0.93f, 0.88f, 0.88f), Vector2.one);
            var brass = Mat("Brass", null, new Color(0.55f, 0.45f, 0.3f), Vector2.one, null, 0.6f, metallic: 0.8f);
            Box("Frame L", g, new Vector3(-0.47f, 1.06f, 0.03f), new Vector3(0.08f, 2.14f, 0.06f), trim);
            Box("Frame R", g, new Vector3(0.47f, 1.06f, 0.03f), new Vector3(0.08f, 2.14f, 0.06f), trim);
            Box("Frame T", g, new Vector3(0, 2.12f, 0.03f), new Vector3(1.02f, 0.08f, 0.06f), trim);

            // the door itself swings on a hinge on its west edge, into the kitchen
            var hinge = Group("Door Hinge", g, new Vector3(-0.43f, 0, 0));
            var slab = Group("Door", hinge, new Vector3(0.43f, 0, 0));
            Box("Door Slab", slab, new Vector3(0, 1.03f, 0.0f), new Vector3(0.86f, 2.06f, 0.05f), door, collider: true);
            foreach (var (x, y) in new[] { (-0.2f, 0.55f), (0.2f, 0.55f) })
                Box("Panel", slab, new Vector3(x, y, 0.03f), new Vector3(0.28f, 0.7f, 0.012f), door);
            Quad("Door Window", slab, new Vector3(0, 1.55f, 0.027f), new Vector2(0.44f, 0.5f), Mat("Door Window", null, new Color(0.12f, 0.14f, 0.2f), Vector2.one, new Color(0.35f, 0.45f, 0.7f) * 0.18f), new Vector3(0, 180, 0));
            Box("Window Muntin", slab, new Vector3(0, 1.55f, 0.03f), new Vector3(0.02f, 0.5f, 0.01f), trim);
            Prim(PrimitiveType.Sphere, "Knob", slab, new Vector3(0.33f, 1.0f, 0.06f), Vector3.one * 0.06f, brass);
            Prim(PrimitiveType.Cylinder, "Peephole", slab, new Vector3(0, 1.62f, 0.03f), new Vector3(0.03f, 0.006f, 0.03f), brass, new Vector3(90, 0, 0));
            Box("Light Under Door", g, new Vector3(0, 0.006f, 0.04f), new Vector3(0.8f, 0.01f, 0.04f),
                Mat("Door Gap Light", null, Color.black, Vector2.one, new Color(0.6f, 0.75f, 1f) * 2.5f));
            var gap = Point(lights, "Under Door Light", g.TransformPoint(new Vector3(0, 0.05f, 0.25f)), new Color(0.6f, 0.75f, 1f), 0.5f, 1.3f, false);
            var gf = gap.gameObject.AddComponent<FlickerLight>(); gf.lights = new[] { gap }; gf.eventRate = 0.08f;

            // the hallway on the other side: cold, flickering, empty
            var hall = Group("Hallway", room, new Vector3(-1.0f, 0, -HZ - 0.2f));
            var wp = Mat("Hall Wallpaper", "wallpaper_dirty", new Color(0.75f, 0.7f, 0.72f), new Vector2(6, 2));
            Box("Hall Floor", hall, new Vector3(0, -0.05f, -3.5f), new Vector3(1.8f, 0.1f, 7f), Mat("Hall Floor", "floor_wood", new Color(0.6f, 0.55f, 0.55f), new Vector2(3, 10)));
            Box("Hall Ceiling", hall, new Vector3(0, 2.5f, -3.5f), new Vector3(1.8f, 0.1f, 7f), Mat("Hall Ceiling", "ceiling", new Color(0.5f, 0.5f, 0.55f), new Vector2(1, 4)));
            Box("Hall Wall W", hall, new Vector3(-0.95f, 1.25f, -3.5f), new Vector3(0.1f, 2.5f, 7f), wp);
            Box("Hall Wall E", hall, new Vector3(0.95f, 1.25f, -3.5f), new Vector3(0.1f, 2.5f, 7f), wp);
            Box("Hall End", hall, new Vector3(0, 1.25f, -7f), new Vector3(1.8f, 2.5f, 0.1f), wp);
            Box("Neighbour Door", hall, new Vector3(0.89f, 1.0f, -4.2f), new Vector3(0.02f, 2.0f, 0.85f), door);
            Box("Elevator", hall, new Vector3(0, 1.05f, -6.94f), new Vector3(1.0f, 2.1f, 0.02f), Mat("Steel", "k_metal", Color.white, Vector2.one, null, 0.6f, metallic: 0.7f));
            Box("Doormat", hall, new Vector3(0, 0.006f, -0.35f), new Vector3(0.85f, 0.012f, 0.5f), Mat("Doormat", "rug", new Color(0.7f, 0.6f, 0.62f), Vector2.one));
            var hl = Point(hall, "Hall Light", hall.TransformPoint(new Vector3(0, 2.3f, -2.2f)), new Color(0.75f, 0.85f, 1f), 1.1f, 6f, true);
            var hf = hl.gameObject.AddComponent<FlickerLight>(); hf.lights = new[] { hl }; hf.mode = FlickerLight.Mode.Flicker; hf.eventRate = 0.6f;

            // she can reach out for the bags, but she can't leave. (Ignore Raycast, so [E] still reaches past it.)
            var block = new GameObject("Threshold (can't leave)");
            block.transform.SetParent(g, false);
            block.transform.localPosition = new Vector3(0, 1.1f, -0.12f);
            block.layer = 2;
            block.AddComponent<BoxCollider>().size = new Vector3(0.95f, 2.2f, 0.1f);

            var it = Interact(slab, "open the door", 0.05f);
            var kd = g.gameObject.AddComponent<KitchenDoor>();
            kd.it = it;
            kd.hinge = hinge;
            kd.knockSource = Audio(audio, "Knocks (front door)", g.TransformPoint(new Vector3(0, 1.3f, 0.2f)), null, 1f, false, true, 16f);
            kd.knocks = new[] { Clip("knock_01.wav"), Clip("knock_02.wav"), Clip("knock_03.wav") };
            kd.openSound = Clip("cupboard.wav");
            kd.slamSound = Clip("thud.wav");
            Hook(it, kd.Use);
            return kd;
        }

        static KitchenClock Clock(Transform room)
        {
            var g = Group("Clock", room, new Vector3(0.9f, 1.95f, -HZ + 0.03f));
            g.localEulerAngles = new Vector3(0, 180, 0);   // local -z faces into the room (+z)
            Prim(PrimitiveType.Cylinder, "Rim", g, new Vector3(0, 0, 0.01f), new Vector3(0.36f, 0.015f, 0.36f), Mat("Clock Rim", null, new Color(0.95f, 0.6f, 0.75f), Vector2.one), new Vector3(90, 0, 0));
            Quad("Face", g, new Vector3(0, 0, -0.007f), new Vector2(0.32f, 0.32f), Mat("Clock Face", "clock_face", Color.white, Vector2.one), Vector3.zero);
            var hand = Mat("Clock Hand", null, new Color(0.15f, 0.1f, 0.12f), Vector2.one);
            var hourPivot = Group("Hour", g, new Vector3(0, 0, -0.01f));
            Box("Hand", hourPivot, new Vector3(0, 0.045f, 0), new Vector3(0.012f, 0.09f, 0.003f), hand);
            var minPivot = Group("Minute", g, new Vector3(0, 0, -0.013f));
            Box("Hand", minPivot, new Vector3(0, 0.065f, 0), new Vector3(0.008f, 0.13f, 0.003f), hand);
            var c = g.gameObject.AddComponent<KitchenClock>();
            c.hourHand = hourPivot; c.minuteHand = minPivot;
            c.tick = Clip("clock_tick.wav");
            return c;
        }

        // ------------------------------------------------------------------ the streamer's room (far under the kitchen, filmed live)

        static void Studio(Transform props, MukbangScreen muk)
        {
            var st = Group("Stream Studio (far below)", props, Vector3.zero);
            st.position = new Vector3(0, -30f, 0);
            st.rotation = Quaternion.identity;

            // the room: pink wallpaper, fairy lights, her pink chair, a table piled with food
            var wall = Mat("Studio Wallpaper", "k_wallpaper", new Color(1f, 0.9f, 0.94f), new Vector2(4, 3));
            Quad("Back Wall", st, new Vector3(0, 0.6f, 0.75f), new Vector2(3.2f, 2.4f), wall, Vector3.zero);
            Quad("Left Wall", st, new Vector3(-1.1f, 0.6f, 0f), new Vector2(2f, 2.4f), wall, new Vector3(0, -90, 0));
            Quad("Right Wall", st, new Vector3(1.1f, 0.6f, 0f), new Vector2(2f, 2.4f), wall, new Vector3(0, 90, 0));
            var chairPink = Mat("Studio Chair", null, new Color(0.93f, 0.5f, 0.68f), Vector2.one, null, 0.35f);
            Box("Chair Back", st, new Vector3(0, 0.36f, 0.17f), new Vector3(0.46f, 0.66f, 0.07f), chairPink);
            Prim(PrimitiveType.Cylinder, "Chair Top", st, new Vector3(0, 0.69f, 0.17f), new Vector3(0.46f, 0.035f, 0.07f), chairPink, new Vector3(0, 0, 90));
            var cloth = Mat("Tablecloth", "sheet_hearts", new Color(1f, 0.9f, 0.94f), new Vector2(2, 2), doubleSided: true);
            Box("Table", st, new Vector3(0, 0.05f, -0.36f), new Vector3(1.4f, 0.06f, 0.62f), cloth);
            var bulb = Mat("Fairy Bulb", null, new Color(1f, 0.95f, 0.85f), Vector2.one, new Color(1.6f, 1.25f, 1.1f));
            var wire = Mat("Fairy Wire", null, new Color(0.35f, 0.3f, 0.32f), Vector2.one);
            for (int strand = 0; strand < 2; strand++)
            {
                float y0 = strand == 0 ? 1.02f : 0.86f, x0 = strand == 0 ? -0.95f : -0.7f, x1 = -x0;
                const int n = 15;
                Vector3 prev = Vector3.zero;
                for (int i = 0; i <= n; i++)
                {
                    float t = i / (float)n;
                    var p = new Vector3(Mathf.Lerp(x0, x1, t), y0 - Mathf.Sin(t * Mathf.PI) * 0.12f, 0.73f);
                    Prim(PrimitiveType.Sphere, "Fairy Light", st, p, Vector3.one * 0.018f, bulb, castShadows: false);
                    if (i > 0)
                    {
                        var d = p - prev;
                        Prim(PrimitiveType.Cylinder, "Wire", st, (p + prev) / 2, new Vector3(0.003f, d.magnitude / 2, 0.003f), wire,
                            Quaternion.FromToRotation(Vector3.up, d).eulerAngles, castShadows: false);
                    }
                    prev = p;
                }
            }
            // ring light glow from the front, warm fill, pink rim behind her, the fairy lights' wash on the wall
            Point(st, "Studio Key", st.TransformPoint(new Vector3(0.3f, 0.85f, -0.75f)), new Color(1f, 0.9f, 0.92f), 0.9f, 2.6f, true);
            Point(st, "Studio Fill", st.TransformPoint(new Vector3(-0.6f, 0.55f, -0.5f)), new Color(1f, 0.8f, 0.86f), 0.45f, 2.2f, false);
            Point(st, "Studio Rim", st.TransformPoint(new Vector3(0.1f, 1.0f, 0.4f)), new Color(1f, 0.55f, 0.78f), 1.1f, 1.4f, false);
            Point(st, "Fairy Wash", st.TransformPoint(new Vector3(0, 0.95f, 0.55f)), new Color(1f, 0.82f, 0.75f), 0.5f, 1.4f, false);

            // the food mountain
            Prop("burger", st, new Vector3(-0.3f, 0.08f, -0.36f), 25f);
            Prop("fries", st, new Vector3(0.27f, 0.08f, -0.3f), -15f);
            Prop("poutine", st, new Vector3(-0.04f, 0.08f, -0.5f), 10f);
            Prop("nuggets", st, new Vector3(0.5f, 0.08f, -0.48f), -30f);
            Prop("boba", st, new Vector3(-0.52f, 0.08f, -0.24f), 0f);
            Prop("donut", st, new Vector3(0.12f, 0.08f, -0.6f), 40f);
            Prop("chips_bag", st, new Vector3(-0.55f, 0.08f, -0.56f), 30f);
            Prop("mcflurry", st, new Vector3(0.58f, 0.08f, -0.26f), 0f);

            // her
            var her = Prop("streamer", st, Vector3.zero, 0f);
            var pup = st.gameObject.AddComponent<StreamerPuppet>();
            pup.model = her.transform;
            pup.facing = Vector3.back;
            var hoodie = PropMat("Sleeve--C-f4b6cf-15");
            var skin = PropMat("Hand--C-f2cfc2-25");
            Transform Arm(string name) => Prim(PrimitiveType.Capsule, name, st, Vector3.zero, Vector3.one * 0.07f, hoodie).transform;
            Transform Hand(string name)
            {
                var h = Group(name, st, Vector3.zero);
                Prim(PrimitiveType.Sphere, "Fist", h, new Vector3(0, 0, 0.012f), new Vector3(0.05f, 0.042f, 0.06f), skin);
                return h;
            }
            pup.shoulderR = Group("Shoulder R", st, new Vector3(-0.15f, 0.37f, 0f));
            pup.shoulderL = Group("Shoulder L", st, new Vector3(0.15f, 0.37f, 0f));
            pup.upperR = Arm("Upper Arm R"); pup.foreR = Arm("Forearm R"); pup.handR = Hand("Hand R");
            pup.upperL = Arm("Upper Arm L"); pup.foreL = Arm("Forearm L"); pup.handL = Hand("Hand L");
            pup.restR = Group("Rest R", st, new Vector3(-0.13f, 0.18f, -0.22f));
            pup.restL = Group("Rest L", st, new Vector3(0.17f, 0.11f, -0.2f));
            pup.grabL = Group("Grab L (fries)", st, new Vector3(0.21f, 0.14f, -0.23f));
            var held = Prop("burger", st, new Vector3(-0.13f, 0.2f, -0.26f), 0f, 0.55f, false);
            held.name = "Her Burger";
            foreach (var t in held.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Wrapper--")) t.gameObject.SetActive(false);
            pup.foodR = held.transform;
            var fry = Box("Her Fry", st, Vector3.zero, new Vector3(0.008f, 0.075f, 0.008f), PropMat("Fry--C-f2c25a-10"));
            fry.SetActive(false);
            pup.foodL = fry.transform;
            pup.PoseArms(pup.restR.position, pup.restL.position);

            // the stream camera: a webcam on her desk. the chat and the LIVE badge ride on the lens.
            var camGo = new GameObject("Stream Camera");
            camGo.transform.SetParent(st, false);
            camGo.transform.localPosition = new Vector3(0.03f, 0.6f, -1.15f);
            camGo.transform.LookAt(st.TransformPoint(new Vector3(0, 0.33f, -0.22f)));
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 6f; cam.depth = -46;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.95f, 0.8f, 0.86f);
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            cam.enabled = false;
            pup.streamCam = cam;

            Material Overlay(string name, string tex, Vector2 tiling)
            {
                var m = Mat(name, tex, new Color(0.08f, 0.08f, 0.08f), tiling, Color.white * 0.95f);
                m.SetTexture("_EmissionMap", Tex(tex));
                return m;
            }
            var chat = Quad("Chat", camGo.transform, new Vector3(0.155f, -0.012f, 0.4f), new Vector2(0.118f, 0.265f), Overlay("Stream Chat", "muk_chat", new Vector2(1, 0.56f)), Vector3.zero);
            Quad("LIVE", camGo.transform, new Vector3(-0.165f, 0.118f, 0.4f), new Vector2(0.096f, 0.024f), Overlay("Stream Live Badge", "muk_live", Vector2.one), Vector3.zero);

            muk.streamer = pup;
            muk.streamCam = cam;
            muk.chat = chat.GetComponent<Renderer>();
            muk.chatPiggy = Tex("muk_chat_piggy");
        }

        // ------------------------------------------------------------------ the table, the laptop, the food

        static KitchenSeat Table(Transform props, Transform lights, List<Behaviour> routineOnly,
            out MukbangScreen mukbang, out GameObject[] foodPieces, out GameObject[] wrappers, out KitchenBags bags, out KitchenPhone phone)
        {
            var white = Mat("Furniture White", "paint_white", Color.white, Vector2.one);
            var cloth = Mat("Tablecloth", "sheet_hearts", new Color(1f, 0.9f, 0.94f), new Vector2(2, 2), doubleSided: true);
            var center = new Vector3(1.2f, 0, -0.6f);
            var g = Group("Table", props, center);
            const float top = 0.74f;
            Prim(PrimitiveType.Cylinder, "Top", g, new Vector3(0, top - 0.015f, 0), new Vector3(1.1f, 0.015f, 1.1f), white, collider: true);
            Prim(PrimitiveType.Cylinder, "Cloth", g, new Vector3(0, top + 0.002f, 0), new Vector3(1.2f, 0.002f, 1.2f), cloth);
            Prim(PrimitiveType.Cylinder, "Cloth Drape", g, new Vector3(0, top - 0.14f, 0), new Vector3(1.22f, 0.13f, 1.22f), cloth);
            Prim(PrimitiveType.Cylinder, "Pedestal", g, new Vector3(0, top / 2, 0), new Vector3(0.1f, top / 2, 0.1f), white, collider: true);
            Prim(PrimitiveType.Cylinder, "Foot", g, new Vector3(0, 0.02f, 0), new Vector3(0.5f, 0.02f, 0.5f), white);

            // three chairs; the one she uses is on the south side, facing north
            Chair(g, new Vector3(0, 0, -0.72f), 0, false);
            Chair(g, new Vector3(0.7f, 0, 0.15f), -100, true);
            Chair(g, new Vector3(-0.45f, 0, 0.6f), 145, true);

            // the place set for one: plate, the mug for tea (hidden until she makes it)
            var plate = Prim(PrimitiveType.Cylinder, "Plate", g, new Vector3(0, top + 0.01f, -0.32f), new Vector3(0.24f, 0.006f, 0.24f), Mat("Plate", null, Color.white, Vector2.one, null, 0.5f));
            var mug = Prop("mug", g, new Vector3(0.21f, top + 0.003f, -0.27f), 200f);
            mug.name = "Mug of Tea";

            // her phone, face up by her plate. it lights up and rattles on the table when it buzzes.
            var ph = Group("Phone", g, new Vector3(0.36f, top + 0.004f, -0.36f));
            ph.localEulerAngles = new Vector3(0, 18, 0);
            var phModel = Prop("phone", ph, Vector3.zero, 0f, 1f, false);
            var scr = phModel.GetComponentsInChildren<Renderer>(true).First(x => x.name.StartsWith("Screen--"));
            var phit = Interact(ph, "look at phone", 0.08f);
            phone = ph.gameObject.AddComponent<KitchenPhone>();
            phone.screen = scr;
            phone.lockScreen = Tex("phone_lock"); phone.notification = Tex("phone_notif");
            phone.cart = Tex("phone_cart"); phone.ordered = Tex("phone_ordered");
            phone.buzz = Clip("phone_buzz.wav");
            phone.glow = Point(ph, "Screen Glow", ph.TransformPoint(new Vector3(0, 0.3f, 0)), new Color(1f, 0.75f, 0.88f), 0.18f, 1.0f, false);
            Hook(phit, phone.Use);
            mug.SetActive(false);
            Object.FindFirstObjectByType<KitchenKettle>().mugOfTea = mug;

            // the laptop, propped up across the table, facing her chair
            var lp = Group("Laptop", g, new Vector3(0, top + 0.005f, 0.13f));
            var shell = Mat("Laptop Shell", null, new Color(0.9f, 0.88f, 0.9f), Vector2.one, null, 0.5f);
            Box("Base", lp, new Vector3(0, 0.008f, 0), new Vector3(0.5f, 0.016f, 0.33f), shell);
            var lid = Group("Lid", lp, new Vector3(0, 0.016f, 0.165f));
            lid.localEulerAngles = new Vector3(12, 0, 0);
            Box("Lid Back", lid, new Vector3(0, 0.17f, 0.004f), new Vector3(0.5f, 0.34f, 0.008f), shell);
            var screen = Quad("Screen", lid, new Vector3(0, 0.172f, -0.0005f), new Vector2(0.47f, 0.313f), Mat("Laptop Screen", null, Color.black, Vector2.one, Color.black), Vector3.zero);
            mukbang = lp.gameObject.AddComponent<MukbangScreen>();
            mukbang.screen = screen.GetComponent<Renderer>();
            Studio(props, mukbang);
            mukbang.speaker = Audio(lp, "Laptop Speakers", Vector3.up * 0.1f, null, 0.8f, false, true, 6f);
            mukbang.chews = Enumerable.Range(0, 5).Select(i => Clip($"chew_{i}.wav")).ToArray();
            mukbang.streamLoop = Clip("mukbang_loop.wav");
            mukbang.glow = Point(lights, "Laptop Glow", lp.TransformPoint(new Vector3(0, 0.2f, -0.3f)), new Color(1f, 0.85f, 0.9f), 0.6f, 1.8f, false);
            // the webcam: behind and above her chair
            var wc = new GameObject("Webcam (behind her)");
            wc.transform.SetParent(g, false);
            wc.transform.localPosition = new Vector3(0.45f, 1.95f, -1.75f);
            wc.transform.LookAt(g.TransformPoint(new Vector3(0, 0.95f, -0.2f)));
            var wcam = wc.AddComponent<Camera>();
            wcam.fieldOfView = 70f; wcam.nearClipPlane = 0.05f; wcam.depth = -45;
            wcam.clearFlags = CameraClearFlags.SolidColor; wcam.backgroundColor = Color.black;
            wcam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            wcam.enabled = false;
            mukbang.webcam = wcam;

            // the seat
            var seatGo = Group("Seat", g, new Vector3(0, 0, -0.72f));
            var seatIt = InteractBox(seatGo, new Vector3(0, 0.55f, 0), new Vector3(0.5f, 1.1f, 0.5f), "sit down");
            var seat = seatGo.gameObject.AddComponent<KitchenSeat>();
            seat.eye = center + new Vector3(0, 1.12f, -0.66f);
            seat.yaw = 0f;
            seat.pitch = -24f;
            seat.standPosition = center + new Vector3(-0.62f, 0.05f, -0.8f);
            Hook(seatIt, seat.Use);

            // the food: everything that comes out of the bags. each child is one bite.
            var spread = Group("Spread", g, new Vector3(0, top + 0.005f, 0));
            var pieces = new List<GameObject>();
            GameObject Part(GameObject model, string prefix) =>
                model.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith(prefix + "--")).gameObject;

            var b1 = Prop("burger", spread, new Vector3(-0.2f, 0, -0.3f), 15f); pieces.Add(b1);
            var fr1 = Prop("fries", spread, new Vector3(-0.34f, 0, -0.04f), 20f); pieces.Add(Part(fr1, "Fries"));
            var b2 = Prop("burger", spread, new Vector3(0.24f, 0, -0.1f), -30f); pieces.Add(b2);
            var pt = Prop("poutine", spread, new Vector3(0.02f, 0, -0.06f), 5f);
            foreach (var tag in new[] { "HeapA", "HeapB" })
            {
                var heap = Part(pt, tag);
                foreach (var extra in new[] { "Curds", "Fries" }) Part(pt, tag + extra).transform.SetParent(heap.transform, true);
            }
            pieces.Add(Part(pt, "HeapA"));
            var fr2 = Prop("fries", spread, new Vector3(0.43f, 0, 0.02f), -15f); pieces.Add(Part(fr2, "Fries"));
            pieces.Add(Part(pt, "HeapB"));
            var ic = Prop("icecream", spread, new Vector3(-0.3f, 0, 0.2f), 30f);
            var nb = Prop("nuggets", spread, new Vector3(0.3f, 0, 0.21f), -10f);
            for (int i = 1; i <= 4; i++) pieces.Add(Part(nb, "Nugget" + i));
            pieces.Add(Part(ic, "Scoop"));
            pieces.Add(Prop("burger", spread, new Vector3(0.14f, 0, 0.4f), 40f));
            Prop("sodacup", spread, new Vector3(-0.43f, 0, -0.24f));
            var fr3 = Prop("fries", spread, new Vector3(-0.1f, 0, 0.37f), 5f); pieces.Add(Part(fr3, "Fries"));
            // boba (gulped down, pearls and all) and the cookies & cream swirl (the top goes, the cup stays)
            var mf = Prop("mcflurry", spread, new Vector3(-0.48f, 0, 0.08f), 20f);
            var serve = Part(mf, "SoftServe");
            foreach (var extra in new[] { "Swirl", "Cookie", "Spoon" }) Part(mf, extra).transform.SetParent(serve.transform, true);
            pieces.Insert(Mathf.Min(5, pieces.Count), serve);
            pieces.Insert(Mathf.Min(9, pieces.Count), Prop("boba", spread, new Vector3(0.46f, 0, -0.18f), -20f));
            // two cookies on her plate
            pieces.Add(Prop("cookie", spread, new Vector3(-0.04f, 0.012f, -0.33f), 0f));
            pieces.Add(Prop("cookie", spread, new Vector3(0.05f, 0.012f, -0.3f), 50f));
            foodPieces = pieces.ToArray();

            // wrappers that pile up faster than she eats: on the table, then the floor
            var wrapRoot = Group("Wrappers (binge)", g, Vector3.zero);
            var wrapMat = Mat("Wrappers", "k_wrappers", Color.white, Vector2.one);
            var rnd = new System.Random(11);
            var ws = new List<GameObject>();
            for (int i = 0; i < 36; i++)
            {
                bool onTable = i < 18;
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = onTable ? 0.15f + (float)rnd.NextDouble() * 0.4f : 0.55f + (float)rnd.NextDouble() * 0.9f;
                var p = new Vector3(Mathf.Cos(a) * r, onTable ? top + 0.03f : 0.03f, Mathf.Sin(a) * r);
                if (!onTable && p.z < -0.5f && Mathf.Abs(p.x) < 0.4f) p.x += 0.6f;   // keep the chair clear
                var trash = new[] { "trash_wrapper", "trash_napkin", "trash_carton", "trash_cup", "trash_box", "trash_wrapper" };
                p.y = onTable ? top + 0.004f : 0.003f;
                var w = Prop(trash[i % trash.Length], wrapRoot, p, rnd.Next(360), 0.9f + (float)rnd.NextDouble() * 0.25f, false);
                w.SetActive(false);
                ws.Add(w);
            }
            wrappers = ws.ToArray();

            // the delivery bags
            var bagGo = new GameObject("Delivery");
            bagGo.transform.SetParent(props, false);
            bags = bagGo.AddComponent<KitchenBags>();
            var kraft = Mat("Kraft Bag", "kraft", Color.white, Vector2.one);
            // left on the doormat outside. nobody there.
            var floor = Group("Bags (outside the door)", bagGo.transform, new Vector3(-1.0f, 0.012f, -HZ - 0.55f));
            Prop("bag", floor, new Vector3(-0.14f, 0, 0), 175f);
            Prop("bag", floor, new Vector3(0.16f, 0, 0.04f), 200f, 0.9f);
            var bit = Interact(floor, "pick up the food", 0.1f);
            Hook(bit, bags.PickUp);
            bags.onFloor = floor.gameObject;

            var cam = Object.FindFirstObjectByType<PlayerInteractor>().cam.transform;
            var hands = Group("Bags (in her hands)", cam, new Vector3(0.0f, -0.42f, 0.45f));
            Prop("bag", hands, new Vector3(-0.15f, -0.16f, 0), 180f, 0.8f, false);
            Prop("bag", hands, new Vector3(0.16f, -0.18f, 0.03f), 195f, 0.75f, false);
            bags.inHands = hands.gameObject;

            bags.table = g;
            bags.seat = seat;
            bags.spread = spread.gameObject;

            var empty = Group("Bags (empty)", g, new Vector3(0.75f, 0, -0.55f));
            Prop("bag_open", empty, Vector3.zero, 30f);
            var tipped = Prop("bag_open", empty, new Vector3(0.18f, 0.08f, 0.22f), -20f);
            tipped.transform.localEulerAngles = new Vector3(0, 160, 85);
            bags.emptyBags = empty.gameObject;
            bags.rustle = Clip("bag_rustle.wav");
            return seat;
        }

        static void Chair(Transform parent, Vector3 pos, float yaw, bool collider)
        {
            var white = Mat("Furniture White", "paint_white", Color.white, Vector2.one);
            var c = Group("Chair", parent, pos);
            c.localEulerAngles = new Vector3(0, yaw, 0);
            Box("Seat", c, new Vector3(0, 0.46f, 0), new Vector3(0.42f, 0.04f, 0.4f), white, collider: collider);
            foreach (var (x, z) in new[] { (-0.18f, -0.17f), (0.18f, -0.17f), (-0.18f, 0.17f), (0.18f, 0.17f) })
                Box("Leg", c, new Vector3(x, 0.22f, z), new Vector3(0.03f, 0.44f, 0.03f), white, collider: collider);
            // spindle back, like the reference chairs (back on local -z, away from the table)
            for (int i = 0; i < 5; i++)
                Box("Spindle", c, new Vector3(-0.16f + i * 0.08f, 0.72f, -0.18f), new Vector3(0.02f, 0.5f, 0.02f), white);
            Box("Back Rail", c, new Vector3(0, 0.98f, -0.18f), new Vector3(0.42f, 0.05f, 0.03f), white);
        }

        // ------------------------------------------------------------------ decor

        static void Decor(Transform props)
        {
            var bow = Mat("Sticker Bow", "sticker_bow", Color.white, Vector2.one, clip: true);
            var berry = Mat("Sticker Strawberry", "sticker_strawberry", Color.white, Vector2.one, clip: true);
            var g = Group("Stickers", props, Vector3.zero);
            // on the lower cabinet doors and the uppers, slightly crooked
            var spots = new[]
            {
                (new Vector3(-2.6f, 0.55f, HZ - 0.585f), bow), (new Vector3(-1.4f, 0.5f, HZ - 0.585f), berry),
                (new Vector3(0.6f, 0.45f, HZ - 0.585f), bow), (new Vector3(-2.9f, 1.9f, HZ - 0.372f), berry),
                (new Vector3(-1.2f, 2.0f, HZ - 0.372f), bow), (new Vector3(0.85f, 1.8f, HZ - 0.372f), berry),
            };
            int n = 0;
            foreach (var (p, m) in spots)
                Quad("Sticker", g, p, new Vector2(0.1f, 0.1f), m, new Vector3(0, 0, (n++ * 37 % 30) - 15));
            // stuffed toys lined up on top of the upper cabinets, like the reference (generic blobs, no characters)
            var plush = new[] { new Color(1f, 0.85f, 0.9f), new Color(0.98f, 0.95f, 0.95f), new Color(0.95f, 0.7f, 0.8f) };
            var plushX = new[] { -2.9f, -1.45f, -1.0f, -0.4f, 0.35f, 0.95f };   // only where there's a cabinet to sit on
            for (int i = 0; i < plushX.Length; i++)
            {
                var pg = Group("Plush", g, new Vector3(plushX[i], 2.32f, HZ - 0.2f));
                var m = Mat("Plush " + (i % 3), "fabric_pink_knit", plush[i % 3], Vector2.one);
                Prim(PrimitiveType.Sphere, "Body", pg, new Vector3(0, 0.08f, 0), new Vector3(0.16f, 0.16f, 0.14f), m);
                Prim(PrimitiveType.Sphere, "Head", pg, new Vector3(0, 0.2f, -0.01f), new Vector3(0.14f, 0.12f, 0.12f), m);
                Prim(PrimitiveType.Sphere, "Ear", pg, new Vector3(-0.05f, 0.27f, 0), new Vector3(0.04f, 0.05f, 0.03f), m);
                Prim(PrimitiveType.Sphere, "Ear", pg, new Vector3(0.05f, 0.27f, 0), new Vector3(0.04f, 0.05f, 0.03f), m);
            }
        }

        // ------------------------------------------------------------------ her body (only reflections see it)

        static ReflectionBody Body(Transform props)
        {
            var root = new GameObject("Her (reflections only)");
            root.transform.SetParent(props, false);
            var b = root.AddComponent<ReflectionBody>();
            var shape = Group("Shape", root.transform, Vector3.zero);
            var hoodie = Mat("Her Hoodie", "fabric_pink_knit", new Color(0.85f, 0.78f, 0.82f), Vector2.one);
            var shorts = Mat("Her Shorts", "fabric_white", new Color(0.6f, 0.6f, 0.68f), Vector2.one);
            var skin = Mat("Her Skin", null, new Color(0.93f, 0.8f, 0.76f), Vector2.one);
            var hair = Mat("Her Hair", null, new Color(0.16f, 0.1f, 0.1f), Vector2.one);

            var legs = Group("Legs", shape, new Vector3(0, 0.92f, 0));
            Prim(PrimitiveType.Capsule, "Leg L", legs, new Vector3(-0.09f, -0.46f, 0), new Vector3(0.13f, 0.46f, 0.13f), skin);
            Prim(PrimitiveType.Capsule, "Leg R", legs, new Vector3(0.09f, -0.46f, 0), new Vector3(0.13f, 0.46f, 0.13f), skin);
            Box("Shorts", shape, new Vector3(0, 0.9f, 0), new Vector3(0.34f, 0.18f, 0.22f), shorts);
            Box("Hoodie", shape, new Vector3(0, 1.2f, 0), new Vector3(0.42f, 0.5f, 0.26f), hoodie);
            Prim(PrimitiveType.Sphere, "Hood", shape, new Vector3(0, 1.42f, 0.08f), new Vector3(0.3f, 0.12f, 0.16f), hoodie);
            var head = Group("Head", shape, new Vector3(0, 1.47f, 0));
            Prim(PrimitiveType.Sphere, "Face", head, new Vector3(0, 0.13f, 0), new Vector3(0.19f, 0.24f, 0.2f), skin);    // no face on it
            Prim(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.16f, 0.03f), new Vector3(0.21f, 0.25f, 0.2f), hair);
            Box("Hair Down", head, new Vector3(0, 0.0f, 0.07f), new Vector3(0.22f, 0.26f, 0.06f), hair);
            Prim(PrimitiveType.Capsule, "Arm L", shape, new Vector3(-0.25f, 1.14f, 0), new Vector3(0.1f, 0.28f, 0.1f), hoodie);
            var arm = Group("Arm R", shape, new Vector3(0.25f, 1.4f, 0));
            Prim(PrimitiveType.Capsule, "Arm", arm, new Vector3(0, -0.26f, 0), new Vector3(0.1f, 0.28f, 0.1f), hoodie);
            Prim(PrimitiveType.Sphere, "Hand", arm, new Vector3(0, -0.53f, 0), Vector3.one * 0.08f, skin);
            b.shape = shape; b.head = head; b.legs = legs; b.eatingArm = arm;

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _bodyLayer;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            return b;
        }

        // ------------------------------------------------------------------ HUD + player (same as the bedroom)

        static HUD BuildHUD()
        {
            var go = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 540);
            scaler.matchWidthOrHeight = 0.5f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Text MakeText(string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color)
            {
                var t = new GameObject(name, typeof(RectTransform), typeof(Text));
                t.transform.SetParent(go.transform, false);
                var rt = (RectTransform)t.transform;
                rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot;
                rt.anchoredPosition = pos; rt.sizeDelta = size;
                var tx = t.GetComponent<Text>();
                tx.font = font; tx.fontSize = fontSize; tx.alignment = align; tx.color = color;
                tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.verticalOverflow = VerticalWrapMode.Overflow;
                tx.raycastTarget = false;
                return tx;
            }

            var hud = go.AddComponent<HUD>();
            hud.objective = MakeText("Objective", new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -20), new Vector2(700, 40), 20, TextAnchor.UpperLeft, new Color(1f, 0.97f, 0.98f));
            hud.prompt = MakeText("Prompt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -42), new Vector2(800, 40), 17, TextAnchor.MiddleCenter, Color.white);
            hud.line = MakeText("Thought Line", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(860, 90), 19, TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.88f));
            hud.title = MakeText("Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 300), 28, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.9f, 0f));

            // the prompt stays readable over a blown-out picture: a dark pink outline, hot pink during the binge
            var outline = hud.prompt.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.45f, 0.1f, 0.25f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            var glow = hud.prompt.gameObject.AddComponent<Shadow>();     // a soft pink halo, only during the binge
            glow.effectColor = new Color(1f, 0.55f, 0.78f, 0.8f);
            glow.effectDistance = new Vector2(-2.5f, 2.5f);
            glow.enabled = false;

            var dot = new GameObject("Crosshair", typeof(RectTransform), typeof(Image));
            dot.transform.SetParent(go.transform, false);
            ((RectTransform)dot.transform).sizeDelta = new Vector2(3, 3);
            var img = dot.GetComponent<Image>(); img.color = new Color(1f, 0.55f, 0.75f, 0.75f); img.raycastTarget = false;
            hud.crosshair = img;

            var fade = new GameObject("Fader", typeof(RectTransform), typeof(Image));
            fade.transform.SetParent(go.transform, false);
            var frt = (RectTransform)fade.transform; frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            hud.fader = fade.GetComponent<Image>(); hud.fader.color = Color.black; hud.fader.raycastTarget = false;
            hud.title.transform.SetAsLastSibling();
            hud.line.transform.SetAsLastSibling();
            return hud;
        }

        static Transform Player(HUD hud, out PlayerInteractor interactor, out Camera cam)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CART315FirstPerson/Prefabs/CART315 First Person.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.name = "Player";
            player.transform.position = new Vector3(-HX + 0.75f, 0.05f, -1.7f);
            player.transform.rotation = Quaternion.Euler(0, 90, 0);

            var ctrl = player.GetComponent<FPController>();
            var so = new SerializedObject(ctrl);
            var speed = so.FindProperty("_movementSpeed"); if (speed != null) speed.floatValue = 1.9f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var sprint = player.GetComponent<FPSprinting>(); if (sprint) sprint.enabled = false;
            var jump = player.GetComponent<FPJumping>(); if (jump) jump.enabled = false;

            var steps = player.GetComponent<FPFootsteps>();
            if (steps)
            {
                var fso = new SerializedObject(steps);
                var arr = fso.FindProperty("_sounds");
                if (arr != null)
                {
                    arr.arraySize = 8;
                    for (int i = 0; i < 8; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = Clip($"step_wood_0{i + 1}.wav");
                }
                var step = fso.FindProperty("_stepDistance"); if (step != null) step.floatValue = 1.3f;
                var vol = fso.FindProperty("_volume"); if (vol != null) vol.floatValue = 0.25f;
                fso.ApplyModifiedPropertiesWithoutUndo();
            }

            // slim enough to walk into the fridge
            var cc = player.GetComponent<CharacterController>();
            if (cc) { cc.radius = 0.2f; cc.stepOffset = 0.25f; cc.height = 1.75f; cc.center = new Vector3(0, 0.875f, 0); }

            cam = player.GetComponentInChildren<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            if (_bodyLayer > 0) cam.cullingMask = ~(1 << _bodyLayer);   // she never sees her own body directly. only reflected.
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            data.dithering = true;

            interactor = cam.gameObject.AddComponent<PlayerInteractor>();
            interactor.cam = cam;
            interactor.hud = hud;
            return player.transform;
        }

        static ParticleSystem Exhale(Transform cam)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            var go = new GameObject("Exhale");
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0, -0.08f, 0.12f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new Color(0.92f, 0.88f, 0.9f, 0.28f);
            main.gravityModifier = -0.015f; main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.02f;
            var vel = ps.limitVelocityOverLifetime; vel.enabled = true; vel.limit = 0.08f; vel.dampen = 0.08f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 5f));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.06f; noise.frequency = 0.5f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0.4f, 0.4f), new GradientAlphaKey(0f, 1) });
            col.color = grad;
            if (mat) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        static ParticleSystem Steam(Transform parent, Vector3 localPos)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            var go = new GameObject("Steam");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-70, 0, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new Color(1f, 1f, 1f, 0.2f);
            main.gravityModifier = -0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 14;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10f; sh.radius = 0.01f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 3f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0.6f, 0), new GradientAlphaKey(0f, 1) });
            col.color = grad;
            if (mat) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        // ------------------------------------------------------------------ props modelled in Blender

        const string ModelDir = Root + "/Models/Kitchen/";

        /// The Blender props carry no materials; each part's name says what it should be made of.
        static void ImportProps()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models/Kitchen" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                if (mi.materialImportMode == ModelImporterMaterialImportMode.None && !mi.importAnimation && Mathf.Approximately(mi.globalScale, 1f)) continue;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importAnimation = false;
                mi.globalScale = 1f;
                mi.SaveAndReimport();
            }
        }

        static GameObject Prop(string model, Transform parent, Vector3 localPos, float yaw = 0f, float scale = 1f, bool shadows = true)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + model + ".fbx");
            GameObject go;
            if (!asset)
            {
                Debug.LogWarning("[My Ana] Missing model: " + model);
                go = new GameObject(model);
            }
            else go = (GameObject)Object.Instantiate(asset);
            go.name = model;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // Blender's front (-Y) comes into Unity facing +Z, so turn every prop around to face -Z like the rest of the builder expects
            go.transform.localRotation = Quaternion.Euler(0, yaw + 180f, 0);
            go.transform.localScale = Vector3.one * scale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = PropMat(r.name);
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return go;
        }

        /// "Part--C-rrggbb-SS" flat colour, "Part--T-texture", "Part--S-screen", "Part--N-note".
        static string LabelModel(string label) =>
            label == "lbl_water" ? "water_bottle" : label == "lbl_coffee" ? "can_coffee" : "can_diet";

        /// A copy of a prop held in her hand (parented to the camera), hidden until she uses one.
        static GameObject Held(string model, float scale = 1f)
        {
            var h = Prop(model, _cam, new Vector3(0.06f, -0.5f, 0.42f), 20f, scale, false);
            h.name = "Held " + model;
            h.SetActive(false);
            return h;
        }

        /// Spots along the front of the counters where she puts the empties down.
        static Transform Litter(Transform props)
        {
            var g = Group("Empties (put down)", props, Vector3.zero);
            var xs = new[] { 0.6f, 0.8f, -1.8f, 1.0f, -2.85f, 1.2f, -1.62f, 0.08f, -1.05f, 1.4f, -2.62f, -0.9f, 0.7f, -1.95f };
            for (int i = 0; i < xs.Length; i++)
            {
                var spot = Group("Spot " + i, g, new Vector3(xs[i], CounterTop, HZ - 0.47f + ((i % 3) - 1) * 0.05f));
                spot.localEulerAngles = new Vector3(0, (i * 47) % 360, 0);
            }
            return g;
        }

        static Material PropMat(string objectName)
        {
            int i = objectName.IndexOf("--", System.StringComparison.Ordinal);
            string code = i >= 0 ? objectName.Substring(i + 2) : "";
            if (code.StartsWith("T-")) return Mat("Prop " + code.Substring(2), code.Substring(2), Color.white, Vector2.one, null, 0.15f);
            if (code.StartsWith("S-")) return Mat("Phone Screen", "phone_lock", Color.white, Vector2.one, Color.white);
            if (code.StartsWith("N-")) return Mat("Sticky Note", "note_a0", Color.white, Vector2.one);
            if (code.StartsWith("C-"))
            {
                var p = code.Split('-');
                Color c = Color.white;
                if (p.Length > 1) ColorUtility.TryParseHtmlString("#" + p[1], out c);
                float sm = p.Length > 2 && int.TryParse(p[2], out var si) ? si / 100f : 0f;
                return Mat("Prop " + (p.Length > 1 ? p[1] : "x") + " " + (p.Length > 2 ? p[2] : "0"), null, c, Vector2.one, null, Mathf.Min(sm, 0.6f));
            }
            return Mat("Prop Default", null, new Color(0.9f, 0.85f, 0.88f), Vector2.one);
        }

        // ------------------------------------------------------------------ helpers

        static int EnsureLayer(string name)
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            for (int i = 8; i < 32; i++)
                if (layers.GetArrayElementAtIndex(i).stringValue == name) return i;
            for (int i = 8; i < 32; i++)
            {
                var p = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(p.stringValue))
                {
                    p.stringValue = name;
                    tm.ApplyModifiedPropertiesWithoutUndo();
                    return i;
                }
            }
            Debug.LogWarning("[My Ana] No free layer for the reflection body; it will be visible to the player camera.");
            return 0;
        }

        static void Hook(Interactable it, UnityAction action)
        {
            UnityEventTools.AddPersistentListener(it.onInteract, action);
        }

        static Transform Group(string name, Transform parent, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat,
            Vector3 euler = default, bool collider = false, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            else if (type == PrimitiveType.Cylinder)
            {
                // a flat cylinder's capsule collider turns into a big invisible ball: use a box instead
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
            }
            return go;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat,
            Vector3 euler = default, bool collider = false, bool castShadows = true)
            => Prim(PrimitiveType.Cube, name, parent, pos, scale, mat, euler, collider, castShadows);

        static GameObject Quad(string name, Transform parent, Vector3 pos, Vector2 size, Material mat, Vector3 euler)
            => Prim(PrimitiveType.Quad, name, parent, pos, new Vector3(size.x, size.y, 1), mat, euler, false, false);

        /// An [E] target that covers everything under root (a trigger box, so it never blocks walking).
        static Interactable Interact(Transform root, string verb, float pad)
        {
            var it = root.gameObject.AddComponent<Interactable>();
            it.verb = verb;
            it.countsTowardMirror = false;
            it.lines = new string[0];
            var rs = root.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray();
            if (rs.Length == 0) return it;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            b.Expand(new Vector3(0.04f, pad, 0.04f));
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = root.InverseTransformPoint(b.center);
            var s = root.InverseTransformVector(b.size);
            bc.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            return it;
        }

        /// An [E] target with a hand-placed box (for things that have no renderers of their own).
        static Interactable InteractBox(Transform root, Vector3 center, Vector3 size, string verb)
        {
            var it = root.gameObject.AddComponent<Interactable>();
            it.verb = verb;
            it.countsTowardMirror = false;
            it.lines = new string[0];
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = center;
            bc.size = size;
            return it;
        }

        static Light Point(Transform parent, string name, Vector3 worldPos, Color color, float intensity, float range, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color; l.intensity = intensity; l.range = range;
            l.shadows = shadows ? LightShadows.Hard : LightShadows.None;
            l.shadowBias = 0.02f; l.shadowNormalBias = 0.3f;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            return l;
        }

        static AudioSource Audio(Transform parent, string name, Vector3 localPos, string clip, float volume, bool loop, bool spatial, float maxDistance = 8f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip != null ? Clip(clip) : null;
            a.volume = volume;
            a.loop = loop;
            a.playOnAwake = loop && a.clip != null;
            a.spatialBlend = spatial ? 1f : 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 0.6f;
            a.maxDistance = maxDistance;
            a.dopplerLevel = 0f;
            return a;
        }

        static AudioClip Clip(string file)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Kitchen/" + file)
                    ?? AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + file);
            if (!c) Debug.LogWarning("[My Ana] Missing audio: " + file);
            return c;
        }

        static Texture2D Tex(string name)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Kitchen/" + name + ".png")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + name + ".png");
            if (!t) Debug.LogWarning("[My Ana] Missing texture: " + name);
            return t;
        }

        /// URP Lit material asset, flat and matte by default (same recipe as the bedroom).
        static Material Mat(string name, string tex, Color color, Vector2 tiling, Color? emission = null, float smoothness = 0f,
            bool clip = false, bool doubleSided = false, float metallic = 0f)
        {
            string key = name;
            if (tiling != Vector2.one) key += $" {tiling.x:0.##}x{tiling.y:0.##}";
            key = key.Replace("/", "-").Replace(":", "-");
            if (_mats.TryGetValue(key, out var cached)) return cached;

            string path = $"{MatDir}/{key}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (isNew) m = new Material(shader); else m.shader = shader;
            m.SetTexture("_BaseMap", tex != null ? Tex(tex) : null);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            bool spec = smoothness > 0.3f;
            m.SetFloat("_SpecularHighlights", spec ? 1f : 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            SetKeyword(m, "_SPECULARHIGHLIGHTS_OFF", !spec);
            SetKeyword(m, "_ENVIRONMENTREFLECTIONS_OFF", true);
            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.DisableKeyword("_EMISSION");
            }
            m.SetFloat("_AlphaClip", clip ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            SetKeyword(m, "_ALPHATEST_ON", clip);
            m.renderQueue = clip ? (int)RenderQueue.AlphaTest : -1;
            m.SetFloat("_Cull", doubleSided ? 0f : 2f);
            m.name = key;
            if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            _mats[key] = m;
            return m;
        }

        static void SetKeyword(Material m, string kw, bool on)
        {
            if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw);
        }
    }
}
