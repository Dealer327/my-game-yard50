using UnityEngine;
using static UnityEngine.Mathf;
using Part = ZombieZone.Part;

public class SurvivorPose : MonoBehaviour
{
    sealed class Side
    {
        public Transform thigh, shin, boot, arm, forearm;
    }

    readonly Side[] sides = { new Side(), new Side() };
    Transform hips, chest, head;
    float phase, motion, run;
    Vector3 strideDirection = Vector3.forward;
    Transform[] dropped;

    void Awake() => Prepare();

    public void AddZombieZones(YardZombie owner)
    {
        if (!Prepare()) return;
        dropped = new Transform[4];
        void Zone(Transform joint,Part part,Vector3 center,Vector3 size) =>
            ZombieZone.Attach(joint,owner,part,center,size);
        Zone(head,Part.Head,new Vector3(0,.123f,.065f),Vector3.zero);
        Zone(chest,Part.Body,new Vector3(0,.245f,0),new Vector3(.38f,.49f,.275f));
        Zone(hips,Part.Body,Vector3.zero,new Vector3(.35f,.20f,.26f));
        for (int i=0;i<2;i++)
        {
            var b=sides[i];
            Part arm=i==0 ? Part.ArmA : Part.ArmB;
            Part leg=i==0 ? Part.LegA : Part.LegB;
            Zone(b.arm,arm,new Vector3(Sign(b.arm.localPosition.x)*.015f,-.13f,0),new Vector3(.145f,.37f,.16f));
            Zone(b.forearm,arm,Vector3.down*.21f,new Vector3(.114f,.44f,.12f));
            Zone(b.thigh,leg,Vector3.down*.21f,new Vector3(.166f,.42f,.18f));
            Zone(b.shin,leg,Vector3.down*.20f,new Vector3(.14f,.41f,.15f));
            Zone(b.boot,leg,new Vector3(0,-.02f,.05f),new Vector3(.15f,.12f,.26f));
        }
    }

    public void DropLimb(Part part)
    {
        int index = (int)part-(int)Part.ArmA;
        Side side = sides[index%2];
        Transform joint = index<2 ? side.arm : side.thigh;
        float outward = Sign(joint.localPosition.x);
        foreach (var zone in joint.GetComponentsInChildren<ZombieZone>()) zone.Volume.enabled=false;
        joint.SetParent(null,true);
        dropped[index] = joint;
        StartCoroutine(Settle(joint,index<2 ? side.forearm : side.shin,outward,index<2));
    }

