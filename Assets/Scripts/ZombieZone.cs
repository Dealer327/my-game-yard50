using UnityEngine;

// Only the procedural zombie rig gets these volumes. Layer 2 is excluded from
// the walker's movement, sight queries and the courtyard navigation bake.
public sealed class ZombieZone : MonoBehaviour
{
    public enum Part { Head, Body, ArmA, ArmB, LegA, LegB }
    public YardZombie Owner { get; private set; }
    public Part Region { get; private set; }
    public Collider Volume { get; private set; }

    public static ZombieZone Attach(Transform joint, YardZombie owner, Part part,
                                    Vector3 center, Vector3 size)
    {
        var zone = joint.gameObject.AddComponent<ZombieZone>();
        zone.Owner = owner;
        zone.Region = part;
        joint.gameObject.layer = 2;
        if (part == Part.Head)
        {
            var sphere = joint.gameObject.AddComponent<SphereCollider>();
            sphere.center = center;
            sphere.radius = .136f;
            zone.Volume = sphere;
        }
        else
        {
            var box = joint.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            zone.Volume = box;
        }
        return zone;
    }
}
