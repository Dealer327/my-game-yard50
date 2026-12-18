using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Yard50 arcade interactions with scenery and the animated zombie rig.
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(YardWalker))]
public sealed class YardArcade : MonoBehaviour
{
    const int Capacity = 30;
    const float RefillTime = 1.45f;
    const int SurfaceLayer = 2; // Built-in Ignore Raycast, excluded from YardWalker's default mask.
    const int SurfaceMask = 1 << SurfaceLayer;
    readonly List<GameObject> surfaces = new();
    [SerializeField,HideInInspector] bool preparedAtBuild;
    YardWalker player;
    YardCamera orbit;
    Transform prop;
    Material[] tones;
    YardImpacts effects;
    GUIStyle digits, caption;
    float nextUse, readyAt, pulse;
    int remaining = Capacity;
    public int Remaining => remaining;
    public bool Reloading => readyAt > 0;
    public Collider LastContact { get; private set; }

    void Start()
    {
        player = GetComponent<YardWalker>();
        orbit = player.view.GetComponent<YardCamera>();
        var model = Resources.Load<GameObject>("Yard50/YardProp");
        if (!orbit || !model)
        {
            Debug.LogError("Yard50: missing orbit camera or YardProp model.",this);
            enabled = false;
            return;
        }
        if (!preparedAtBuild) CacheSurfaces();
        // Keep the FBX root's Blender-to-Unity axis conversion below the pose pivot.
        prop = new GameObject("Prop pose").transform;
        prop.SetParent(transform,false);
        var renderer = Instantiate(model,prop,false).GetComponentInChildren<MeshRenderer>();
        tones = renderer.sharedMaterials;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        for (int i=0;i<tones.Length;i++)
        {
            string key = tones[i].name;
            if (!ColorUtility.TryParseHtmlString("#"+key.Substring(key.LastIndexOf('_')+1),out Color tint))
                tint = Color.gray;
            tones[i] = new Material(shader) {name=key};
            tones[i].SetColor("_BaseColor",tint);
            tones[i].SetFloat("_Smoothness",.32f);
        }
        renderer.sharedMaterials = tones;
        effects = new YardImpacts();
    }

#if UNITY_EDITOR
    // Build callbacks work on a temporary scene; keep the open authoring scene untouched.
    public int PrepareForBuild()
    {
        if (!preparedAtBuild) CacheSurfaces();
        preparedAtBuild = true;
        return surfaces.Count;
    }
#endif

