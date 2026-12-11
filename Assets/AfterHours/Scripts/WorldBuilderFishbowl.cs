using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
namespace AfterHours
{
    // The ninth chapter's room: a goldfish bowl on the carpet of a giant office, with giant people standing all round it, looking in.
    // Anything that moves or switches on and off while playing is built under one group (FishbowlRoom.changing), which the scene's
    // merging leaves alone. See FishbowlRoom for how it plays.
    public static partial class WorldBuilder
    {
        // How big the giants are next to a person (a goldfish bowl next to a person, turned round), and how far from the bowl they stand.
        const float GiantScale=5.2f,GiantRing=5.2f;
        // Where the player arrives: in the bowl, a little forward of its middle, so the glass in front is a short swing from the seat.
        const float FishbowlSeat=.55f;
        // The giants, by the angle they stand at round the bowl (0 is straight ahead of the seat). Straight ahead is left open, so
        // the room's heading on the far wall can be read between them.
        static readonly float[] GiantAngles={-48,48,-100,100,-152,152};

        // A surface of revolution round the y axis following the bowl's outline, from height `from` to `to`, drawn `inset` inside the
        // glass, between two angles. Optionally closed with a flat disc on top (the water's surface). Heights in the mesh are measured
        // from `baseY`, so the mesh can be scaled down onto that height (the water draining).
        static Mesh Lathe(string name,float from,float to,float inset,int segments,int rings,bool cap,float baseY=0,float a0=0,float a1=360,float grow=0)
        {
            var vs=new List<Vector3>();var ts=new List<int>();var ns=new List<Vector3>();
            bool full=Mathf.Approximately(a1-a0,360);int columns=full?segments:segments+1;
            for(int j=0;j<=rings;j++)
            {
                float y=Mathf.Lerp(from,to,j/(float)rings),r=FishbowlRoom.RadiusAt(y)-inset+grow;
                for(int i=0;i<columns;i++)
                {
                    float a=Mathf.Lerp(a0,a1,i/(float)segments)*Mathf.Deg2Rad;var way=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                    vs.Add(way*r+Vector3.up*(y-baseY));ns.Add(way);
                }
            }
            for(int j=0;j<rings;j++)for(int i=0;i<segments;i++)
            {
                int i1=full?(i+1)%columns:i+1;int a=j*columns+i,b=j*columns+i1,c=(j+1)*columns+i,d=(j+1)*columns+i1;
                ts.AddRange(new[]{a,c,b,b,c,d});
            }
            if(cap)
            {
                int centre=vs.Count;vs.Add(Vector3.up*(to-baseY));ns.Add(Vector3.up);int top=rings*columns;
                for(int i=0;i<segments;i++){int i1=full?(i+1)%columns:i+1;ts.AddRange(new[]{centre,top+i,top+i1});}
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(vs);mesh.SetNormals(ns);mesh.SetTriangles(ts,0);mesh.RecalculateBounds();return mesh;
        }
        static GameObject Surface(string name,Mesh mesh,Material material,Transform parent)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent?parent:Art.Root,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return go;
        }
        // The spilled water: a flat disc of radius 1 with a ragged edge, a centimetre above the floor. It is scaled out as it spreads.
        static Mesh PuddleMesh()
        {
            var random=new System.Random(20261210);const int points=48;
            var vs=new List<Vector3>{Vector3.zero};var ts=new List<int>();
            for(int i=0;i<points;i++){float a=i*Mathf.PI*2/points,r=.86f+.14f*(float)random.NextDouble();vs.Add(new Vector3(Mathf.Sin(a)*r,0,Mathf.Cos(a)*r));}
            for(int i=0;i<points;i++)ts.AddRange(new[]{0,1+i,1+(i+1)%points});
            var mesh=new Mesh{name="Fishbowl puddle"};mesh.SetVertices(vs);mesh.SetTriangles(ts,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        // One crack: lines running out from where the hammer struck, with a few short branches. Built flat, facing +z; shown on the glass at each strike.
        static GameObject GlassCrack(int seed,Transform parent)
        {
            var g=Art.Group("Glass crack",Vector3.zero,parent);var random=new System.Random(seed);float R()=>(float)random.NextDouble();
            int lines=7+seed%3;
            for(int i=0;i<lines;i++)
            {
                float a=(i+R()*.6f)*Mathf.PI*2/lines,length=.12f+R()*.2f;var end=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*length;
                Art.Line("Crack line",Vector3.zero,end,.006f,Art.White,g);
                var mid=end*(.45f+R()*.2f);float b=a+(R()-.5f)*1.4f;
                Art.Line("Crack line",mid,mid+new Vector3(Mathf.Cos(b),Mathf.Sin(b),0)*(length*.45f),.004f,Art.White,g);
            }
            // A ring of short chords round the point of impact, as thick glass crazes.
            for(int i=0;i<6;i++){float a=i*Mathf.PI/3+R()*.3f,b=a+Mathf.PI/3;Art.Line("Crack ring",new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*.05f,new Vector3(Mathf.Cos(b),Mathf.Sin(b),0)*.05f,.004f,Art.White,g);}
            foreach(var r in g.GetComponentsInChildren<Renderer>(true))r.shadowCastingMode=ShadowCastingMode.Off;
            g.gameObject.SetActive(false);return g.gameObject;
        }
        // The emergency hammer: a red handle, a black grip and a steel head with a point on each end. Its grip is at the origin, where the hand holds it,
        // and its head is FishbowlRoom's GlassHammer.head along +z.
        static Grabbable EmergencyHammer(FishbowlRoom room,Vector3 at,Transform parent)
        {
            var h=Art.Group("Emergency hammer",at,parent);h.localRotation=Quaternion.Euler(-80,-30,0);
            const float head=.42f;
            Art.Box("Hammer grip",new Vector3(0,0,-.02f),new Vector3(.034f,.034f,.15f),Art.Ink,false,h,.008f);
            Art.Box("Hammer handle",new Vector3(0,0,.2f),new Vector3(.03f,.03f,.32f),Art.Coral,false,h,.006f);
            Art.Box("Hammer collar",new Vector3(0,0,head-.035f),new Vector3(.042f,.042f,.03f),Art.Metal,false,h,.004f);
            Art.Box("Hammer head",new Vector3(0,0,head),new Vector3(.17f,.05f,.05f),Art.Metal,false,h,.006f);
            for(int s=-1;s<=1;s+=2)Art.Facet("Hammer point",new Vector3(s*.1f,0,head),new Vector3(.045f,.06f,.045f),Art.Metal,6,h).transform.localRotation=Quaternion.Euler(0,0,s>0?-90:90);
            var box=h.gameObject.AddComponent<BoxCollider>();box.center=new Vector3(0,0,.2f);box.size=new Vector3(.08f,.07f,.52f);
            var body=h.gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.interpolation=RigidbodyInterpolation.Interpolate;
            var grab=h.gameObject.AddComponent<Grabbable>();grab.label="The emergency hammer";grab.room=FishbowlRoom.Room;grab.tool=true;room.hammer=grab;
            var swing=h.gameObject.AddComponent<GlassHammer>();swing.room=room;swing.grabbable=grab;swing.head=head;
            return grab;
        }
        // One giant, built at a person's size facing +z and scaled up afterwards, so every bevel grows with it.
        // What it holds: 0 nothing (hands by its sides), 1 a phone held up to film you, 2 a clipboard, 3 a mug.
        static void Giant(Transform parent,float angle,Material skin,Material hair,Material top,Material legs,int holds,bool skirt,bool tie,bool glasses)
        {
            var way=Quaternion.Euler(0,angle,0)*Vector3.forward;
            var g=Art.Group("Giant",way*GiantRing,parent);g.localRotation=Quaternion.LookRotation(-way,Vector3.up);
            // Shoes and legs.
            for(int s=-1;s<=1;s+=2)
            {
                Art.Box("Giant shoe",new Vector3(s*.11f,.04f,.04f),new Vector3(.12f,.08f,.28f),Art.Ink,false,g,.02f);
                if(skirt)Art.Box("Giant leg",new Vector3(s*.1f,.4f,0),new Vector3(.11f,.66f,.12f),skin,false,g,.03f);
                else Art.Box("Giant leg",new Vector3(s*.11f,.49f,0),new Vector3(.15f,.84f,.17f),legs,false,g,.03f);
            }
            if(skirt)Art.Facet("Giant skirt",new Vector3(0,.83f,0),new Vector3(.46f,.62f,.32f),legs,8,g).transform.localRotation=Quaternion.Euler(180,0,0);
            else Art.Box("Giant hips",new Vector3(0,.93f,0),new Vector3(.38f,.16f,.2f),legs,false,g,.04f);
            // The body leans in a little toward the bowl, and the head bows to look down into it.
            var body=Art.Group("Giant body",new Vector3(0,.96f,0),g);body.localRotation=Quaternion.Euler(7,0,0);
            Art.Box("Giant torso",new Vector3(0,.3f,0),new Vector3(.42f,.6f,.24f),top,false,body,.06f);
            Art.Box("Giant collar",new Vector3(0,.58f,.01f),new Vector3(.2f,.05f,.2f),top,false,body,.02f);
            if(tie)Art.Box("Giant tie",new Vector3(0,.36f,.125f),new Vector3(.06f,.36f,.02f),Art.Coral,false,body,.01f);
            else{Art.Shape("Giant lanyard",PrimitiveType.Cylinder,new Vector3(0,.5f,0),new Vector3(.22f,.006f,.18f),Art.Navy,false,body);Art.Box("Giant badge",new Vector3(.04f,.3f,.13f),new Vector3(.07f,.09f,.01f),Art.Cream,false,body,.01f);}
            Art.Shape("Giant neck",PrimitiveType.Cylinder,new Vector3(0,.63f,0),new Vector3(.1f,.05f,.1f),skin,false,body);
            var head=Art.Group("Giant head",new Vector3(0,.66f,0),body);head.localRotation=Quaternion.Euler(30,0,0);
            Art.Shape("Giant face",PrimitiveType.Sphere,new Vector3(0,.13f,0),new Vector3(.21f,.26f,.23f),skin,false,head);
            Art.Shape("Giant hair",PrimitiveType.Sphere,new Vector3(0,.19f,-.02f),new Vector3(.23f,.16f,.24f),hair,false,head);
            Art.Shape("Giant nose",PrimitiveType.Sphere,new Vector3(0,.12f,.11f),new Vector3(.035f,.05f,.04f),skin,false,head);
            for(int s=-1;s<=1;s+=2)
            {
                Art.Shape("Giant eye",PrimitiveType.Sphere,new Vector3(s*.045f,.15f,.098f),new Vector3(.028f,.032f,.02f),Art.Ink,false,head);
                Art.Box("Giant brow",new Vector3(s*.045f,.185f,.1f),new Vector3(.05f,.012f,.015f),hair,false,head,.004f);
                Art.Shape("Giant ear",PrimitiveType.Sphere,new Vector3(s*.105f,.13f,0),new Vector3(.03f,.06f,.04f),skin,false,head);
                if(glasses)Art.Box("Giant glasses",new Vector3(s*.045f,.15f,.112f),new Vector3(.055f,.04f,.008f),Art.Ink,false,head,.004f);
            }
            if(glasses)Art.Box("Giant glasses bridge",new Vector3(0,.155f,.112f),new Vector3(.04f,.008f,.008f),Art.Ink,false,head,.002f);
            Art.Box("Giant mouth",new Vector3(0,.07f,.105f),new Vector3(.06f,.01f,.01f),Art.Ink,false,head,.003f);
            // Arms: a shoulder and an elbow each. The right hand holds the prop up in front, the left hangs.
            for(int s=-1;s<=1;s+=2)
            {
                bool holding=holds!=0&&s>0;
                var shoulder=Art.Group("Giant shoulder",new Vector3(s*.26f,.55f,0),body);shoulder.localRotation=holding?Quaternion.Euler(-30,0,s*6):Quaternion.Euler(4,0,s*8);
                Art.Box("Giant upper arm",new Vector3(0,-.15f,0),new Vector3(.11f,.32f,.12f),top,false,shoulder,.03f);
                var elbow=Art.Group("Giant elbow",new Vector3(0,-.3f,0),shoulder);elbow.localRotation=holding?Quaternion.Euler(-70,0,0):Quaternion.Euler(-8,0,0);
                Art.Box("Giant forearm",new Vector3(0,-.13f,0),new Vector3(.1f,.28f,.11f),top,false,elbow,.03f);
                var hand=Art.Group("Giant hand",new Vector3(0,-.3f,0),elbow);
                Art.Box("Giant palm",new Vector3(0,-.02f,0),new Vector3(.08f,.1f,.04f),skin,false,hand,.015f);
                if(!holding)continue;
                // The prop, held out over the bowl.
                var prop=Art.Group("Giant prop",new Vector3(0,-.06f,.03f),hand);prop.localRotation=Quaternion.Euler(70,0,0);
                switch(holds)
                {
                    case 1:
                        Art.Box("Giant phone",Vector3.zero,new Vector3(.075f,.15f,.012f),Art.Ink,false,prop,.008f);
                        Art.Box("Giant phone screen",new Vector3(0,0,-.007f),new Vector3(.065f,.13f,.002f),Art.Teal,false,prop,.001f);
                        Art.Shape("Giant phone lens",PrimitiveType.Sphere,new Vector3(.02f,.055f,.007f),Vector3.one*.014f,Art.Metal,false,prop);
                        break;
                    case 2:
                        Art.Box("Giant clipboard",Vector3.zero,new Vector3(.23f,.31f,.012f),Art.Wood,false,prop,.006f);
                        Art.Box("Giant clipboard paper",new Vector3(0,-.015f,-.008f),new Vector3(.2f,.26f,.002f),Art.Cream,false,prop,.001f);
                        Art.Box("Giant clipboard clip",new Vector3(0,.14f,-.01f),new Vector3(.09f,.03f,.01f),Art.Metal,false,prop,.003f);
                        for(int k=0;k<5;k++)Art.Box("Giant note line",new Vector3(-.01f,.08f-k*.045f,-.01f),new Vector3(k%2==0?.15f:.12f,.006f,.002f),Art.Navy,false,prop,0);
                        break;
                    default:
                        prop.localRotation=Quaternion.identity;
                        Art.Shape("Giant mug",PrimitiveType.Cylinder,new Vector3(0,.03f,.04f),new Vector3(.08f,.05f,.08f),Art.White,false,prop);
                        Art.Shape("Giant coffee",PrimitiveType.Cylinder,new Vector3(0,.08f,.04f),new Vector3(.068f,.002f,.068f),Art.Wood,false,prop);
                        Art.Box("Giant mug handle",new Vector3(.05f,.03f,.04f),new Vector3(.02f,.06f,.02f),Art.White,false,prop,.006f);
                        break;
                }
            }
            g.localScale=Vector3.one*GiantScale;
        }
        // The giants' parts as one mesh per look, so they draw in a handful of calls. Each merged mesh keeps its solid look, and the
        // matching see-through look it swaps to while fading.
        static void MergeGiants(FishbowlRoom room,Transform group)
        {
            var parts=group.GetComponentsInChildren<MeshRenderer>(true).ToList();
            var merged=new List<Renderer>();var solid=new List<Material>();var fading=new List<Material>();
            foreach(var look in parts.GroupBy(r=>r.sharedMaterial))
            {
                var combine=look.Select(r=>new CombineInstance{mesh=r.GetComponent<MeshFilter>().sharedMesh,transform=group.worldToLocalMatrix*r.transform.localToWorldMatrix}).ToArray();
                var mesh=new Mesh{name="Giants - "+look.Key.name,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(combine,true,true);mesh.RecalculateBounds();
                var go=new GameObject("Giants - "+look.Key.name,typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(group,false);
                go.GetComponent<MeshFilter>().sharedMesh=mesh;var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=look.Key;r.shadowCastingMode=ShadowCastingMode.On;
                merged.Add(r);solid.Add(look.Key);fading.Add(Art.Fading!=null?Art.Fading(look.Key):null);
            }
            foreach(Transform child in group.Cast<Transform>().ToArray())if(!child.name.StartsWith("Giants - ",System.StringComparison.Ordinal))Object.DestroyImmediate(child.gameObject);
            room.giantParts=merged.ToArray();room.solidLooks=solid.ToArray();room.fadingLooks=fading.ToArray();
        }
        static void Fishbowl()
        {
            var room=d.rooms[FishbowlRoom.Room].root.AddComponent<FishbowlRoom>();room.director=d;d.fishbowl=room;
            d.rooms[FishbowlRoom.Room].total=FishbowlRoom.Strikes;
            var seat=d.rooms[FishbowlRoom.Room].spawn.localPosition;
            // ----- The giant office: carpet to the walls, tall panelled walls and a ceiling far overhead.
            const float half=13,height=18;
            Floor(new Vector3(0,-.15f,0),new Vector3(half*2,.3f,half*2),Art.Navy);
            Art.Tiled("Left wall",new Vector3(-half,height/2,0),new Vector3(.4f,height,half*2),Art.Ink,new Vector3(0,0,8.7f));
            Art.Tiled("Right wall",new Vector3(half,height/2,0),new Vector3(.4f,height,half*2),Art.Ink,new Vector3(0,0,8.7f));
            Art.Tiled("Back wall",new Vector3(0,height/2,half),new Vector3(half*2,height,.4f),Art.Navy,new Vector3(8.7f,0,0));
            Art.Tiled("Entrance wall",new Vector3(0,height/2,-half),new Vector3(half*2,height,.4f),Art.Ink,new Vector3(8.7f,0,0));
            Art.Tiled("Ceiling",new Vector3(0,height+.2f,0),new Vector3(half*2,.4f,half*2),Art.Ink,new Vector3(6.5f,0,6.5f),false);
            foreach(float z in new[]{-6.5f,0f,6.5f})Art.Box("Ceiling luminous strip",new Vector3(0,height-.1f,z),new Vector3(half*1.4f,.15f,.5f),Art.White,false);
            for(int side=-1;side<=1;side+=2)Art.Box("Giant skirting",new Vector3(side*(half-.25f),.35f,0),new Vector3(.12f,.7f,half*2-.6f),Art.Gold,false);
            Art.Box("Giant skirting",new Vector3(0,.35f,half-.25f),new Vector3(half*2-.6f,.7f,.12f),Art.Gold,false);
            // A huge window on the left wall, dark with night outside, and a giant desk's leg and a waste bin at the edges of the room.
            Art.Box("Giant window",new Vector3(-half+.25f,9,-2),new Vector3(.1f,8,10),Art.Ink,false);
            for(int k=-1;k<=1;k++)Art.Box("Giant window bar",new Vector3(-half+.32f,9,-2+k*3.3f),new Vector3(.12f,8,.25f),Art.Metal,false);
            Art.Box("Giant window bar",new Vector3(-half+.32f,9,-2),new Vector3(.12f,.25f,10),Art.Metal,false);
            Art.Box("Giant desk leg",new Vector3(9.5f,4.5f,-9),new Vector3(.9f,9,.9f),Art.Wood);
            Art.Box("Giant desk top",new Vector3(10.5f,9.2f,-9.5f),new Vector3(5,.5f,5),Art.Wood);
            Art.Shape("Giant waste bin",PrimitiveType.Cylinder,new Vector3(-9.2f,1.6f,8.6f),new Vector3(2.6f,1.6f,2.6f),Art.Metal);
            // The heading, high on the far wall, read between the two giants in front.
            Header(FishbowlRoom.Room,"09 / THE FISHBOWL","Everyone is watching.","Every move you made was watched. Break the glass.",new Vector3(0,4.4f,half-.25f),12,0,1.5f,1.5f);
            // ----- The bowl.
            var changing=Art.Group("Moving parts",Vector3.zero);room.changing=changing;
            // The gravel bed it stands on, which is also the floor inside it, with a little castle, a plant and some shells.
            var bed=Art.Shape("Fishbowl gravel",PrimitiveType.Cylinder,new Vector3(0,FishbowlRoom.Bed*.5f,0),new Vector3(FishbowlRoom.BaseRadius*2-.03f,FishbowlRoom.Bed*.5f,FishbowlRoom.BaseRadius*2-.03f),Art.Gravel,false);
            bed.AddComponent<BoxCollider>();bed.AddComponent<TeleportSurface>();
            var random=new System.Random(91);float R()=>(float)random.NextDouble();
            var pebbles=new[]{Art.Coral,Art.Teal,Art.Gold,Art.Cream,Art.Mint};
            for(int k=0;k<40;k++){float a=R()*Mathf.PI*2,r=Mathf.Sqrt(R())*(FishbowlRoom.BaseRadius-.08f);Art.Facet("Pebble",new Vector3(Mathf.Sin(a)*r,FishbowlRoom.Bed,Mathf.Cos(a)*r),new Vector3(.05f,.03f,.045f)*(.7f+R()*.6f),pebbles[k%pebbles.Length],5);}
            var castle=Art.Group("Little castle",new Vector3(-.38f,FishbowlRoom.Bed,-.32f));
            Art.Box("Castle keep",new Vector3(0,.13f,0),new Vector3(.2f,.26f,.2f),Art.Cream,false,castle,.01f);
            for(int s=-1;s<=1;s+=2){Art.Shape("Castle tower",PrimitiveType.Cylinder,new Vector3(s*.13f,.17f,0),new Vector3(.09f,.17f,.09f),Art.Cream,false,castle);Art.Facet("Castle roof",new Vector3(s*.13f,.38f,0),new Vector3(.12f,.12f,.12f),Art.Coral,6,castle);}
            Art.Box("Castle door",new Vector3(0,.06f,.101f),new Vector3(.07f,.11f,.01f),Art.Ink,false,castle,.005f);
            var plant=Art.Group("Water plant",new Vector3(.42f,FishbowlRoom.Bed,-.28f));
            for(int k=0;k<6;k++){var leaf=Art.Facet("Water leaf",new Vector3(Mathf.Sin(k)*.04f,.18f+k*.06f,Mathf.Cos(k)*.04f),new Vector3(.08f,.36f,.05f),k%2==0?Art.Teal:Art.Mint,5,plant);leaf.transform.localRotation=Quaternion.Euler(10+k*4,k*60,12);}
            // The glass: a clear bowl with a brighter lip at the rim and a few soft highlights, two-sided so it shows from inside and out.
            var glass=Art.Group("Fishbowl glass",Vector3.zero,changing);room.glass=glass.gameObject;
            Surface("Bowl glass",Lathe("Fishbowl glass",0,FishbowlRoom.Rim,0,40,18,false),Art.BowlGlass,glass);
            Surface("Bowl rim",Lathe("Fishbowl rim",FishbowlRoom.Rim-.035f,FishbowlRoom.Rim,-.012f,40,1,false),Art.BowlRim,glass);
            foreach(float a in new[]{-62f,-48f,118f,205f})Surface("Bowl highlight",Lathe("Fishbowl highlight "+a,.45f,1.6f,-.004f,2,10,false,0,a,a+(a<0?6:4)),Art.BowlRim,glass);
            // The ring that keeps a walking player inside until the glass breaks. Never drawn, and nothing is pointed at through it.
            var walls=new List<Collider>();const int pieces=16;const float ring=.9f;
            for(int k=0;k<pieces;k++)
            {
                float a=k*360f/pieces;var way=Quaternion.Euler(0,a,0)*Vector3.forward;
                var w=new GameObject("Bowl wall",typeof(BoxCollider));w.transform.SetParent(changing,false);w.transform.SetLocalPositionAndRotation(way*ring+Vector3.up*1.2f,Quaternion.LookRotation(way,Vector3.up));
                var box=w.GetComponent<BoxCollider>();box.size=new Vector3(2*Mathf.PI*ring/pieces*1.15f,2.4f,.1f);walls.Add(box);
            }
            room.walls=walls.ToArray();
            room.cracks=Enumerable.Range(0,FishbowlRoom.Strikes-1).Select(k=>GlassCrack(k+3,changing)).ToArray();
            // The water, up to the player's waist, and the puddle it leaves.
            var water=Art.Group("Fishbowl water",Vector3.up*FishbowlRoom.Bed,changing);room.water=water;
            Surface("Water",Lathe("Fishbowl water",FishbowlRoom.Bed,FishbowlRoom.WaterLevel,.015f,40,8,true,FishbowlRoom.Bed),Art.BowlWater,water);
            var puddle=Art.Group("Spilled water",new Vector3(0,.012f,0),changing);room.puddle=puddle;
            Surface("Puddle",PuddleMesh(),Art.Puddle,puddle);puddle.gameObject.SetActive(false);
            // The hammer's hook, behind the seat to the right, with BREAK GLASS on a red sign above it. The hammer is put in your hand on arrival,
            // and only rests here before a hand is found.
            var hook=seat+Quaternion.Euler(0,140,0)*Vector3.forward*.42f;hook.y=FishbowlRoom.Bed;
            Art.Box("Hammer post",hook+Vector3.up*.55f,new Vector3(.03f,1.1f,.03f),Art.Metal);
            var sign=Art.Box("Hammer sign",hook+Vector3.up*1.18f,new Vector3(.38f,.17f,.02f),Art.Coral,false,null,.006f);
            var toSeat=seat-hook;toSeat.y=0;sign.transform.localRotation=Quaternion.LookRotation(-toSeat.normalized,Vector3.up);
            var signText=Art.Text("Hammer sign words","IN CASE OF EMERGENCY\nBREAK GLASS",Vector3.zero,.025f,Color.white,.34f,sign.transform.parent,false);
            signText.transform.SetPositionAndRotation(sign.transform.position-sign.transform.forward*.015f,sign.transform.rotation);
            EmergencyHammer(room,hook+Vector3.up*.3f,changing);
            // ----- The giants, all round the bowl.
            var giants=Art.Group("Giants",Vector3.zero,changing);room.giants=giants.gameObject;
            var skins=Art.Skins;var hairs=Art.Hairs;
            Giant(giants,GiantAngles[0],skins[1],hairs[0],Art.White,Art.Navy,1,false,true,false);
            Giant(giants,GiantAngles[1],skins[4],hairs[1],Art.Teal,Art.Ink,2,true,false,true);
            Giant(giants,GiantAngles[2],skins[2],hairs[3],Art.Coral,Art.Ink,3,false,false,false);
            Giant(giants,GiantAngles[3],skins[5],hairs[0],Art.Navy,Art.Navy,0,false,true,true);
            Giant(giants,GiantAngles[4],skins[0],hairs[2],Art.Gold,Art.Metal,2,false,false,false);
            Giant(giants,GiantAngles[5],skins[3],hairs[4],Art.Mint,Art.Ink,1,true,false,false);
            MergeGiants(room,giants);
            // ----- Glass and water thrown outward as it breaks.
            var sphere=Geometry.Get(PrimitiveType.Sphere);var cube=Geometry.Get(PrimitiveType.Cube);
            var floor=Art.Group("Shard floor",new Vector3(0,.012f,0),changing);
            var fade=new AnimationCurve(new Keyframe(0,1),new Keyframe(.7f,.9f),new Keyframe(1,0));
            room.shards=BlastSystem("Glass shards",changing,cube,new[]{new Color(.85f,.95f,.97f),new Color(.68f,.86f,.9f),Color.white},160,new Vector2(1.8f,2.8f),Vector2.zero,.05f,1.1f,.5f,new Vector2(.03f,.08f),fade,floor,chip:true);
            room.spray=BlastSystem("Water spray",changing,sphere,new[]{new Color(.36f,.66f,.72f),new Color(.55f,.8f,.85f),new Color(.82f,.93f,.95f)},220,new Vector2(.6f,1.2f),Vector2.zero,.05f,1f,.3f,new Vector2(.03f,.07f),fade);
            // Both are thrown from code, piece by piece round the glass, never in one burst from where the systems stand.
            foreach(var ps in new[]{room.shards,room.spray}){var emission=ps.emission;emission.SetBursts(System.Array.Empty<ParticleSystem.Burst>());var main=ps.main;main.maxParticles=260;}
            room.crackSound=SoundBank.Get("SFX - Glass crack");room.breakSound=SoundBank.Get("SFX - Glass break");room.rushSound=SoundBank.Get("SFX - Water rush");
            room.swingSound=SoundBank.Get("SFX - Swing");room.calmSound=SoundBank.Get("SFX - Calm");
            Sound("Ambience - Fishbowl",.5f);
        }
    }
}
