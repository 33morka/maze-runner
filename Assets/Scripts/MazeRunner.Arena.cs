using System.Collections.Generic;
using UnityEngine;

public partial class MazeRunner
{
    const int MaxHearts = 3;
    int hearts = MaxHearts;
    float burstTime, chaseDelay;
    Mesh spikeMesh;
    Transform hunter, skyOrb;
    Vector3 orbOrigin;
    readonly Queue<Vector3> trail = new Queue<Vector3>();
    readonly List<Transform> fragments = new List<Transform>();
    readonly Dictionary<Vector2Int,Transform> spikeBeds = new Dictionary<Vector2Int,Transform>();
    readonly List<Transform> slidingBeds = new List<Transform>();
    readonly List<Vector3> bedOffsets = new List<Vector3>();
    bool BossLevel => (stage + 1) % 5 == 0;

    // Horizon, playing surface, masonry, illuminated trim.
    readonly string[,] palettes = {
        {"#D08769","#966943","#A45442","#FFE19B"},
        {"#608C80","#30584F","#306C52","#BEF284"},
        {"#85AECE","#3F6684","#427D9D","#C6FCFF"},
        {"#BC7360","#784A41","#9F5542","#FFA769"},
        {"#802F43","#513747","#703F48","#FF9D48"},
        {"#856FA9","#514169","#705187","#E4ADFF"},
        {"#71B4BC","#2D666E","#44827E","#FFB09D"},
        {"#47466E","#363850","#45435E","#7AE3FA"},
        {"#CAAB71","#78634A","#92684A","#FFF39B"},
        {"#505E89","#38445B","#47557A","#B3C5FF"},
        {"#CE92AA","#7E5269","#965B78","#FFD4D9"},
        {"#578F91","#335656","#497280","#A2FFCC"},
        {"#9B6158","#584844","#6D4B49","#FFAE70"},
        {"#727DA1","#424C64","#5E6885","#D4EBFF"},
        {"#502E58","#432F4B","#694163","#FF80BD"}
    };
    string SkyColor => palettes[stage,0];
    string FloorColor => palettes[stage,1];
    string WallColor => palettes[stage,2];
    string AccentColor => palettes[stage,3];

    class Machine
    {
        public Transform body, lamp;
        public bool sweeper, live;
        public float phase;
    }
    readonly Dictionary<Vector2Int, Machine> machines = new Dictionary<Vector2Int, Machine>();

    void AddMachine(Vector3 center,char type,bool leftWall)
    {
        var cell=new Vector2Int(Mathf.RoundToInt(center.x/Cell),Mathf.RoundToInt(center.z/Cell));
        var machine=new Machine { sweeper=type=='V', phase=cell.x*.73f+cell.y*.29f };
        if(machine.sweeper)
        {
            var foot=center+(leftWall?Vector3.left:Vector3.back)*.46f;
            Shape("Sweep motor",PrimitiveType.Cylinder,foot+Vector3.up*.12f,new Vector3(.25f,.12f,.25f),Gold);
            machine.body=Box("Rotating bumper",foot+Vector3.up*.29f,1.12f,.16f,.15f,"#FF634E");
        }
        else
        {
            Box("Pulse tile",center+Vector3.up*.02f,1.52f,.04f,1.52f,"#522C46");
            machine.body=Box("Pulse field",center+Vector3.down*.12f,1.35f,.24f,1.35f,"#FF534F");
            machine.lamp=Box("Countdown stripe",center+Vector3.up*.055f,1.32f,.025f,.13f,Gold);
        }
        machines.Add(cell,machine);
    }

    bool HitsMachine(Vector2Int cell)
    {
        for(int z=-1;z<=1;z++)
        for(int x=-1;x<=1;x++)
        {
            if(!machines.TryGetValue(cell+new Vector2Int(x,z),out var m)) continue;
            Vector3 local=Quaternion.Inverse(m.body.rotation)*(ball.position-m.body.position);
            if(m.sweeper)
            {
                float dx=Mathf.Max(0,Mathf.Abs(local.x)-.56f);
                float dz=Mathf.Max(0,Mathf.Abs(local.z)-.075f);
                if(dx*dx+dz*dz<Radius*Radius) return true;
            }
            else if(m.live && Mathf.Abs(local.x)<.675f+Radius && Mathf.Abs(local.z)<.675f+Radius) return true;
        }
        return false;
    }

