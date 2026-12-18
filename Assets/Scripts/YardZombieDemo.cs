using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public sealed class YardZombieDemo : MonoBehaviour
{
    const int Limit = 30;
    readonly List<YardZombie> bots = new();
    readonly Dictionary<string,Material> palette = new();
    readonly string[] coats = {"955441","697252","74637A","6A747F"};
    NavMeshPath path;
    NavMeshSurface surface;
    GameObject model;
    YardWalker player;
    int selected = 3, serial;
    float previousScale, nextListen;
    bool waitForRelease;
    string message;
    public bool IsOpen { get; private set; }
    public bool BlocksInput => IsOpen || waitForRelease;
    public int Count => bots.Count;

    void Awake()
    {
        player = GetComponent<YardWalker>();
        path = new NavMeshPath();
    }

    bool BuildNavigation()
    {
        if (surface) return surface.navMeshData;
        var root = new GameObject("Yard50 navigation");
        surface = root.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Volume;
        surface.center = Vector3.up;
        surface.size = new Vector3(49.8f,5,49.8f);
        surface.layerMask = 1; // Yard50 solids only, excluding cosmetic meshes.
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.overrideVoxelSize = true;
        surface.voxelSize = .095f;
        // Disallow even the low log and benches; the standard humanoid steps up 75 cm.
        var temporary = new List<NavMeshModifier>();
        foreach (var box in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
        {
            if (box.gameObject.scene!=gameObject.scene || box.name is "Ground" or "Steps" or "Porch") continue;
            if (box.TryGetComponent<NavMeshModifier>(out _)) continue;
            var modifier = box.gameObject.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = 1; // Not Walkable
            temporary.Add(modifier);
        }
        try { surface.BuildNavMesh(); }
        finally { foreach (var modifier in temporary) Destroy(modifier); }
        return surface.navMeshData;
    }

    Material Tone(Material source,int variant)
    {
        string key = source.name;
        if (key.StartsWith("Coat_")) key = "Coat_"+coats[variant%coats.Length];
        if (palette.TryGetValue(key,out Material saved)) return saved;
        ColorUtility.TryParseHtmlString("#"+key.Substring(key.LastIndexOf('_')+1),out Color tint);
        var tone = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name=key };
        tone.SetColor("_BaseColor",tint);
        tone.SetFloat("_Smoothness",.12f);
        palette.Add(key,tone);
        return tone;
    }

    bool Available(Vector3 point,Vector3 home)
    {
        if (Mathf.Abs(point.x)>23.6f || point.z < -23.5f || point.z>20.5f ||
            (point-home).sqrMagnitude<8 || point.y>.25f) return false;
        foreach (var bot in bots)
            if ((bot.transform.position-point).sqrMagnitude<1.44f) return false;
        return NavMesh.CalculatePath(point,home,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete;
    }

    public int Add(int amount)
    {
        amount = Mathf.Clamp(amount,0,Limit-bots.Count);
        if (amount==0) return 0;
        if (!model) model = Resources.Load<GameObject>("Yard50/Shambler");
        Vector3 center = transform.position;
        center.y = 0;
        if (!model || !BuildNavigation() || !NavMesh.SamplePosition(center,out var home,3,NavMesh.AllAreas))
            return 0;

        int added = 0;
        float yaw = player.view.eulerAngles.y;
        for (int i=0;i<240 && added<amount;i++)
        {
            float radius = i<5 ? 3.45f+.36f*i : 5.4f+(i%17)*.48f;
            Vector3 guess = center+Quaternion.Euler(0,yaw+i*137.508f,0)*Vector3.forward*radius;
            if (!NavMesh.SamplePosition(guess,out var point,1.1f,NavMesh.AllAreas) ||
                !Available(point.position,home.position)) continue;
            var root = new GameObject("Shambler "+(++serial));
            Vector3 face = center-point.position;
            face.y = 0;
            root.transform.SetPositionAndRotation(point.position,Quaternion.LookRotation(face)*
                Quaternion.Euler(0,added%3==0 ? 0 : 120+serial*19%120,0));
            var body = Instantiate(model,root.transform,false);
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] slots = r.sharedMaterials;
                for (int j=0;j<slots.Length;j++) slots[j]=Tone(slots[j],serial);
                r.sharedMaterials = slots;
            }
            root.AddComponent<SurvivorPose>();
            var bot = root.AddComponent<YardZombie>();
            bot.Initialize(transform,serial);
            bots.Add(bot);
            added++;
        }
        return added;
    }

    public void Noise(Vector3 point,float radius)
    {
        foreach (var bot in bots) bot.Hear(point,radius);
    }

    public void Clear()
    {
        foreach (var bot in bots)
            if (bot) { bot.gameObject.SetActive(false); Destroy(bot.gameObject); }
        bots.Clear();
    }

    void Toggle()
    {
        IsOpen = !IsOpen;
        message = null;
        if (IsOpen)
        {
            previousScale = Time.timeScale;
            Time.timeScale = 0;
            selected = Mathf.Min(selected,Mathf.Max(1,Limit-bots.Count));
        }
        else
        {
            Time.timeScale = previousScale;
            waitForRelease = true;
        }
    }

    void Confirm()
    {
        int n=Add(selected);
        if (n==0) { message="Нет свободного места"; return; }
        Toggle();
    }

    void Update()
    {
        if (player.Settings && player.Settings.BlocksInput) return;
        if (!IsOpen && bots.Count>0 && Time.time>=nextListen)
        {
            nextListen=Time.time+.5f;
            YardZombie nearest=null;
            float best=144;
            foreach (var bot in bots)
            {
                if (!bot || bot.PermanentStop) continue;
                float dist=(bot.transform.position-transform.position).sqrMagnitude;
                if (dist<best) { best=dist; nearest=bot; }
            }
            if (nearest) player.Sounds.Nearby(nearest.transform.position,player.view.right);
        }
        var kb=Keyboard.current;
        var mouse=Mouse.current;
        if (waitForRelease && (mouse==null || (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed)))
            waitForRelease=false;
        if (kb==null) return;
        if (kb.hKey.wasPressedThisFrame || (IsOpen && kb.escapeKey.wasPressedThisFrame))
        {
            Toggle();
            return;
        }
        if (!IsOpen) return;
        if (kb.leftArrowKey.wasPressedThisFrame) selected=Mathf.Max(1,selected-1);
        if (kb.rightArrowKey.wasPressedThisFrame) selected=Mathf.Min(Mathf.Max(1,Limit-Count),selected+1);
        if (kb.deleteKey.wasPressedThisFrame) Clear();
        if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && Count<Limit) Confirm();
    }

    GUIStyle title, text, number, button;
    void OnGUI()
    {
        if (!IsOpen) return;
        title ??= new GUIStyle(GUI.skin.label) {fontSize=19,fontStyle=FontStyle.Bold};
        text ??= new GUIStyle(GUI.skin.label) {fontSize=13};
        number ??= new GUIStyle(title) {alignment=TextAnchor.MiddleCenter,fontSize=24};
        button ??= new GUIStyle(GUI.skin.button) {fontSize=15};
        Color previous = GUI.color;
        GUI.BeginGroup(new Rect((Screen.width-310)/2f,(Screen.height-226)/2f,310,226));
        GUI.color = new Color(.059f,.095f,.098f,.97f);
        GUI.DrawTexture(new Rect(0,0,310,226),Texture2D.whiteTexture);
        GUI.color = new Color(.94f,.59f,.29f);
        GUI.DrawTexture(new Rect(0,0,310,3),Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(18,13,225,30),"Зомби во дворе",title);
        if (GUI.Button(new Rect(257,14,35,26),"×",button)) Toggle();
        GUI.Label(new Rect(18,49,263,23),message ?? $"Сейчас: {Count} из {Limit}     •     Сколько добавить?",text);
        GUI.enabled = selected>1 && Count<Limit;
        if (GUI.Button(new Rect(18,79,68,39),"−",button)) selected--;
        GUI.Label(new Rect(86,79,138,39),Count==Limit ? "0" : selected.ToString(),number);
        GUI.enabled = selected<Limit-Count;
        if (GUI.Button(new Rect(224,79,68,39),"+",button)) selected++;
        GUI.enabled = Count<Limit;
        GUI.backgroundColor = new Color(.52f,.87f,.73f);
        if (GUI.Button(new Rect(18,134,139,40),"Добавить",button)) Confirm();
        GUI.backgroundColor = Color.white;
        GUI.enabled = Count>0;
        if (GUI.Button(new Rect(165,134,127,40),"Убрать всех",button)) { Clear(); message=null; }
        GUI.enabled = true;
        GUI.Label(new Rect(18,188,284,26),"←  →   число      Enter   добавить      H   выйти",text);
        GUI.EndGroup();
        GUI.color = previous;
    }

    void OnDisable()
    {
        if (IsOpen) Toggle();
        waitForRelease=false;
    }

    void OnDestroy()
    {
        Clear();
        foreach (var tone in palette.Values) Destroy(tone);
        if (surface)
        {
            surface.RemoveData();
            if (surface.navMeshData) Destroy(surface.navMeshData);
            Destroy(surface.gameObject);
        }
    }
}
