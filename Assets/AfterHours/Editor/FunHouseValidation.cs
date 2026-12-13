using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace AfterHours.Editor
{
    // Regression test for the fun house: the door in the lobby floor, the room under it (the lobby mirrored left to right, every
    // colour inverted, the signs saying what the lobby's say), that nothing down there works but the hatch back up, choosing the
    // hatch, stepping onto it both ways, and that it is no chapter and keeps the lobby's music.
    public static class FunHouseValidation
    {
        static IEnumerator<float> run;static double next;static float deadline;static Mouse mouse;static Keyboard keyboard;
        static readonly List<string> lines=new List<string>();
        static readonly string[] keys={CheckpointStore.Key,"AfterHours.Progress.v1","AfterHours.Seated","AfterHours.SeatedHeight","AfterHours.Vignette","AfterHours.Clean",OceanRoom.NightKey,IntroGuide.Key,Wardrobe.Key};
        static bool[] existed;static string checkpoint,wardrobe;static int[] values;
        public static string Status="Not run";
        static GameDirector D=>GameDirector.Instance;
        static VRPlayer P=>D.player;
        static FunHouseRoom F=>D.funHouse;
        static MindRoom Room=>D.rooms[FunHouseRoom.Room];
        public static void Start()
        {
            if(!EditorApplication.isPlaying||!D||!D.player||D.player.IsXR)throw new InvalidOperationException("Start desktop Play Mode first.");
            if(run!=null)return;existed=keys.Select(PlayerPrefs.HasKey).ToArray();checkpoint=PlayerPrefs.GetString(keys[0]);wardrobe=PlayerPrefs.GetString(Wardrobe.Key);values=keys.Select(k=>k==Wardrobe.Key?0:PlayerPrefs.GetInt(k)).ToArray();
            foreach(var key in keys)PlayerPrefs.DeleteKey(key);PlayerPrefs.SetInt(IntroGuide.Key,1);D.saveEnabled=false;
            mouse=InputSystem.AddDevice<Mouse>("FunHouseValidationMouse");keyboard=InputSystem.AddDevice<Keyboard>("FunHouseValidationKeyboard");TestInput.Claim(mouse,keyboard);lines.Clear();Status="Running";run=Checks();deadline=0;
            EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=OnPlay;
        }
        static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Finish("Stopped");}
        static void Queue<T>(InputDevice device,T state) where T:struct,IInputStateTypeInfo{device.MakeCurrent();InputSystem.QueueStateEvent(device,state);}
        static void Check(bool value,string label){lines.Add((value?"PASS: ":"FAIL: ")+label);if(!value)throw new Exception(label);}
        static void Info(string text){lines.Add("INFO: "+text);}
        static void Aim(Interactable b)
        {
            P.Head.rotation=Quaternion.LookRotation(b.transform.position-P.Head.position);
            if(!Physics.Raycast(P.Head.position,P.Head.forward,out var hit,14,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.collider.GetComponentInParent<Interactable>()!=b)
                throw new Exception("Pointer target obstructed: "+b.name+" by "+(hit.collider?hit.collider.name:"nothing"));
        }
        static void Press(bool down){Queue(mouse,new MouseState().WithButton(MouseButton.Left,down));}
        static IEnumerable<float> Click(Interactable b){Check(b,"The button to press exists");Aim(b);Press(true);yield return .12f;Press(false);yield return .2f;}
        // Walks forward until the room changes, for up to `seconds`.
        static IEnumerable<float> WalkUntil(int room,float seconds)
        {
            for(float end=Time.time+seconds;Time.time<end&&D.currentRoom!=room;){Queue(keyboard,new KeyboardState(Key.W));yield return 0;}
            Queue(keyboard,new KeyboardState());yield return .9f;
        }
        static Transform Hatch(GameObject root)=>root.GetComponentsInChildren<Transform>(true).First(x=>x.name==WorldBuilder.TrapdoorName);
        static Interactable HatchButton(GameObject root)=>Hatch(root).GetComponentsInChildren<Interactable>(true).First();
        // Stands the player on the floor a little way back from a hatch (toward the arrival end), facing along the hall.
        static void StandBefore(Transform hatch,float back){var at=hatch.position+new Vector3(0,.04f,-back);P.Place(at,0);P.Head.rotation=Quaternion.LookRotation(hatch.position-P.Head.position);}
        static Color Base(Material m)=>m.HasProperty("_BaseColor")?m.GetColor("_BaseColor"):m.color;
        static bool Near(Color a,Color b)=>Mathf.Abs(a.r-b.r)<.002f&&Mathf.Abs(a.g-b.g)<.002f&&Mathf.Abs(a.b-b.b)<.002f&&Mathf.Abs(a.a-b.a)<.002f;
        // Whether a straight walk across the floor between two points passes over a rectangle (centre, half-size), with some room to spare.
        static bool Crosses(Vector2 a,Vector2 b,Vector2 centre,Vector2 half,float spare)
        {
            for(int i=0;i<=200;i++){var p=Vector2.Lerp(a,b,i/200f);if(Mathf.Abs(p.x-centre.x)<half.x+spare&&Mathf.Abs(p.y-centre.y)<half.y+spare)return true;}
            return false;
        }

        static IEnumerator<float> Checks()
        {
            SceneManager.LoadScene("AfterHours");yield return .8f;
            var f=F;var lobby=D.rooms[0].root;
            // ---- What the scene holds
            Check(f&&D.rooms.Length==12&&Room.title=="The fun house"&&f.director==D&&Room.root==f.gameObject,"The game has twelve rooms, and room 11 is The fun house");
            Check(!GameDirector.IsChapter(FunHouseRoom.Room)&&!GameDirector.CanReset(FunHouseRoom.Room)&&GameDirector.Chapters.Length==9&&D.lobbyProgress.text.Contains("0 / 9"),"It is no chapter and has nothing to reset: the lobby still counts nine rooms");
            Check(D.music.ClipFor(FunHouseRoom.Room)==D.music.theme,"It keeps the lobby's theme");
            var hatch=Hatch(lobby);var door=HatchButton(lobby);
            Check(door.kind==ActionKind.Travel&&door.value==FunHouseRoom.Room,"The lobby has a door in the floor to the fun house");
            var lidTop=door.GetComponent<Collider>().bounds.max.y;
            Check(lidTop<.1f&&Mathf.Abs(hatch.position.y)<.01f,"It lies in the floor ("+(lidTop*100).ToString("0")+" cm proud of it)");
            var label=hatch.GetComponentsInChildren<TextMeshPro>(true).First(t=>t.name.EndsWith(" label"));
            Check(label.text=="THE FUN HOUSE"&&Vector3.Dot(label.transform.forward,Vector3.down)>.99f&&Vector3.Dot(label.transform.up,Vector3.forward)>.99f,"It reads THE FUN HOUSE, face up, the right way round from the arrival end");
            var drop=hatch.GetComponentsInChildren<Portal>(true).Single();
            Check(drop.destination==FunHouseRoom.Room&&drop.GetComponent<BoxCollider>().isTrigger,"Stepping onto it drops you through");
            // Clear of the way to every door: from the arrival point to each door's ENTER, nobody walks over the hatch by accident.
            var dropBox=drop.GetComponent<BoxCollider>();var c=new Vector2(dropBox.bounds.center.x,dropBox.bounds.center.z);var half=new Vector2(dropBox.bounds.extents.x,dropBox.bounds.extents.z);
            var arrival=new Vector2(D.rooms[0].spawn.position.x,D.rooms[0].spawn.position.z);
            var doors=lobby.GetComponentsInChildren<Interactable>().Where(x=>x.kind==ActionKind.Travel&&x.value!=FunHouseRoom.Room).ToArray();
            var crossing=doors.Where(x=>{var before=x.transform.position-x.transform.forward*1.2f;return Crosses(arrival,new Vector2(before.x,before.z),c,half,.35f);}).Select(x=>x.name).ToArray();
            Check(doors.Length>=10&&crossing.Length==0,"No straight walk from the arrival point to any of the "+doors.Length+" ENTER signs crosses it"+(crossing.Length>0?" (crosses: "+string.Join(", ",crossing)+")":""));

            // ---- The room under it: the lobby the other way round
            var copy=Room.root;
            Check(Mathf.Abs(Room.spawn.localPosition.x+D.rooms[0].spawn.localPosition.x)<.001f&&Mathf.Abs(Room.spawn.localPosition.z-D.rooms[0].spawn.localPosition.z)<.001f,"You arrive where you would stand in the lobby");
            var lobbyDoors=lobby.GetComponentsInChildren<Transform>(true).Where(x=>x.name.EndsWith(" doorway")).ToArray();
            int mirrored=0;
            foreach(var d in lobbyDoors)
            {
                var twin=copy.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name==d.name);if(!twin)continue;
                Vector3 a=d.localPosition,b=twin.localPosition;
                if(Mathf.Abs(a.x+b.x)<.001f&&Mathf.Abs(a.y-b.y)<.001f&&Mathf.Abs(a.z-b.z)<.001f&&Mathf.Abs(Mathf.DeltaAngle(d.localEulerAngles.y,-twin.localEulerAngles.y))<.1f)mirrored++;
            }
            Check(lobbyDoors.Length>=9&&mirrored==lobbyDoors.Length,"All "+lobbyDoors.Length+" doors stand where their mirror image would, turned the other way");
            var mirrorWall=copy.GetComponentsInChildren<Transform>(true).First(x=>x.name=="Mirror wall");
            Check(mirrorWall.position.x-copy.transform.position.x>6.5f,"The mirror is in the right-hand wall down here");
            var hatchBack=Hatch(copy);
            Check(Mathf.Abs(hatchBack.localPosition.x+hatch.localPosition.x)<.001f&&Mathf.Abs(hatchBack.localPosition.z-hatch.localPosition.z)<.001f,"So is the door in the floor");
            // Every colour inside out.
            var lobbyLooks=new Dictionary<string,Material>();
            foreach(var r in lobby.GetComponentsInChildren<Renderer>(true))foreach(var m in r.sharedMaterials)if(m&&!r.GetComponent<TMP_Text>())lobbyLooks[m.name]=m;
            var looks=copy.GetComponentsInChildren<MeshRenderer>(true).Where(r=>!r.GetComponent<TMP_Text>()&&!r.GetComponent<TMP_SubMesh>()).SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
            var wrong=looks.Where(m=>{const string tag="43 Inverted - ";if(!m.name.StartsWith(tag))return true;return !lobbyLooks.TryGetValue(m.name.Substring(tag.Length),out var o)||!Near(Base(m),FunHouseRoom.Invert(Base(o)));}).Select(m=>m.name).ToArray();
            Check(looks.Length>=6&&wrong.Length==0,"Every surface down here ("+looks.Length+" looks) is its lobby colour turned inside out"+(wrong.Length>0?" (not: "+string.Join(", ",wrong)+")":""));
            var floor=looks.FirstOrDefault(m=>m.name.EndsWith("Polished limestone"));var walls=looks.FirstOrDefault(m=>m.name.EndsWith("Deep blue"));
            Check(floor&&walls&&Base(floor).grayscale<.25f&&Base(walls).grayscale>.65f,"The pale floor is dark and the dark walls are pale");
            var pairs=f.lobbyTexts.Zip(f.mirrorTexts,(a,b)=>(a,b)).Where(p=>p.a&&p.b).ToArray();
            Check(pairs.Length>=20&&pairs.All(p=>Near(p.b.color,FunHouseRoom.Invert(p.a.color))),"Its "+pairs.Length+" signs are in inverted colours");
            Check(pairs.All(p=>!p.b.transform.IsChildOf(hatchBack)),"The hatch down here is not one of the signs that copy the lobby");
            // Nothing works but the way back.
            var buttons=copy.GetComponentsInChildren<Interactable>(true);var portals=copy.GetComponentsInChildren<Portal>(true);
            Check(buttons.Length==1&&buttons[0]==f.wayBack&&f.wayBack.kind==ActionKind.Travel&&f.wayBack.value==0&&portals.Length==1&&portals[0].destination==0,"Nothing down here works except the hatch, which goes back up");
            Check(hatchBack.GetComponentsInChildren<TextMeshPro>(true).Any(t=>t.text==FunHouseRoom.WayBackLabel),"Its hatch reads "+FunHouseRoom.WayBackLabel);
            Check(!copy.GetComponentInChildren<MirrorAvatar>(true)&&!copy.GetComponentInChildren<Wardrobe>(true)&&!copy.GetComponentInChildren<IntroGuide>(true)&&!copy.GetComponentInChildren<RoomResetButton>(true),"The reflection, the wardrobe, the first-visit guide and the reset buttons stay upstairs");
            Check(copy.GetComponentsInChildren<TeleportSurface>(true).Length>0,"Its floor can be teleported across");
            var sounds=copy.GetComponents<AudioSource>();
            Check(sounds.Length==1&&copy.GetComponentsInChildren<AudioSource>(true).Length==1,"It has one sound of its own");
            if(sounds[0].clip)Check(sounds[0].clip.name=="Ambience - Fun house","And it is the fun house's ambience");else Info("The fun house ambience is not imported yet (Tools/make_audio.py writes it).");
            if(!f.drop)Info("The trapdoor sound is not imported yet (Tools/make_audio.py writes it).");

            // ---- Choosing the door in the floor
            D.Travel(0);yield return .3f;
            StandBefore(hatch,1.6f);yield return .3f;
            int changes=P.RoomChanges;
            foreach(var t in Click(door))yield return t;yield return 1f;
            Check(D.currentRoom==FunHouseRoom.Room&&!P.busy&&P.RoomChanges==changes+1&&f.Visits==1,"Pointing at the hatch and choosing it goes down into the fun house");
            Check(D.rooms.Count(x=>x.root.activeSelf)==1&&copy.activeSelf&&!lobby.activeSelf,"The fun house is the only room showing");
            Check(Vector3.Distance(P.transform.position,Room.spawn.position)<.3f,"You arrive at the fun house's arrival point");
            Check(P.hint.text.Contains("fun house"),"The room says where you are");
            var progress=pairs.First(p=>p.a==D.lobbyProgress);
            Check(progress.b.text==FunHouseRoom.InvertTags(D.lobbyProgress.text)&&progress.b.text.Contains("<color=#543B3A>")&&progress.b.text.Contains("0 / 9"),"Its progress sign says what the lobby's does, colours inverted");
            Check(pairs.All(p=>p.b.text==FunHouseRoom.InvertTags(p.a.text)),"So does every other sign");

            // ---- Stepping onto the hatch back up
            P.smoothMotion=true;
            StandBefore(hatchBack,1.4f);yield return .3f;
            foreach(var t in WalkUntil(0,3))yield return t;
            Check(D.currentRoom==0&&!P.busy,"Walking onto the hatch down there goes back up to the lobby");
            // ---- Stepping onto the lobby's
            D.rooms[1].complete=true;D.RefreshProgress();
            StandBefore(hatch,1.4f);yield return .3f;
            foreach(var t in WalkUntil(FunHouseRoom.Room,3))yield return t;
            Check(D.currentRoom==FunHouseRoom.Room&&f.Visits==2,"Walking onto the door in the lobby floor drops you through");
            Check(progress.b.text.Contains("1 / 9"),"The signs follow the lobby's as they change");
            D.rooms[1].complete=false;D.RefreshProgress();
            // ---- Choosing the way back
            StandBefore(hatchBack,1.6f);yield return .3f;
            foreach(var t in Click(f.wayBack))yield return t;yield return 1f;
            Check(D.currentRoom==0&&!P.busy,"Choosing the hatch down there goes back up too");
            // ---- The menu's LOBBY works from there like anywhere
            D.Travel(FunHouseRoom.Room);yield return 1f;
            Check(D.currentRoom==FunHouseRoom.Room&&!D.menu.tryAgain.activeSelf,"The menu has no TRY AGAIN down there");
            D.Travel(0);yield return 1f;
            Check(D.currentRoom==0,"And LOBBY leaves it");
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying){Finish("Stopped");return;}
            if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.017;EditorApplication.Step();
            if(Time.time<deadline)return;
            try{if(!run.MoveNext()){Finish("Passed");return;}deadline=Time.time+run.Current;}catch(Exception e){Finish("Failed: "+e.Message);}
        }
        static void Finish(string result)
        {
            if(run==null)return;run=null;Status=result;EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=OnPlay;EditorApplication.isPaused=false;
            if(D)D.saveEnabled=false;
            if(keyboard!=null)Queue(keyboard,new KeyboardState());
            TestInput.Release();if(mouse!=null)InputSystem.RemoveDevice(mouse);if(keyboard!=null)InputSystem.RemoveDevice(keyboard);
            for(int i=0;i<keys.Length;i++){if(!existed[i])PlayerPrefs.DeleteKey(keys[i]);else if(i==0)PlayerPrefs.SetString(keys[i],checkpoint);else if(keys[i]==Wardrobe.Key)PlayerPrefs.SetString(keys[i],wardrobe);else PlayerPrefs.SetInt(keys[i],values[i]);}PlayerPrefs.Save();
            Directory.CreateDirectory("Documentation");File.WriteAllLines("Documentation/FunHouse-validation.txt",new[]{DateTime.UtcNow.ToString("u"),Status,"The door in the lobby floor, the fun house under it (the lobby mirrored, every colour inverted, its signs following the lobby's), nothing working there but the hatch back up, choosing and stepping onto the hatch both ways."}.Concat(lines));Debug.Log("Fun house validation: "+Status);
        }
    }
}