    void ResetEncounter()
    {
        machines.Clear();
        hunter = null;
        burstTime = 0;
        trail.Clear();
        fragments.Clear();
        spikeBeds.Clear();
        slidingBeds.Clear();
        bedOffsets.Clear();
    }

    void BuildBackdrop(Vector3 center)
    {
        view.backgroundColor = Colour(SkyColor);
        RenderSettings.fogColor = view.backgroundColor;
        RenderSettings.fogDensity = .017f;
        var rng = new System.Random(3109 + stage);
        float radius = Mathf.Max(Width,Height)*Cell*.72f + 6f;
        for (int i=0; i<48; i++)
        {
            float angle = i*Mathf.PI/24f;
            Vector3 outward = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            Vector3 foot = center + outward*(radius + rng.Next(5)) + Vector3.down*1.5f;
            float height = 3 + rng.Next(8);
            float width = 1.8f + (float)rng.NextDouble()*2f;
            switch(stage)
            {
                case 1: case 6: case 11:
                    Shape("Trunk",PrimitiveType.Cylinder,foot+Vector3.up*height*.33f,new Vector3(.6f,height*.33f,.6f),WallColor);
                    Shape("Canopy",PrimitiveType.Sphere,foot+Vector3.up*height*.78f,new Vector3(width*1.5f,height*.5f,width*1.5f),i%4==0?AccentColor:FloorColor);
                    break;
                case 2: case 5: case 10: case 13:
                    var shard=Box("Facet",foot+Vector3.up*height*.4f,width*.7f,height,width*.7f,i%5==0?AccentColor:WallColor);
                    shard.rotation=Quaternion.Euler(12,i*23,25);
                    break;
                case 4: case 7: case 9: case 14:
                    Box("Tower",foot+Vector3.up*height*.5f,width,height,width,WallColor);
                    Box("Light band",foot+Vector3.up*(height-.5f),width+.04f,.23f,width+.04f,AccentColor);
                    break;
                default:
                    Shape("Mesa",PrimitiveType.Cylinder,foot+Vector3.up*height*.3f,new Vector3(width*2,height*.3f,width*2),WallColor);
                    Shape("Upper terrace",PrimitiveType.Cylinder,foot+Vector3.up*height*.72f,new Vector3(width*1.4f,height*.14f,width*1.4f),AccentColor);
                    break;
            }
        }
        orbOrigin=center+new Vector3(radius*.4f,radius*.55f,radius);
        skyOrb=Shape("Horizon sun",PrimitiveType.Sphere,orbOrigin,Vector3.one*(5+stage%4),AccentColor);
    }