    void CacheSurfaces()
    {
        // The walker uses simplified boxes. Only visual hits use the actual environment
        // meshes, including the gaps between rails and curved vehicle surfaces.
        foreach (var root in gameObject.scene.GetRootGameObjects())
        foreach (var mesh in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mesh.gameObject.scene!=gameObject.scene || !mesh.sharedMesh || mesh.transform.IsChildOf(transform)
                || mesh.GetComponentInParent<YardZombie>()) continue;
            string id = mesh.name;
            if (id.StartsWith("Crown") || id.StartsWith("Meadow") || id.StartsWith("Seed") || id=="ScatteredLeaves") continue;
            var surface = new GameObject("Visual surface") { layer=SurfaceLayer };
            surface.transform.SetParent(mesh.transform,false);
            surface.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
            surfaces.Add(surface);
        }
    }

    void LateUpdate()
    {
        if (!prop || player.ControlsBlocked) return;
        if (player.Climbing)
        {
            prop.gameObject.SetActive(false);
            readyAt = 0;
        }
        else UpdateProp();
        effects.Draw(player.view);
    }

    void UpdateProp()
    {
        if (!prop.gameObject.activeSelf) prop.gameObject.SetActive(true);
        if (Reloading && Time.time >= readyAt)
        {
            remaining = Capacity;
            readyAt = 0;
            player.Sounds.Click();
        }
        if (!Reloading && remaining<Capacity && Keyboard.current!=null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            readyAt = Time.time+RefillTime;
            player.Sounds.Click();
        }

        Vector3 pivot = transform.position+Vector3.up*1.27f;
        Mouse mouse = Mouse.current;
        bool pressed = orbit.HasPointer && !Reloading && remaining>0 && Time.time>=nextUse &&
                       Time.timeScale>0 && mouse!=null && (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame);
        // The animated poses may have changed since the most recent physics tick.
        if (pressed && player.Demo && player.Demo.Count>0) Physics.SyncTransforms();
        RaycastHit surface = default;
        bool found = orbit.HasPointer && Physics.Raycast(orbit.PointerRay,out surface,140,SurfaceMask,QueryTriggerInteraction.Ignore);
        Vector3 toPoint = found ? surface.point-pivot : transform.forward;
        float change = Reloading ? Mathf.Sin(Mathf.PI*(readyAt-Time.time)/RefillTime) : 0;
        float pitch = -Mathf.Atan2(toPoint.y,Vector3.ProjectOnPlane(toPoint,Vector3.up).magnitude)*Mathf.Rad2Deg;
        pulse = Mathf.MoveTowards(pulse,0,Time.deltaTime*9);
        prop.localPosition = new Vector3(.095f,1.27f-.12f*change,.265f-.04f*pulse);
        prop.localRotation = Quaternion.Euler(Mathf.Clamp(pitch,-24,32)+22*change-4*pulse,-5-22*change,change*32);
        player.pose.HoldProp(prop,change);

        if (!found || !pressed) return;

        surface.collider.TryGetComponent<ZombieZone>(out var zone);
        // Respect cover, but keep the visible region under the cursor on the same actor.
        if (Physics.Raycast(pivot,toPoint.normalized,out var obstruction,toPoint.magnitude,SurfaceMask,QueryTriggerInteraction.Ignore))
        {
            obstruction.collider.TryGetComponent<ZombieZone>(out var blocker);
            if (!zone || !blocker || blocker.Owner!=zone.Owner)
            {
                surface=obstruction;
                zone=blocker;
            }
        }
        LastContact = surface.collider;
        Vector3 origin = prop.TransformPoint(0,.01f,.765f);
        if (Vector3.Distance(pivot,surface.point)<1.1f) origin = pivot;
        effects.Add(origin,surface,zone!=null);
        player.Sounds.Pulse();
        if (zone) zone.Owner.Contact(zone.Region);
        if (player.Demo) player.Demo.Noise(transform.position,32);
        remaining--;
        pulse = 1;
        nextUse = Time.time+.115f;
    }

    void OnGUI()
    {
        if (Event.current.type!=EventType.Repaint || !prop || player.ControlsBlocked) return;
        digits ??= new GUIStyle(GUI.skin.label) {fontSize=23,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleRight};
        caption ??= new GUIStyle(GUI.skin.label) {fontSize=13,alignment=TextAnchor.MiddleLeft};
        float x=Screen.width-208, y=Screen.height-68;
        Color old=GUI.color;
        GUI.color = new Color(.03f,.04f,.05f,.78f);
        GUI.DrawTexture(new Rect(x,y,186,46),Texture2D.whiteTexture);
        GUI.color = Color.white;
        digits.normal.textColor = remaining<=5 ? new Color(1,.64f,.26f) : Color.white;
        caption.normal.textColor = Color.white;
        GUI.Label(new Rect(x+8,y+2,96,38),Reloading ? "Перезарядка" : remaining==0 ? "R  Зарядить" : "АК   /   R",caption);
        GUI.Label(new Rect(x+96,y+2,81,38),$"{remaining:00}/{Capacity}",digits);
        float fraction = Reloading ? 1-(readyAt-Time.time)/RefillTime : remaining/(float)Capacity;
        GUI.color = new Color(1,.69f,.33f);
        GUI.DrawTexture(new Rect(x,y+43,186*Mathf.Clamp01(fraction),3),Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnDestroy()
    {
        if (prop) Destroy(prop.gameObject);
        if (tones!=null) foreach (var m in tones) Destroy(m);
        foreach (var surface in surfaces) if (surface) Destroy(surface);
        effects?.Dispose();
    }
}

