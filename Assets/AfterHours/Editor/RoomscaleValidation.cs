using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace AfterHours.Editor
{
    // Regression test for roomscale first, seated second: a fresh profile plays standing at its real height, the first-visit card asks
    // PLAY STANDING or PLAY SEATED, the menu's PLAY MODE switches between them, the view dims while the head is inside a wall or a piece
    // of furniture (and never for props, held things or triggers), every arrival point has room for a standing head, and a recentre
    // from the headset keeps the world still. It also notes how much open floor each arrival point has, for laying rooms out to walk.
    public static class RoomscaleValidation
    {
        static IEnumerator<float> run;static double next;static float deadline;static Mouse mouse;static Keyboard keyboard;
        static readonly List<string> lines=new List<string>();
        static readonly string[] keys={CheckpointStore.Key,"AfterHours.Progress.v1","AfterHours.Seated","AfterHours.SeatedHeight","AfterHours.Vignette","AfterHours.Clean",OceanRoom.NightKey,IntroGuide.Key,Wardrobe.Key};
        static bool[] existed;static string checkpoint,wardrobe;static int[] values;
        static readonly List<GameObject> made=new List<GameObject>();
        public static string Status="Not run";
        static GameDirector D=>GameDirector.Instance;
        static VRPlayer P=>D.player;
        public static void Start()
        {
            if(!EditorApplication.isPlaying||!D||!D.player||D.player.IsXR)throw new InvalidOperationException("Start desktop Play Mode first.");
            if(run!=null)return;existed=keys.Select(PlayerPrefs.HasKey).ToArray();checkpoint=PlayerPrefs.GetString(keys[0]);wardrobe=PlayerPrefs.GetString(Wardrobe.Key);values=keys.Select(k=>k==Wardrobe.Key?0:PlayerPrefs.GetInt(k)).ToArray();
            foreach(var key in keys)PlayerPrefs.DeleteKey(key);D.saveEnabled=false;
            mouse=InputSystem.AddDevice<Mouse>("RoomscaleValidationMouse");keyboard=InputSystem.AddDevice<Keyboard>("RoomscaleValidationKeyboard");TestInput.Claim(mouse,keyboard);lines.Clear();Status="Running";run=Checks();deadline=0;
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
        static void AimAt(Vector3 point){P.Head.rotation=Quaternion.LookRotation(point-P.Head.position);}
        static void Press(bool down){Queue(mouse,new MouseState().WithButton(MouseButton.Left,down));}
        static IEnumerable<float> Click(Interactable b){Check(b,"The button to press exists");Aim(b);Press(true);yield return .12f;Press(false);yield return .2f;}
        static IEnumerable<float> Hold(Key key,float seconds){Queue(keyboard,new KeyboardState(key));yield return seconds;Queue(keyboard,new KeyboardState());yield return .15f;}
        static IEnumerable<float> MenuKey(bool open){for(int attempt=0;attempt<2&&D.menu.IsOpen!=open;attempt++)foreach(var t in Hold(Key.Tab,.1f))yield return t;}
        static float EyeHeight=>P.Head.position.y-P.transform.position.y;
        static float FadeAlpha=>P.fade?P.fade.color.a:0;
        // A small block just over the eyes, overlapping the head as a wall would if the player leaned into it. It sits above the top of
        // the player's body, so the body is never pushed out of it and the head stays put.
        static GameObject Block(string name,Vector3 head,bool moving=false,bool trigger=false)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.position=head+Vector3.up*.15f;go.transform.localScale=Vector3.one*.2f;
            go.GetComponent<Collider>().isTrigger=trigger;if(moving)go.AddComponent<Rigidbody>().isKinematic=true;
            made.Add(go);Physics.SyncTransforms();return go;
        }
        static void Clear(){foreach(var go in made)if(go)UnityEngine.Object.Destroy(go);made.Clear();}

        static IEnumerator<float> Checks()
        {
            SceneManager.LoadScene("AfterHours");yield return 1f;
            // ---- Roomscale is the default
            Check(P.Roomscale&&!P.seatedMode&&Mathf.Abs(P.rig.transform.localPosition.y)<.01f,"A fresh profile plays roomscale: standing, at the headset's own height, with no seated lift");
            // ---- The first-visit card asks how to play
            Check(D.intro&&D.intro.IsShowing&&D.intro.Step==0,"A first visit opens the guide");
            Check(D.intro.next.activeSelf&&D.intro.nextLabel.text=="PLAY STANDING"&&D.intro.seated&&D.intro.seated.activeSelf&&!D.intro.skip.activeSelf,"The first card offers PLAY STANDING and PLAY SEATED in place of SKIP");
            Check(IntroGuide.Body(0,false).Contains("standing")&&IntroGuide.Body(0,false).Contains("seated")&&IntroGuide.Body(2,false).Contains("play mode"),"The guide's words name both ways to play, and the menu step names PLAY MODE");
            foreach(var t in Click(D.intro.seated.GetComponentInChildren<Interactable>()))yield return t;
            Check(P.seatedMode&&D.intro.Step==1&&Mathf.Abs(EyeHeight-P.SeatedEyeHeight)<.03f&&PlayerPrefs.GetInt("AfterHours.Seated",0)==1,"PLAY SEATED switches seated play on at "+P.SeatedEyeHeight.ToString("0.00")+" m, stores it, and moves the guide on");
            Check(!D.intro.seated.activeSelf&&D.intro.skip.activeSelf,"From the second card the choice is gone and SKIP is back");
            D.intro.Hide();D.intro.Begin();yield return .2f;
            foreach(var t in Click(D.intro.next.GetComponentInChildren<Interactable>()))yield return t;
            Check(P.Roomscale&&D.intro.Step==1&&Mathf.Abs(P.rig.transform.localPosition.y)<.01f&&PlayerPrefs.GetInt("AfterHours.Seated",1)==0,"PLAY STANDING switches back to roomscale, at the tracked height, and moves the guide on");
            D.intro.Skip();PlayerPrefs.SetInt(IntroGuide.Key,1);yield return .2f;D.ClearMessages();
            // ---- PLAY MODE in the menu
            foreach(var t in MenuKey(true))yield return t;
            Check(D.menu.IsOpen&&D.menu.seated.text.Contains("PLAY MODE")&&D.menu.seated.text.Contains("ROOMSCALE"),"The menu's first comfort button reads PLAY MODE: ROOMSCALE");
            foreach(var t in Click(D.menu.Button(ActionKind.SeatedMode)))yield return t;
            Check(P.seatedMode&&D.menu.seated.text.Contains("SEATED")&&P.hint.text.StartsWith("Seated play on"),"PLAY MODE switches to SEATED and says so");
            foreach(var t in Click(D.menu.Button(ActionKind.SeatedMode)))yield return t;
            Check(P.Roomscale&&D.menu.seated.text.Contains("ROOMSCALE")&&P.hint.text.StartsWith("Roomscale play on")&&Mathf.Abs(P.rig.transform.localPosition.y)<.01f,"And back to ROOMSCALE, which gives the tracked height back");
            foreach(var t in MenuKey(false))yield return t;D.ClearMessages();
            // ---- The head inside a wall
            yield return .3f;
            Check(!P.HeadInWall&&P.WallDim==0,"Standing at the lobby's arrival point, the head is clear");
            var wall=Block("Test wall",P.Head.position);yield return .5f;
            Check(P.HeadInWall&&P.WallDim>VRPlayer.WallDimMax*.95f&&FadeAlpha>VRPlayer.WallDimMax*.95f,"A head inside a wall dims the view to "+FadeAlpha.ToString("0.00"));
            Check(P.HintVisible&&P.hint.text.StartsWith("Step back"),"And asks the player to step back");
            UnityEngine.Object.Destroy(wall);made.Remove(wall);yield return .5f;
            Check(!P.HeadInWall&&P.WallDim==0&&FadeAlpha<.001f,"Stepping out clears the dim completely");
            Block("Test prop",P.Head.position,moving:true);yield return .4f;
            Check(!P.HeadInWall&&P.WallDim==0,"Something that moves (a prop, a door, a held tool) never dims the view");
            Clear();Block("Test trigger",P.Head.position,trigger:true);yield return .4f;
            Check(!P.HeadInWall&&P.WallDim==0,"Nor does a trigger, such as a cobweb");
            Clear();yield return .1f;
            Block("Test wall",P.Head.position);yield return .5f;
            D.Travel(2);yield return 1f;
            Check(D.currentRoom==2&&!P.HeadInWall&&P.WallDim==0&&FadeAlpha<.001f,"A room change while dimmed arrives with a clear view");
            Clear();D.Travel(0);yield return 1f;
            // ---- Every arrival point has room for a standing head (and a seated one), and how much floor there is to walk
            int checkedRooms=0;D.darkOpening=false;
            for(int r=0;r<D.rooms.Length;r++)
            {
                for(float end=Time.time+6;P.busy&&Time.time<end;)yield return .2f;
                if(r!=D.currentRoom){D.Travel(r);yield return 1f;}
                if(D.currentRoom!=r){Info(D.rooms[r].title+": not entered (a room pack that is not owned)");continue;}
                checkedRooms++;var spawn=D.rooms[r].spawn;
                foreach(float h in new[]{1.45f,1.65f,1.85f})
                    Check(!P.HeadInside(spawn.position+Vector3.up*h),D.rooms[r].title+": a head at "+h.ToString("0.00")+" m over the arrival point is clear");
                var forward=Vector3.ProjectOnPlane(spawn.forward,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,forward);
                var notes=new List<string>();
                foreach(float radius in new[]{.5f,1f})
                {
                    int blocked=0;var where=new List<string>();
                    for(int k=0;k<8;k++)
                    {
                        float a=k*45*Mathf.Deg2Rad;var at=spawn.position+(forward*Mathf.Cos(a)+right*Mathf.Sin(a))*radius;
                        if(P.HeadInside(at+Vector3.up*1.65f)||P.HeadInside(at+Vector3.up*.8f)){blocked++;where.Add(new[]{"ahead","ahead right","right","behind right","behind","behind left","left","ahead left"}[k]);}
                    }
                    notes.Add(radius.ToString("0.0")+" m out: "+(blocked==0?"all clear":blocked+" of 8 blocked ("+string.Join(", ",where)+")"));
                }
                Info(D.rooms[r].title+" floor around the arrival point: "+string.Join("; ",notes));
            }
            Check(checkedRooms>=10,"Every room the profile can enter was checked ("+checkedRooms+")");
            D.Travel(0);yield return 1f;
            // ---- Recentring from the headset
            yield return .2f;var head=P.Head.position;float yaw=P.Head.eulerAngles.y;
            P.OnRecentered();yield return .1f;
            Check(Vector3.Distance(P.Head.position,head)<.02f&&Mathf.Abs(Mathf.DeltaAngle(P.Head.eulerAngles.y,yaw))<.5f,"A recentre in roomscale leaves the world exactly where it was");
            P.SetSeated(true,false);yield return .2f;P.SnapTurn(90);yield return .2f;head=P.Head.position;
            P.OnRecentered();yield return .2f;
            Check(Vector3.Distance(new Vector3(P.Head.position.x,0,P.Head.position.z),new Vector3(head.x,0,head.z))<.02f&&Mathf.Abs(Mathf.DeltaAngle(P.Head.eulerAngles.y,D.rooms[0].spawn.eulerAngles.y))<.5f&&Mathf.Abs(EyeHeight-P.SeatedEyeHeight)<.03f,"A recentre in seated play keeps the place, turns the room's main view in front and keeps the seated eye height");
            P.SetSeated(false,false);yield return .2f;
            Check(P.Roomscale&&Mathf.Abs(P.rig.transform.localPosition.y)<.01f,"Back in roomscale");
            foreach(var t in Layouts())yield return t;
        }
        static float Flat(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        static Vector3 World(RoomLayout.Move m,bool roomscale)=>m.target.parent.TransformPoint(roomscale?m.roomscale:m.seated);
        static bool At(RoomLayout.Move m,bool roomscale)
        {
            var item=m.target.GetComponent<Grabbable>();var want=World(m,roomscale);
            return Vector3.Distance(m.target.position,want)<.01f&&(!item||Vector3.Distance(item.Home,want)<.01f);
        }
        // ---- The rooms laid out twice: as built for seated play, and for roomscale, with the work brought into a 2 m play area.
        static IEnumerable<float> Layouts()
        {
            var heavy=D.LayoutOf(2);
            Check(heavy&&heavy.moves.Count==10&&!heavy.roomscaleArrival,"The heavy room has a roomscale layout: five plinths and their five boxes");
            Check(D.LayoutOf(ArchiveRoom.Room).moves.Count==6&&new[]{3,ArchiveRoom.Room,6}.All(r=>D.LayoutOf(r)&&D.LayoutOf(r).roomscaleArrival&&D.LayoutOf(r).roomscaleArrival.IsChildOf(D.rooms[r].root.transform)),"The kitchen, the archive (with its six notes closed up) and the résumé room have a roomscale arrival spot");
            // On the desktop the built (seated) layout stays, so every other suite sees the rooms as built.
            D.Travel(2);yield return 1f;
            Check(!P.UsesRoomscaleLayout&&!heavy.RoomscaleApplied&&heavy.moves.All(m=>At(m,false)),"On the desktop, even in roomscale, the heavy room keeps its built layout");
            VRPlayer.RoomscaleLayoutOnDesktop=true;D.Travel(0);yield return 1f;D.Travel(2);yield return 1f;
            var spawn=D.rooms[2].spawn.position;
            Check(P.UsesRoomscaleLayout&&heavy.RoomscaleApplied&&heavy.moves.All(m=>At(m,true)),"Laid out for roomscale, every plinth and box stands at its roomscale place");
            var plinths=heavy.moves.Where(m=>!m.target.GetComponent<Grabbable>()).Select(m=>m.target).ToArray();var boxes=heavy.moves.Select(m=>m.target.GetComponent<Grabbable>()).Where(g=>g).ToArray();
            Check(boxes.All(b=>Flat(b.transform.position,spawn)<WorldBuilder.RoomscaleArc+.05f&&Flat(b.transform.position,spawn)>1.2f),"Every box is a step from the arrival point, about "+WorldBuilder.RoomscaleArc+" m away");
            bool apart=true;for(int i=0;i<plinths.Length;i++)for(int j=i+1;j<plinths.Length;j++)apart&=Flat(plinths[i].position,plinths[j].position)>.96f;
            Check(apart,"The plinths stand apart, none overlapping another");
            Check(plinths.All(x=>Vector3.Dot(Vector3.ProjectOnPlane(spawn-x.position,Vector3.up).normalized,-x.forward)>.95f||Vector3.Dot(Vector3.ProjectOnPlane(spawn-x.position,Vector3.up).normalized,x.forward)>.95f),"Each plinth is turned to face the arrival point");
            Check(!P.HeadInside(P.Head.position)&&Physics.OverlapCapsule(spawn+Vector3.up*.5f,spawn+Vector3.up*1.6f,.3f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).All(c=>c.transform.IsChildOf(P.transform)||c.attachedRigidbody),"Nothing stands where the player arrives");
            // A delivered box stays in the truck through a change of mode; the others go back to their built places, and come out again.
            var zone=D.rooms[2].root.GetComponentInChildren<DropZone>();zone.RestoreItem(boxes[0]);D.AcceptItem(2,boxes[0].label);var inTruck=boxes[0].transform.position;
            P.SetSeated(true);yield return 1f;
            Check(!heavy.RoomscaleApplied&&heavy.moves.Where(m=>m.target!=boxes[0].transform).All(m=>At(m,false))&&Vector3.Distance(boxes[0].transform.position,inTruck)<.01f,"PLAY MODE to SEATED in the room lays it out as built, and the delivered box stays in the truck");
            Check(Flat(P.Head.position,D.rooms[2].spawn.position)<.05f&&!P.busy,"And the player stands at the arrival point again");
            P.SetSeated(false);yield return 1f;
            Check(heavy.RoomscaleApplied&&heavy.moves.Where(m=>m.target!=boxes[0].transform).All(m=>At(m,true))&&Vector3.Distance(boxes[0].Home,World(heavy.moves.First(m=>m.target==boxes[0].transform),true))<.01f,"Back to ROOMSCALE: laid out again, and the delivered box's home moved with its plinth");
            D.ResetRoom(2);yield return 1f;
            Check(Vector3.Distance(boxes[0].transform.position,World(heavy.moves.First(m=>m.target==boxes[0].transform),true))<.02f,"TRY AGAIN puts the delivered box back on its roomscale plinth");
            // A box in the hand as PLAY MODE changes is let go and glides to its new home, not back to where it lived in the old layout.
            for(float end=Time.time+6;P.busy&&Time.time<end;)yield return .2f;
            var carried=boxes[1];var carriedMove=heavy.moves.First(m=>m.target==carried.transform);
            AimAt(carried.transform.position);Press(true);yield return .6f;
            Check(carried.held&&P.IsHolding(carried),"The player's hand holds a box in the roomscale layout");
            P.SetSeated(true);yield return .3f;Press(false);yield return 1.5f;
            Check(!carried.held&&!P.IsHolding(carried)&&Vector3.Distance(carried.transform.position,World(carriedMove,false))<.03f&&Vector3.Distance(carried.Home,World(carriedMove,false))<.01f,"PLAY MODE to SEATED with a box in hand lets it go, and it glides to its seated home, not its old roomscale one");
            P.SetSeated(false);yield return 1.5f;
            Check(heavy.RoomscaleApplied&&At(carriedMove,true),"And back in roomscale it is on its roomscale plinth again");
            // SEATED HEIGHT pressed while standing switches to seated play, so it lays the room out for seated play too.
            D.ClearMessages();P.CycleSeatedHeight();yield return 1f;
            Check(P.seatedMode&&!heavy.RoomscaleApplied&&heavy.moves.All(m=>At(m,false))&&Flat(P.Head.position,D.rooms[2].spawn.position)<.05f&&!P.busy,"SEATED HEIGHT from roomscale switches to seated and lays the room out as built, with the player at the arrival point");
            P.CycleSeatedHeight();yield return .5f;
            Check(P.seatedMode&&!heavy.RoomscaleApplied&&!P.busy,"A second SEATED HEIGHT press only changes the height");
            P.SetSeated(false,false);yield return 1f;
            Check(heavy.RoomscaleApplied&&heavy.moves.All(m=>At(m,true)),"Back to ROOMSCALE, laid out for walking again");
            // The rooms with their own roomscale spot: arriving there, with room for the head and the work within a step or two.
            foreach(int r in new[]{3,ArchiveRoom.Room,6})
            {
                D.Travel(r);yield return 1f;var spot=D.LayoutOf(r).roomscaleArrival.position;
                Check(D.currentRoom==r&&Flat(P.Head.position,spot)<.05f,D.rooms[r].title+": a roomscale player arrives at its roomscale spot");
                foreach(float h in new[]{1.45f,1.65f,1.85f})Check(!P.HeadInside(spot+Vector3.up*h),D.rooms[r].title+": a head at "+h.ToString("0.00")+" m over the roomscale spot is clear");
            }
            D.Travel(3);yield return 1f;var at=D.LayoutOf(3).roomscaleArrival.position;
            Check(Flat(D.kitchen.nozzle.position,at)<1.2f&&Flat(D.kitchen.cup.transform.position,at)<1.6f,"In the kitchen the spout is within "+Flat(D.kitchen.nozzle.position,at).ToString("0.0")+" m and your cup within "+Flat(D.kitchen.cup.transform.position,at).ToString("0.0")+" m");
            D.Travel(ArchiveRoom.Room);yield return 1f;at=D.LayoutOf(ArchiveRoom.Room).roomscaleArrival.position;
            int near=D.rooms[ArchiveRoom.Room].root.GetComponentsInChildren<Grabbable>().Count(g=>g.category!=null&&g.category.Length>0&&Flat(g.transform.position,at)<1.8f);
            Check(near>=4,"In the archive "+near+" of the six notes are within a step and a reach");
            D.Travel(6);yield return 1f;at=D.LayoutOf(6).roomscaleArrival.position;
            Check(D.shredder.pages.All(x=>Flat(x.transform.position,at)<1.8f)&&Flat(D.shredder.transform.position,at)<2.2f,"In the résumé room every page is within a step and a reach, and the shredder a step or two to the right");
            // Seated play arrives at the built arrival point, wherever roomscale would.
            P.SetSeated(true,false);yield return 1f;
            Check(Flat(P.Head.position,D.rooms[6].spawn.position)<.05f,"Switching to seated in the résumé room brings the player back to the built arrival point");
            P.SetSeated(false,false);yield return 1f;
            VRPlayer.RoomscaleLayoutOnDesktop=false;D.Travel(0);yield return 1f;
            foreach(var r in D.rooms){var l=r.root.GetComponent<RoomLayout>();if(l)l.Apply(false);}
            Check(P.Roomscale&&heavy.moves.All(m=>At(m,false)),"The profile ends in roomscale, with every room laid out as built again");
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
            Clear();VRPlayer.RoomscaleLayoutOnDesktop=false;if(D)D.saveEnabled=false;
            if(keyboard!=null)Queue(keyboard,new KeyboardState());
            TestInput.Release();if(mouse!=null)InputSystem.RemoveDevice(mouse);if(keyboard!=null)InputSystem.RemoveDevice(keyboard);
            for(int i=0;i<keys.Length;i++){if(!existed[i])PlayerPrefs.DeleteKey(keys[i]);else if(i==0)PlayerPrefs.SetString(keys[i],checkpoint);else if(keys[i]==Wardrobe.Key)PlayerPrefs.SetString(keys[i],wardrobe);else PlayerPrefs.SetInt(keys[i],values[i]);}PlayerPrefs.Save();
            Directory.CreateDirectory("Documentation");File.WriteAllLines("Documentation/Roomscale-validation.txt",new[]{DateTime.UtcNow.ToString("u"),Status,"Roomscale first, seated second: the default, the first-visit choice, PLAY MODE (with a box in hand, and from SEATED HEIGHT), dimming while the head is inside a wall, room for a standing head at every arrival point, and recentring."}.Concat(lines));
            Debug.Log("[RoomscaleValidation] "+Status);
        }
    }
}