    Mesh ToothMesh()
    {
        if (spikeMesh) return spikeMesh;
        Vector3[] corners={new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1)};
        var vertices=new List<Vector3>();
        var indices=new List<int>();
        for(int i=0;i<4;i++)
        {
            vertices.Add(corners[i]); vertices.Add(corners[(i+1)%4]); vertices.Add(Vector3.up);
            indices.Add(i*3); indices.Add(i*3+1); indices.Add(i*3+2);
        }
        spikeMesh=new Mesh { name="Pyramid teeth" };
        spikeMesh.SetVertices(vertices);
        spikeMesh.SetTriangles(indices,0);
        spikeMesh.RecalculateNormals();
        return spikeMesh;
    }

    void AddSpikes(Vector3 center,bool leftWall)
    {
        var cell=new Vector2Int(Mathf.RoundToInt(center.x/Cell),Mathf.RoundToInt(center.z/Cell));
        Vector3 offset=(leftWall?Vector3.left:Vector3.back)*.62f;
        var basePlate=Box("Spike sled",center+offset+Vector3.up*.04f,.36f,.08f,.36f,"#BF4844");
        spikeBeds.Add(cell,basePlate);
        for(int i=0;i<3;i++)
        {
            float angle=i*Mathf.PI*2/3;
            Vector3 p=basePlate.position+new Vector3(Mathf.Cos(angle)*.09f,.04f,Mathf.Sin(angle)*.09f);
            var tooth=Shape("Spike",PrimitiveType.Cube,p,new Vector3(.085f,.36f,.085f),Ivory);
            tooth.GetComponent<MeshFilter>().sharedMesh=ToothMesh();
            tooth.SetParent(basePlate,true);
        }
        if(stage>=5 && spikeBeds.Count%3==0)
        {
            slidingBeds.Add(basePlate);
            bedOffsets.Add(offset);
        }
    }

    bool HitsSpikes(Vector2Int cell)
    {
        // Include adjacent cells because a sphere can graze a tooth across a seam.
        for(int z=-1;z<=1;z++)
        for(int x=-1;x<=1;x++)
        {
            if(!spikeBeds.TryGetValue(cell+new Vector2Int(x,z),out var bed)) continue;
            Vector3 gap=ball.position-bed.position;
            if(gap.x*gap.x+gap.z*gap.z < .44f*.44f) return true;
        }
        return false;
    }

    void AnimateArena()
    {
        foreach(var m in machines.Values)
        {
            if(m.sweeper)
            {
                m.body.rotation=Quaternion.Euler(0,elapsed*(70+stage*3)+m.phase*60,0);
                continue;
            }
            float cycle=Mathf.Repeat(elapsed+m.phase,3.8f);
            m.live=cycle>=2.95f;
            var p=m.body.position;
            p.y=m.live?.18f:-.13f;
            m.body.position=p;
            m.lamp.gameObject.SetActive(cycle>=2f && !m.live);
        }
        skyOrb.position=orbOrigin+Vector3.up*Mathf.Sin(Time.time*.5f)*.8f;
        for(int i=0;i<slidingBeds.Count;i++)
        {
            var bed=slidingBeds[i];
            var p=bed.position;
            var center=new Vector3(Mathf.Round(p.x/Cell)*Cell,p.y,Mathf.Round(p.z/Cell)*Cell);
            bed.position=center+bedOffsets[i]*(.45f+.55f*Mathf.Cos(elapsed*2f+i));
        }
    }

    bool UpdateHunter(Vector3 previous)
    {
        if (!BossLevel || lockedGates.Count>0) return false;
        if (!hunter)
        {
            hunter=Shape("The Warden",PrimitiveType.Sphere,previous,Vector3.one*.86f,"#50253F");
            for(int i=0;i<6;i++)
            {
                float angle=i*Mathf.PI/3;
                var spike=Shape("Warden crown",PrimitiveType.Cube,previous+new Vector3(.3f*Mathf.Cos(angle),.27f,.3f*Mathf.Sin(angle)),new Vector3(.12f,.34f,.12f),Red);
                spike.GetComponent<MeshFilter>().sharedMesh=ToothMesh();
                spike.SetParent(hunter,true);
            }
            Shape("Warden eye",PrimitiveType.Sphere,previous+Vector3.up*.38f,Vector3.one*.25f,Mint).SetParent(hunter,true);
            chaseDelay=5f;
        }
        if ((ball.position-previous).sqrMagnitude>.000001f) trail.Enqueue(ball.position);
        chaseDelay-=Time.deltaTime;
        if(chaseDelay>0) return false;
        float distance=(2.8f + stage*.09f)*Mathf.Min(Time.deltaTime,.05f);
        while(distance>0 && trail.Count>0)
        {
            Vector3 point=trail.Peek();
            float segment=Vector3.Distance(hunter.position,point);
            hunter.position=Vector3.MoveTowards(hunter.position,point,distance);
            if(segment>distance) break;
            distance-=segment;
            trail.Dequeue();
        }
        return Vector3.Distance(hunter.position,ball.position)<.62f;
    }

    void PopBall()
    {
        hearts--;
        burstTime=1.2f;
        ball.gameObject.SetActive(false);
        for(int i=0;i<12;i++)
            fragments.Add(Shape("Marble fragment",PrimitiveType.Sphere,ball.position,Vector3.one*.14f,i%3==0?Ivory:Red));
    }

    bool UpdateBurst()
    {
        AnimateArena();
        if(burstTime<=0) return false;
        burstTime-=Time.deltaTime;
        float age=1.2f-Mathf.Max(0,burstTime);
        for(int i=0;i<fragments.Count;i++)
        {
            float angle=i*Mathf.PI/6;
            fragments[i].position=ball.position+new Vector3(Mathf.Cos(angle)*age,Mathf.Max(-.2f,age*(2.5f-3f*age)),Mathf.Sin(angle)*age);
            fragments[i].localScale=Vector3.one*.14f*Mathf.Clamp01(1-age/1.2f);
        }
        if(burstTime<=0) LoadStage(hearts==0?0:stage);
        return true;
    }
}
