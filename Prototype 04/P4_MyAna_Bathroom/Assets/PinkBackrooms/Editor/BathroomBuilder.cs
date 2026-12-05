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
    /// Builds level 03, the bathroom, out of Unity primitives in one click (same approach as the bedroom and kitchen).
    /// Running it again rebuilds the scene from scratch, so hand edits to Bathroom.unity would be lost.
    [InitializeOnLoad]
    public static partial class BathroomBuilder
    {
        const string Root = LookSetup.Root;
        public const string ScenePath = Root + "/Scenes/Bathroom.unity";
        const string BedroomPath = Root + "/Scenes/Bedroom.unity";
        const string KitchenPath = Root + "/Scenes/Kitchen.unity";
        const string MatDir = Root + "/Materials/Bathroom";
        const string BodyLayerName = "Her Reflection";

        // Room in metres. x: west(-) to east(+), z: south(-) to north(+). A small 60s pink bathroom.
        const float W = 2.8f, D = 3.4f, H = 2.45f;
        const float HX = W / 2f, HZ = D / 2f;
        const float TileH = 1.3f;
        // the door: south wall. you come in facing the tub and the toilet.
        const float DX = -0.55f, DW = 0.8f, DH = 2.03f;
        // the tub: in a tiled alcove along the north wall, west end
        const float TubX0 = -HX, TubX1 = 0.15f, TubZ0 = HZ - 0.76f, TubZ1 = HZ;
        const float WallX1 = TubX1 + 0.12f;     // the alcove's end wall
        // the toilet: north wall, next to the alcove, facing south
        const float TX = 0.7f, TZ = HZ - 0.42f;
        // the vanity + mirror: east wall, facing west
        const float VZ = -0.05f;
        // the bow scale: on the floor in front of the vanity
        static readonly Vector3 ScalePos = new Vector3(-0.3f, 0f, 0.5f);     // on the floor right in front of the shower, next to the toilet
        const string ModelDir = Root + "/Models/Bathroom/";

        static Dictionary<string, Material> _mats;
        static int _bodyLayer;

        /// Bumped whenever the builder changes, so the scene rebuilds itself once after the scripts reload.
        const int BuildVersion = 33;
        const string VersionKey = "MyAna.BathroomBuildVersion";

        static BathroomBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (File.Exists(ScenePath) && EditorPrefs.GetInt(VersionKey, 0) >= BuildVersion) return;
                if (SessionState.GetBool("bathroom_autobuilt_" + BuildVersion, false)) return;
                SessionState.SetBool("bathroom_autobuilt_" + BuildVersion, true);
                Build();
            };
        }

        public static void SetBuildScenes()
        {
            var order = new[] { BedroomPath, KitchenPath, ScenePath, Root + "/Scenes/Hallway.unity" };
            var list = new List<EditorBuildSettingsScene>();
            foreach (var p in order) if (File.Exists(p)) list.Add(new EditorBuildSettingsScene(p, true));
            foreach (var s in EditorBuildSettings.scenes)
                if (!order.Contains(s.path)) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
        }

        [MenuItem("My Ana/4. Build Bathroom Scene", priority = 4)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LookSetup.ImportTextures();
            SharpenAnaTextures();
            Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh();
            _mats = new Dictionary<string, Material>();
            _bodyLayer = EnsureLayer(BodyLayerName);
            ImportProps();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var profile = LookSetup.CreateOrUpdateProfile();
            var volume = Environment(profile);

            var room = new GameObject("Room").transform;
            var props = new GameObject("Props").transform;
            var lights = new GameObject("Lights").transform;
            var audio = new GameObject("Audio").transform;

            var hud = BuildHUD();
            var player = Player(hud, out var interactor, out var cam);
            var body = Body(props);

            Shell(room);
            var doorHinge = Door(room, props);
            Beyond(room);
            var lightList = CeilingLights(lights, out var flicker);
            Tub(room, props, audio, out var showerHandle, out var showerStream, out var showerAudio);
            Vanity(props, audio, body, out var mirror, out var tapStream, out var tapAudio, out var mirrorEye, out var mirrorCentre);
            var toilet = Toilet(props, out var rim, out var sick, out var splashes, out var kneelEye, out var bowlCentre);
            var scale = Scale(props, out var dial, out var scaleStand, out var scaleLook);
            var lilies = Lilies(props);
            Decor(props);
            var ana = Ana(props);
            SaveAnaChaser(ana);

            // ---- director
            var dirGo = new GameObject("Bathroom Director");
            var dir = dirGo.AddComponent<BathroomDirector>();
            dir.hud = hud;
            dir.player = player;
            dir.interactor = interactor;
            dir.volume = volume;
            dir.spawnPosition = new Vector3(DX, 0.05f, -HZ + 0.65f);
            dir.spawnYaw = 0f;
            dir.showerHandle = showerHandle;
            dir.toilet = toilet;
            dir.rim = rim;
            dir.mirror = mirror;
            dir.showerStream = showerStream;
            dir.tapStream = tapStream;
            dir.sick = sick;
            dir.rimSplash = splashes;
            dir.scale = scale;
            dir.scaleDial = dial;
            dir.scaleStand = scaleStand;
            dir.scaleLook = scaleLook;
            dir.doorHinge = doorHinge;
            dir.doorThreshold = new Vector3(DX, 0f, -HZ - 0.45f);
            dir.kneelEye = kneelEye;
            dir.bowlCentre = bowlCentre;
            dir.mirrorEye = mirrorEye;
            dir.mirrorCentre = mirrorCentre;
            dir.lilies = lilies;
            dir.ana = ana;
            dir.herReflection = body;
            var lipsR = body.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("Lips Blood"));
            if (lipsR) dir.lipsBlood = lipsR.gameObject;

            // ---- the end: cracks over the mirror (one stage per hit) and the glass that falls out
            {
                var glassT = mirror.transform; var vg = glassT.parent;
                var crackMat = Mat("Mirror Cracks", "mirror_crack_1", Color.white, Vector2.one, null, 0.85f, clip: true);
                var crack = Quad("Mirror Cracks", vg, glassT.localPosition + new Vector3(0, 0, -0.003f), new Vector2(0.8f, 0.95f), crackMat, glassT.localEulerAngles);
                crack.GetComponent<Renderer>().enabled = false;
                dir.mirrorCracks = crack.GetComponent<Renderer>();
                dir.crackStages = new[] { Tex("mirror_crack_1"), Tex("mirror_crack_2"), Tex("mirror_crack_3") };
                var shardMat = Mat("Mirror Shard", null, new Color(0.72f, 0.76f, 0.8f), Vector2.one, null, 0.95f, metallic: 0.7f);
                var shards = Group("Mirror Shards", vg, Vector3.zero);
                var rnd = new System.Random(7);
                float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
                for (int i = 0; i < 9; i++)     // on the counter, in the sink
                    Box("Shard " + i, shards, new Vector3(R(-0.3f, 0.3f), 0.9f, R(-0.35f, -0.12f)), new Vector3(R(0.03f, 0.1f), 0.004f, R(0.02f, 0.07f)), shardMat, new Vector3(R(-8, 8), R(0, 360), R(-8, 8)), castShadows: false);
                for (int i = 0; i < 12; i++)    // on the floor at her feet
                    Box("Floor Shard " + i, shards, new Vector3(R(-0.45f, 0.45f), 0.004f, R(-0.95f, -0.45f)), new Vector3(R(0.02f, 0.12f), 0.004f, R(0.02f, 0.08f)), shardMat, new Vector3(R(-5, 5), R(0, 360), R(-5, 5)), castShadows: false);
                shards.gameObject.SetActive(false);
                dir.shards = shards.gameObject;
            }
            dir.roomLights = lightList;
            dir.flicker = flicker;

            dir.shower = showerAudio;
            dir.tap = tapAudio;
            dir.sfx = dirGo.AddComponent<AudioSource>();
            dir.sfx.playOnAwake = false;
            dir.heartbeat = Audio(dirGo.transform, "Heartbeat", Vector3.zero, "heartbeat.wav", 0.06f, true, false);
            dir.drone = Audio(audio, "Room Drone", Vector3.up * 1.5f, "room_drone.ogg", 0.1f, true, false);
            dir.whispers = Enumerable.Range(0, 4).Select(i =>
            {
                var w = Audio(audio, "Whispers " + i, Vector3.zero, $"whisper_{i}.wav", 0f, true, false);
                w.pitch = 0.9f + i * 0.06f;
                return w;
            }).ToArray();
            dir.tapOn = Clip("tap_on.wav");
            dir.scrub = Clip("scrub.wav");
            dir.brushing = Clip("brushing.wav");
            dir.doorCreak = Clip("door_creak.wav");
            dir.glassCrack = Clip("glass_crack.wav");
            dir.gasp = Clip("gasp_0.wav");
            dir.thud = Clip("thud.wav");
            dir.lightsOut = Clip("lights_out.wav");
            dir.earRing = Clip("ear_ring.wav");
            dir.zap = Clip("zap.wav");
            dir.scaleClunk = Clip("scale_clunk.wav");
            dir.flatline = Clip("flatline.wav");
            dir.flush = Clip("flush.wav");
            dir.toothClink = Clip("hit_pen.wav");
            dir.scaleReadout = _scaleReadout;
            dir.anaLoop = 2; dir.startWeight = 50.6f; dir.dropPerPuke = 0.4f; dir.unit = "kg";
            {
                var vg = mirror.transform.parent;
                if (HasModel("sink_blood") && HasModel("tooth"))
                {
                    // modelled in Blender, lying on the bottom of the sink: blood thinning to pink, a tooth in it
                    var spitG = Group("Spit", vg, new Vector3(0, 0.832f, -0.29f));
                    Fx("sink_blood", spitG, new Vector3(0, -0.832f, 0.29f), 0f);
                    spitG.localScale = new Vector3(1.8f, 1f, 1.8f);      // big enough to read from where you stand
                    spitG.gameObject.SetActive(false);
                    dir.spit = spitG.gameObject;
                    var toothG = Group("Tooth", vg, new Vector3(0, 0.835f, -0.285f));
                    var toothM = Fx("tooth", toothG, new Vector3(0f, -0.835f, 0.285f), 0f);
                    toothG.localScale = Vector3.one * 3.2f;      // has to read from standing height
                    foreach (var r in toothM.GetComponentsInChildren<Renderer>(true))
                        if (r.name.StartsWith("Tooth--")) r.sharedMaterial = Mat("Tooth Bright", null, new Color(1f, 0.97f, 0.9f), Vector2.one, new Color(0.35f, 0.33f, 0.3f), 0.6f);
                    toothG.gameObject.SetActive(false);
                    dir.tooth = toothG.gameObject;
                }
                else
                {
                    var spitMat = Mat("Spit", null, Color.white, Vector2.one, null, 0.6f);
                    var spitG = Group("Spit", vg, new Vector3(0, 0.898f, -0.29f));
                    Prim(PrimitiveType.Cylinder, "Foam", spitG, Vector3.zero, new Vector3(0.11f, 0.002f, 0.08f), spitMat, castShadows: false);
                    Prim(PrimitiveType.Cylinder, "Foam 2", spitG, new Vector3(0.05f, 0.0005f, 0.03f), new Vector3(0.05f, 0.002f, 0.04f), spitMat, castShadows: false);
                    Prim(PrimitiveType.Cylinder, "Drip", spitG, new Vector3(-0.03f, 0.0008f, -0.04f), new Vector3(0.025f, 0.002f, 0.06f), spitMat, castShadows: false);
                    spitG.gameObject.SetActive(false);
                    dir.spit = spitG.gameObject;
                    var toothG = Group("Tooth", vg, new Vector3(0.025f, 0.905f, -0.275f));
                    Prim(PrimitiveType.Capsule, "Crown", toothG, Vector3.zero, new Vector3(0.011f, 0.008f, 0.011f), Mat("Tooth", null, new Color(0.95f, 0.92f, 0.82f), Vector2.one, null, 0.6f), new Vector3(0, 0, 80), castShadows: false);
                    Prim(PrimitiveType.Sphere, "Root Blood", toothG, new Vector3(-0.007f, 0, 0), new Vector3(0.008f, 0.006f, 0.008f), Mat("Tooth Blood", null, new Color(0.4f, 0.02f, 0.04f), Vector2.one, null, 0.7f), castShadows: false);
                    toothG.gameObject.SetActive(false);
                    dir.tooth = toothG.gameObject;
                }
                var chipG = Group("Tooth Chip", vg, new Vector3(-0.02f, 0.9f, -0.3f));
                Box("Chip", chipG, Vector3.zero, new Vector3(0.006f, 0.003f, 0.004f), Mat("Tooth", null, new Color(0.95f, 0.92f, 0.82f), Vector2.one, null, 0.6f), new Vector3(0, 35, 10), castShadows: false);
                Prim(PrimitiveType.Sphere, "Chip Blood", chipG, new Vector3(0.004f, 0, 0.002f), new Vector3(0.006f, 0.001f, 0.009f), Mat("Tooth Blood", null, new Color(0.4f, 0.02f, 0.04f), Vector2.one, null, 0.7f), castShadows: false);
                chipG.gameObject.SetActive(false);
                dir.chip = chipG.gameObject;
            }
            // real recordings (Freesound, CC0) when they're in; the old made-up ones otherwise
            AudioClip Real(string file, string fallback) { var c = Clip(file); return c ? c : (fallback != null ? Clip(fallback) : null); }
            dir.heaves = new[] { Real("sick_1.wav", "puke_0.wav"), Real("sick_2.wav", "puke_1.wav"), Real("sick_3.wav", "puke_2.wav") };
            dir.spitSound = Real("spit.wav", null);
            dir.scare = Real("scare.wav", null);
            dir.scareSting = Real("scare_sting.wav", null);
            dir.chaseMusic = Real("chase_loop.wav", null);
            { var fl = Real("flush_real.wav", "flush.wav"); if (fl) dir.flush = fl; }
            dir.knocks = new[] { Clip("knock_01.wav"), Clip("knock_02.wav"), Clip("knock_03.wav") };

            Hook(showerHandle, dir.UseShower);
            Hook(toilet, dir.UseToilet);
            Hook(rim, dir.Scrub);
            Hook(mirror, dir.UseMirror);
            Hook(scale, dir.UseScale);

            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(VersionKey, BuildVersion);
            Debug.Log("[My Ana] Bathroom built: " + ScenePath + ". Play from the Kitchen to come out of the fridge, or press Play here.");
        }

        // ------------------------------------------------------------------ environment

        static Volume Environment(VolumeProfile profile)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.09f, 0.065f, 0.075f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.05f, 0.035f, 0.045f);
            RenderSettings.fogDensity = 0.11f;
            RenderSettings.reflectionIntensity = 0.3f;

            var go = new GameObject("Post Processing (Look)");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return volume;
        }

        // ------------------------------------------------------------------ room

        static Material Floor() => Mat("Bath Mosaic", "b_mosaic", Color.white, new Vector2(W / 0.5f, D / 0.5f), null, 0.5f);
        static Material WallTile(float w, float h) => Mat("Bath Wall Tile", "b_wall", Color.white, new Vector2(w / 0.3f, h / 0.3f), null, 0.6f);
        static Material Paper(float w) => Mat("Bath Wallpaper", "wallpaper_dirty", new Color(1f, 0.86f, 0.9f), new Vector2(w / 1.5f, 1f));
        static Material Pink() => Mat("Pink Enamel", null, new Color(1f, 0.78f, 0.84f), Vector2.one, null, 0.75f);
        static Material PinkDeep() => Mat("Pink Enamel Shade", null, new Color(0.9f, 0.66f, 0.73f), Vector2.one, null, 0.75f);
        static Material Chrome() => Mat("Chrome", null, new Color(0.78f, 0.77f, 0.8f), Vector2.one, null, 0.85f, metallic: 0.9f);
        static Material Trim() => Mat("Bath Trim", "paint_white", new Color(0.98f, 0.92f, 0.94f), Vector2.one, null, 0.4f);

        static void Shell(Transform room)
        {
            Box("Floor", room, new Vector3(0, -0.05f, 0), new Vector3(W, 0.1f, D), Floor(), collider: true);
            Box("Ceiling", room, new Vector3(0, H + 0.05f, 0), new Vector3(W, 0.1f, D),
                Mat("Bath Ceiling", "ceiling", new Color(0.92f, 0.86f, 0.88f), new Vector2(1.5f, 1.5f)), collider: true);

            Wall(room, "North", new Vector3(0, 0, HZ + 0.05f), W, 0f);
            Wall(room, "East", new Vector3(HX + 0.05f, 0, 0), D, 90f);
            Wall(room, "West", new Vector3(-HX - 0.05f, 0, 0), D, 90f);
            float l0 = -HX, l1 = DX - DW / 2f, r0 = DX + DW / 2f, r1 = HX;
            Wall(room, "South L", new Vector3((l0 + l1) / 2f, 0, -HZ - 0.05f), l1 - l0, 0f);
            Wall(room, "South R", new Vector3((r0 + r1) / 2f, 0, -HZ - 0.05f), r1 - r0, 0f);
            Box("South Above Door", room, new Vector3(DX, (DH + H) / 2f, -HZ - 0.05f), new Vector3(DW, H - DH, 0.1f), Paper(DW), collider: true);

            // bullnose cap where the tile stops, pink baseboard tile at the floor
            var trim = Trim();
            var base_ = PinkDeep();
            Box("Cap N", room, new Vector3(0, TileH, HZ - 0.008f), new Vector3(W, 0.035f, 0.025f), trim);
            Box("Cap E", room, new Vector3(HX - 0.008f, TileH, 0), new Vector3(0.025f, 0.035f, D), trim);
            Box("Cap W", room, new Vector3(-HX + 0.008f, TileH, 0), new Vector3(0.025f, 0.035f, D), trim);
            // south cap stops at the door frame (it used to run right across the doorway)
            float sl = l1 - 0.06f, sr = r0 + 0.06f;
            Box("Cap S L", room, new Vector3((l0 + sl) / 2f, TileH, -HZ + 0.008f), new Vector3(sl - l0, 0.035f, 0.025f), trim);
            Box("Cap S R", room, new Vector3((sr + r1) / 2f, TileH, -HZ + 0.008f), new Vector3(r1 - sr, 0.035f, 0.025f), trim);
            Box("Base N", room, new Vector3(0, 0.05f, HZ - 0.008f), new Vector3(W, 0.1f, 0.02f), base_);
            Box("Base E", room, new Vector3(HX - 0.008f, 0.05f, 0), new Vector3(0.02f, 0.1f, D), base_);
            Box("Base W", room, new Vector3(-HX + 0.008f, 0.05f, 0), new Vector3(0.02f, 0.1f, D), base_);

            var mould = Mat("Bath Mould", "stain_mold", Color.white, Vector2.one, null, 0f, clip: true);
            Quad("Mould", room, new Vector3(HX - 0.015f, H - 0.35f, -HZ + 0.5f), new Vector2(0.9f, 0.7f), mould, new Vector3(0, 90, 0));
            Quad("Water Stain", room, new Vector3(0.3f, H - 0.01f, 0.2f), new Vector2(1.1f, 0.9f),
                Mat("Bath Ceiling Stain", "stain_water", Color.white, Vector2.one, null, 0f, clip: true), new Vector3(-90, 0, 0));
        }

        static void Wall(Transform room, string name, Vector3 pos, float length, float yaw)
        {
            var g = Group("Wall " + name, room, pos);
            g.localEulerAngles = new Vector3(0, yaw, 0);
            Box("Tile", g, new Vector3(0, TileH / 2f, 0), new Vector3(length, TileH, 0.1f), WallTile(length, TileH), collider: true);
            Box("Paper", g, new Vector3(0, TileH + (H - TileH) / 2f, 0), new Vector3(length, H - TileH, 0.1f), Paper(length), collider: true);
        }

        static Transform Door(Transform room, Transform props)
        {
            var frame = Trim();
            Box("Frame L", room, new Vector3(DX - DW / 2f - 0.03f, DH / 2f, -HZ + 0.01f), new Vector3(0.06f, DH, 0.14f), frame);
            Box("Frame R", room, new Vector3(DX + DW / 2f + 0.03f, DH / 2f, -HZ + 0.01f), new Vector3(0.06f, DH, 0.14f), frame);
            Box("Frame Top", room, new Vector3(DX, DH + 0.03f, -HZ + 0.01f), new Vector3(DW + 0.12f, 0.06f, 0.14f), frame);

            var hinge = Group("Door Hinge", props, new Vector3(DX - DW / 2f, 0, -HZ + 0.03f));
            var door = Mat("Door", "paint_white", new Color(1f, 0.86f, 0.9f), Vector2.one, null, 0.35f);
            Box("Door", hinge, new Vector3(DW / 2f, DH / 2f, 0), new Vector3(DW - 0.01f, DH - 0.01f, 0.045f), door, collider: true);
            Box("Panel Top", hinge, new Vector3(DW / 2f, 1.5f, 0.026f), new Vector3(DW - 0.2f, 0.6f, 0.008f), frame);
            Box("Panel Bottom", hinge, new Vector3(DW / 2f, 0.55f, 0.026f), new Vector3(DW - 0.2f, 0.7f, 0.008f), frame);
            var brass = Mat("Brass", null, new Color(0.85f, 0.7f, 0.45f), Vector2.one, null, 0.7f, metallic: 0.8f);
            Prim(PrimitiveType.Sphere, "Handle", hinge, new Vector3(DW - 0.08f, 1.0f, 0.05f), Vector3.one * 0.06f, brass);
            Prim(PrimitiveType.Sphere, "Handle Back", hinge, new Vector3(DW - 0.08f, 1.0f, -0.05f), Vector3.one * 0.06f, brass);
            return hinge;
        }

        static void Beyond(Transform room)
        {
            var black = Mat("Nothing", null, Color.black, Vector2.one);
            var g = Group("Beyond The Door", room, new Vector3(DX, 0, -HZ - 0.7f));
            Box("Floor", g, new Vector3(0, -0.05f, 0), new Vector3(DW + 0.4f, 0.1f, 1.3f), black, collider: true);
            Box("Ceiling", g, new Vector3(0, DH + 0.05f, 0), new Vector3(DW + 0.4f, 0.1f, 1.3f), black, collider: true);
            Box("Wall L", g, new Vector3(-DW / 2f - 0.2f, DH / 2f, 0), new Vector3(0.1f, DH, 1.3f), black, collider: true);
            Box("Wall R", g, new Vector3(DW / 2f + 0.2f, DH / 2f, 0), new Vector3(0.1f, DH, 1.3f), black, collider: true);
            Box("Wall End", g, new Vector3(0, DH / 2f, -0.65f), new Vector3(DW + 0.4f, DH, 0.1f), black, collider: true);
        }

        static Light[] CeilingLights(Transform lights, out FlickerLight flicker)
        {
            var bulbMat = Mat("Bath Bulb", null, new Color(1f, 0.92f, 0.95f), Vector2.one, new Color(1f, 0.72f, 0.82f) * 2f);
            var main = Point(lights, "Ceiling Light", new Vector3(0, H - 0.25f, 0.1f), new Color(1f, 0.74f, 0.83f), 1.4f, 5.5f, true);
            var dome = Prim(PrimitiveType.Sphere, "Ceiling Dome", lights, new Vector3(0, H - 0.04f, 0.1f), new Vector3(0.34f, 0.12f, 0.34f), bulbMat, castShadows: false);
            Prim(PrimitiveType.Cylinder, "Dome Rim", lights, new Vector3(0, H - 0.005f, 0.1f), new Vector3(0.38f, 0.006f, 0.38f), Chrome());
            var vanity = Point(lights, "Vanity Light", new Vector3(HX - 0.45f, 1.75f, VZ), new Color(1f, 0.82f, 0.88f), 0.7f, 2.6f, false);
            var stripA = Box("Vanity Strip L", lights, new Vector3(HX - 0.04f, 1.55f, VZ - 0.42f), new Vector3(0.05f, 0.72f, 0.05f), bulbMat, castShadows: false);
            var stripB = Box("Vanity Strip R", lights, new Vector3(HX - 0.04f, 1.55f, VZ + 0.42f), new Vector3(0.05f, 0.72f, 0.05f), bulbMat, castShadows: false);
            var buzz = Audio(lights, "Light Buzz", new Vector3(0, H - 0.2f, 0), "light_buzz.wav", 0.06f, true, true, 4f);
            flicker = lights.gameObject.AddComponent<FlickerLight>();
            flicker.lights = new[] { main, vanity };
            flicker.bulbs = new[] { dome.GetComponent<Renderer>(), stripA.GetComponent<Renderer>(), stripB.GetComponent<Renderer>() };
            flicker.buzz = buzz;
            flicker.mode = FlickerLight.Mode.Flicker;
            flicker.eventRate = 0.2f;
            return new[] { main, vanity };
        }

        // ------------------------------------------------------------------ particles

        static Material ParticleMat() =>
            AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");

        /// Falling water: lots of tiny stretched droplets, not lines.
        static ParticleSystem Spray(Transform parent, string name, Vector3 localPos, Vector3 euler, float rate, float speed, float life, float angle, float radius, float size, float alpha)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = true; main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.85f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.85f, speed * 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.9f, 1f, alpha), new Color(1f, 0.92f, 0.96f, alpha * 0.6f));
            main.gravityModifier = 1f;
            main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angle; sh.radius = radius;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f; r.lengthScale = 1.2f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var m = ParticleMat(); if (m) r.sharedMaterial = m;
            return ps;
        }

        static ParticleSystem Splash(Transform parent, Vector3 localPos)
        {
            var ps = Spray(parent, "Splash", localPos, new Vector3(-90, 0, 0), 140f, 0.9f, 0.28f, 55f, 0.08f, 0.012f, 0.6f);
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.velocityScale = 0.02f;
            return ps;
        }

        static ParticleSystem Mist(Transform parent, Vector3 localPos, float rate)
        {
            var go = new GameObject("Steam");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = new Vector3(-90, 0, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = true; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startColor = new Color(1f, 0.95f, 0.97f, 0.05f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.6f, 0.4f, 0.1f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0f, 0), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            var m = ParticleMat(); if (m) r.sharedMaterial = m;
            return ps;
        }

        // ------------------------------------------------------------------ the tub and the shower

        static void Tub(Transform room, Transform props, Transform audio, out Interactable handle, out GameObject stream, out AudioSource sound)
        {
            var pink = Pink();
            var shade = PinkDeep();
            var chrome = Chrome();
            float cx = (TubX0 + TubX1) / 2f, cz = (TubZ0 + TubZ1) / 2f, lx = TubX1 - TubX0, lz = TubZ1 - TubZ0;
            var g = Group("Tub", props, Vector3.zero);

            if (!PropIfExists("tub", g, new Vector3(cx, 0, cz), 0f))
            {
                // apron with a rolled rim, like the 60s ones
                Box("Apron", g, new Vector3(cx, 0.25f, TubZ0 + 0.04f), new Vector3(lx, 0.5f, 0.08f), pink, collider: true);
                Prim(PrimitiveType.Capsule, "Rim Front", g, new Vector3(cx, 0.5f, TubZ0 + 0.045f), new Vector3(0.09f, lx / 2f, 0.09f), pink, new Vector3(0, 0, 90));
                Box("Rim Back", g, new Vector3(cx, 0.5f, TubZ1 - 0.05f), new Vector3(lx, 0.06f, 0.1f), pink);
                Box("Rim West", g, new Vector3(TubX0 + 0.06f, 0.5f, cz), new Vector3(0.12f, 0.06f, lz), pink);
                Box("Rim East", g, new Vector3(TubX1 - 0.06f, 0.5f, cz), new Vector3(0.12f, 0.06f, lz), pink);
                Box("Inside Front", g, new Vector3(cx, 0.32f, TubZ0 + 0.11f), new Vector3(lx - 0.2f, 0.36f, 0.04f), shade, new Vector3(-12, 0, 0));
                Box("Inside Back", g, new Vector3(cx, 0.32f, TubZ1 - 0.12f), new Vector3(lx - 0.2f, 0.36f, 0.04f), shade, new Vector3(18, 0, 0));
                Box("Inside East", g, new Vector3(TubX1 - 0.14f, 0.32f, cz), new Vector3(0.04f, 0.36f, lz - 0.2f), shade, new Vector3(0, 0, 10));
                Box("Inside West", g, new Vector3(TubX0 + 0.16f, 0.32f, cz), new Vector3(0.04f, 0.36f, lz - 0.2f), shade, new Vector3(0, 0, -25));
                Box("Bottom", g, new Vector3(cx, 0.1f, cz), new Vector3(lx - 0.3f, 0.2f, lz - 0.22f), shade, collider: true);
            }
            else
            {
                Solid("Apron", g, new Vector3(cx, 0.26f, TubZ0 + 0.05f), new Vector3(lx, 0.52f, 0.1f));
                Solid("Bottom", g, new Vector3(cx, 0.09f, cz), new Vector3(lx, 0.18f, lz));
            }
            Prim(PrimitiveType.Cylinder, "Drain", g, new Vector3(TubX0 + 0.3f, 0.202f, cz), new Vector3(0.06f, 0.002f, 0.06f), chrome);
            var grime = Mat("Tub Grime", "stain_dark", new Color(0.8f, 0.7f, 0.7f), Vector2.one, null, 0f, clip: true);
            Quad("Grime", g, new Vector3(TubX0 + 0.45f, 0.204f, cz), new Vector2(0.5f, 0.4f), grime, new Vector3(90, 0, 0));
            Box("Rubber Mat", g, new Vector3(cx + 0.1f, 0.205f, cz), new Vector3(0.6f, 0.006f, 0.32f), Mat("Tub Mat", null, new Color(0.96f, 0.9f, 0.7f), Vector2.one, null, 0.3f));

            // the alcove: tile all the way up behind and beside the tub, and a little end wall
            float up = H - TileH;
            Box("Alcove Tile N", room, new Vector3(cx, TileH + up / 2f, HZ - 0.006f), new Vector3(lx, up, 0.012f), WallTile(lx, up));
            Box("Alcove Tile W", room, new Vector3(-HX + 0.006f, TileH + up / 2f, cz), new Vector3(0.012f, up, lz), WallTile(lz, up));
            var end = Group("Alcove End Wall", room, new Vector3((TubX1 + WallX1) / 2f, 0, cz));
            Box("End Wall", end, new Vector3(0, H / 2f, 0), new Vector3(WallX1 - TubX1, H, lz), WallTile(lz, H), collider: true);
            Box("End Cap", end, new Vector3(0, H / 2f, -lz / 2f), new Vector3(WallX1 - TubX1 + 0.01f, H, 0.02f), Trim());
            Box("Soap Dish", room, new Vector3(-HX + 0.04f, 0.85f, cz + 0.2f), new Vector3(0.06f, 0.03f, 0.14f), pink);

            // tub taps and spout low on the west wall, the shower head and its handle above
            var w = Group("Taps", g, new Vector3(-HX + 0.012f, 0, cz));
            Prim(PrimitiveType.Cylinder, "Spout", w, new Vector3(0.06f, 0.62f, 0), new Vector3(0.04f, 0.07f, 0.04f), chrome, new Vector3(0, 0, 90));
            Prim(PrimitiveType.Sphere, "Tap Hot", w, new Vector3(0.03f, 0.75f, -0.14f), new Vector3(0.07f, 0.05f, 0.07f), chrome);
            Prim(PrimitiveType.Sphere, "Tap Cold", w, new Vector3(0.03f, 0.75f, 0.14f), new Vector3(0.07f, 0.05f, 0.07f), chrome);
            Prim(PrimitiveType.Cylinder, "Riser", w, new Vector3(0.025f, 1.45f, 0), new Vector3(0.022f, 0.45f, 0.022f), chrome);
            Prim(PrimitiveType.Cylinder, "Shower Arm", w, new Vector3(0.1f, 1.92f, 0), new Vector3(0.022f, 0.1f, 0.022f), chrome, new Vector3(0, 0, 70));
            Prim(PrimitiveType.Cylinder, "Shower Head", w, new Vector3(0.2f, 1.88f, 0), new Vector3(0.12f, 0.03f, 0.12f), chrome, new Vector3(0, 0, 25));
            var h = Group("Shower Handle", w, new Vector3(0.02f, 1.08f, 0));
            Prim(PrimitiveType.Cylinder, "Plate", h, Vector3.zero, new Vector3(0.15f, 0.008f, 0.15f), chrome, new Vector3(0, 0, 90));
            Prim(PrimitiveType.Sphere, "Knob", h, new Vector3(0.04f, 0, 0), new Vector3(0.08f, 0.08f, 0.08f), Mat("Knob Pink", null, new Color(1f, 0.7f, 0.82f), Vector2.one, null, 0.8f));
            handle = InteractBox(h, new Vector3(0.05f, 0, 0), new Vector3(0.3f, 0.35f, 0.35f), "turn on the shower");

            stream = Group("Shower Water", w, Vector3.zero).gameObject;
            Spray(stream.transform, "Shower Spray", new Vector3(0.22f, 1.86f, 0), new Vector3(70, 90, 0), 650f, 2.6f, 0.4f, 9f, 0.045f, 0.014f, 0.55f);
            Splash(stream.transform, new Vector3(0.5f, 0.22f, 0));
            Mist(stream.transform, new Vector3(0.6f, 0.6f, 0), 4f);
            stream.SetActive(false);
            sound = Audio(audio, "Shower", new Vector3(-HX + 0.3f, 1.4f, cz), "shower_run.wav", 0.25f, true, true, 9f);
            sound.playOnAwake = false;

            // curtain on a rail across the front, bunched up at the east end
            var curtain = Mat("Curtain", "b_curtain", Color.white, new Vector2(1f, 1f), null, 0.3f, doubleSided: true);
            Prim(PrimitiveType.Cylinder, "Rail", g, new Vector3(cx, 2.08f, TubZ0 + 0.03f), new Vector3(0.016f, lx / 2f, 0.016f), chrome, new Vector3(0, 0, 90));
            for (int i = 0; i < 6; i++)
            {
                float x = TubX1 - 0.05f - i * 0.055f;
                Box("Curtain Fold " + i, g, new Vector3(x, 1.24f, TubZ0 + 0.03f + (i % 2 == 0 ? 0.02f : -0.02f)), new Vector3(0.08f, 1.68f, 0.008f), curtain,
                    new Vector3(0, i % 2 == 0 ? 35 : -35, 0));
                Prim(PrimitiveType.Sphere, "Ring " + i, g, new Vector3(x, 2.08f, TubZ0 + 0.03f), Vector3.one * 0.025f, chrome);
            }
        }

        // ------------------------------------------------------------------ the vanity and the mirror

        static void Vanity(Transform props, Transform audio, ReflectionBody body, out Interactable mirror, out GameObject stream, out AudioSource sound,
            out Transform mirrorEye, out Transform mirrorCentre)
        {
            var g = Group("Vanity", props, new Vector3(HX, 0, VZ));
            g.localEulerAngles = new Vector3(0, 90, 0);      // local -z faces into the room (west)
            var cab = Mat("Vanity", "paint_white", new Color(0.98f, 0.93f, 0.95f), Vector2.one, null, 0.45f);
            var top = Mat("Vanity Top", null, new Color(1f, 0.86f, 0.9f), Vector2.one, null, 0.7f);
            var pink = Pink(); var shade = PinkDeep(); var chrome = Chrome();
            var dark = Mat("Drain Dark", null, new Color(0.05f, 0.04f, 0.04f), Vector2.one);

            bool vModel = PropIfExists("vanity", g, Vector3.zero, 0f);
            if (vModel) Solid("Cabinet", g, new Vector3(0, 0.44f, -0.26f), new Vector3(0.92f, 0.88f, 0.52f));
            else
            {
                Box("Cabinet", g, new Vector3(0, 0.42f, -0.26f), new Vector3(0.9f, 0.84f, 0.5f), cab, collider: true);
                Box("Door Line", g, new Vector3(0, 0.44f, -0.512f), new Vector3(0.006f, 0.66f, 0.005f), dark);
                Box("Door Panel L", g, new Vector3(-0.22f, 0.44f, -0.513f), new Vector3(0.36f, 0.6f, 0.005f), Trim());
                Box("Door Panel R", g, new Vector3(0.22f, 0.44f, -0.513f), new Vector3(0.36f, 0.6f, 0.005f), Trim());
                Box("Toe Kick", g, new Vector3(0, 0.04f, -0.49f), new Vector3(0.9f, 0.08f, 0.02f), dark);
                Box("Top", g, new Vector3(0, 0.865f, -0.27f), new Vector3(0.94f, 0.05f, 0.55f), top);
                Box("Backsplash", g, new Vector3(0, 0.95f, -0.01f), new Vector3(0.94f, 0.12f, 0.02f), top);
                // oval pink basin: rim, sloped inside, drain
                Prim(PrimitiveType.Cylinder, "Basin Rim", g, new Vector3(0, 0.892f, -0.29f), new Vector3(0.5f, 0.006f, 0.38f), pink);
                Prim(PrimitiveType.Cylinder, "Basin Slope", g, new Vector3(0, 0.893f, -0.29f), new Vector3(0.42f, 0.006f, 0.3f), shade);
                Prim(PrimitiveType.Cylinder, "Basin Deep", g, new Vector3(0, 0.894f, -0.29f), new Vector3(0.28f, 0.006f, 0.19f), Mat("Basin Shadow", null, new Color(0.74f, 0.52f, 0.6f), Vector2.one, null, 0.8f));
            }
            if (!vModel)
            {
                Prim(PrimitiveType.Cylinder, "Basin Drain", g, new Vector3(0, 0.9f, -0.29f), new Vector3(0.03f, 0.002f, 0.03f), chrome);
                Box("Knob L", g, new Vector3(-0.21f, 0.47f, -0.52f), new Vector3(0.02f, 0.05f, 0.02f), chrome);
                Box("Knob R", g, new Vector3(0.21f, 0.47f, -0.52f), new Vector3(0.02f, 0.05f, 0.02f), chrome);
            }
            Prim(PrimitiveType.Cylinder, "Tap", g, new Vector3(0, 0.95f, -0.08f), new Vector3(0.03f, 0.06f, 0.03f), chrome);
            Box("Spout", g, new Vector3(0, 1.0f, -0.14f), new Vector3(0.028f, 0.025f, 0.13f), chrome);
            Prim(PrimitiveType.Sphere, "Tap Hot", g, new Vector3(-0.12f, 0.93f, -0.08f), new Vector3(0.05f, 0.04f, 0.05f), chrome);
            Prim(PrimitiveType.Sphere, "Tap Cold", g, new Vector3(0.12f, 0.93f, -0.08f), new Vector3(0.05f, 0.04f, 0.05f), chrome);
            stream = Group("Tap Water", g, Vector3.zero).gameObject;
            Spray(stream.transform, "Tap Spray", new Vector3(0, 0.985f, -0.2f), new Vector3(90, 0, 0), 220f, 0.4f, vModel ? 0.19f : 0.11f, 2f, 0.008f, 0.009f, 0.6f);
            stream.SetActive(false);
            sound = Audio(audio, "Tap", new Vector3(HX - 0.2f, 1.0f, VZ), "water_run.wav", 0.15f, true, true, 7f);
            sound.playOnAwake = false;

            var cupM = Mat("Cup", null, new Color(1f, 0.85f, 0.9f), Vector2.one, null, 0.6f);
            Prim(PrimitiveType.Cylinder, "Cup", g, new Vector3(0.34f, 0.93f, -0.1f), new Vector3(0.07f, 0.045f, 0.07f), cupM);
            Prim(PrimitiveType.Cylinder, "Toothbrush", g, new Vector3(0.35f, 1.0f, -0.1f), new Vector3(0.012f, 0.09f, 0.012f), Mat("Brush Pink", null, new Color(1f, 0.55f, 0.75f), Vector2.one, null, 0.5f), new Vector3(8, 0, 10));
            Box("Toothpaste", g, new Vector3(-0.34f, 0.905f, -0.14f), new Vector3(0.15f, 0.032f, 0.04f), Mat("Toothpaste", null, Color.white, Vector2.one, null, 0.4f), new Vector3(0, 20, 0));
            Prim(PrimitiveType.Cylinder, "Perfume", g, new Vector3(-0.36f, 0.94f, -0.04f), new Vector3(0.05f, 0.05f, 0.05f), Mat("Perfume", null, new Color(1f, 0.75f, 0.85f), Vector2.one, null, 0.9f));

            // medicine cabinet mirror with a chrome frame; light strips either side (in the lights group)
            Box("Mirror Frame", g, new Vector3(0, 1.6f, -0.025f), new Vector3(0.86f, 1.01f, 0.05f), chrome);
            Box("Mirror Shelf", g, new Vector3(0, 1.08f, -0.06f), new Vector3(0.7f, 0.02f, 0.1f), Mat("Glass Shelf", null, new Color(0.85f, 0.95f, 0.95f), Vector2.one, null, 0.9f));
            var glass = Glass(g, "Mirror Glass", new Vector3(0, 1.6f, -0.052f), new Vector2(0.8f, 0.95f), 0f, 1.0f, 0f, 0.4f, 0.85f);
            glass.body = body;
            glass.maxDistance = 5f;
            glass.resolution = new Vector2Int(300, 356);     // sharp enough to see her face. still pixelated.
            mirror = InteractBox(glass.transform, new Vector3(0, 0, -0.2f), new Vector3(1.0f, 1.0f, 0.4f), "brush your teeth");
            mirrorEye = Group("Mirror Eye", g, new Vector3(0, 1.58f, -0.72f));
            mirrorCentre = Group("Mirror Centre", g, new Vector3(0, 1.56f, -0.06f));
        }

        // ------------------------------------------------------------------ the toilet

        static Interactable Toilet(Transform props, out Interactable rim, out Transform sick, out Renderer[] splashes, out Transform kneelEye, out Transform bowlCentre)
        {
            var g = Group("Toilet", props, new Vector3(TX, 0, TZ));
            g.localEulerAngles = new Vector3(0, 180, 0);   // local +z faces into the room (south)
            var pink = Pink(); var shade = PinkDeep(); var chrome = Chrome();
            var water = Mat("Toilet Water", null, new Color(0.5f, 0.55f, 0.58f), Vector2.one, null, 0.95f);
            var hole = Mat("Toilet Throat", null, new Color(0.22f, 0.2f, 0.22f), Vector2.one, null, 0.9f);

            bool tModel = PropIfExists("toilet", g, Vector3.zero, 180f);
            float wy = tModel ? 0.40f : 0.4612f;     // the water sits lower in the modelled bowl
            if (tModel)
            {
                Solid("Tank", g, new Vector3(0, 0.78f, -0.3f), new Vector3(0.46f, 0.42f, 0.2f));
                Solid("Pedestal", g, new Vector3(0, 0.2f, -0.02f), new Vector3(0.24f, 0.4f, 0.4f));
            }
            else
            {
                // rounded tank with a soft lid, a pedestal, an egg-shaped bowl, an oval seat
                Box("Tank", g, new Vector3(0, 0.79f, -0.3f), new Vector3(0.44f, 0.36f, 0.18f), pink, collider: true);
                Prim(PrimitiveType.Capsule, "Tank Round L", g, new Vector3(-0.2f, 0.79f, -0.3f), new Vector3(0.18f, 0.18f, 0.18f), pink);
                Prim(PrimitiveType.Capsule, "Tank Round R", g, new Vector3(0.2f, 0.79f, -0.3f), new Vector3(0.18f, 0.18f, 0.18f), pink);
                Box("Tank Lid", g, new Vector3(0, 0.99f, -0.3f), new Vector3(0.5f, 0.04f, 0.21f), pink);
                Prim(PrimitiveType.Capsule, "Lid Edge", g, new Vector3(0, 0.99f, -0.2f), new Vector3(0.045f, 0.25f, 0.045f), pink, new Vector3(0, 0, 90));
                Prim(PrimitiveType.Cylinder, "Pedestal", g, new Vector3(0, 0.17f, -0.06f), new Vector3(0.22f, 0.17f, 0.3f), pink, collider: true);
                Prim(PrimitiveType.Sphere, "Bowl", g, new Vector3(0, 0.33f, 0.03f), new Vector3(0.4f, 0.24f, 0.52f), pink);
                Prim(PrimitiveType.Cylinder, "Seat", g, new Vector3(0, 0.448f, 0.03f), new Vector3(0.42f, 0.012f, 0.53f), pink);
                Prim(PrimitiveType.Cylinder, "Seat Inner Edge", g, new Vector3(0, 0.4605f, 0.035f), new Vector3(0.3f, 0.001f, 0.38f), shade);
                Box("Lid (up)", g, new Vector3(0, 0.7f, -0.18f), new Vector3(0.4f, 0.48f, 0.03f), pink, new Vector3(-8, 0, 0));
                Prim(PrimitiveType.Sphere, "Lid Rose", g, new Vector3(0, 0.72f, -0.16f), new Vector3(0.14f, 0.14f, 0.02f), shade);
            }
            if (!tModel)    // the modelled toilet has its own water, throat and handle
            {
                Prim(PrimitiveType.Cylinder, "Throat", g, new Vector3(0, wy - 0.0002f, 0.0f), new Vector3(0.16f, 0.001f, 0.2f), hole);
                Prim(PrimitiveType.Cylinder, "Water", g, new Vector3(0, wy, 0.045f), new Vector3(0.24f, 0.001f, 0.3f), water);
                Box("Flush Lever", g, new Vector3(-0.19f, 0.92f, -0.2f), new Vector3(0.08f, 0.015f, 0.015f), chrome);
            }

            // what comes up: a tinted pool and lumps in the water (coloured per loop at runtime)
            if (tModel && HasModel("sick"))
            {
                // modelled in Blender: a ragged puddle with bits in it, thinning into the water
                sick = Group("What Came Up", g, Vector3.zero);
                Fx("sick", sick, Vector3.zero, 180f);
            }
            else
            {
                var sickM = Mat("Sick", "stain_sick", Color.white, Vector2.one, null, 0.85f, clip: true);
                var lumpM = Mat("Sick Lumps", null, Color.white, Vector2.one, null, 0.7f);
                sick = Group("What Came Up", g, new Vector3(0, wy + 0.0003f, 0.04f));
                Prim(PrimitiveType.Cylinder, "Pool", sick, Vector3.zero, new Vector3(0.25f, 0.001f, 0.31f), sickM);
                var rnd = new System.Random(9);
                for (int i = 0; i < 14; i++)
                {
                    float a = (float)rnd.NextDouble() * Mathf.PI * 2f, rr = Mathf.Sqrt((float)rnd.NextDouble());
                    var p = new Vector3(Mathf.Cos(a) * rr * 0.09f, 0.002f, Mathf.Sin(a) * rr * 0.12f);
                    float s = 0.015f + (float)rnd.NextDouble() * 0.03f;
                    Prim(PrimitiveType.Sphere, "Lump " + i, sick, p, new Vector3(s, s * 0.35f, s * (0.7f + (float)rnd.NextDouble() * 0.6f)), lumpM, new Vector3(0, (float)rnd.NextDouble() * 180f, 0));
                }
            }
            sick.gameObject.SetActive(false);

            // splashes: on the seat, the front of the bowl, a drip down the outside, drops on the mat. the last one never comes off.
            var list = new List<Renderer>();
            if (tModel && HasModel("stain_line"))
            {
                // the line of sick left on the inside of the bowl, above the water. scrubbed off piece by piece.
                var st = Fx("stain_line", g, Vector3.zero, 180f);
                foreach (var r in st.GetComponentsInChildren<Renderer>(true).OrderBy(r => r.name))
                {
                    r.gameObject.SetActive(false);
                    list.Add(r);
                }
            }
            else
            {
                var splashM = Mat("Splash", null, Color.white, Vector2.one, null, 0.8f);
                (Vector3 p, Vector3 s, Vector3 e)[] spots =
                {
                    (new Vector3(-0.15f, 0.462f, 0.1f), new Vector3(0.045f, 0.006f, 0.03f), new Vector3(0, 30, 0)),
                    (new Vector3(0.16f, 0.462f, 0.05f), new Vector3(0.03f, 0.006f, 0.05f), new Vector3(0, -20, 0)),
                    (new Vector3(-0.06f, 0.462f, 0.26f), new Vector3(0.05f, 0.006f, 0.025f), Vector3.zero),
                    (new Vector3(0.0f, 0.36f, 0.262f), new Vector3(0.018f, 0.1f, 0.006f), new Vector3(-20, 0, 0)),
                    (new Vector3(0.1f, 0.018f, 0.48f), new Vector3(0.05f, 0.004f, 0.04f), Vector3.zero),
                    (new Vector3(-0.12f, 0.018f, 0.55f), new Vector3(0.03f, 0.004f, 0.03f), Vector3.zero),
                    (new Vector3(0.07f, 0.463f, 0.255f), new Vector3(0.07f, 0.007f, 0.03f), new Vector3(0, 10, 0)),   // the one that stays
                };
                for (int i = 0; i < spots.Length; i++)
                {
                    var o = Prim(PrimitiveType.Sphere, "Splash " + i, g, spots[i].p, spots[i].s, splashM, spots[i].e);
                    o.SetActive(false);
                    list.Add(o.GetComponent<Renderer>());
                }
            }
            splashes = list.ToArray();

            var it = InteractBox(g, new Vector3(0, 0.5f, 0.05f), new Vector3(0.5f, 0.35f, 0.58f), "kneel");
            var rimGo = Group("Rim", g, new Vector3(0, 0.46f, 0.15f));
            rim = InteractBox(rimGo, Vector3.zero, new Vector3(0.48f, 0.14f, 0.36f), "scrub");

            kneelEye = Group("Kneel Eye", g, new Vector3(0, 0.95f, 0.62f));
            bowlCentre = Group("Bowl Centre", g, new Vector3(0, 0.45f, 0.04f));

            var mat = Mat("Bathmat", "fabric_pink_knit", new Color(1f, 0.72f, 0.85f), new Vector2(2, 2));
            Box("Toilet Mat", g, new Vector3(0, 0.008f, 0.42f), new Vector3(0.5f, 0.016f, 0.36f), mat);
            return it;
        }

        // ------------------------------------------------------------------ the scale. no number. ever.

        static TextMesh _scaleReadout;

        static Interactable Scale(Transform props, out Renderer dial, out Transform stand, out Transform look)
        {
            var g = Group("Scale", props, ScalePos);
            g.localEulerAngles = new Vector3(0, 200, 0);
            var top = Mat("Scale Top", "b_scale_top", Color.white, new Vector2(1.5f, 1.5f), null, 0.5f);
            var chrome = Chrome();
            if (!PropIfExists("scale", g, Vector3.zero, 0f))
            {
                Box("Body", g, new Vector3(0, 0.03f, 0), new Vector3(0.3f, 0.055f, 0.34f), top);
                Prim(PrimitiveType.Capsule, "Edge L", g, new Vector3(-0.15f, 0.03f, 0), new Vector3(0.055f, 0.17f, 0.055f), top, new Vector3(90, 0, 0));
                Prim(PrimitiveType.Capsule, "Edge R", g, new Vector3(0.15f, 0.03f, 0), new Vector3(0.055f, 0.17f, 0.055f), top, new Vector3(90, 0, 0));
                Box("Window Frame", g, new Vector3(0, 0.06f, -0.12f), new Vector3(0.13f, 0.008f, 0.06f), chrome);
            }
            // the drum under the window: a strip of ticks that scrolls. the red line doesn't move.
            var dialM = Mat("Scale Dial", "b_scale_dial", Color.white, new Vector2(0.35f, 1f), new Color(0.35f, 0.33f, 0.3f), 0.3f);
            var d = Quad("Scale Dial", g, new Vector3(0, 0.0645f, -0.12f), new Vector2(0.11f, 0.04f), dialM, new Vector3(90, 0, 0));
            dial = d.GetComponent<Renderer>();
            Box("Red Line", g, new Vector3(0, 0.066f, -0.12f), new Vector3(0.003f, 0.001f, 0.042f), Mat("Scale Line", null, new Color(0.85f, 0.05f, 0.1f), Vector2.one, new Color(0.4f, 0f, 0f)));
            // a little LCD over the window with the number on it
            Box("LCD", g, new Vector3(0, 0.0665f, -0.115f), new Vector3(0.16f, 0.003f, 0.06f), Mat("Scale LCD", null, new Color(0.06f, 0.05f, 0.06f), Vector2.one, null, 0.8f));
            var rt = new GameObject("Readout");
            rt.transform.SetParent(g, false);
            rt.transform.localPosition = new Vector3(0, 0.069f, -0.115f);
            rt.transform.localEulerAngles = new Vector3(90, 180, 0);
            var tm = rt.AddComponent<TextMesh>();
            var lcdFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = lcdFont; tm.fontSize = 96; tm.characterSize = 0.0045f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.35f, 0.5f); tm.text = "";
            rt.GetComponent<MeshRenderer>().sharedMaterial = lcdFont.material;
            _scaleReadout = tm;
            stand = Group("Stand", g, new Vector3(0, 0.05f, 0.04f));
            look = Group("Look", g, new Vector3(0, 0.065f, -0.12f));
            return InteractBox(g, new Vector3(0, 0.3f, 0), new Vector3(0.42f, 0.6f, 0.46f), "step on the scale");
        }

        // ------------------------------------------------------------------ lilies. one more each time round.

        static GameObject[] Lilies(Transform props)
        {
            var stem = Mat("Lily Stem", null, new Color(0.35f, 0.42f, 0.3f), Vector2.one);
            var petal = Mat("Lily Petal", null, new Color(0.97f, 0.96f, 0.93f), Vector2.one, null, 0.3f);
            var wilt = Mat("Lily Wilted", null, new Color(0.78f, 0.74f, 0.62f), Vector2.one, null, 0.1f);
            var vase = Mat("Vase", null, new Color(0.9f, 0.92f, 0.95f), Vector2.one, null, 0.8f);
            var spots = new[]
            {
                (new Vector3(HX - 0.12f, 0.89f, VZ + 0.36f), 0f),      // on the vanity
                (new Vector3(TX + 0.12f, 1.01f, HZ - 0.12f), 0.5f),     // on the toilet tank
                (new Vector3(-0.05f, 0f, -HZ + 0.22f), 1f),             // on the floor by the door
            };
            var list = new List<GameObject>();
            for (int i = 0; i < spots.Length; i++)
            {
                var (pos, w) = spots[i];
                var g = Group("Lily " + (i + 1), props, pos);
                Prim(PrimitiveType.Cylinder, "Vase", g, new Vector3(0, 0.07f, 0), new Vector3(0.08f, 0.07f, 0.08f), vase);
                for (int k = 0; k < 3; k++)
                {
                    var flower = Group("Flower " + k, g, Vector3.zero);
                    flower.localEulerAngles = new Vector3(14f + k * 4f + w * 25f, k * 120f + i * 30f, 0);
                    Prim(PrimitiveType.Cylinder, "Stem", flower, new Vector3(0, 0.2f, 0), new Vector3(0.008f, 0.2f, 0.008f), stem);
                    var head = Group("Head", flower, new Vector3(0, 0.4f, 0));
                    head.localEulerAngles = new Vector3(60f + w * 50f, 0, 0);
                    for (int p = 0; p < 5; p++)
                    {
                        var pt = Group("Petal " + p, head, Vector3.zero);
                        pt.localEulerAngles = new Vector3(0, p * 72f, 0);
                        Prim(PrimitiveType.Sphere, "Petal", pt, new Vector3(0, 0.04f, 0.035f), new Vector3(0.03f, 0.09f, 0.012f), w > 0.7f ? wilt : petal, new Vector3(35f, 0, 0));
                    }
                }
                list.Add(g.gameObject);
            }
            return list.ToArray();
        }

        static void Decor(Transform props)
        {
            var chrome = Chrome();
            var pink = Pink();
            // wicker hamper by the west wall
            var wick = Mat("Wicker", "wicker", new Color(1f, 0.86f, 0.9f), new Vector2(2, 3));
            var hamper = Group("Hamper", props, new Vector3(-HX + 0.24f, 0, -0.55f));
            Box("Hamper Body", hamper, new Vector3(0, 0.31f, 0), new Vector3(0.36f, 0.62f, 0.5f), wick, collider: true);
            Box("Hamper Lid", hamper, new Vector3(0, 0.635f, 0), new Vector3(0.4f, 0.04f, 0.54f), wick);
            Box("Hamper Band", hamper, new Vector3(0, 0.5f, 0), new Vector3(0.37f, 0.025f, 0.51f), Trim());
            // towel bar and towel above it
            var towel = Mat("Towel", "fabric_pink_knit", new Color(1f, 0.74f, 0.86f), new Vector2(1, 2));
            Prim(PrimitiveType.Cylinder, "Towel Bar", props, new Vector3(-HX + 0.06f, 1.32f, -0.55f), new Vector3(0.018f, 0.3f, 0.018f), chrome, new Vector3(90, 0, 0));
            Box("Towel", props, new Vector3(-HX + 0.07f, 1.07f, -0.55f), new Vector3(0.035f, 0.52f, 0.46f), towel);
            // radiator under the... south wall, east of the door
            var rad = Group("Radiator", props, new Vector3(0.55f, 0, -HZ + 0.09f));
            var paint = Mat("Radiator Paint", "paint_white", new Color(0.96f, 0.9f, 0.92f), Vector2.one, null, 0.5f);
            for (int i = 0; i < 11; i++)
                Box("Fin " + i, rad, new Vector3(-0.3f + i * 0.06f, 0.42f, 0), new Vector3(0.04f, 0.62f, 0.1f), paint);
            Box("Pipe", rad, new Vector3(0, 0.12f, 0), new Vector3(0.66f, 0.04f, 0.04f), paint);
            // toilet roll holder on the alcove end wall, beside the toilet
            var roll = Group("Roll Holder", props, new Vector3(WallX1 + 0.02f, 0.7f, TZ - 0.1f));
            Box("Plate", roll, Vector3.zero, new Vector3(0.02f, 0.1f, 0.16f), pink);
            Prim(PrimitiveType.Cylinder, "Roll", roll, new Vector3(0.07f, -0.02f, 0), new Vector3(0.11f, 0.055f, 0.11f), Mat("Paper Roll", null, Color.white, Vector2.one), new Vector3(90, 0, 0));
            // bathmat in front of the tub
            var mat = Mat("Bathmat", "fabric_pink_knit", new Color(1f, 0.72f, 0.85f), new Vector2(2, 2));
            Box("Bathmat", props, new Vector3(-0.65f, 0.008f, TubZ0 - 0.3f), new Vector3(0.75f, 0.016f, 0.45f), mat);
            // a bin by the vanity
            Prim(PrimitiveType.Cylinder, "Bin", props, new Vector3(HX - 0.16f, 0.13f, VZ - 0.62f), new Vector3(0.2f, 0.13f, 0.2f), chrome);
        }

        // ------------------------------------------------------------------ Blender models (if they exist)

        static bool HasModel(string model) => File.Exists(ModelDir + model + ".fbx");

        /// The room keeps its crunchy point-filtered look, but Ana's textures stay full-res and smooth,
        /// so the tube, the bandage and the hospital band read in the mirror.
        static void SharpenAnaTextures()
        {
            foreach (var name in new[] { "ana_albedo", "ana_normal", "ana_wristband", "ana_toetag", "ana_bag", "me_albedo", "me_normal" })
            {
                var path = Root + "/Textures/Bathroom/" + name + ".png";
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                bool normal = name.EndsWith("normal");
                bool me = false;
                bool changed = ti.filterMode != FilterMode.Trilinear || ti.mipmapEnabled == me || ti.maxTextureSize < 4096 ||
                               ti.textureCompression != TextureImporterCompression.CompressedHQ ||
                               (normal && ti.textureType != TextureImporterType.NormalMap);
                if (!changed) continue;
                ti.filterMode = FilterMode.Trilinear;
                ti.mipmapEnabled = !me;
                ti.maxTextureSize = 4096;
                ti.anisoLevel = 4;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                if (normal) ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }

        /// An invisible solid box (Blender models come in without colliders).
        static void Solid(string name, Transform parent, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name + " (collider)");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<BoxCollider>().size = size;
        }

        /// An effect modelled in Blender (sick, the stain, the blood): textured parts get alpha-clipped, glossy.
        static GameObject Fx(string model, Transform parent, Vector3 localPos, float yaw)
        {
            var go = Prop(model, parent, localPos, yaw, 1f, false);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                int i = r.name.IndexOf("--T-", System.StringComparison.Ordinal);
                if (i >= 0)
                {
                    var t = r.name.Substring(i + 4);
                    var m = Mat("Fx " + t, t, Color.white, Vector2.one, new Color(0.42f, 0.42f, 0.42f), 0.55f, clip: true);
                    // glows a little in its own colours, so the dim pink light doesn't turn it all to brown mud
                    m.SetTexture("_EmissionMap", Tex(t));
                    EditorUtility.SetDirty(m);
                    r.sharedMaterial = m;
                }
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        static bool PropIfExists(string model, Transform parent, Vector3 localPos, float yaw)
        {
            if (!HasModel(model)) return false;
            Prop(model, parent, localPos, yaw);
            return true;
        }

        // ------------------------------------------------------------------ Ana

        /// Ana: a sweet pink-and-white lolita doll from far away. Up close, a corpse.
        /// Too tall, too long, bone-thin limbs with an extra bend, bruised joints, a feeding tube taped across her cheek,
        /// a hospital bracelet, a toe tag, a burial veil. Lives on the reflection-only layer: she's only ever in the mirror.
        public const string AnaChaserPrefab = Root + "/Prefabs/AnaChaser.prefab";

        /// The same Ana, but real: a copy that can walk around the kitchen and the hallway after you.
        static void SaveAnaChaser(GameObject ana)
        {
            Directory.CreateDirectory(Root + "/Prefabs");
            var copy = Object.Instantiate(ana);
            copy.name = "Ana (chasing)";
            copy.SetActive(true);
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            foreach (var f in copy.GetComponentsInChildren<AnaFigure>(true)) Object.DestroyImmediate(f);
            foreach (var lr in copy.GetComponentsInChildren<LineRenderer>(true)) lr.enabled = false;
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
            copy.AddComponent<AnaChaser>();
            PrefabUtility.SaveAsPrefabAsset(copy, AnaChaserPrefab);
            Object.DestroyImmediate(copy);
        }

        static GameObject Ana(Transform props)
        {
            var root = new GameObject("Ana (mirror only)");
            root.transform.SetParent(props, false);
            var fig = root.AddComponent<AnaFigure>();

            if (HasModel("ana_meshy"))
            {
                // generated in Meshy from the concept image, rigged there, posed in Blender (hunched, head fallen to one side)
                var body = Prop("ana_meshy", root.transform, Vector3.zero, 180f, 1f, false);
                var bones = body.GetComponentsInChildren<Transform>(true);
                Transform B(string n) => bones.FirstOrDefault(t => t.name == n || t.name.EndsWith(":" + n) || t.name.EndsWith(n));
                var headBone = B("mixamorig:Head");
                var front = B("headfront");
                var hips = B("mixamorig:Hips");
                // stand her up and face her the way the root faces, whatever axes the FBX came in with
                if (headBone && hips)
                {
                    Vector3 upv = root.transform.InverseTransformDirection(headBone.position - hips.position);
                    var fix = Quaternion.FromToRotation(upv.normalized, Vector3.up);
                    body.transform.localRotation = fix * body.transform.localRotation;
                }
                if (headBone && front)
                {
                    Vector3 f = root.transform.InverseTransformDirection(front.position - headBone.position); f.y = 0;
                    if (f.sqrMagnitude > 1e-6f)
                        body.transform.localRotation = Quaternion.FromToRotation(f.normalized, Vector3.forward) * body.transform.localRotation;
                }
                float lowest = bones.Min(t => root.transform.InverseTransformPoint(t.position).y);
                body.transform.localPosition -= new Vector3(0, lowest - 0.01f, 0);
                // centre her over the root
                if (hips)
                {
                    var hp = root.transform.InverseTransformPoint(hips.position);
                    body.transform.localPosition -= new Vector3(hp.x, 0, hp.z);
                }

                var npath = Root + "/Textures/Bathroom/ana_normal.png";
                if (AssetImporter.GetAtPath(npath) is TextureImporter nti && nti.textureType != TextureImporterType.NormalMap)
                {
                    nti.textureType = TextureImporterType.NormalMap; nti.SaveAndReimport();
                }
                var mat = Mat("Ana", "ana_albedo", Color.white, Vector2.one, null, 0.25f);
                var nt = AssetDatabase.LoadAssetAtPath<Texture2D>(npath);
                if (nt) { mat.SetTexture("_BumpMap", nt); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(mat); }
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    // her body gets the full 4K Meshy texture; the tube and the tape keep their own colours
                    if (r.name.StartsWith("Ana Body") || r is SkinnedMeshRenderer) r.sharedMaterial = mat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }
                fig.head = headBone;
                fig.behind = 0.8f;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _bodyLayer;
                root.SetActive(false);
                return root;
            }

            if (HasModel("ana"))
            {
                // modelled in Blender (Tools~/blender_bathroom.py). Everything named "Head ..." twitches around the neck.
                var body = Prop("ana", root.transform, Vector3.zero, 180f, 1f, false);
                var pivot = Group("Head Pivot", root.transform, new Vector3(0, 1.743f, 0.214f));
                foreach (var t in body.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Head ")).ToArray())
                    t.SetParent(pivot, true);
                fig.head = pivot;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _bodyLayer;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                root.SetActive(false);
                return root;
            }

            var skin = Mat("Ana Skin", null, new Color(0.8f, 0.83f, 0.86f), Vector2.one, null, 0.25f);
            var bruise = Mat("Ana Bruise", null, new Color(0.45f, 0.36f, 0.5f), Vector2.one, null, 0.2f);
            var black = Mat("Ana Fingertips", null, new Color(0.08f, 0.05f, 0.08f), Vector2.one);
            var eye = Mat("Ana Eyes", null, new Color(0.02f, 0f, 0.01f), Vector2.one, null, 0.9f);
            var lips = Mat("Ana Lips", null, new Color(0.38f, 0.42f, 0.58f), Vector2.one, null, 0.4f);
            var lace = Mat("Ana Lace", "fabric_white", new Color(0.97f, 0.95f, 0.94f), new Vector2(2, 2), null, 0.2f);
            var pink = Mat("Ana Pink", "fabric_white", new Color(1f, 0.7f, 0.83f), Vector2.one, null, 0.3f);
            var rose = Mat("Ana Dusty Rose", null, new Color(0.74f, 0.52f, 0.58f), Vector2.one, null, 0.3f);
            var stained = Mat("Ana Hem Stain", null, new Color(0.45f, 0.3f, 0.28f), Vector2.one);
            var hair = Mat("Ana Hair", null, new Color(0.02f, 0.015f, 0.02f), Vector2.one, null, 0.75f);
            var bandage = Mat("Ana Bandage", "tape", new Color(0.95f, 0.93f, 0.88f), Vector2.one);
            var tape = Mat("Ana Tape", "tape", new Color(0.92f, 0.88f, 0.75f), Vector2.one);
            var button = Mat("Ana Button", null, new Color(0.25f, 0.2f, 0.22f), Vector2.one, null, 0.6f);

            var shape = Group("Shape", root.transform, Vector3.zero);

            // ---- legs: bone-thin, knees wider than the legs, lace stockings with bows, slouched button leg warmers
            for (int s = -1; s <= 1; s += 2)
            {
                var leg = Group(s < 0 ? "Leg L" : "Leg R", shape, new Vector3(0.075f * s, 0, 0));
                Prim(PrimitiveType.Cylinder, "Thigh", leg, new Vector3(0, 0.82f, 0), new Vector3(0.05f, 0.2f, 0.05f), skin);
                Prim(PrimitiveType.Cylinder, "Stocking", leg, new Vector3(0, 0.72f, 0), new Vector3(0.062f, 0.11f, 0.062f), lace);
                Prim(PrimitiveType.Sphere, "Bow", leg, new Vector3(0.02f * s, 0.83f, 0.025f), new Vector3(0.05f, 0.03f, 0.02f), pink);
                Prim(PrimitiveType.Sphere, "Knee", leg, new Vector3(0, 0.6f, 0.005f), Vector3.one * 0.072f, bruise);
                Prim(PrimitiveType.Cylinder, "Shin", leg, new Vector3(0, 0.36f, 0), new Vector3(0.045f, 0.22f, 0.045f), skin);
                Prim(PrimitiveType.Cylinder, "Leg Warmer", leg, new Vector3(0, 0.2f, 0), new Vector3(0.085f, 0.14f, 0.085f), lace);
                Prim(PrimitiveType.Cylinder, "Warmer Slouch", leg, new Vector3(0, 0.33f, 0), new Vector3(0.095f, 0.03f, 0.095f), pink);
                for (int b = 0; b < 4; b++)
                    Prim(PrimitiveType.Sphere, "Button " + b, leg, new Vector3(0.03f * s, 0.1f + b * 0.06f, 0.03f), Vector3.one * 0.014f, button);
                Box("Foot", leg, new Vector3(0, 0.025f, 0.05f), new Vector3(0.055f, 0.045f, 0.17f), skin);
                Prim(PrimitiveType.Sphere, "Ankle Bone", leg, new Vector3(0.022f * s, 0.06f, 0), Vector3.one * 0.03f, bruise);
                if (s > 0)
                {
                    // toe tag
                    Box("Toe Tag", leg, new Vector3(0.035f, 0.02f, 0.15f), new Vector3(0.003f, 0.03f, 0.05f), Mat("Toe Tag", "paper_back", new Color(0.95f, 0.92f, 0.82f), Vector2.one), new Vector3(0, 0, 25));
                    Box("Tag String", leg, new Vector3(0.02f, 0.035f, 0.12f), new Vector3(0.003f, 0.003f, 0.04f), black);
                }
            }

            // ---- bloomers and a tiered ruffle skirt, the hems stained
            Prim(PrimitiveType.Sphere, "Bloomers", shape, new Vector3(0, 0.98f, 0), new Vector3(0.22f, 0.13f, 0.17f), pink);
            Prim(PrimitiveType.Cylinder, "Skirt Tier 1", shape, new Vector3(0, 1.03f, 0), new Vector3(0.34f, 0.045f, 0.28f), lace);
            Prim(PrimitiveType.Cylinder, "Skirt Hem Stain", shape, new Vector3(0, 0.99f, 0), new Vector3(0.341f, 0.006f, 0.281f), stained);
            Prim(PrimitiveType.Cylinder, "Skirt Tier 2", shape, new Vector3(0, 1.09f, 0), new Vector3(0.3f, 0.04f, 0.25f), pink);
            Prim(PrimitiveType.Cylinder, "Skirt Tier 3", shape, new Vector3(0, 1.14f, 0), new Vector3(0.25f, 0.035f, 0.21f), lace);

            // ---- torso, hunched forward
            var torso = Group("Torso", shape, new Vector3(0, 1.15f, 0));
            torso.localEulerAngles = new Vector3(18f, 0, -4f);
            Box("Blouse", torso, new Vector3(0, 0.2f, 0), new Vector3(0.19f, 0.4f, 0.12f), lace);
            // the lace is torn at the ribs: the ribs show through
            Box("Tear", torso, new Vector3(-0.08f, 0.17f, 0.045f), new Vector3(0.05f, 0.14f, 0.04f), skin);
            for (int i = 0; i < 4; i++)
                Box("Rib " + i, torso, new Vector3(-0.08f, 0.12f + i * 0.033f, 0.066f), new Vector3(0.055f, 0.008f, 0.006f), bruise, new Vector3(0, 0, -10));
            Box("Lacing", torso, new Vector3(0, 0.2f, 0.062f), new Vector3(0.022f, 0.34f, 0.004f), pink);
            for (int i = 0; i < 6; i++)
            {
                Box("Cross " + i, torso, new Vector3(0, 0.06f + i * 0.055f, 0.064f), new Vector3(0.05f, 0.006f, 0.003f), pink, new Vector3(0, 0, i % 2 == 0 ? 30 : -30));
                Prim(PrimitiveType.Sphere, "Ruffle L" + i, torso, new Vector3(-0.045f, 0.06f + i * 0.055f, 0.062f), new Vector3(0.035f, 0.03f, 0.012f), lace);
                Prim(PrimitiveType.Sphere, "Ruffle R" + i, torso, new Vector3(0.045f, 0.06f + i * 0.055f, 0.062f), new Vector3(0.035f, 0.03f, 0.012f), lace);
            }
            Box("Ribbon Bow", torso, new Vector3(0, 0.37f, 0.066f), new Vector3(0.09f, 0.035f, 0.01f), pink);
            Prim(PrimitiveType.Cylinder, "High Collar", torso, new Vector3(0, 0.43f, 0.01f), new Vector3(0.075f, 0.035f, 0.075f), lace);
            Prim(PrimitiveType.Cylinder, "Collar Frill", torso, new Vector3(0, 0.465f, 0.01f), new Vector3(0.09f, 0.008f, 0.09f), pink);
            Box("Collarbones", torso, new Vector3(0, 0.39f, 0.06f), new Vector3(0.17f, 0.014f, 0.02f), skin);
            var collar = Group("Tube Collar", torso, new Vector3(0.035f, 0.45f, 0.06f));
            Prim(PrimitiveType.Cylinder, "Neck", torso, new Vector3(0, 0.53f, 0.02f), new Vector3(0.032f, 0.09f, 0.032f), skin);

            // ---- head, tilted too far, like it's barely attached
            var head = Group("Head", torso, new Vector3(0, 0.62f, 0.035f));
            head.localEulerAngles = new Vector3(8f, 0, 26f);
            Prim(PrimitiveType.Sphere, "Skull", head, new Vector3(0, 0.1f, 0), new Vector3(0.16f, 0.21f, 0.17f), skin);
            Prim(PrimitiveType.Sphere, "Cheek Hollow L", head, new Vector3(-0.055f, 0.06f, 0.05f), new Vector3(0.04f, 0.05f, 0.03f), bruise);
            Prim(PrimitiveType.Sphere, "Cheek Hollow R", head, new Vector3(0.055f, 0.06f, 0.05f), new Vector3(0.04f, 0.05f, 0.03f), bruise);
            Prim(PrimitiveType.Sphere, "Socket R", head, new Vector3(0.037f, 0.115f, 0.068f), new Vector3(0.048f, 0.04f, 0.03f), bruise);
            Prim(PrimitiveType.Sphere, "Eye R", head, new Vector3(0.037f, 0.115f, 0.074f), new Vector3(0.03f, 0.024f, 0.02f), eye);
            Box("Bandage Over Eye", head, new Vector3(-0.037f, 0.118f, 0.078f), new Vector3(0.075f, 0.05f, 0.012f), bandage, new Vector3(0, -12, 0));
            Box("Bandage Strap", head, new Vector3(0, 0.14f, 0f), new Vector3(0.172f, 0.02f, 0.175f), bandage);
            Prim(PrimitiveType.Sphere, "Mouth (open)", head, new Vector3(0, 0.028f, 0.078f), new Vector3(0.032f, 0.045f, 0.02f), eye);
            Prim(PrimitiveType.Sphere, "Lips", head, new Vector3(0, 0.028f, 0.074f), new Vector3(0.045f, 0.055f, 0.016f), lips);
            Prim(PrimitiveType.Sphere, "Nose", head, new Vector3(0, 0.08f, 0.086f), new Vector3(0.02f, 0.03f, 0.02f), skin);
            var nose = Group("Tube In", head, new Vector3(0.008f, 0.07f, 0.092f));
            var cheek = Group("Tube Taped", head, new Vector3(0.065f, 0.075f, 0.07f));
            Box("Cheek Tape", head, new Vector3(0.062f, 0.075f, 0.071f), new Vector3(0.045f, 0.035f, 0.004f), tape, new Vector3(0, 40, 0));

            // hime cut: blunt bangs, blunt side locks, and then far, far too long. wet.
            Prim(PrimitiveType.Sphere, "Hair Cap", head, new Vector3(0, 0.125f, -0.012f), new Vector3(0.175f, 0.225f, 0.185f), hair);
            Box("Bangs", head, new Vector3(0, 0.17f, 0.078f), new Vector3(0.165f, 0.06f, 0.02f), hair);
            Box("Side Lock L", head, new Vector3(-0.08f, 0.0f, 0.045f), new Vector3(0.018f, 0.24f, 0.04f), hair);
            Box("Side Lock R", head, new Vector3(0.08f, 0.0f, 0.045f), new Vector3(0.018f, 0.24f, 0.04f), hair);
            for (int i = 0; i < 3; i++)
                Box("Strand Over Face " + i, head, new Vector3(-0.03f + i * 0.028f, -0.08f, 0.09f), new Vector3(0.008f, 0.34f, 0.006f), hair, new Vector3(0, 0, (i - 1) * 4f));
            var rnd = new System.Random(3);
            for (int i = 0; i < 14; i++)
            {
                float x = -0.085f + i * 0.013f;
                float len = 1.05f + (float)rnd.NextDouble() * 0.25f;
                Box("Long Hair " + i, torso, new Vector3(x, 0.66f - len / 2f, -0.075f - (float)rnd.NextDouble() * 0.02f), new Vector3(0.016f, len, 0.012f), hair,
                    new Vector3(-6f + (float)rnd.NextDouble() * 4f, 0, -8f + (float)rnd.NextDouble() * 16f));
            }

            // frilled headband, and a burial veil falling down her back
            Box("Headband", head, new Vector3(0, 0.215f, 0.0f), new Vector3(0.19f, 0.03f, 0.1f), lace, new Vector3(-20, 0, 0));
            for (int i = 0; i < 7; i++)
                Prim(PrimitiveType.Sphere, "Headband Frill " + i, head, new Vector3(-0.09f + i * 0.03f, 0.235f, 0.03f), new Vector3(0.035f, 0.025f, 0.02f), i % 2 == 0 ? lace : pink);
            Box("Veil", torso, new Vector3(0, 0.38f, -0.1f), new Vector3(0.3f, 0.95f, 0.006f), lace, new Vector3(6, 0, 0));

            // ---- arms: too long (the hands hang past the knees), extra-wide elbows, long fingers, black tips
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = Group(s < 0 ? "Arm L" : "Arm R", torso, new Vector3(0.125f * s, 0.35f, 0));
                arm.localEulerAngles = s > 0 ? new Vector3(-28f, 0, 6f) : new Vector3(-6f, 0, -5f);  // the right one is reaching for you
                Prim(PrimitiveType.Sphere, "Puff Sleeve", arm, new Vector3(0, -0.02f, 0), new Vector3(0.1f, 0.08f, 0.1f), lace);
                Prim(PrimitiveType.Cylinder, "Upper Arm", arm, new Vector3(0, -0.22f, 0), new Vector3(0.032f, 0.2f, 0.032f), skin);
                Prim(PrimitiveType.Sphere, "Elbow", arm, new Vector3(0, -0.43f, 0), Vector3.one * 0.05f, bruise);
                Prim(PrimitiveType.Cylinder, "Forearm", arm, new Vector3(0, -0.64f, 0), new Vector3(0.028f, 0.21f, 0.028f), skin);
                Prim(PrimitiveType.Sphere, "Wrist", arm, new Vector3(0, -0.86f, 0), Vector3.one * 0.038f, bruise);
                Box("Hand", arm, new Vector3(0, -0.91f, 0), new Vector3(0.055f, 0.07f, 0.018f), skin);
                for (int f = 0; f < 4; f++)
                {
                    float fx = -0.021f + f * 0.014f;
                    Prim(PrimitiveType.Cylinder, "Finger " + f, arm, new Vector3(fx, -1.02f, 0.004f * f), new Vector3(0.008f, 0.075f, 0.008f), skin, new Vector3(6f * f, 0, 0));
                    Prim(PrimitiveType.Sphere, "Fingertip " + f, arm, new Vector3(fx, -1.1f, 0.009f * f), Vector3.one * 0.011f, black);
                }
                if (s > 0)
                {
                    // hospital bracelet
                    Prim(PrimitiveType.Cylinder, "Hospital Bracelet", arm, new Vector3(0, -0.83f, 0), new Vector3(0.05f, 0.012f, 0.05f), Mat("Bracelet", null, new Color(0.96f, 0.96f, 0.97f), Vector2.one, null, 0.5f));
                    Box("Bracelet Label", arm, new Vector3(0, -0.83f, 0.024f), new Vector3(0.03f, 0.018f, 0.004f), pink);
                }
            }

            // ---- the feeding tube: in the nose, taped on the cheek, down over the collar, trailing on the floor behind her
            var tubeGo = new GameObject("Feeding Tube");
            tubeGo.transform.SetParent(root.transform, false);
            var lr = tubeGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.007f;
            lr.numCornerVertices = 3;
            lr.sharedMaterial = Mat("Feeding Tube", null, new Color(0.95f, 0.88f, 0.45f), Vector2.one, null, 0.7f);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.positionCount = 2;

            fig.head = head;
            fig.tube = lr;
            fig.nose = nose;
            fig.cheek = cheek;
            fig.collar = collar;

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _bodyLayer;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            root.SetActive(false);
            return root;
        }

        // ------------------------------------------------------------------ shared helpers (same as the kitchen's)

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


        static ReflectionBody Body(Transform props)
        {
            var root = new GameObject("Her (reflections only)");
            root.transform.SetParent(props, false);
            var b = root.AddComponent<ReflectionBody>();

            if (HasModel("me_meshy"))
            {
                // her: generated in Meshy from her photos, rigged there, slippers checked in Blender
                var shapeT = Group("Shape", root.transform, Vector3.zero);
                var body = Prop("me_meshy", shapeT, Vector3.zero, 180f, 1f, false);
                var bones = body.GetComponentsInChildren<Transform>(true);
                Transform Bn(string n) => bones.FirstOrDefault(t => t.name == n || t.name.EndsWith(":" + n) || t.name.EndsWith(n));
                var hb = Bn("mixamorig:Head"); var fb = Bn("headfront"); var hp = Bn("mixamorig:Hips");
                if (hb && hp)
                {
                    Vector3 upv = shapeT.InverseTransformDirection(hb.position - hp.position);
                    body.transform.localRotation = Quaternion.FromToRotation(upv.normalized, Vector3.up) * body.transform.localRotation;
                }
                if (hb && fb)
                {
                    Vector3 f = shapeT.InverseTransformDirection(fb.position - hb.position); f.y = 0;
                    if (f.sqrMagnitude > 1e-6f)
                        body.transform.localRotation = Quaternion.FromToRotation(f.normalized, Vector3.forward) * body.transform.localRotation;
                }
                float low = bones.Min(t => shapeT.InverseTransformPoint(t.position).y);
                body.transform.localPosition -= new Vector3(0, low - 0.05f, 0);     // toe bones sit ~5 cm above the sole
                if (hp)
                {
                    var hpp = shapeT.InverseTransformPoint(hp.position);
                    body.transform.localPosition -= new Vector3(hpp.x, 0, hpp.z);
                }
                var mpath = Root + "/Textures/Bathroom/me_normal.png";
                if (AssetImporter.GetAtPath(mpath) is TextureImporter mti && mti.textureType != TextureImporterType.NormalMap)
                { mti.textureType = TextureImporterType.NormalMap; mti.SaveAndReimport(); }
                var meMat = Mat("Me", "me_albedo", Color.white, Vector2.one, null, 0.3f);
                var mn = AssetDatabase.LoadAssetAtPath<Texture2D>(mpath);
                if (mn) { meMat.SetTexture("_BumpMap", mn); meMat.SetFloat("_BumpScale", 1f); meMat.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(meMat); }
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.StartsWith("Lips Blood"))
                    {
                        // blood on her lips after she spits, dripping from the corner of her mouth. hidden until then.
                        r.sharedMaterial = Mat("Lips Blood", "lips_blood", Color.white, Vector2.one, null, 0.6f, clip: true);
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        if (r is SkinnedMeshRenderer ls) ls.updateWhenOffscreen = true;
                        r.gameObject.SetActive(false);
                        continue;
                    }
                    r.sharedMaterial = meMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                }
                // play her idle on a loop (breathing, arms relaxed)
                var idleClip = AssetDatabase.LoadAllAssetsAtPath(ModelDir + "me_meshy.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
                if (idleClip)
                {
                    var an = body.GetComponent<Animation>(); if (!an) an = body.AddComponent<Animation>();
                    idleClip.wrapMode = WrapMode.Loop;
                    an.AddClip(idleClip, idleClip.name);
                    an.clip = idleClip; an.playAutomatically = true; an.wrapMode = WrapMode.Loop;
                    an.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                b.shape = shapeT; b.head = null; b.legs = null; b.eatingArm = null;
                b.eyeHeight = 1.58f;
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _bodyLayer;
                return b;
            }
            var shape = Group("Shape", root.transform, Vector3.zero);
            var hoodie = Mat("Her Hoodie", "fabric_pink_knit", new Color(0.85f, 0.78f, 0.82f), Vector2.one);
            var shorts = Mat("Her Shorts", "fabric_white", new Color(0.6f, 0.6f, 0.68f), Vector2.one);
            var skin = Mat("Her Skin", null, new Color(0.46f, 0.3f, 0.22f), Vector2.one, null, 0.35f);
            var hair = Mat("Her Hair", null, new Color(0.03f, 0.025f, 0.03f), Vector2.one, null, 0.5f);

            var legs = Group("Legs", shape, new Vector3(0, 0.92f, 0));
            Prim(PrimitiveType.Capsule, "Leg L", legs, new Vector3(-0.09f, -0.46f, 0), new Vector3(0.13f, 0.46f, 0.13f), skin);
            Prim(PrimitiveType.Capsule, "Leg R", legs, new Vector3(0.09f, -0.46f, 0), new Vector3(0.13f, 0.46f, 0.13f), skin);
            Box("Shorts", shape, new Vector3(0, 0.9f, 0), new Vector3(0.34f, 0.18f, 0.22f), shorts);
            Box("Hoodie", shape, new Vector3(0, 1.2f, 0), new Vector3(0.42f, 0.5f, 0.26f), hoodie);
            Prim(PrimitiveType.Sphere, "Hood", shape, new Vector3(0, 1.42f, 0.08f), new Vector3(0.3f, 0.12f, 0.16f), hoodie);
            var head = Group("Head", shape, new Vector3(0, 1.47f, 0));
            Prim(PrimitiveType.Sphere, "Face", head, new Vector3(0, 0.13f, 0), new Vector3(0.19f, 0.24f, 0.2f), skin);    // no face on it
            Prim(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.16f, 0.03f), new Vector3(0.21f, 0.25f, 0.2f), hair);
            Box("Hair Down", head, new Vector3(0, -0.12f, 0.07f), new Vector3(0.22f, 0.5f, 0.06f), hair);
            Prim(PrimitiveType.Capsule, "Arm L", shape, new Vector3(-0.25f, 1.14f, 0), new Vector3(0.1f, 0.28f, 0.1f), hoodie);
            var arm = Group("Arm R", shape, new Vector3(0.25f, 1.4f, 0));
            Prim(PrimitiveType.Capsule, "Arm", arm, new Vector3(0, -0.26f, 0), new Vector3(0.1f, 0.28f, 0.1f), hoodie);
            Prim(PrimitiveType.Sphere, "Hand", arm, new Vector3(0, -0.53f, 0), Vector3.one * 0.08f, skin);
            b.shape = shape; b.head = head; b.legs = legs; b.eatingArm = arm;

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = _bodyLayer;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            return b;
        }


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


        static void ImportProps()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Models/Bathroom" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                bool anim = path.EndsWith("me_meshy.fbx") || path.EndsWith("me_drained.fbx");      // her idle (breathing, relaxed hands) comes in with the model
                if (anim)
                {
                    var clips = mi.defaultClipAnimations;
                    bool loops = clips.Length > 0 && clips[0].loopTime;
                    if (mi.materialImportMode == ModelImporterMaterialImportMode.None && mi.importAnimation && mi.animationType == ModelImporterAnimationType.Legacy && loops && Mathf.Approximately(mi.globalScale, 1f)) continue;
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.importAnimation = true;
                    mi.animationType = ModelImporterAnimationType.Legacy;
                    mi.globalScale = 1f;
                    foreach (var c in clips) { c.loopTime = true; c.wrapMode = WrapMode.Loop; }
                    mi.clipAnimations = clips;
                    mi.SaveAndReimport();
                    continue;
                }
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
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Bathroom/" + file)
                    ?? AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Kitchen/" + file)
                    ?? AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + file);
            if (!c) Debug.LogWarning("[My Ana] Missing audio: " + file);
            return c;
        }

        static Texture2D Tex(string name)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Bathroom/" + name + ".png")
                    ?? AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Kitchen/" + name + ".png")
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
