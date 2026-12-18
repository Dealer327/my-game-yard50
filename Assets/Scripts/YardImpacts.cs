using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Transient world-space graphics. One renderer and a bounded ring of surface marks.
sealed class YardImpacts
{
    struct Contact
    {
        public Vector3 from, point, normal;
        public float born;
        public Color tint;
        public bool moving;
    }

    readonly Contact[] contacts = new Contact[48];
    readonly List<Vector3> vertices = new(2048);
    readonly List<Color> colors = new(2048);
    readonly List<int> indices = new(4096);
    readonly Mesh mesh = new Mesh { name = "Yard contacts" };
    readonly Material material;
    readonly GameObject root;
    int next, count;

    public YardImpacts()
    {
        root = new GameObject("Surface feedback");
        mesh.MarkDynamic();
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = root.AddComponent<MeshRenderer>();
        material = new Material(Resources.Load<Shader>("Yard50/YardFX"));
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    public void Add(Vector3 from, RaycastHit hit, bool moving)
    {
        Transform parent = hit.collider.transform.parent;
        string id = parent ? parent.name : hit.collider.name;
        bool wood = id=="Freight" || id=="Playground" || id.StartsWith("Birch");
        bool metal = id=="Van" || id=="Sedan" || id.StartsWith("Garage");
        contacts[next] = new Contact {
            from=from, point=hit.point+hit.normal*.008f, normal=hit.normal, born=Time.time,
            moving=moving,
            tint=moving ? new Color(.42f,.07f,.035f) :
                 metal ? new Color(3,1.25f,.25f) : wood ? new Color(.84f,.45f,.18f) : new Color(.66f,.63f,.56f)
        };
        next = (next+1)%contacts.Length;
        count = Mathf.Min(count+1,contacts.Length);
    }

    public void Draw(Transform camera)
    {
        if (count == 0) return;
        vertices.Clear();
        colors.Clear();
        indices.Clear();
        bool any = false;
        for (int i=0;i<count;i++)
        {
            var c = contacts[i];
            float age = Time.time-c.born;
            if (age >= (c.moving ? .35f : 14)) continue;
            any = true;
            Vector3 normal = c.normal;
            Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y)>.9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(normal,u);
            if (!c.moving)
            {
                float fade = Mathf.Clamp01(14-age);
                Disc(c.point,u,v,.053f,new Color(.44f,.38f,.29f,.52f*fade));
                Disc(c.point,u,v,.038f,new Color(.012f,.009f,.007f,.94f*fade));
            }
            if (age>.35f) continue;
            if (age<.067f)
            {
                Vector3 half = (c.point-c.from)*.5f;
                Vector3 width = Vector3.Cross(half,camera.forward).normalized*.009f;
                Quad(c.from+half,half,width,new Color(3,1.58f,.52f,1-age/.067f));
                Disc(c.from,camera.right,camera.up,.086f,new Color(5,2,.4f,.92f));
                Disc(c.point,camera.right,camera.up,.068f,c.tint);
            }
            for (int j=0;j<9;j++)
            {
                float a = i*3.7f+j*2.4f;
                Vector3 tangent = u*Mathf.Sin(a)+v*Mathf.Cos(a);
                Vector3 scatter = tangent*(.35f+j*.17f)+normal*(.75f+(j%4)*.43f);
                Vector3 offset = scatter*age+Physics.gravity*(age*age*.5f);
                if (Vector3.Dot(offset,normal)<0) continue;
                Color color = c.tint;
                color.a = 1-age/.35f;
                Quad(c.point+offset,scatter.normalized*.026f,camera.right*.013f,color);
            }
        }
        mesh.Clear();
        if (!any) { next=count=0; return; }
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices,0);
    }

    void Disc(Vector3 p,Vector3 u,Vector3 v,float radius,Color color)
    {
        int start=vertices.Count;
        for (int j=0;j<8;j++)
        {
            float angle=j*Mathf.PI*.25f;
            vertices.Add(p+(u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*radius);
            colors.Add(color);
            if (j<2) continue;
            indices.Add(start); indices.Add(start+j-1); indices.Add(start+j);
        }
    }

    void Quad(Vector3 p,Vector3 a,Vector3 b,Color color)
    {
        int n=vertices.Count;
        vertices.Add(p-a-b); vertices.Add(p+a-b); vertices.Add(p+a+b); vertices.Add(p-a+b);
        for (int j=0;j<4;j++) colors.Add(color);
        indices.Add(n); indices.Add(n+1); indices.Add(n+2);
        indices.Add(n); indices.Add(n+2); indices.Add(n+3);
    }

    public void Dispose()
    {
        Object.Destroy(root);
        Object.Destroy(mesh);
        Object.Destroy(material);
    }
}
