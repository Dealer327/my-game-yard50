using UnityEngine;
using UnityEngine.InputSystem;

// Feet are the origin. All scenery is static; the player uses queries, not a dynamic body.
public sealed class YardWalker : MonoBehaviour
{
    public Transform view;
    public SurvivorPose pose;
    public Collider[] ledges;
    [Tooltip("W — к крестику, S — назад, A/D — вбок. Выключить для движения относительно камеры.")]
    [SerializeField] bool moveRelativeToFacing = true;
    [SerializeField] float walk = 2.25f, run = 5.4f, jumpHeight = .53f;
    const float Radius = .293f, Height = 1.8f, Skin = .015f, Step = .165f, Gravity = 19;
    const int World = Physics.DefaultRaycastLayers;
    const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;
    static readonly Vector3 Up = Vector3.up;
    InputAction move, sprint, jump;
    YardCamera orbit;
    Vector3 planarMotion;
    float previousYaw;
    Quaternion lastBasis;
    bool steering;
    Vector3 velocity, start, end;
    float vertical, time, duration, jumpBuffer;
    bool grounded;
    public bool Climbing => duration > 0;
    public YardZombieDemo Demo { get; private set; }
    public YardSettings Settings { get; private set; }
    public YardAudio Sounds { get; private set; }
    public bool ControlsBlocked => (Demo && Demo.BlocksInput) || (Settings && Settings.BlocksInput);
    public bool MoveToPointer
    {
        get => moveRelativeToFacing;
        set { moveRelativeToFacing = value; steering = false; }
    }
    float stepDistance;

    void Awake()
    {
        orbit = view.GetComponent<YardCamera>();
        previousYaw = view.eulerAngles.y;
        var actions = InputSystem.actions;
        move = actions.FindAction("Player/Move", true);
        sprint = actions.FindAction("Player/Sprint", true);
        jump = actions.FindAction("Player/Jump", true);
    }

    void Start()
    {
        if (!pose || !orbit) return;
        if (!TryGetComponent<YardArcade>(out _)) gameObject.AddComponent<YardArcade>();
        Demo = GetComponent<YardZombieDemo>();
        if (!Demo) Demo = gameObject.AddComponent<YardZombieDemo>();
        Sounds = gameObject.AddComponent<YardAudio>();
        Settings = gameObject.AddComponent<YardSettings>();
    }

    void Update()
    {
        if (ControlsBlocked) return;
        Vector2 axes = move.ReadValue<Vector2>();
        float yaw = view.eulerAngles.y;
        bool useFacing = moveRelativeToFacing && orbit && Mouse.current != null && !Climbing;
        Quaternion basis = useFacing ? PointerRotation(yaw) : Quaternion.Euler(0,yaw,0);
        bool moving = useFacing && grounded && axes.sqrMagnitude > .001f;
        // Steer an ongoing ground stride without redirecting a jump or the braking coast.
        if (moving && steering)
            velocity = (basis * Quaternion.Inverse(lastBasis)) * velocity;
        steering = moving;
        lastBasis = basis;
        if (useFacing)
        {
            transform.rotation = basis;
            previousYaw = yaw;
        }
        Vector3 heading = basis * new Vector3(axes.x,0,axes.y);
        bool wasAirborne = !grounded && vertical < -1 && !Climbing;
        bool wasClimbing = Climbing;
        bool onFloor = grounded;
        float dt = Mathf.Min(Time.deltaTime,.08f);
        Simulate(heading, sprint.IsPressed(), jump.WasPressedThisFrame(), dt);
        if (onFloor && !grounded && (vertical>0 || Climbing)) Sounds.Lift();
        if (wasClimbing && !Climbing) Sounds.Land();
        if (Demo && grounded)
        {
            float speed = planarMotion.magnitude;
            stepDistance += speed*dt;
            bool fast = speed>walk+.2f;
            if (wasAirborne || stepDistance >= (fast ? 1.35f : .86f))
            {
                Demo.Noise(transform.position,wasAirborne ? 9 : fast ? 12 : 5);
                if (wasAirborne) Sounds.Land();
                else Sounds.Step(fast);
                stepDistance = 0;
            }
        }
    }

    Quaternion PointerRotation(float yaw)
    {
        if (orbit && orbit.TryGetFacing(out Vector3 facing)) return Quaternion.LookRotation(facing);
        // Maintain the last direction relative to the camera inside the pointer dead zone.
        return Quaternion.Euler(0,Mathf.DeltaAngle(previousYaw,yaw),0)*transform.rotation;
    }

    void LateUpdate()
    {
        if (ControlsBlocked) return;
        float yaw = view.eulerAngles.y;
        if (!Climbing)
        {
            // Use the final camera pose, including this frame's follow lag and zoom.
            if (Mouse.current == null && planarMotion.sqrMagnitude > .001f)
                transform.rotation = Quaternion.LookRotation(planarMotion);
            else
                transform.rotation = PointerRotation(yaw);
        }
        previousYaw = yaw;
        if (pose)
            pose.SetPose(transform.InverseTransformDirection(planarMotion), grounded, vertical,
                         Climbing ? time/duration : -1);
    }

