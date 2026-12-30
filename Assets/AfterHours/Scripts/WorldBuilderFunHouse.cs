using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
namespace AfterHours
{
    // The fun house: a door in the lobby floor, and under it the lobby again, mirrored left to right with every colour inverted.
    // The room is a copy of the finished lobby, so it always matches it. See FunHouseRoom for how it plays.
    public static partial class WorldBuilder
    {
        // Where the hatch lies in the lobby floor: left of the runner, between doors 06 and 03, clear of every path to a door
        // and of the lines of sight from the arrival point. In the fun house its mirror image (x the other way) leads back up.
        public static readonly Vector3 TrapdoorAt=new Vector3(-3.4f,0,5.55f);
        // The lid, flat on the floor: across (x) and along the hall (z). The trigger that drops you through is a little smaller,
        // so you have to step onto the lid itself.
        public static readonly Vector2 TrapdoorSize=new Vector2(1.4f,1f);
        public const string TrapdoorName="Fun house trapdoor";

        // A wooden hatch set into the floor with a coral frame, brass hinges and a ring pull. Pointing at it and choosing, or stepping
        // onto it, goes to `destination`.
        static void Trapdoor(int destination,string label)
        {
            var old=Art.Root;var t=Art.Group(TrapdoorName,TrapdoorAt);Art.Root=t;
            float w=TrapdoorSize.x,l=TrapdoorSize.y,edge=.07f;
            // The frame: four coral strips round the opening, flush with the floor, and a dark gap just inside them.
            Art.Box("Trapdoor frame",new Vector3(0,.012f,l/2+edge/2),new Vector3(w+2*edge,.025f,edge),Art.Coral,false);
            Art.Box("Trapdoor frame",new Vector3(0,.012f,-l/2-edge/2),new Vector3(w+2*edge,.025f,edge),Art.Coral,false);
            Art.Box("Trapdoor frame",new Vector3(w/2+edge/2,.012f,0),new Vector3(edge,.025f,l),Art.Coral,false);
            Art.Box("Trapdoor frame",new Vector3(-w/2-edge/2,.012f,0),new Vector3(edge,.025f,l),Art.Coral,false);
            // The lid lies flat, its face up: the group is turned so the button's front (-z) faces the ceiling and its words read
            // from the arrival side.
            var lid=Art.Group("Trapdoor lid",new Vector3(0,.03f,0),t);lid.localRotation=Quaternion.Euler(90,0,0);
            Art.Button("Enter "+label,label,Vector3.zero,new Vector3(w-.04f,l-.04f,.05f),Art.Ink,ActionKind.Travel,d,destination,lid);
            var words=lid.Find("Enter "+label+" label").GetComponent<TextMeshPro>();
            words.transform.localPosition+=new Vector3(0,.1f,0);words.rectTransform.sizeDelta=new Vector2(w*.82f,.36f);
            Art.Text("Trapdoor note","A DOOR IN THE FLOOR",new Vector3(0,-.3f,-.04f),.07f,muted,w*.8f,lid);
            // Brass hinges at the far edge and a ring pull at the near edge, clear of the words.
            for(int k=-1;k<=1;k+=2)Art.Box("Trapdoor hinge",new Vector3(k*w*.3f,.06f,l/2-.06f),new Vector3(.16f,.012f,.09f),Art.Gold,false);
            Art.Shape("Trapdoor ring pull",PrimitiveType.Cylinder,new Vector3(0,.062f,-l/2+.09f),new Vector3(.12f,.006f,.12f),Art.Gold,false);
            // Stepping onto the lid drops you through.
            var drop=new GameObject("Step through trapdoor");drop.transform.SetParent(t,false);drop.transform.localPosition=new Vector3(0,.6f,0);
            var trigger=drop.AddComponent<BoxCollider>();trigger.isTrigger=true;trigger.size=new Vector3(w*.7f,1.1f,l*.6f);
            var portal=drop.AddComponent<Portal>();portal.director=d;portal.destination=destination;
            Art.Root=old;
        }

