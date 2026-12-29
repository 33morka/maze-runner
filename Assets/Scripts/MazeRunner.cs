using System.Collections.Generic;
using UnityEngine;

public partial class MazeRunner : MonoBehaviour
{
    const float Cell = 1.9f;
    const float Radius = .29f;
    const string Gold = "#E7AF54", Mint = "#68F1C9", Ivory = "#F7E9CB", Red = "#D9453B";
    readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    readonly Dictionary<Vector2Int, Transform> pickups = new Dictionary<Vector2Int, Transform>();
    readonly List<Transform> shutters = new List<Transform>();
    readonly string[] names = { "Sunrise Dunes", "Jade Canopy", "Glacier Run", "Copper Canyon", "Ember Forge", "Amethyst Rift", "Coral Reef", "Midnight City", "Solar Ruins", "Storm Spire", "Rose Quarry", "Aurora Fields", "Cinder Coast", "Lunar Outpost", "Eclipse Core" };
    const string Keys = "KJB", Gates = "DGF";
    readonly string[] lockColors = { Mint, "#809CFF", "#F79952" };
    readonly Dictionary<char, Transform> lockedGates = new Dictionary<char, Transform>();
    Transform board, ball;
    Camera view;
    Vector3 cameraFocus;
    float cameraYaw;
    Quaternion Heading => Quaternion.Euler(0f, cameraYaw, 0f);
    string[] rows;
    int stage, total, coins;
    float elapsed;
    bool finished, started;
    GUIStyle label;
    int Width => rows[0].Length;
    int Height => rows.Length;

    void Start()
    {
        QualitySettings.antiAliasing = 4;
        view = new GameObject("Marble follow camera").AddComponent<Camera>();
        view.transform.SetParent(transform);
        view.orthographic = false;
        view.fieldOfView = 58f;
        view.nearClipPlane = .08f;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Colour("#10232A");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .035f;
        RenderSettings.fogColor = view.backgroundColor;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Colour("#A9BBC2");
        var sun = new GameObject("Softbox").AddComponent<Light>();
        sun.transform.SetParent(transform);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(48, -35, 0);
        sun.intensity = 1.18f;
        sun.color = Colour("#FFF0D5");
        sun.shadows = LightShadows.Soft;
        LoadStage(0);
    }