    System.Collections.IEnumerator Settle(Transform joint,Transform lower,float side,bool arm)
    {
        Vector3 start = joint.position;
        Quaternion rotation = joint.rotation;
        Vector3 end = start+transform.right*(side*.38f);
        end.y = transform.position.y;
        if (Physics.Raycast(end+Vector3.up*.6f,Vector3.down,out var floor,2,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            end.y = floor.point.y;
        end.y += arm ? .078f : .105f;
        Quaternion flat=transform.rotation*Quaternion.Euler(0,side*36,0)*Quaternion.Euler(90,0,0);
        Quaternion bend=lower.localRotation;
        for (float elapsed=0;elapsed<.48f;elapsed+=Time.deltaTime)
        {
            float t=elapsed/.48f;
            Vector3 p=Vector3.Lerp(start,end,t);
            p.y=Mathf.Lerp(start.y,end.y,t*t)+.09f*Sin(PI*t);
            joint.SetPositionAndRotation(p,Quaternion.Slerp(rotation,flat,SmoothStep(0,1,t)));
            lower.localRotation=Quaternion.Slerp(bend,Quaternion.identity,t);
            yield return null;
        }
        joint.SetPositionAndRotation(end,flat);
        lower.localRotation=Quaternion.identity;
    }

    void OnDestroy()
    {
        if (dropped==null) return;
        foreach (var piece in dropped)
            if (piece) Destroy(piece.gameObject);
    }

    public void Shamble(float speed, float offset, bool alerted, float prone, bool crawling)
    {
        if (!Prepare()) return;
        float dt = Time.deltaTime;
        motion = MoveTowards(motion,Clamp01(speed/.62f),dt*4);
        phase = Repeat(phase+speed*dt*5.6f,2*PI);
        float t = phase+offset;
        float sway = Sin(t)*motion;
        float idle = Sin(Time.time*1.7f+offset);
        float slump = 19+idle*2+motion*4;
        float down=SmoothStep(0,1,prone);
        float drag=crawling ? Sin(phase*1.75f+offset)*Clamp01(speed/.3f) : 0;
        hips.localPosition = Vector3.Lerp(new Vector3(.034f*sway,.873f-.023f*sway*sway,0),
                                          new Vector3(.025f*drag,.166f,-.12f),down);
        hips.localRotation = Quaternion.Euler(90*down,0,0);
        chest.localRotation = Quaternion.Slerp(Quaternion.Euler(slump,8*sway,4*idle-6*sway),
            Quaternion.Euler(crawling ? -14 : 0,4*drag,0),down);
        head.localRotation = Quaternion.Slerp(Quaternion.Euler(-slump*.47f,9*idle,12*Cos(offset)+5*sway),
            crawling ? Quaternion.Euler(-35,6*drag,0) : Quaternion.Euler(0,57,0),down);
        for (int i=0;i<2;i++)
        {
            Side limb = sides[i];
            float sign = i==0 ? 1 : -1;
            float side = Sign(limb.arm.localPosition.x);
            float lift = Max(0,sign*Cos(t))*motion;
            float bend = 14+lift*(i==0 ? 32 : 19);
            float step = -bend*.5f-sign*sway*14;
            if (limb.thigh.parent)
            {
                limb.thigh.localRotation = Quaternion.Euler(Lerp(step,-3,down),0,side*Lerp(3,12,down));
                limb.shin.localRotation = Quaternion.Euler(Lerp(bend,10,down),0,0);
                limb.boot.localRotation = Quaternion.Euler(Lerp(-step-bend+lift*9,-24,down),0,0);
            }
            if (!limb.arm.parent) continue;
            float reach = (alerted ? 46 : 18) + 13*sign+6*idle-8*sway*sign;
            Quaternion rest = Quaternion.Euler(crawling ? 16 : 5,0,side*(crawling ? 108+drag*sign*32 : 47));
            limb.arm.localRotation = Quaternion.Slerp(Quaternion.Euler(-slump-reach,0,side*13),rest,down);
            limb.forearm.localRotation = Quaternion.Slerp(Quaternion.Euler(-13-6*sign,0,-side*6),
                Quaternion.Euler(crawling ? -10 : -6,0,side*(crawling ? 64 : 18)),down);
        }
    }

    bool Prepare()
    {
        if (hips) return true;
        if (transform.childCount != 1) return false;
        var meshes = transform.GetComponentsInChildren<MeshRenderer>(true);
        if (meshes.Length < 13) return false;
        Transform Mesh(string id) => System.Array.Find(meshes, m => m.name == id).transform;
        Vector3 Center(string id)
        {
            var t = Mesh(id);
            return transform.InverseTransformPoint(t.TransformPoint(t.GetComponent<MeshFilter>().sharedMesh.bounds.center));
        }

        // Toe overhang identifies forward even when importer mirrors X or turns the model.
        if (Center("BootA").z < 0)
            transform.GetChild(0).RotateAround(transform.position, transform.up, 180);
        float side = Sign(Center("ThighA").x);
        Transform Joint(string id, Transform parent, float x, float y)
        {
            var t = new GameObject(id + "Pivot").transform;
            t.SetParent(parent, false);
            t.position = transform.TransformPoint(x,y,0);
            Mesh(id).SetParent(t, true);
            return t;
        }

        hips = Joint("Hips", transform, 0, .90f);
        chest = Joint("Chest", hips, 0, .99f);
        head = Joint("Head", chest, 0, 1.51f);
        for (int i=0; i<2; i++, side=-side)
        {
            var k = i==0 ? "A" : "B";
            var b = sides[i];
            b.thigh = Joint("Thigh"+k, hips, side*.10f, .90f);
            b.shin = Joint("Shin"+k, b.thigh, side*.10f, .49f);
            b.boot = Joint("Boot"+k, b.shin, side*.10f, .08f);
            b.arm = Joint("Arm"+k, chest, side*.242f, 1.37f);
            b.forearm = Joint("Forearm"+k, b.arm, side*.264f, 1.07f);
        }
        return true;
    }

    // The procedural rig has the palms inside the forearm meshes, not separate hand bones.
    public void HoldProp(Transform prop, float change)
    {
        if (!hips) return;
        foreach (var b in sides)
        {
            bool right = b.arm.localPosition.x > 0;
            Vector3 palm = prop.TransformPoint(right ? new Vector3(.016f,-.076f,.04f)
                                                     : new Vector3(-.04f,-.052f,.31f));
            if (!right) palm = Vector3.Lerp(palm,transform.TransformPoint(-.18f,.94f,.22f),change);
            Vector3 shoulder = b.arm.position;
            Vector3 reach = palm-shoulder;
            Vector3 axis = reach.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(-transform.up + transform.right*(right ? .58f : -.58f),axis).normalized;
            float upper = b.forearm.localPosition.magnitude;
            const float lower = .35f;
            float length = Clamp(reach.magnitude,.08f,upper+lower-.001f);
            float along = (upper*upper-lower*lower+length*length)/(2*length);
            Vector3 elbow = axis*along+bend*Sqrt(Max(0,upper*upper-along*along));
            b.arm.rotation = transform.rotation*Quaternion.FromToRotation(b.forearm.localPosition,transform.InverseTransformDirection(elbow));
            b.forearm.rotation = transform.rotation*Quaternion.FromToRotation(Vector3.down,transform.InverseTransformDirection(palm-b.forearm.position));
        }
    }

    public void SetPose(Vector3 localVelocity, bool grounded, float verticalSpeed, float climb)
    {
        if (!Prepare()) return;
        float dt = Time.deltaTime;
        float speed = localVelocity.magnitude;
        if (speed > .05f)
            strideDirection = Vector3.MoveTowards(strideDirection,localVelocity/speed,dt*14);
        motion = MoveTowards(motion, Clamp01(speed/1.5f), dt*8);
        run = MoveTowards(run, InverseLerp(2.25f,5.4f,speed), dt*5);
        float pull = climb < 0 ? 0 : Sin(PI*climb);
        float air = grounded || climb >= 0 ? 0 : 1;
        float walk = motion*(1-air)*(1-pull);
        phase = Repeat(phase + dt*Lerp(3.5f*speed,11.4f,run)*walk,2*PI);
        float stride = Sin(phase);
        float breath = Sin(Time.time*2.7f);
        float drop = walk*(.013f + (.062f+.042f*run)*stride*stride)+.12f*pull;
        hips.localPosition = Vector3.up*(.90f-drop);
        float lean = 3+walk*(6+11*run)*strideDirection.z+breath+pull*35+air*13;
        float roll = walk*(Cos(phase)*3 - strideDirection.x*(4+4*run));
        chest.localRotation = Quaternion.Euler(lean, 6*walk*stride*Sign(sides[0].arm.localPosition.x), roll);
        head.localRotation = Quaternion.Euler(-lean*.66f, 4*Sin(Time.time*1.3f)*(1-walk),0);

        for (int i=0; i<2; i++)
        {
            var b = sides[i];
            float sign = i==0 ? 1 : -1;
            float swing = stride*sign*walk;
            float lift = Max(0,sign*Cos(phase));
            float reach = (.33f+.09f*run)*swing*strideDirection.z;
            // A side step opens one leg and draws the other in without crossing the boots.
            float side = Sign(b.thigh.localPosition.x);
            float lateral = side*Max(-.052f,side*strideDirection.x*swing*(.22f+.06f*run));
            float length = .82f-drop-walk*lift*lift*(.135f+.23f*run);
            // Solve two equal leg segments from the desired ankle displacement.
            float span = Sqrt(length*length+lateral*lateral);
            float spread = Rad2Deg*Atan2(lateral,length);
            float knee = Rad2Deg*Acos(Clamp01(Sqrt(span*span+reach*reach)/.82f));
            float thigh = -Rad2Deg*Atan2(reach,span)-knee;
            float ankle = lift*run*walk*40;
            float fold = air+pull;
            thigh = Lerp(thigh, i==0 ? -65-45*pull : -10, fold);
            knee = Lerp(knee, 35+16*pull, fold);
            ankle = Lerp(ankle, 15-2*Clamp(verticalSpeed,-5,5), fold);
            b.thigh.localRotation = Quaternion.AngleAxis(spread,Vector3.forward)*Quaternion.Euler(thigh,0,0);
            b.shin.localRotation = Quaternion.Euler(2*knee,0,0);
            b.boot.localRotation = Quaternion.Euler(-thigh-2*knee,0,0)*Quaternion.AngleAxis(-spread,Vector3.forward)
                                   *Quaternion.Euler(ankle,0,0);

            float arm = 4+breath+walk*(7+19*run)+swing*(28+22*run)*strideDirection.z;
            arm = Lerp(arm, -28+sign*32, air);
            arm = Lerp(arm, -134+105*climb, pull);
            b.arm.localRotation = Quaternion.Euler(arm-lean,0,Sign(b.arm.localPosition.x)*(3+air*34));
            b.forearm.localRotation = Quaternion.Euler(-13-walk*(11+46*run)-25*air-39*pull,0,0);
        }
    }
}
