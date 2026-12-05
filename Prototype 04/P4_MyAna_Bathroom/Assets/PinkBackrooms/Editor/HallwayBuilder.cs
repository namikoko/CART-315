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
    /// Upstairs, after the kitchen: the hallway of the house, turning into a hospital, with her pink heart door at the end.
    public static partial class BathroomBuilder
    {
        const string HallPath = Root + "/Scenes/Hallway.unity";
        const float HW = 2.0f, HH = 2.6f, Seg = 5f;
        const int Segs = 8;
        static List<Transform> _girlSpots = new List<Transform>();
        static List<GameObject> _girlShapes = new List<GameObject>();
        static Transform _wardDoor;

        public static void BuildHallwayOld()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            LookSetup.ImportTextures();
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Root + "/Scenes");
            AssetDatabase.Refresh();
            _mats = new Dictionary<string, Material>();
            _bodyLayer = EnsureLayer(BodyLayerName);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var volume = Environment(LookSetup.CreateOrUpdateProfile());
            RenderSettings.fogDensity = 0.07f;
            RenderSettings.ambientLight = new Color(0.12f, 0.08f, 0.1f);

            var hud = BuildHUD();
            var player = Player(hud, out var interactor, out var cam);
            player.position = new Vector3(0, 0.05f, 0.5f);
            player.rotation = Quaternion.identity;
            var ctrl = player.GetComponent<FPController>();
            var so = new SerializedObject(ctrl);
            var sp = so.FindProperty("_movementSpeed"); if (sp != null) sp.floatValue = 3.4f;
            so.ApplyModifiedPropertiesWithoutUndo();

            _girlSpots.Clear(); _girlShapes.Clear(); _wardDoor = null;
            var hall = new GameObject("Hallway").transform;
            float endZ = Segs * Seg;

            // ---- materials
            var paper = Mat("Hall Wallpaper", "wallpaper_floral", new Color(1f, 0.82f, 0.88f), new Vector2(Seg / 1.2f, 1.6f));
            var wood = Mat("Hall Floor", "floor_wood", new Color(0.95f, 0.8f, 0.82f), new Vector2(1.5f, Seg / 1.2f), null, 0.3f);
            var ceil = Mat("Hall Ceiling", "ceiling", new Color(1f, 0.9f, 0.92f), new Vector2(1, 2));
            var trim = Mat("Hall Trim", "paint_white", new Color(0.98f, 0.9f, 0.93f), Vector2.one, null, 0.4f);
            var tile = Mat("Ward Tile", "b_wall", new Color(1f, 0.8f, 0.88f), new Vector2(Seg / 0.3f, HH / 0.3f), null, 0.6f);
            var tileLow = Mat("Ward Tile Pink", null, new Color(0.93f, 0.72f, 0.78f), Vector2.one, null, 0.5f);
            var lino = Mat("Ward Lino", null, new Color(0.9f, 0.7f, 0.78f), Vector2.one, null, 0.7f);
            var panel = Mat("Ward Ceiling", null, new Color(1f, 0.88f, 0.92f), Vector2.one);
            var tubeOn = Mat("Fluorescent", null, Color.white, Vector2.one, new Color(0.9f, 1f, 0.95f) * 2.5f);
            var steel = Mat("Steel", null, new Color(0.7f, 0.72f, 0.74f), Vector2.one, null, 0.8f, metallic: 0.8f);
            var sheet = Mat("Bed Sheet", "fabric_white", new Color(0.95f, 0.96f, 0.97f), Vector2.one, null, 0.1f);
            var curtain = Mat("Ward Curtain", null, new Color(0.95f, 0.75f, 0.82f), Vector2.one, null, 0.1f, doubleSided: true);
            var black = Mat("Black", null, Color.black, Vector2.one);
            var frame = Mat("Photo Frame", null, new Color(0.95f, 0.85f, 0.88f), Vector2.one, null, 0.6f);
            var photo = Mat("Hall Photo", "photo", Color.white, Vector2.one, new Color(0.3f, 0.25f, 0.27f));

            // ---- landing behind you: the top of the stairs, dark
            var land = Group("Landing", hall, Vector3.zero);
            Box("Landing Floor", land, new Vector3(0, -0.05f, -3.5f), new Vector3(HW, 0.1f, 7f), wood, collider: true);
            Box("Landing W", land, new Vector3(-HW / 2 - 0.05f, HH / 2, -3.5f), new Vector3(0.1f, HH, 7f), paper, collider: true);
            Box("Landing E", land, new Vector3(HW / 2 + 0.05f, HH / 2, -3.5f), new Vector3(0.1f, HH, 7f), paper, collider: true);
            Box("Landing Ceiling", land, new Vector3(0, HH + 0.05f, -3.5f), new Vector3(HW, 0.1f, 7f), ceil);
            Box("Landing End", land, new Vector3(0, HH / 2, -7.05f), new Vector3(HW, HH, 0.1f), black, collider: true);
            var pushGo = new GameObject("Push Wall");
            pushGo.transform.SetParent(hall, false);
            pushGo.transform.position = new Vector3(0, HH / 2, -0.4f);
            pushGo.AddComponent<BoxCollider>().size = new Vector3(HW, HH, 0.2f);

            var house = new List<GameObject>();
            var hosp = new List<GameObject>();
            var buzz = Clip("fan_hum.wav");
            for (int i = 0; i < Segs; i++)
            {
                float z0 = i * Seg, zc = z0 + Seg / 2;
                var s = Group("Segment " + i, hall, Vector3.zero);
                // the floor and the walls' colliders are shared, so swapping looks never changes where you can walk
                var solid = Group("Solid", s, Vector3.zero);
                AddBoxCollider(solid, new Vector3(0, -0.05f, zc), new Vector3(HW, 0.1f, Seg));
                AddBoxCollider(solid, new Vector3(-HW / 2 - 0.05f, HH / 2, zc), new Vector3(0.1f, HH, Seg));
                if (i != 5) AddBoxCollider(solid, new Vector3(HW / 2 + 0.05f, HH / 2, zc), new Vector3(0.1f, HH, Seg));
                else
                {
                    // the ward doors are open on the right
                    AddBoxCollider(solid, new Vector3(HW / 2 + 0.05f, HH / 2, z0 + 0.9f), new Vector3(0.1f, HH, 1.8f));
                    AddBoxCollider(solid, new Vector3(HW / 2 + 0.05f, HH / 2, z0 + Seg - 1.2f), new Vector3(0.1f, HH, 2.4f));
                }

                // house
                var h = Group("House", s, Vector3.zero);
                Box("Floor", h, new Vector3(0, -0.05f, zc), new Vector3(HW, 0.1f, Seg), wood);
                Box("Wall W", h, new Vector3(-HW / 2 - 0.05f, HH / 2, zc), new Vector3(0.1f, HH, Seg), paper);
                Box("Wall E", h, new Vector3(HW / 2 + 0.05f, HH / 2, zc), new Vector3(0.1f, HH, Seg), paper);
                Box("Ceiling", h, new Vector3(0, HH + 0.05f, zc), new Vector3(HW, 0.1f, Seg), ceil);
                Box("Skirting W", h, new Vector3(-HW / 2 + 0.01f, 0.06f, zc), new Vector3(0.03f, 0.12f, Seg), trim);
                Box("Skirting E", h, new Vector3(HW / 2 - 0.01f, 0.06f, zc), new Vector3(0.03f, 0.12f, Seg), trim);
                float side = i % 2 == 0 ? -1 : 1;
                Box("Frame", h, new Vector3(side * (HW / 2 - 0.02f), 1.55f, zc), new Vector3(0.03f, 0.42f, 0.34f), frame);
                Box("Photo", h, new Vector3(side * (HW / 2 - 0.04f), 1.55f, zc), new Vector3(0.01f, 0.34f, 0.26f), photo);
                Point(h, "Lamp", new Vector3(0, HH - 0.3f, zc), new Color(1f, 0.6f, 0.75f), 0.9f, 5f, false);
                Prim(PrimitiveType.Sphere, "Lamp Shade", h, new Vector3(0, HH - 0.12f, zc), new Vector3(0.3f, 0.18f, 0.3f), Mat("Lamp Shade", null, new Color(1f, 0.8f, 0.88f), Vector2.one, new Color(1f, 0.6f, 0.75f) * 1.2f), castShadows: false);
                house.Add(h.gameObject);

                // hospital
                var w = Group("Hospital", s, Vector3.zero);
                Box("Floor", w, new Vector3(0, -0.05f, zc), new Vector3(HW, 0.1f, Seg), lino);
                Box("Wall W", w, new Vector3(-HW / 2 - 0.05f, HH / 2, zc), new Vector3(0.1f, HH, Seg), tile);
                if (i != 5) Box("Wall E", w, new Vector3(HW / 2 + 0.05f, HH / 2, zc), new Vector3(0.1f, HH, Seg), tile);
                Box("Dado W", w, new Vector3(-HW / 2 + 0.005f, 0.5f, zc), new Vector3(0.02f, 1.0f, Seg), tileLow);
                if (i != 5) Box("Dado E", w, new Vector3(HW / 2 - 0.005f, 0.5f, zc), new Vector3(0.02f, 1.0f, Seg), tileLow);
                Box("Rail W", w, new Vector3(-HW / 2 + 0.05f, 0.9f, zc), new Vector3(0.04f, 0.04f, Seg), steel);
                Box("Ceiling", w, new Vector3(0, HH + 0.05f, zc), new Vector3(HW, 0.1f, Seg), panel);
                var tube = Box("Fluorescent Tube", w, new Vector3(0, HH - 0.02f, zc), new Vector3(0.18f, 0.03f, 1.3f), tubeOn, castShadows: false);
                var fl = Point(w, "Fluorescent", new Vector3(0, HH - 0.25f, zc), new Color(1f, 0.85f, 0.92f), 1.3f, 5.5f, false);
                var f = fl.gameObject.AddComponent<FlickerLight>();
                f.lights = new[] { fl }; f.bulbs = new[] { tube.GetComponent<Renderer>() };
                f.bulbColor = new Color(0.9f, 1f, 0.95f) * 2.5f;
                f.mode = i % 3 == 1 ? FlickerLight.Mode.Dying : FlickerLight.Mode.Flicker;
                if (buzz && i % 2 == 0)
                {
                    var a = new GameObject("Buzz").AddComponent<AudioSource>();
                    a.transform.SetParent(w, false); a.transform.position = new Vector3(0, HH - 0.2f, zc);
                    a.clip = buzz; a.loop = true; a.playOnAwake = true; a.volume = 0.35f; a.spatialBlend = 1f; a.maxDistance = 6f; a.rolloffMode = AudioRolloffMode.Linear;
                }
                if (i % 3 == 0) Cart(w, new Vector3(-HW / 2 + 0.32f, 0, zc + 1.2f), steel);
                if (i == 4) Gurney(w, new Vector3(HW / 2 - 0.4f, 0, zc - 0.5f), steel, sheet);
                if (i == 5) Ward(w, new Vector3(HW / 2, 0, z0), tile, lino, panel, steel, sheet, curtain, tubeOn);
                hosp.Add(w.gameObject);
            }

            // ---- her door
            var end = Group("Her Door", hall, new Vector3(0, 0, endZ));
            var heart = Mat("Heart", null, new Color(1f, 0.25f, 0.5f), Vector2.one, new Color(1f, 0.2f, 0.45f) * 1.2f, 0.7f);
            var pinkWall = Mat("Door Wall", "wallpaper_floral", new Color(1f, 0.78f, 0.88f), new Vector2(1.5f, 1.6f));
            // the wall around her door, with the doorway in it
            Box("End Wall L", end, new Vector3(-0.725f, HH / 2, 0.05f), new Vector3(0.55f, HH, 0.1f), pinkWall, collider: true);
            Box("End Wall R", end, new Vector3(0.725f, HH / 2, 0.05f), new Vector3(0.55f, HH, 0.1f), pinkWall, collider: true);
            Box("End Wall Top", end, new Vector3(0, 2.05f + (HH - 2.05f) / 2, 0.05f), new Vector3(0.9f, HH - 2.05f, 0.1f), pinkWall, collider: true);
            // through the doorway: dark, with her room's pink glow
            Box("Beyond Door", end, new Vector3(0, HH / 2, 0.9f), new Vector3(HW, HH, 0.1f), black);
            Point(end, "Her Room Glow", new Vector3(0, 1.2f, endZ + 0.5f), new Color(1f, 0.5f, 0.75f), 1.2f, 2.5f, false);
            var doorPink = Mat("Heart Door", null, new Color(1f, 0.6f, 0.78f), Vector2.one, new Color(0.35f, 0.08f, 0.18f), 0.6f);
            var hinge = Group("Hinge", end, new Vector3(-0.45f, 0, -0.02f));
            Box("Door", hinge, new Vector3(0.45f, 1.0f, 0), new Vector3(0.9f, 2.0f, 0.05f), doorPink, collider: true);
            // the heart
            Prim(PrimitiveType.Cylinder, "Heart L", hinge, new Vector3(0.45f - 0.085f, 1.38f, -0.035f), new Vector3(0.2f, 0.01f, 0.2f), heart, new Vector3(90, 0, 0), castShadows: false);
            Prim(PrimitiveType.Cylinder, "Heart R", hinge, new Vector3(0.45f + 0.085f, 1.38f, -0.035f), new Vector3(0.2f, 0.01f, 0.2f), heart, new Vector3(90, 0, 0), castShadows: false);
            Box("Heart Point", hinge, new Vector3(0.45f, 1.3f, -0.034f), new Vector3(0.2f, 0.2f, 0.02f), heart, new Vector3(0, 0, 45), castShadows: false);
            Prim(PrimitiveType.Sphere, "Knob", hinge, new Vector3(0.8f, 1.0f, -0.05f), Vector3.one * 0.06f, Mat("Knob", null, new Color(1f, 0.85f, 0.6f), Vector2.one, null, 0.9f, metallic: 0.8f), castShadows: false);
            Box("Door Frame Top", end, new Vector3(0, 2.05f, -0.03f), new Vector3(1.04f, 0.08f, 0.06f), trim);
            Box("Door Frame L", end, new Vector3(-0.5f, 1.0f, -0.03f), new Vector3(0.06f, 2.06f, 0.06f), trim);
            Box("Door Frame R", end, new Vector3(0.5f, 1.0f, -0.03f), new Vector3(0.06f, 2.06f, 0.06f), trim);
            // fairy lights around the frame
            var fairy = Mat("Fairy Light", null, Color.white, Vector2.one, new Color(1f, 0.75f, 0.85f) * 3f);
            for (int k = 0; k < 22; k++)
            {
                float t = k / 21f;
                Vector3 p = t < 0.35f ? new Vector3(-0.56f, Mathf.Lerp(0.3f, 2.12f, t / 0.35f), -0.06f)
                          : t < 0.65f ? new Vector3(Mathf.Lerp(-0.56f, 0.56f, (t - 0.35f) / 0.3f), 2.14f - Mathf.Sin((t - 0.35f) / 0.3f * Mathf.PI) * 0.06f, -0.06f)
                          : new Vector3(0.56f, Mathf.Lerp(2.12f, 0.3f, (t - 0.65f) / 0.35f), -0.06f);
                Prim(PrimitiveType.Sphere, "Fairy", end, p, Vector3.one * 0.03f, fairy, castShadows: false);
            }
            var doorLight = Point(end, "Door Light", new Vector3(0, 1.6f, endZ - 0.8f), new Color(1f, 0.45f, 0.7f), 1.2f, 6f, false);

            // ---- director
            var dirGo = new GameObject("Hallway Director");
            var dir = dirGo.AddComponent<HallwayDirector>();
            dir.hud = hud;
            dir.player = player;
            dir.house = house.ToArray();
            dir.hospital = hosp.ToArray();
            dir.houseSegments = 3;
            dir.pushWall = pushGo.transform;
            dir.endZ = endZ;
            dir.doorHinge = hinge;
            dir.doorLight = doorLight;
            dir.anaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AnaChaserPrefab);
            AudioClip A(string f) => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Bathroom/" + f);
            dir.chaseMusic = A("chase_loop.wav");
            dir.slam = Clip("thud.wav");
            dir.hit = Clip("thud.wav");
            dir.doorOpen = A("door_creak.wav");
            dir.scream = A("scare.wav");
            dir.sting = A("scare_sting.wav");
            // the girls nearest the door get up first
            var order = Enumerable.Range(0, _girlSpots.Count).OrderBy(k => Vector3.Distance(_girlSpots[k].position, _wardDoor ? _wardDoor.position : Vector3.zero)).ToArray();
            dir.girlSpots = order.Select(k => _girlSpots[k]).ToArray();
            dir.girlShapes = order.Select(k => _girlShapes[k]).ToArray();
            dir.wardDoor = _wardDoor;
            dir.heartbeat = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/heartbeat.wav");
            dir.earRing = A("ear_ring.wav");
            dir.grab = A("grab.wav");
            dir.breath = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/Kitchen/breath_heavy.wav");
            dir.herStep = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/step_wood_03.wav");
            dir.whispers = new[] { A("whisper_0.wav"), A("whisper_1.wav"), A("whisper_2.wav"), A("whisper_3.wav") }.Where(c => c).ToArray();

            EditorSceneManager.SaveScene(scene, HallPath);
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[My Ana] Hallway built: " + HallPath);
        }

        public const string DrainedPrefab = Root + "/Prefabs/MeDrained.prefab";

        /// You, at the end: drained, in a hospital gown, the feeding tube taped to your face, the bracelet that says Ana.
        public static GameObject BuildDrainedPrefab()
        {
            if (_mats == null) _mats = new Dictionary<string, Material>();
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Root + "/Prefabs");
            ImportProps();
            if (!HasModel("me_drained")) { Debug.LogWarning("[My Ana] me_drained.fbx missing"); return null; }
            var root = new GameObject("You (drained)");
            var body = Prop("me_drained", root.transform, Vector3.zero, 180f, 1f, false);
            var bones = body.GetComponentsInChildren<Transform>(true);
            Transform Bn(string n) => bones.FirstOrDefault(t => t.name == n || t.name.EndsWith(":" + n) || t.name.EndsWith(n));
            var hb = Bn("mixamorig:Head"); var fb = Bn("headfront"); var hp = Bn("mixamorig:Hips");
            if (hb && hp)
            {
                Vector3 upv = root.transform.InverseTransformDirection(hb.position - hp.position);
                body.transform.localRotation = Quaternion.FromToRotation(upv.normalized, Vector3.up) * body.transform.localRotation;
            }
            if (hb && fb)
            {
                Vector3 f = root.transform.InverseTransformDirection(fb.position - hb.position); f.y = 0;
                if (f.sqrMagnitude > 1e-6f) body.transform.localRotation = Quaternion.FromToRotation(f.normalized, Vector3.forward) * body.transform.localRotation;
            }
            float low = bones.Min(t => root.transform.InverseTransformPoint(t.position).y);
            body.transform.localPosition -= new Vector3(0, low - 0.05f, 0);
            if (hp) { var hpp = root.transform.InverseTransformPoint(hp.position); body.transform.localPosition -= new Vector3(hpp.x, 0, hpp.z); }
            var skin = Mat("Me Drained", "me_drained", Color.white, Vector2.one, null, 0.2f);
            var mn = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Bathroom/me_normal.png");
            if (mn) { skin.SetTexture("_BumpMap", mn); skin.SetFloat("_BumpScale", 1f); skin.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(skin); }
            var gown = Mat("Hospital Gown", "gown", Color.white, new Vector2(1, 1), null, 0.1f, doubleSided: true);
            var tube = Mat("Feeding Tube", null, new Color(0.91f, 0.87f, 0.65f), Vector2.one, null, 0.7f);
            var tape = Mat("Tube Tape", null, new Color(0.93f, 0.89f, 0.82f), Vector2.one, null, 0.3f);
            var band = Mat("Wristband Ana", "band_ana", Color.white, Vector2.one, null, 0.5f, doubleSided: true);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = r.name.StartsWith("Gown") ? gown : r.name.StartsWith("Feeding Tube") ? tube : r.name.StartsWith("Tube Tape") ? tape : r.name.StartsWith("Wristband") ? band : skin;
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            var idle = AssetDatabase.LoadAllAssetsAtPath(ModelDir + "me_drained.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
            if (idle)
            {
                var an = body.GetComponent<Animation>(); if (!an) an = body.AddComponent<Animation>();
                idle.wrapMode = WrapMode.Loop;
                an.AddClip(idle, idle.name); an.clip = idle; an.playAutomatically = true; an.wrapMode = WrapMode.Loop;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, DrainedPrefab);
            Object.DestroyImmediate(root);
            return prefab;
        }

        public static void SetAllBuildScenes() => SetBuildScenes();

        static void AddBoxCollider(Transform parent, Vector3 centre, Vector3 size)
        {
            var go = new GameObject("Wall Collider");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void Cart(Transform parent, Vector3 at, Material steel)
        {
            var g = Group("Cart", parent, at);
            Box("Top", g, new Vector3(0, 0.85f, 0), new Vector3(0.5f, 0.03f, 0.8f), steel);
            Box("Shelf", g, new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.03f, 0.8f), steel);
            foreach (var (x, z) in new[] { (-0.23f, -0.38f), (0.23f, -0.38f), (-0.23f, 0.38f), (0.23f, 0.38f) })
            {
                Box("Leg", g, new Vector3(x, 0.44f, z), new Vector3(0.025f, 0.86f, 0.025f), steel);
                Prim(PrimitiveType.Sphere, "Wheel", g, new Vector3(x, 0.03f, z), Vector3.one * 0.06f, steel, castShadows: false);
            }
            Prim(PrimitiveType.Cylinder, "Tray", g, new Vector3(0.05f, 0.88f, 0.1f), new Vector3(0.22f, 0.01f, 0.22f), steel);
            Prim(PrimitiveType.Cylinder, "Bottle", g, new Vector3(-0.12f, 0.95f, -0.2f), new Vector3(0.06f, 0.08f, 0.06f), Mat("Feed Bottle", null, new Color(0.95f, 0.92f, 0.82f), Vector2.one, null, 0.6f));
            AddBoxCollider(g, new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.9f, 0.8f));
        }

        static void Gurney(Transform parent, Vector3 at, Material steel, Material sheet)
        {
            var g = Group("Gurney", parent, at);
            Box("Bed", g, new Vector3(0, 0.75f, 0), new Vector3(0.6f, 0.12f, 1.9f), sheet);
            Box("Frame", g, new Vector3(0, 0.66f, 0), new Vector3(0.62f, 0.05f, 1.92f), steel);
            Box("Pillow", g, new Vector3(0, 0.86f, 0.75f), new Vector3(0.45f, 0.1f, 0.3f), sheet);
            foreach (var z in new[] { -0.85f, 0.85f }) Box("Post", g, new Vector3(0, 0.33f, z), new Vector3(0.05f, 0.66f, 0.05f), steel);
            Prim(PrimitiveType.Cylinder, "Drip Pole", g, new Vector3(0.28f, 1.1f, 0.9f), new Vector3(0.025f, 1.1f, 0.025f), steel);
            Box("Drip Bag", g, new Vector3(0.28f, 1.95f, 0.9f), new Vector3(0.12f, 0.18f, 0.04f), Mat("Drip Bag", null, new Color(0.95f, 0.95f, 0.85f), Vector2.one, null, 0.8f), castShadows: false);
            AddBoxCollider(g, new Vector3(0, 0.45f, 0), new Vector3(0.62f, 0.9f, 1.92f));
        }

        /// Double doors held open on the right, and a room of beds behind them. Somebody's waiting for each one.
        static void Ward(Transform parent, Vector3 at, Material tile, Material lino, Material panel, Material steel, Material sheet, Material curtain, Material tubeOn)
        {
            var g = Group("Ward", parent, at);
            const float RW = 5f, RD = 5f;
            // the corridor wall either side of the doorway
            Box("Wall E A", g, new Vector3(0.05f, HH / 2, 0.9f), new Vector3(0.1f, HH, 1.8f), tile);
            Box("Wall E B", g, new Vector3(0.05f, HH / 2, Seg - 1.2f), new Vector3(0.1f, HH, 2.4f), tile);
            Box("Over Door", g, new Vector3(0.05f, 2.35f, 2.2f), new Vector3(0.1f, 0.5f, 0.8f), tile);
            // the doors, swung in
            var doorMat = Mat("Ward Door", null, new Color(0.93f, 0.78f, 0.84f), Vector2.one, null, 0.4f);
            var glass = Mat("Ward Window", null, new Color(0.1f, 0.12f, 0.12f), Vector2.one, null, 0.9f);
            foreach (var (z, yaw) in new[] { (1.8f, 80f), (2.6f, -80f) })
            {
                var hg = Group("Ward Door Hinge", g, new Vector3(0.1f, 0, z));
                hg.localEulerAngles = new Vector3(0, yaw, 0);
                float dz = yaw > 0 ? 0.2f : -0.2f;
                Box("Leaf", hg, new Vector3(0, 1.05f, dz), new Vector3(0.04f, 2.1f, 0.4f), doorMat);
                Box("Window", hg, new Vector3(-0.025f, 1.5f, dz), new Vector3(0.01f, 0.3f, 0.18f), glass);
            }
            // the room
            Box("Ward Floor", g, new Vector3(RW / 2 + 0.1f, -0.05f, 2.2f), new Vector3(RW, 0.1f, RD), lino, collider: true);
            Box("Ward Ceiling", g, new Vector3(RW / 2 + 0.1f, HH + 0.05f, 2.2f), new Vector3(RW, 0.1f, RD), panel);
            Box("Ward Back", g, new Vector3(RW + 0.15f, HH / 2, 2.2f), new Vector3(0.1f, HH, RD), tile, collider: true);
            Box("Ward N", g, new Vector3(RW / 2 + 0.1f, HH / 2, 2.2f + RD / 2 + 0.05f), new Vector3(RW, HH, 0.1f), tile, collider: true);
            Box("Ward S", g, new Vector3(RW / 2 + 0.1f, HH / 2, 2.2f - RD / 2 - 0.05f), new Vector3(RW, HH, 0.1f), tile, collider: true);
            for (int b = 0; b < 4; b++)
            {
                float x = 1.2f + b * 1.1f;
                foreach (var side in new[] { -1f, 1f })
                {
                    var bed = Group("Bed", g, new Vector3(x, 0, 2.2f + side * 1.55f));
                    bed.localEulerAngles = new Vector3(0, side > 0 ? 180 : 0, 0);
                    Box("Mattress", bed, new Vector3(0, 0.6f, 0), new Vector3(0.85f, 0.14f, 1.9f), sheet);
                    Box("Frame", bed, new Vector3(0, 0.5f, 0), new Vector3(0.88f, 0.06f, 1.95f), steel);
                    Box("Head", bed, new Vector3(0, 0.8f, -0.97f), new Vector3(0.88f, 0.6f, 0.04f), steel);
                    Box("Pillow", bed, new Vector3(0, 0.72f, -0.75f), new Vector3(0.55f, 0.1f, 0.3f), sheet);
                    // the shape of somebody under the sheet, on some of them
                    if ((b + (side > 0 ? 1 : 0)) % 2 == 0)
                    {
                        var shape = Prim(PrimitiveType.Capsule, "Somebody", bed, new Vector3(0, 0.7f, 0.05f), new Vector3(0.32f, 0.75f, 0.2f), sheet, new Vector3(90, 0, 0), castShadows: false);
                        // one of her, lying here. she gets up when you go past.
                        var spot = Group("Girl Spot", bed, new Vector3(0, 0.69f, 0.85f));
                        _girlSpots.Add(spot); _girlShapes.Add(shape);
                    }
                    Box("Curtain", bed, new Vector3(0.5f, 1.3f, 0), new Vector3(0.01f, 1.9f, 2.0f), curtain, castShadows: false);
                }
            }
            _wardDoor = Group("Ward Doorway", g, new Vector3(-0.4f, 0, 2.2f));
            var tube = Box("Ward Tube", g, new Vector3(RW / 2 + 0.1f, HH - 0.02f, 2.2f), new Vector3(0.18f, 0.03f, 1.6f), tubeOn, castShadows: false);
            var l = Point(g, "Ward Light", g.TransformPoint(new Vector3(RW / 2 + 0.1f, HH - 0.3f, 2.2f)), new Color(0.8f, 1f, 0.9f), 1.0f, 6f, false);
            var f = l.gameObject.AddComponent<FlickerLight>();
            f.lights = new[] { l }; f.bulbs = new[] { tube.GetComponent<Renderer>() }; f.bulbColor = new Color(0.9f, 1f, 0.95f) * 2.5f; f.mode = FlickerLight.Mode.Dying;
        }
    }
}
