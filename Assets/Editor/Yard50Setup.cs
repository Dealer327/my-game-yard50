using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class Yard50Setup
{
    const string ScenePath = "Assets/Scenes/Yard50.unity";
    const string Sample = "Assets/Scenes/SampleScene.unity";
    const string Surfaces = "Assets/Yard/Surfaces/";
    const string Mats = "Assets/Yard/Materials/";
    const string Court = "Assets/Yard/Courtyard.fbx";
    const string Hero = "Assets/Models/Survivor.fbx";
    const string Van = "Assets/Models/Van.fbx";
    const string Sedan = "Assets/Models/Sedan.fbx";
    [Serializable] class Box { public string name; public float x,y,z,w,h,d,angle; }
    [Serializable] class Geometry { public Box[] boxes; }

    [InitializeOnLoadMethod]
    static void InitialImport()
    {
        if (!Application.isBatchMode && !SessionState.GetBool("Yard50.Opened",false))
            EditorApplication.delayCall += FirstScene;
    }

    static void FirstScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged += OnPlayFinished;
            return;
        }
        if (EditorApplication.isUpdating || EditorApplication.isCompiling)
        {
            EditorApplication.delayCall += FirstScene;
            return;
        }
        Scene current = SceneManager.GetActiveScene();
        if (SceneManager.sceneCount != 1 || current.path != Sample || current.isDirty) return;
        SessionState.SetBool("Yard50.Opened",true);
        Open();
    }

    static void OnPlayFinished(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayFinished;
        EditorApplication.delayCall += FirstScene;
    }

    [MenuItem("Game/Open Yard50")]
    public static void Open()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(ScenePath)) Build();
        if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
        var cam = Camera.main;
        if (SceneView.lastActiveSceneView && cam)
            SceneView.lastActiveSceneView.LookAt(cam.transform.position+cam.transform.forward*10,
                                                  cam.transform.rotation, 7, false, true);
        if (Application.isBatchMode) Yard50Check.Check();
        else EditorApplication.delayCall += Yard50Check.Check;
    }

    static T Asset<T>(string path) where T : UnityEngine.Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new InvalidOperationException("Yard50: missing " + path);
        return asset;
    }

    static void Import()
    {
        foreach (string file in new[]{Court,Hero,Van,Sedan})
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(file);
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            importer.importAnimation = false;
            importer.SaveAndReimport();
        }
        foreach (string file in Directory.GetFiles(Surfaces,"*.*"))
        {
            if (file.EndsWith(".meta")) continue;
            var imp = (TextureImporter)AssetImporter.GetAtPath(file.Replace('\\','/'));
            imp.anisoLevel = 6;
            if (file.EndsWith("PavementMask.png"))
            {
                imp.sRGBTexture = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (file.EndsWith("asphalt_02_n.jpg")) imp.sRGBTexture = false;
            else if (file.EndsWith("_n.jpg")) imp.textureType = TextureImporterType.NormalMap;
            imp.SaveAndReimport();
        }
        if (!AssetDatabase.IsValidFolder("Assets/Yard/Materials"))
            AssetDatabase.CreateFolder("Assets/Yard","Materials");
    }

    static Texture2D Tex(string id) => Asset<Texture2D>(Surfaces+id+".jpg");

    static Material Finish(string key)
    {
        string path = Mats+key+".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        int split = key.LastIndexOf('_');
        if (split < 0 || !ColorUtility.TryParseHtmlString("#"+key.Substring(split+1),out Color color))
            throw new InvalidDataException("Yard50: unexpected material name " + key);
        string type = key.Substring(0,split);
        if (type == "Rain")
        {
            m = new Material(Asset<Shader>("Assets/Yard/AfterRain.shader"));
            m.SetTexture("_BaseMap", Tex("asphalt_02"));
            m.SetTexture("_Shape", Tex("asphalt_02_n"));
            m.SetTexture("_Gravel", Tex("worn_asphalt"));
            m.SetTexture("_Soil", Tex("sparse_grass"));
            m.SetTexture("_Weather", Asset<Texture2D>(Surfaces+"PavementMask.png"));
        }
        else
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetFloat("_Smoothness",type == "Glass" ? .79f : type is "VanPaint" or "Chrome" ? .47f : .22f);
            void Surface(string id, float scale, bool normals = false)
            {
                m.SetTexture("_BaseMap", Tex(id));
                m.SetTextureScale("_BaseMap", Vector2.one*scale);
                if (!normals) return;
                m.SetTexture("_BumpMap",Tex(id+"_n"));
                m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_BumpScale",.7f);
            }
            switch (type)
            {
                case "Cement": case "Bark": Surface("rough_concrete",.54f,true); break;
                case "VanPaint": case "Cream":
                    Surface("rough_concrete",.39f);
                    color = new Color(.96f,.935f,.97f);
                    m.SetFloat("_Smoothness",.34f);
                    break;
                case "Storm": case "Canvas": case "Pocket":
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor",color.linear*.23f);
                    break;
                case "Brick": Surface("brick_wall_001",.31f,true); break;
                case "Gate": Surface("green_metal_rust",.54f); color = Color.Lerp(color,Color.white,.54f); break;
                case "Wood": Surface("wood_planks_dirt",.61f); color=Color.Lerp(color,Color.white,.54f); break;
                case "Leaf": case "Grass": case "Seed":
                    m.SetFloat("_Cull",0); m.doubleSidedGI = true;
                    m.SetFloat("_Smoothness",.06f);
                    break;
            }
            m.SetColor("_BaseColor",color);
        }
        AssetDatabase.CreateAsset(m,path);
        return m;
    }

    static GameObject Place(string asset, Transform parent)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>(asset),parent);
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            r.sharedMaterials = r.sharedMaterials.Select(m=>Finish(m.name)).ToArray();
            if (r.name.StartsWith("Meadow") || r.name == "ScatteredLeaves" || r.name == "RainCourt")
                r.shadowCastingMode = ShadowCastingMode.Off;
            if (r.name.StartsWith("Crown")) r.shadowCastingMode = ShadowCastingMode.TwoSided;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        return go;
    }

    static void Build()
    {
        Import();
        if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path)) EditorSceneManager.OpenScene(Sample);
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var environment = new GameObject("Courtyard 50m").transform;
            var court = Place(Court,environment);
            var pieces = court.GetComponentsInChildren<MeshRenderer>();
            Vector3 house = pieces.First(r=>r.name=="Khrushchevka").bounds.center;
            Vector3 garage = pieces.First(r=>r.name=="Garage00").bounds.center;
            Debug.Log($"Yard50 import: house {house}, garages {garage}");
            if (Mathf.Abs(house.z)<20 || Mathf.Abs(garage.x)<18) throw new InvalidDataException("Unexpected FBX scale");
            environment.localScale = new Vector3(-Mathf.Sign(garage.x),1,Mathf.Sign(house.z));
            var physics = new GameObject("Solids").transform;
            var ledges = new List<Collider>();
            void Solid(string id,Vector3 center,Vector3 size,float yaw=0)
            {
                var box = new GameObject(id).AddComponent<BoxCollider>();
                box.transform.SetParent(physics,false);
                box.transform.SetPositionAndRotation(center,Quaternion.Euler(0,yaw,0));
                box.size = size;
                if (id=="Crate" || id=="Van") ledges.Add(box);
            }
            var data = JsonUtility.FromJson<Geometry>(Asset<TextAsset>("Assets/Yard/Solids.json").text);
            foreach (var b in data.boxes)
                Solid(b.name,new Vector3(b.x,b.y,b.z),new Vector3(b.w,b.h,b.d),b.angle);
            void Vehicle(string file, Vector3 p, float yaw, Vector3 size)
            {
                var anchor = new GameObject(Path.GetFileNameWithoutExtension(file));
                anchor.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));
                Place(file,anchor.transform);
                Solid(anchor.name,p+Vector3.up*size.y*.5f,size,yaw);
            }
            Vehicle(Van,new Vector3(-3.5f,0,-2.3f),0,new Vector3(2,2.21f,5.2f));
            Vehicle(Sedan,new Vector3(2,0,10),-47,new Vector3(1.78f,1.42f,4.4f));
            var player = new GameObject("Survivor");
            player.transform.position = new Vector3(0,0,-4.2f);
            var model = Place(Hero,player.transform);
            if (model.GetComponentsInChildren<Renderer>().First(r=>r.name=="BootA").bounds.center.z < player.transform.position.z)
            {
                model.transform.RotateAround(player.transform.position,Vector3.up,180);
                PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
            }
            var walker = player.AddComponent<YardWalker>();
            walker.ledges = ledges.ToArray();
            walker.pose = player.AddComponent<SurvivorPose>();
            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.gameObject.AddComponent<AudioListener>();
            camera.fieldOfView = 43;
            camera.nearClipPlane = .08f;
            camera.farClipPlane = 130;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var orbit = camera.gameObject.AddComponent<YardCamera>();
            orbit.target = player.transform;
            orbit.occluders = pieces.Where(r=>r.name.StartsWith("Crown") ||
                r.name.StartsWith("Garage") || r.name=="Khrushchevka").Cast<Renderer>().ToArray();
            orbit.Frame();
            walker.view = camera.transform;
            Lighting(orbit.daylight);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene,ScenePath)) throw new IOException("Cannot save " + ScenePath);
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene,true);
        }
        var others = EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath).ToList();
        foreach (var s in others) if (s.path==Sample) s.enabled=false;
        others.Insert(0,new EditorBuildSettingsScene(ScenePath,true));
        EditorBuildSettings.scenes = others.ToArray();
    }

    static void Lighting(YardDaylight daylight)
    {
        var sun = new GameObject("Evening through birches").AddComponent<Light>();
        sun.type = LightType.Directional;
        RenderSettings.sun = sun;
        daylight.Apply(sun);
        var volume = new GameObject("After Rain").AddComponent<Volume>();
        volume.isGlobal = true;
        const string path = "Assets/Yard/Evening.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile,path);
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(.21f);
            vignette.smoothness.Override(.36f);
            var grade = profile.Add<ColorAdjustments>();
            grade.contrast.Override(7);
            grade.saturation.Override(-5);
            grade.postExposure.Override(.42f);
            var tones = profile.Add<SplitToning>();
            tones.shadows.Override(new Color(.465f,.51f,.535f));
            tones.highlights.Override(new Color(.531f,.508f,.47f));
            var glow = profile.Add<Bloom>();
            glow.threshold.Override(.88f);
            glow.intensity.Override(.18f);
            glow.scatter.Override(.63f);
            foreach (var effect in profile.components) AssetDatabase.AddObjectToAsset(effect,profile);
            EditorUtility.SetDirty(profile);
        }
        volume.sharedProfile = profile;
    }
}
