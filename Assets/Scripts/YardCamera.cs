using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(-50)] // Read the orbit before WASD, place the camera before facing the pointer.
public sealed class YardCamera : MonoBehaviour
{
    public Transform target;
    public Renderer[] occluders;
    public float pitch = 48, yaw = -12, distance = 9.4f;
    [Header("Miniature (V)")]
    [Tooltip("Включает дальнюю камеру и эффект миниатюры. В Play можно сравнить по V.")]
    public bool miniature = true;
    [Range(7,48)] public float miniatureDistance = 29;
    [Range(22,38)] public float miniatureFov = 29;
    [Range(0,.2f)] public float lookAhead = .115f;
    [Range(0,1.5f)] public float blurStrength = 1;
    [Range(.12f,.44f)] public float focusBand = .25f;
    [Tooltip("Свет двора при входе в Play. Отключи Enabled, чтобы оставить настройки сцены.")]
    public YardDaylight daylight = new YardDaylight();
    [Tooltip("Отражения в лужах. Отключи на слабом ПК, чтобы убрать дополнительный проход камеры.")]
    public bool puddleReflections = true;
    public bool KeyboardOrbit { get; set; }
    public float Sensitivity { get; set; } = 1f;
    YardReflection reflection;
    YardTiltShift tiltShift;
    UniversalAdditionalCameraData cameraData;
    float originalFov;
    bool previousMode;
    float DesiredDistance => miniature ? miniatureDistance : distance;
    float zoom;
    Vector3 focus;
    ShadowCastingMode[] modes;
    Camera lens;
    YardWalker walker;
    Vector2 pointer;
    bool pointing, orbiting;
    public bool HasPointer => pointing && isActiveAndEnabled;
    public Ray PointerRay => lens.ScreenPointToRay(pointer);

    void Awake() => daylight.Apply(RenderSettings.sun);

    public void Frame()
    {
        focus = target.position + Vector3.up*.92f;
        // The scene builder saves the original lens. The preset only applies in Play.
        if (!Application.isPlaying)
        {
            Quaternion rotation = Quaternion.Euler(pitch,yaw,0);
            transform.SetPositionAndRotation(focus-rotation*Vector3.forward*distance,rotation);
            return;
        }
        zoom = DesiredDistance;
        previousMode = miniature;
        Place();
    }

    void OnEnable()
    {
        lens = GetComponent<Camera>();
        originalFov = lens.fieldOfView;
        cameraData = lens.GetUniversalAdditionalCameraData();
        var shader = Resources.Load<Shader>("Yard50/Miniature");
        if (shader && shader.isSupported)
        {
            tiltShift = new YardTiltShift(shader);
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }
        else Debug.LogWarning("Yard50: Miniature shader unavailable.",this);
        walker = target.GetComponent<YardWalker>();
        modes = new ShadowCastingMode[occluders.Length];
        for (int i=0; i<modes.Length; i++) modes[i] = occluders[i].shadowCastingMode;
        Frame();
    }

    void BeforeCamera(ScriptableRenderContext context,Camera camera)
    {
        if (camera!=lens || !miniature || blurStrength<=0 || !target) return;
        // Follow the projected torso, including while walking up steps or jumping.
        float center = lens.WorldToViewportPoint(target.position+Vector3.up*.92f).y;
        float halfBand = Mathf.Max(focusBand*.5f,1.1f/FrameHeight());
        tiltShift.Setup(center,halfBand,blurStrength,lens.aspect);
        cameraData.scriptableRenderer.EnqueuePass(tiltShift);
    }

    void Update()
    {
        Mouse mouse = Mouse.current;
        if ((walker && walker.ControlsBlocked) || mouse == null || (!Application.isFocused && !Application.isBatchMode))
        {
            ReleasePointer();
            return;
        }

        var keys = Keyboard.current;
        if (keys!=null && keys.vKey.wasPressedThisFrame)
        {
            miniature = !miniature;
            if (walker && walker.Settings) walker.Settings.Save();
        }
        if (previousMode!=miniature) Frame();
        if (KeyboardOrbit && keys!=null)
        {
            float x = keys.eKey.ReadValue()-keys.qKey.ReadValue();
            float y = keys.pageUpKey.ReadValue()-keys.pageDownKey.ReadValue();
            yaw += x*105*Sensitivity*Time.deltaTime;
            pitch = Mathf.Clamp(pitch+y*52*Sensitivity*Time.deltaTime,32,75);
            if (x!=0 || y!=0) Place();
        }

        if (orbiting)
        {
            if (!mouse.rightButton.isPressed || Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.None;
                mouse.WarpCursorPosition(pointer);
                orbiting = false;
            }
            else
            {
                Vector2 drag = mouse.delta.ReadValue();
                yaw += drag.x*.22f*Sensitivity;
                pitch = Mathf.Clamp(pitch-drag.y*.18f*Sensitivity,32,75);
                // Movement reads the pointer ray before LateUpdate. Orbit the origin too.
                Place();
            }
        }
        else
        {
            pointer = mouse.position.ReadValue();
            if (!lens.pixelRect.Contains(pointer))
            {
                ReleasePointer();
                return;
            }
            pointing = true;
            Cursor.visible = false;
            if (!KeyboardOrbit && mouse.rightButton.wasPressedThisFrame)
            {
                // Keep the cross at its screen position while the camera orbits beneath it.
                orbiting = true;
                Cursor.lockState = CursorLockMode.Locked;
            }
        }
        float scroll = mouse.scroll.ReadValue().y;
        if (scroll != 0)
        {
            float next = DesiredDistance * Mathf.Pow(.89f, Mathf.Sign(scroll));
            if (miniature) miniatureDistance = Mathf.Clamp(next,7,48);
            else distance = Mathf.Clamp(next,4.6f,48);
        }
    }