    static Color Colour(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var color);
        return color;
    }

    Transform Shape(string name, PrimitiveType type, Vector3 pos, Vector3 size, string colour)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(board, false);
        obj.transform.position = pos;
        obj.transform.localScale = size;
        Destroy(obj.GetComponent<Collider>());
        if (!materials.TryGetValue(colour, out var mat))
        {
            mat = new Material(Shader.Find("Standard"));
            mat.color = Colour(colour);
            mat.SetFloat("_Glossiness", .48f);
            if (colour == Gold) mat.SetFloat("_Metallic", .38f);
            if (colour == Mint)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", mat.color * .55f);
            }
            materials.Add(colour, mat);
        }
        obj.GetComponent<Renderer>().sharedMaterial = mat;
        return obj.transform;
    }

    Transform Box(string name, Vector3 p, float w, float h, float d, string color)
    {
        return Shape(name, PrimitiveType.Cube, p, new Vector3(w,h,d), color);
    }

    void LoadStage(int index)
    {
        if (board) { board.gameObject.SetActive(false); Destroy(board.gameObject); }
        board = new GameObject("Marble table").transform;
        board.SetParent(transform);
        stage = index;
        if (stage == 0 && (hearts == 0 || finished)) hearts = MaxHearts;
        ResetEncounter();
        rows = Resources.Load<TextAsset>("Maze" + (stage + 1)).text.Trim().Replace("\r","").Split('\n');
        coins = total = 0;
        elapsed = 0;
        started = finished = false;
        lockedGates.Clear();
        pickups.Clear();
        shutters.Clear();
        var center = new Vector3((Width-1)*.5f, 0, (Height-1)*.5f) * Cell;
        BuildBackdrop(center);
        Box("Lacquered base", center + Vector3.down*.34f, Width*Cell+.42f,.42f,Height*Cell+.42f,"#1B323A");
        Box("Brass inlay", center + Vector3.down*.15f, Width*Cell+.34f,.09f,Height*Cell+.34f,Gold);
        Box("Deep teal playing surface",center + Vector3.down*.085f,Width*Cell+.22f,.17f,Height*Cell+.22f,FloorColor);
        Box("Studio floor", center + Vector3.down*1.58f, 240,.12f,240,SkyColor);
        Box("Plinth", center + Vector3.down*.95f, Width*Cell-.4f,.95f,Height*Cell-.4f,"#243F47");
        for (int z=0; z<Height; z++)
        for (int x=0; x<Width; x++)
        {
            var p = new Vector3(x,0,z) * Cell;
            switch (rows[z][x])
            {
                case '#':
                    int end=x;
                    while(end+1<Width && rows[z][end+1]=='#') end++;
                    float length=(end-x+1)*Cell-.012f;
                    p.x=(x+end)*.5f*Cell;
                    Box("Walnut rail",p+Vector3.up*.21f,length,.42f,Cell-.01f,WallColor);
                    Box("Maple cap",p+Vector3.up*.43f,length,.06f,Cell-.01f,AccentColor);
                    Box("Brass rail trim",p+Vector3.up*.34f,length+.008f,.025f,Cell,Gold);
                    x=end;
                    break;
                case 'S':
                    ball=Shape("Scarlet marble",PrimitiveType.Sphere,p+Vector3.up*Radius,Vector3.one*Radius*2,Red);
                    var band=Shape("Ivory stripe",PrimitiveType.Sphere,ball.position,new Vector3(.586f,.17f,.586f),Ivory);
                    band.SetParent(ball,true);
                    ball.rotation=Quaternion.Euler(15,0,40);
                    break;
                case 'C':
                    var coin=Shape("Brass token",PrimitiveType.Cylinder,p+Vector3.up*.31f,new Vector3(.40f,.045f,.40f),Gold);
                    coin.rotation=Quaternion.Euler(65,0,0);
                    pickups.Add(new Vector2Int(x,z),coin);
                    total++;
                    break;
                case 'K': case 'J': case 'B':
                    string keyColor = lockColors[Keys.IndexOf(rows[z][x])];
                    var key=Box("Key shaft",p+Vector3.up*.24f,.10f,.10f,.5f,keyColor);
                    Shape("Key bow",PrimitiveType.Cylinder,key.position+Vector3.forward*.23f,new Vector3(.28f,.06f,.28f),keyColor).SetParent(key,true);
                    Box("Key tooth",key.position+new Vector3(.08f,0,-.16f),.19f,.1f,.09f,keyColor).SetParent(key,true);
                    pickups.Add(new Vector2Int(x,z),key);
                    break;
                case 'D': case 'G': case 'F':
                    char gate = rows[z][x];
                    var door=Box("Locked gate",p+Vector3.up*.35f,Cell-.05f,.7f,Cell-.05f,"#287A77");
                    Box("Gate lock",door.position+Vector3.up*.36f,.26f,.05f,.26f,lockColors[Gates.IndexOf(gate)]).SetParent(door,true);
                    lockedGates.Add(gate, door);
                    break;
                case 'V': case 'T':
                    AddMachine(p,rows[z][x],rows[z][x-1]=='#');
                    break;
                case 'X':
                    AddSpikes(p, rows[z][x-1]=='#');
                    break;
                case 'H':
                    Box("Shutter track",p,Cell-.05f,.06f,Cell-.05f,"#472F31");
                    shutters.Add(Box("Timed shutter",p,Cell-.07f,.60f,Cell-.07f,Red));
                    break;
                case 'E':
                    Shape("Exit beacon",PrimitiveType.Cylinder,p+Vector3.up*.03f,new Vector3(.91f,.03f,.91f),Mint);
                    Shape("Exit inset",PrimitiveType.Cylinder,p+Vector3.up*.07f,new Vector3(.66f,.02f,.66f),"#145F59");
                    Box("Beacon post",p+new Vector3(-.36f,.62f,.35f),.08f,1.24f,.08f,Gold);
                    Box("Beacon post",p+new Vector3(.36f,.62f,.35f),.08f,1.24f,.08f,Gold);
                    Box("Luminous arch",p+new Vector3(0,1.24f,.35f),.8f,.09f,.1f,Mint);
                    Shape("Exit core",PrimitiveType.Cylinder,p+Vector3.up*.10f,new Vector3(.30f,.02f,.30f),Mint);
                    break;
            }
        }
        cameraYaw = 0f;
        cameraFocus = ball.position;
        PositionCamera();
    }

    void PositionCamera()
    {
        var heading = Heading;
        view.transform.position = cameraFocus + heading * new Vector3(0f, 2.3f, -3.3f);
        view.transform.LookAt(cameraFocus + heading * Vector3.forward * .72f);
    }

    void LateUpdate()
    {
        cameraFocus = Vector3.Lerp(cameraFocus, ball.position, 1f - Mathf.Exp(-18f * Time.deltaTime));
        PositionCamera();
    }

    bool Clear(Vector3 p)
    {
        for(int z=Mathf.RoundToInt((p.z-Radius)/Cell); z<=Mathf.RoundToInt((p.z+Radius)/Cell); z++)
        for(int x=Mathf.RoundToInt((p.x-Radius)/Cell); x<=Mathf.RoundToInt((p.x+Radius)/Cell); x++)
        {
            if(x<0 || z<0 || x>=Width || z>=Height) return false;
            char tile=rows[z][x];
            if(tile=='#' || lockedGates.ContainsKey(tile)) return false;
            if(tile=='H' && ShutterHeight(x,z)>0 && (Mathf.Abs(ball.position.x-x*Cell)>=Cell*.5f+Radius || Mathf.Abs(ball.position.z-z*Cell)>=Cell*.5f+Radius)) return false;
        }
        return true;
    }

    float ShutterHeight(float x,float z) => -.22f+.48f*Mathf.Sin(elapsed * (2f + Mathf.Max(0, stage-2)*.24f) + x + z);

    static int Direction(KeyCode a,KeyCode b) => Input.GetKey(a)||Input.GetKey(b) ? 1 : 0;

    void Update()
    {
        if (UpdateBurst()) return;
        if(Input.GetKeyDown(KeyCode.R)) { LoadStage(stage); return; }
        if(finished)
        {
            if(Input.GetKeyDown(KeyCode.Return)) LoadStage((stage+1)%names.Length);
            return;
        }
        var move=new Vector3(Direction(KeyCode.D,KeyCode.RightArrow)-Direction(KeyCode.A,KeyCode.LeftArrow),0,
            Direction(KeyCode.W,KeyCode.UpArrow)-Direction(KeyCode.S,KeyCode.DownArrow));
        float turn = (Input.GetKey(KeyCode.E) ? 1f : 0f) - (Input.GetKey(KeyCode.Q) ? 1f : 0f);
        cameraYaw = Mathf.Repeat(cameraYaw + turn * 110f * Time.deltaTime, 360f);
        move = Heading * move;
        if(move.sqrMagnitude>0) started=true;
        if(started) elapsed+=Time.deltaTime;
        foreach(var shutter in shutters)
        {
            var pos=shutter.position;
            pos.y=ShutterHeight(pos.x/Cell,pos.z/Cell)-.29f;
            shutter.position=pos;
        }
        foreach(var item in pickups.Values) item.Rotate(Vector3.up,Time.deltaTime*95,Space.World);
        move=move.normalized*(5.6f*Mathf.Min(Time.deltaTime,.05f));
        var old=ball.position;
        var next=old+Vector3.right*move.x;
        if(Clear(next)) ball.position=next;
        next=ball.position+Vector3.forward*move.z;
        if(Clear(next)) ball.position=next;
        var delta=ball.position-old;
        if(delta.sqrMagnitude>0) ball.Rotate(Vector3.Cross(Vector3.up,delta).normalized,delta.magnitude/Radius*Mathf.Rad2Deg,Space.World);
        var cell=new Vector2Int(Mathf.RoundToInt(ball.position.x/Cell),Mathf.RoundToInt(ball.position.z/Cell));
        if(pickups.TryGetValue(cell,out var pickup))
        {
            int keyIndex = Keys.IndexOf(rows[cell.y][cell.x]);
            if(keyIndex >= 0)
            {
                char gate = Gates[keyIndex];
                lockedGates[gate].gameObject.SetActive(false);
                lockedGates.Remove(gate);
            }
            else coins++;
            pickups.Remove(cell);
            Destroy(pickup.gameObject);
        }
        if (HitsMachine(cell) || HitsSpikes(cell) || UpdateHunter(old)) { PopBall(); return; }
        finished=rows[cell.y][cell.x]=='E';
    }

    void Panel(Rect rect,string color)
    {
        GUI.color=Colour(color);
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color=Color.white;
    }

    void Text(Rect rect,string value,int size,string color,TextAnchor align, bool bold=false)
    {
        if(label==null) label=new GUIStyle(GUI.skin.label);
        label.fontSize=size;
        label.alignment=align;
        label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
        label.normal.textColor=Colour(color);
        GUI.Label(rect,value,label);
    }

    void OnGUI()
    {
        if(!board) return;
        float scale=Mathf.Min(Screen.width/800f,Screen.height/520f);
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        float w=Screen.width/scale,h=Screen.height/scale;
        Panel(new Rect(0,0,w,60),"#10232A");
        Panel(new Rect(20,54,w-40,1),"#5B655D");
        Text(new Rect(24,0,215,28),"MAZE RUNNER",21,Ivory,TextAnchor.MiddleLeft,true);
        Text(new Rect(w/2-130,4,260,47),$"{stage+1:00} of {names.Length:00}   /   {names[stage]}",19,Gold,TextAnchor.MiddleCenter);
        Text(new Rect(24,26,220,26),new string('♥',hearts) + new string('♡',MaxHearts-hearts),19,"#FF8073",TextAnchor.MiddleLeft);
        string time=$"{(int)elapsed/60:00}:{elapsed%60:00.0}";
        Text(new Rect(w-245,4,220,47),$"Coins  {coins}/{total}      {time}",18,Ivory,TextAnchor.MiddleRight);
        string hint=stage==0?"Reach the mint beacon":lockedGates.Count>0?$"Find matching keys   |   Gates left: {lockedGates.Count}":"Cross when the red shutters drop";
        if (stage==0) hint="Avoid the spikes. Reach the mint beacon.";
        if (BossLevel) hint=hunter ? (chaseDelay>0 ? "RUN! The Warden is waking up" : "WARDEN IN PURSUIT  •  Reach the exit") : "Escape stage  •  The last key wakes the Warden";
        if (burstTime>0) hint=hearts==0 ? "Out of hearts  •  Returning to level 1" : "Marble burst  •  Restarting this level";
        Panel(new Rect(0,h-42,w,42),SkyColor);
        Text(new Rect(24,h-44,w-340,40),hint,16,Mint,TextAnchor.MiddleLeft);
        Text(new Rect(w-350,h-44,326,40),"WASD / Arrows    Q / E  Orbit    R  Restart",15,Ivory,TextAnchor.MiddleRight);
        if(!finished) return;
        var card=new Rect(w/2-185,h/2-94,370,188);
        Panel(card,"#12282F");
        Panel(new Rect(card.x,card.y,card.width,3),Gold);
        Text(new Rect(card.x,card.y+18,370,45),stage==names.Length-1?"All mazes cleared":"Stage cleared",32,Ivory,TextAnchor.MiddleCenter,true);
        Text(new Rect(card.x,card.y+65,370,38),$"{time}      •      {coins}/{total} coins",19,Gold,TextAnchor.MiddleCenter);
        var button=new Rect(card.x+55,card.y+117,260,47);
        Panel(button,"#33706C");
        Text(button,stage==names.Length-1?"Play again   ↵":"Next maze   ↵",20,Ivory,TextAnchor.MiddleCenter,true);
        if(GUI.Button(button,GUIContent.none,GUIStyle.none)) LoadStage((stage+1)%names.Length);
    }

    void OnDestroy()
    {
        if (spikeMesh) Destroy(spikeMesh);
        foreach(var material in materials.Values) Destroy(material);
    }
}