        public const string PackStandName="Room pack stand";
        // The fun house is a room pack (RoomPacks): until it is bought, a small stand on the arrival side of the hatch offers TRY and BUY.
        // It stands in front of the hatch's near edge, facing the arrival point, about a metre high so it reads seated or standing.
        static void PackStand(int room,string title,Vector3 position)
        {
            var old=Art.Root;var t=Art.Group(PackStandName,position);Art.Root=t;
            var stand=t.gameObject.AddComponent<RoomPackStand>();stand.director=d;stand.room=room;
            var body=Art.Group("Room pack stand body",Vector3.zero,t);stand.body=body.gameObject;
            Art.Box("Stand post",new Vector3(0,.42f,.04f),new Vector3(.06f,.84f,.06f),Art.Gold,false,body);
            Art.Box("Stand foot",new Vector3(0,.012f,.04f),new Vector3(.4f,.025f,.3f),Art.Gold,false,body);
            Art.Box("Stand board",new Vector3(0,1.0f,.03f),new Vector3(.96f,.5f,.04f),Art.Navy,false,body);
            Art.Text("Stand title",title+"  /  ROOM PACK",new Vector3(0,1.19f,0),.06f,ivory,.9f,body);
            Art.Button("Try "+title,"TRY  /  2 MIN",new Vector3(-.22f,1.03f,-.005f),new Vector3(.4f,.15f,.04f),Art.Teal,ActionKind.TryRoom,d,room,body);
            var buy=Art.Group("Room pack buy",Vector3.zero,body);stand.buyButton=buy.gameObject;
            Art.Button("Buy "+title,"BUY",new Vector3(.22f,1.03f,-.005f),new Vector3(.4f,.15f,.04f),Art.Coral,ActionKind.BuyRoom,d,room,buy);
            stand.buyLabel=buy.Find("Buy "+title+" label").GetComponent<TextMeshPro>();
            var bundle=Art.Group("Room pack bundle",Vector3.zero,body);stand.bundleButton=bundle.gameObject;
            Art.Button("Buy everything","EVERYTHING",new Vector3(0,.85f,-.005f),new Vector3(.88f,.1f,.04f),Art.Gold,ActionKind.BuyBundle,d,Outfits.Bundles.FindIndex(b=>b.id==Outfits.EverythingBundle),bundle);
            stand.bundleLabel=bundle.Find("Buy everything label").GetComponent<TextMeshPro>();
            stand.note=Art.Text("Stand note","NOT IN THE STORE YET",new Vector3(.22f,1.03f,0),.045f,muted,.4f,body);
            // Hidden until the game decides at launch that the room is not owned (RoomPackStand.Refresh).
            body.gameObject.SetActive(false);
            Art.Root=old;
        }

