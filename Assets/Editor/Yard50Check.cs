using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Yard50Check
{
    const string Folder = "Art/Yard50/";

    [MenuItem("Game/Check Yard50")]
    public static void Check()
    {
        if (Application.isPlaying || SceneManager.GetActiveScene().path!="Assets/Scenes/Yard50.unity") return;
        var player = UnityEngine.Object.FindFirstObjectByType<YardWalker>();
        Camera camera = Camera.main;
        Capture(camera,"Unity-preview");
        var log = new StringBuilder();
        int errors = 0;
        void Expect(bool condition,string detail)
        {
            if (!condition) errors++;
            log.AppendLine((condition ? "OK " : "FAIL ")+detail);
        }
        var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        foreach (var r in renderers)
            foreach (var m in r.sharedMaterials)
                if (!m || !m.shader.isSupported || ShaderUtil.ShaderHasError(m.shader) ||
                    !AssetDatabase.GetAssetPath(m).EndsWith(".mat")) Expect(false,"Material: "+r.name);
        Expect(renderers.Length>=89,"Renderers: "+renderers.Length);
        var probe = new GameObject("Route probe") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            Physics.SyncTransforms();
            var w = probe.AddComponent<YardWalker>();
            w.ledges = player.ledges;
            Vector3 Pos() => probe.transform.position;
            void Walk(int frames, bool jump=false, bool run=false)
            {
                for(int i=0;i<frames;i++) w.Simulate(Vector3.forward,run,jump && i==0,1f/60);
            }
            void Start(float x,float z)
            {
                probe.transform.position = new Vector3(x,0,z);
                for(int i=0;i<30;i++) w.Simulate(Vector3.zero,false,false,1f/60);
            }
            Start(0,-4.2f);
            Walk(60);
            Expect(Pos().z is > -2.2f and < -1.9f,"Walk: "+Pos());
            Walk(60,false,true);
            Expect(Pos().z is > 2.45f and < 2.65f,"Run to log, blocked: "+Pos());
            float peak = 0;
            for (int i=0;i<45;i++) { Walk(1,i==0,true); peak=Mathf.Max(peak,Pos().y); }
            Expect(peak is > .49f and < .55f && Pos().y<.01f && Pos().z>4,"Jump and land: "+peak+" "+Pos());
            Start(-3.5f,-6.77f);
            Walk(44,true);
            Expect(Mathf.Abs(Pos().y-1.02f)<.02f,"Crate: "+Pos());
            Walk(23);
            Walk(49,true);
            Expect(Mathf.Abs(Pos().y-2.21f)<.02f && !w.Climbing,"Van roof: "+Pos());
            Walk(113,false,true);
            Expect(Mathf.Abs(Pos().y)<.02f && Pos().z>1,"Fall and land: "+Pos());
            Start(11,17);
            Walk(180);
            Expect(Pos().z is > 20.5f and < 21.5f && Mathf.Abs(Pos().y-.44f)<.02f,"Porch: "+Pos());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(probe);
        }
        File.WriteAllText(Folder+"route.txt",log.ToString());
        if (errors!=0) Debug.LogError("Yard50\n"+log);
        else Debug.Log("Yard50\n"+log);
    }

    static void Capture(Camera camera,string name)
    {
        var active = RenderTexture.active;
        var old = camera.targetTexture;
        var target = RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32);
        var image = new Texture2D(1440,810,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0,0,1440,810),0,0);
            File.WriteAllBytes(Folder+name+".png",image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = old;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