    public bool TryGetFacing(out Vector3 direction)
    {
        direction = Vector3.zero;
        if (!pointing) return false;
        // Use a plane through the torso, so scenery and roof edges cannot jerk the facing.
        Vector3 pivot = target.position + Vector3.up*.92f;
        Vector2 offset = pointer - (Vector2)lens.WorldToScreenPoint(pivot);
        if (offset.sqrMagnitude < 12*12) return false;
        Ray ray = PointerRay;
        var plane = new Plane(Vector3.up,pivot);
        if (!plane.Raycast(ray,out float distanceToPlane)) return false;
        direction = Vector3.ProjectOnPlane(ray.GetPoint(distanceToPlane)-pivot, Vector3.up).normalized;
        return direction.sqrMagnitude > .5f;
    }

    void LateUpdate()
    {
        float blend = 1 - Mathf.Exp(-Time.deltaTime*12);
        zoom = Mathf.Lerp(zoom,DesiredDistance,blend);
        focus = Vector3.Lerp(focus,target.position+Vector3.up*.92f,blend);
        Place();
        if (puddleReflections)
        {
            reflection ??= new YardReflection(lens);
            reflection.Align();
        }
        else if (reflection != null)
        {
            reflection.Dispose();
            reflection = null;
        }
        Vector3 toPlayer = target.position+Vector3.up*.92f-transform.position;
        Ray sight = new Ray(transform.position,toPlayer);
        float sightDistance = toPlayer.magnitude;
        for (int i=0; i<modes.Length; i++)
        {
            var r = occluders[i];
            Bounds b = r.bounds;
            b.Expand(.42f);
            bool hidden = b.IntersectRay(sight,out float hit) && hit < sightDistance;
            r.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : modes[i];
        }
    }

    float FrameHeight() => 2*zoom*Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);

    void Place()
    {
        float fov = miniature ? miniatureFov : originalFov;
        if (!Mathf.Approximately(lens.fieldOfView,fov)) lens.fieldOfView = fov;
        Quaternion rotation = Quaternion.Euler(pitch,yaw,0);
        float lift = miniature ? lookAhead*FrameHeight()*Mathf.InverseLerp(7,17,zoom) : 0;
        transform.SetPositionAndRotation(focus + rotation*new Vector3(0,lift,-zoom),rotation);
    }

    void OnGUI()
    {
        if (!pointing || Event.current.type != EventType.Repaint) return;
        Vector2 center = new Vector2(Mathf.Round(pointer.x), Mathf.Round(Screen.height-pointer.y));
        float scale = Mathf.Clamp(Screen.height/900f,1f,2f);
        float edge = Mathf.Round(2*scale);
        Color previous = GUI.color;
        void Bar(float x,float y,float w,float h)
        {
            x = center.x+Mathf.Round(x*scale);
            y = center.y+Mathf.Round(y*scale);
            w = Mathf.Round(w*scale);
            h = Mathf.Round(h*scale);
            GUI.color = new Color(0,0,0,.92f);
            GUI.DrawTexture(new Rect(x-edge,y-edge,w+2*edge,h+2*edge),Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
        }
        Bar(-17,-2,10,4);
        Bar(7,-2,10,4);
        Bar(-2,-17,4,10);
        Bar(-2,7,4,10);
        Bar(-2,-2,4,4);
        GUI.color = previous;
    }

    void ReleasePointer()
    {
        if (orbiting) Cursor.lockState = CursorLockMode.None;
        if (pointing) Cursor.visible = true;
        orbiting = pointing = false;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) ReleasePointer();
    }

    void OnDisable()
    {
        reflection?.Dispose();
        reflection = null;
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        tiltShift?.Dispose();
        tiltShift = null;
        if (lens) lens.fieldOfView = originalFov;
        ReleasePointer();
        if (modes == null) return;
        for (int i=0; i<modes.Length; i++)
            if (occluders[i]) occluders[i].shadowCastingMode = modes[i];
    }
}