        // Builds room 11 from the finished lobby. Runs once every room's plates are fitted and guidance is marked, so the copy
        // carries both. Every transform in the copy is reflected across the room's middle (x to -x, and each turn the other
        // way): the shapes are all symmetric left to right, so this is the lobby's mirror image without any negative scale,
        // which keeps colliders, lighting and merged meshes the right way out. Words come out reading forwards.
        static void FunHouse()
        {
            var lobby=d.rooms[0].root;
            var copy=Object.Instantiate(lobby);copy.name=FunHouseRoom.Room.ToString("00")+" - The fun house";
            copy.transform.SetParent(null,false);copy.transform.SetPositionAndRotation(new Vector3(880,0,0),Quaternion.identity);
            var room=copy.AddComponent<FunHouseRoom>();room.director=d;d.funHouse=room;
            room.drop=SoundBank.Get("SFX - Trapdoor");
            // Pairs of signs, lobby and copy, before anything is taken out of the copy (Instantiate keeps the order).
            var lobbyTexts=lobby.GetComponentsInChildren<TextMeshPro>(true);var copyTexts=copy.GetComponentsInChildren<TextMeshPro>(true);
            // The lobby's own moving parts stay upstairs: the first-visit guide, the reflection in the mirror, the X-ray and BUY.
            foreach(var name in new[]{"First visit guide","Reflection","X-ray backdrop","Wardrobe buy",PackStandName})
                foreach(var part in copy.GetComponentsInChildren<Transform>(true).Where(x=>x.name==name).ToArray())if(part)Object.DestroyImmediate(part.gameObject);
            var hatch=copy.GetComponentsInChildren<Transform>(true).First(x=>x.name==TrapdoorName);
            // Nothing down here works except the hatch back up: the doors, CONTINUE, the mirror and the wardrobe are only their look.
            // Signs keep their wording for hands or controllers and still go in clean mode; floors can still be teleported across.
            foreach(var b in copy.GetComponentsInChildren<MonoBehaviour>(true).ToArray())
            {
                if(!b||b is TMP_Text||b is TMP_SubMesh||b is TeleportSurface||b is InputText||b is Guidance||b is FunHouseRoom)continue;
                if(b.transform.IsChildOf(hatch)&&(b is Interactable||b is Portal))continue;
                Object.DestroyImmediate(b);
            }
            foreach(var a in copy.GetComponentsInChildren<AudioSource>(true).ToArray())Object.DestroyImmediate(a);
            foreach(var p in hatch.GetComponentsInChildren<Portal>(true))p.destination=0;
            var back=hatch.GetComponentsInChildren<Interactable>(true).First();back.value=0;back.prompt=FunHouseRoom.WayBackLabel;room.wayBack=back;
            var backLabel=hatch.GetComponentsInChildren<TextMeshPro>(true).First(x=>x.name.EndsWith(" label"));backLabel.text=FunHouseRoom.WayBackLabel;
            // The mirror image.
            foreach(var t in copy.GetComponentsInChildren<Transform>(true))
            {
                if(t==copy.transform)continue;
                var p=t.localPosition;t.localPosition=new Vector3(-p.x,p.y,p.z);
                var q=t.localRotation;t.localRotation=new Quaternion(q.x,-q.y,-q.z,q.w);
            }
            // Every colour inside out: each look swapped for its inverted twin, and each sign's colour and outline turned round with it
            // (light words with a dark outline become dark words with a light one).
            var looks=new Dictionary<Material,Material>();
            Material Swap(Material m){if(!m)return m;if(!looks.TryGetValue(m,out var inv)){inv=Art.Inverted!=null?Art.Inverted(m):m;looks[m]=inv;}return inv;}
            foreach(var r in copy.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(r.GetComponent<TMP_Text>()||r.GetComponent<TMP_SubMesh>())continue;
                r.sharedMaterials=r.sharedMaterials.Select(Swap).ToArray();
            }
            foreach(var t in copy.GetComponentsInChildren<TextMeshPro>(true))
            {
                t.color=FunHouseRoom.Invert(t.color);t.text=FunHouseRoom.InvertTags(t.text);
                if(Art.TextHalo&&t.fontSharedMaterial==Art.TextHalo)t.fontSharedMaterial=Art.TextHaloDark;
                else if(Art.TextHaloDark&&t.fontSharedMaterial==Art.TextHaloDark)t.fontSharedMaterial=Art.TextHalo;
            }
            // Which signs follow the lobby's: every pair still standing, except the hatch, which reads the way back.
            var from=new List<TextMeshPro>();var to=new List<TextMeshPro>();
            for(int i=0;i<lobbyTexts.Length&&i<copyTexts.Length;i++)
            {
                if(!copyTexts[i]||copyTexts[i].transform.IsChildOf(hatch))continue;
                from.Add(lobbyTexts[i]);to.Add(copyTexts[i]);
            }
            room.lobbyTexts=from.ToArray();room.mirrorTexts=to.ToArray();
            d.rooms[FunHouseRoom.Room]=new MindRoom{title="The fun house",root=copy,spawn=copy.transform.Find("Arrival")};
            Sound("Ambience - Fun house",.5f,copy.transform);
        }
    }
}
