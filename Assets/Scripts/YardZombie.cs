using UnityEngine;
using UnityEngine.AI;
using Part = ZombieZone.Part;

[RequireComponent(typeof(NavMeshAgent))]
public sealed class YardZombie : MonoBehaviour
{
    public enum Behaviour { Idle, Investigating, Following }
    public Behaviour State { get; private set; }
    public enum Condition { Walking, KnockedDown, Crawling, Immobile, Dead }
    public Condition Body { get; private set; }
    public bool PermanentStop => Body is Condition.Immobile or Condition.Dead;
    const int BreakAt = 3;
    readonly int[] hits = new int[6];
    float prone, recoverAt;

    NavMeshAgent agent;
    Transform player;
    SurvivorPose pose;
    Vector3 remembered, destination;
    float nextLook, nextRoute, offset, searchUntil;
    bool routed;

    public void Initialize(Transform target, int index)
    {
        player = target;
        pose = GetComponent<SurvivorPose>();
        pose.AddZombieZones(this);
        agent = GetComponent<NavMeshAgent>();
        offset = index*2.39996f;
        // Spawn in the same slouched pose used by Update, even on the menu's paused frame.
        pose.Shamble(0,offset,false,0,false);
        agent.speed = .84f+.12f*Mathf.Sin(offset);
        agent.acceleration = 2.8f;
        agent.radius = .34f;
        agent.height = 1.74f;
        agent.avoidancePriority = 35+index%30;
        agent.updateRotation = false;
        agent.stoppingDistance = .92f;
        nextLook = Time.time+.01f*(index%14);
    }

    public void Contact(Part part)
    {
        if (Body==Condition.Dead) return;
        if (part==Part.Head)
        {
            StopPermanently(Condition.Dead);
            foreach (var zone in GetComponentsInChildren<ZombieZone>()) zone.Volume.enabled=false;
            return;
        }
        if (part==Part.Body)
        {
            if (Body==Condition.Walking && ++hits[(int)part]>=2)
            {
                hits[(int)part]=0;
                Body=Condition.KnockedDown;
                recoverAt=Time.time+1.65f;
                agent.isStopped=true;
            }
            return;
        }
        if (++hits[(int)part]!=BreakAt) return;
        pose.DropLimb(part);
        bool Lost(Part p) => hits[(int)p]>=BreakAt;
        if (Lost(Part.ArmA) && Lost(Part.ArmB) && Lost(Part.LegA) && Lost(Part.LegB))
        {
            StopPermanently(Condition.Immobile);
        }
        else if (Lost(Part.LegA) || Lost(Part.LegB))
        {
            Body=Condition.Crawling;
            agent.isStopped=prone<1;
            agent.height=.55f;
            agent.speed=Lost(Part.ArmA) && Lost(Part.ArmB) ? .16f : .38f;
        }
    }

    void StopPermanently(Condition reason)
    {
        Body=reason;
        State=Behaviour.Idle;
        agent.enabled=false;
    }

    bool UpdateBody()
    {
        if (Body==Condition.Walking) return true;
        bool rising=Body==Condition.KnockedDown && Time.time>=recoverAt;
        prone=Mathf.MoveTowards(prone,rising ? 0 : 1,Time.deltaTime/(rising ? .85f : .47f));
        if (rising && prone==0)
        {
            Body=Condition.Walking;
            agent.isStopped=false;
            routed=false;
            nextLook=nextRoute=0;
            return true;
        }
        if (Body==Condition.Crawling && prone==1)
        {
            if (agent.isStopped)
            {
                agent.isStopped=false;
                routed=false;
                nextLook=nextRoute=0;
            }
            return true;
        }
        pose.Shamble(0,offset,false,prone,false);
        if (PermanentStop && prone==1) enabled=false;
        return false;
    }

    public void Hear(Vector3 point, float radius)
    {
        if (PermanentStop || State==Behaviour.Following || (point-transform.position).sqrMagnitude>radius*radius) return;
        Remember(point,Behaviour.Investigating);
    }

    void Remember(Vector3 point, Behaviour state)
    {
        remembered = point;
        searchUntil = 0;
        if (State!=state)
        {
            State = state;
            nextRoute = 0;
            routed = false;
        }
    }

    bool CanSee()
    {
        Vector3 toPlayer = player.position-transform.position;
        if (toPlayer.sqrMagnitude>13*13) return false;
        toPlayer.y = 0;
        if (Vector3.Dot(transform.forward,toPlayer.normalized)<.5f) return false;
        float height=Body==Condition.Crawling ? .41f : 1.48f;
        return !Physics.Linecast(transform.position+Vector3.up*height,player.position+Vector3.up*1.25f,
                                 Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
    }

    void Update()
    {
        if (Time.deltaTime<=0 || !UpdateBody() || !player || !agent.isOnNavMesh) return;
        if (Time.time >= nextLook)
        {
            nextLook = Time.time+.15f;
            if (CanSee()) Remember(player.position,Behaviour.Following);
            else if (State==Behaviour.Following) Remember(remembered,Behaviour.Investigating);
        }
        if (State!=Behaviour.Idle) Navigate();
        Vector3 direction = agent.desiredVelocity;
        if (direction.sqrMagnitude<.01f && State==Behaviour.Following)
            direction = remembered-transform.position;
        direction.y=0;
        if (direction.sqrMagnitude>.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(direction),120*Time.deltaTime);
        pose.Shamble(agent.velocity.magnitude,offset,State!=Behaviour.Idle,prone,Body==Condition.Crawling);
    }

    void Navigate()
    {
        if (Time.time>=nextRoute && !agent.pathPending)
        {
            nextRoute = Time.time+.3f;
            // A player on a roof is approached from the pavement, never by teleporting.
            Vector3 point = new Vector3(remembered.x,0,remembered.z);
            if ((!routed || (point-destination).sqrMagnitude>.09f) &&
                NavMesh.SamplePosition(point,out var hit,3,NavMesh.AllAreas))
            {
                agent.stoppingDistance = State==Behaviour.Following ? .95f : .45f;
                routed = agent.SetDestination(hit.position);
                destination = point;
            }
        }
        if (State!=Behaviour.Investigating || agent.pathPending) return;
        if (agent.hasPath && agent.remainingDistance>agent.stoppingDistance+.1f) return;
        if (searchUntil==0) searchUntil = Time.time+2.4f;
        if (Time.time<searchUntil) return;
        agent.ResetPath();
        State = Behaviour.Idle;
        routed = false;
    }
}