    // Also used for repeatable route checks in the editor, independent of keyboard focus.
    public void Simulate(Vector3 intent, bool running, bool pressed, float dt)
    {
        if (dt <= 0) return;
        if (pressed && !Climbing) jumpBuffer = .11f;
        Vector3 before = transform.position;
        int count = Mathf.CeilToInt(dt * 90);
        for (int i = 0; i < count; i++)
            StepMotor(Vector3.ClampMagnitude(intent,1), running, dt/count);
        planarMotion = Climbing ? Vector3.zero : Vector3.ProjectOnPlane(transform.position-before,Up)/dt;
    }

    void StepMotor(Vector3 intent, bool running, float dt)
    {
        if (Climbing)
        {
            time = Mathf.Min(duration, time + dt);
            float u = time/duration;
            Vector3 p = Vector3.Lerp(start,end,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1,u)));
            p.y = Mathf.Lerp(start.y,end.y,Mathf.SmoothStep(0,1,u/.57f)) + .055f*Mathf.Sin(u*Mathf.PI);
            transform.position = p;
            if (time >= duration) { duration = 0; grounded = true; transform.position = end; }
            return;
        }

        Vector3 feet = transform.position;
        bool moving = intent.sqrMagnitude > .001f;
        if (grounded && jumpBuffer > 0)
        {
            jumpBuffer = 0;
            if (BeginClimb(feet,moving ? intent.normalized : transform.forward)) return;
            vertical = Mathf.Sqrt(2 * Gravity * jumpHeight);
            grounded = false;
        }
        jumpBuffer -= dt;
        velocity = Vector3.MoveTowards(velocity, intent*(running ? run : walk), dt*(grounded ? 29 : 9));
        feet = Slide(feet, velocity * dt);
        float fall = vertical*dt - Gravity*dt*dt*.5f;
        vertical -= Gravity*dt;
        float reach = (grounded ? Step : .012f) + Mathf.Max(0,-fall);
        grounded = false;
        if (fall <= 0 && Floor(feet,reach,out float level))
        {
            feet.y = level;
            vertical = 0;
            grounded = true;
        }
        else
        {
            if (fall > 0 && Physics.SphereCast(feet+Up*(Height-Radius), Radius, Up, out var ceiling,
                    fall + Skin, World, Ignore))
            {
                vertical = 0;
                fall = Mathf.Max(0,ceiling.distance-Skin);
            }
            feet.y += fall;
        }
        transform.position = feet;
    }

    static bool Floor(Vector3 feet, float depth, out float height)
    {
        const float probe = Radius - Skin;
        // A shallow cast also supports the boot on the lip of a roof while walking off.
        if (Physics.SphereCast(feet+Up*(probe+Skin),probe,Vector3.down,out var hit,depth+Skin,
                              World,Ignore) && hit.normal.y > .05f)
        {
            height = hit.point.y;
            return true;
        }
        height = 0;
        return false;
    }

    static bool Cast(Vector3 p, Vector3 dir, float distance, out RaycastHit hit)
    {
        return Physics.CapsuleCast(p+Up*(Radius+Skin),p+Up*(Height-Radius),Radius,
                                   dir,out hit,distance+Skin,World,Ignore);
    }

    Vector3 Slide(Vector3 p, Vector3 delta)
    {
        for (int i=0; i<3 && delta.sqrMagnitude>1e-10f; i++)
        {
            float distance = delta.magnitude;
            Vector3 dir = delta/distance;
            if (!Cast(p,dir,distance,out var hit)) return p+delta;
            float ledge = hit.collider.bounds.max.y - p.y;
            if (grounded && ledge>0 && ledge<=Step && !Cast(p+Up*ledge,dir,distance,out _))
                return p + Up*ledge + delta;
            Vector3 advance = dir*Mathf.Max(0,hit.distance-Skin);
            p += advance;
            Vector3 side = Vector3.ProjectOnPlane(hit.normal,Up).normalized;
            delta = Vector3.ProjectOnPlane(delta-advance,side);
        }
        return p;
    }

    bool BeginClimb(Vector3 feet, Vector3 forward)
    {
        if (!Physics.Raycast(feet+Up*.49f,forward,out var hit,.86f,World,Ignore)
            || System.Array.IndexOf(ledges,hit.collider)<0 || Vector3.Dot(forward,-hit.normal)<.63f)
            return false;
        float top = hit.collider.bounds.max.y;
        float lift = top-feet.y;
        if (lift < .55f || lift>1.48f) return false;
        Vector3 landing = hit.point - hit.normal*.49f;
        landing.y = top;
        // Reject a glancing grip at a corner, an occupied landing or a blocked approach.
        Vector3 across = Vector3.Cross(Up,hit.normal)*Radius;
        if (!hit.collider.bounds.Contains(landing+across-Up*.04f)
            || !hit.collider.bounds.Contains(landing-across-Up*.04f)
            || Cast(feet,Up,lift+.06f,out _)
            || Cast(feet+Up*lift,(landing-feet-Up*lift).normalized,
                    (landing-feet-Up*lift).magnitude,out _)) return false;
        start = feet;
        end = landing;
        time = 0;
        duration = .45f+.25f*lift;
        vertical = 0;
        velocity = Vector3.zero;
        grounded = false;
        transform.rotation = Quaternion.LookRotation(-hit.normal);
        return true;
    }
}
