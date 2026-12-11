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
    // The "airplane seat test": the first-visit guide, then every chapter completed from its arrival point without ever
    // moving the player. Only pointer presses and the menu key are used, the way a seated, hands-only player would.
    public static class SeatedReachValidation
    {
        static IEnumerator<float> run;static double next,deadline;static Mouse mouse;static Keyboard keyboard;
        static readonly List<string> lines=new List<string>();
        static readonly string[] keys={CheckpointStore.Key,"AfterHours.Progress.v1","AfterHours.Seated","AfterHours.SeatedHeight","AfterHours.Vignette","AfterHours.Clean",OceanRoom.NightKey,IntroGuide.Key,Wardrobe.Key};
        static bool[] existed;static string checkpoint,wardrobe;static int[] values;
        public static string Status="Not run";
        static GameDirector D=>GameDirector.Instance;
        static VRPlayer P=>D.player;
        public static void Start()
        {
            if(!EditorApplication.isPlaying||!D||!D.player||D.player.IsXR)throw new InvalidOperationException("Start desktop Play Mode first.");
            if(run!=null)return;existed=keys.Select(PlayerPrefs.HasKey).ToArray();checkpoint=PlayerPrefs.GetString(keys[0]);wardrobe=PlayerPrefs.GetString(Wardrobe.Key);values=keys.Select(k=>k==Wardrobe.Key?0:PlayerPrefs.GetInt(k)).ToArray();
            foreach(var key in keys)PlayerPrefs.DeleteKey(key);D.saveEnabled=false;
            mouse=InputSystem.AddDevice<Mouse>("SeatedReachMouse");keyboard=InputSystem.AddDevice<Keyboard>("SeatedReachKeyboard");TestInput.Claim(mouse,keyboard);
            lines.Clear();Status="Running";run=Checks();deadline=0;
            EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=OnPlay;
        }
        static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Finish("Stopped");}
        static void Check(bool value,string label){lines.Add((value?"PASS: ":"FAIL: ")+label);if(!value)throw new Exception(label);}
        static void Queue<T>(InputDevice device,T state) where T:struct,IInputStateTypeInfo{device.MakeCurrent();InputSystem.QueueStateEvent(device,state);}
        static void Press(bool down){Queue(mouse,new MouseState().WithButton(MouseButton.Left,down));}
        static void Look(Vector3 at){P.Head.rotation=Quaternion.LookRotation(at-P.Head.position);}
        // Aims at a button or object and confirms the pointer would really reach it from the seat.
        static void AimAt(Component target)
        {
            Look(target.transform.position);
            if(!Physics.Raycast(P.Head.position,P.Head.forward,out var hit,14,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||!hit.collider.transform.IsChildOf(target.transform))
                throw new Exception("Pointer target obstructed from the seat: "+target.name+" by "+(hit.collider?hit.collider.name:"nothing"));
        }
        static bool Reachable(Component target)
        {
            Look(target.transform.position);
            return Physics.Raycast(P.Head.position,P.Head.forward,out var hit,14,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&hit.collider.transform.IsChildOf(target.transform);
        }
        static IEnumerable<float> Click(Component button){AimAt(button);Press(true);yield return .12f;Press(false);yield return .25f;}
        static IEnumerable<float> Key(Key key){Queue(keyboard,new KeyboardState(key));yield return .1f;Queue(keyboard,new KeyboardState());yield return .15f;}
        static Interactable Button(ActionKind kind)=>D.rooms[D.currentRoom].root.GetComponentsInChildren<Interactable>().First(x=>x.kind==kind);
        static SendTarget Target(Func<SendTarget,bool> match)=>D.Targets.First(match);
        // Pick an object up from across the room, point at where it belongs and let go.
        static IEnumerable<float> Send(Grabbable item,SendTarget target)
        {
            float away=Vector3.Distance(P.Head.position,item.transform.position);
            AimAt(item);Press(true);yield return .3f;
            Check(item.held,"Pinch picks up "+item.label.Replace("\n"," ")+" from the seat ("+away.ToString("0.0")+" m away)");
            Look(target.LandingPoint);yield return .25f;
            Check(target.highlight&&target.highlight.activeSelf,"Pointing at the destination lights it up");
            Press(false);yield return 1.2f;
        }
        static float Moved(Vector3 seat)=>Vector2.Distance(new Vector2(seat.x,seat.z),new Vector2(P.transform.position.x,P.transform.position.z));
        static IEnumerator<float> Checks()
        {
            SceneManager.LoadScene("AfterHours");yield return 1f;
            // The ambush opens in the dark by default; its own suite covers that. Here the lights are on from the start.
            D.darkOpening=false;
            // First visit: the guide is taught by doing.
            Check(D.intro&&D.intro.IsShowing&&D.intro.Step==0,"A first visit opens the guide with its content note");
            foreach(var t in Click(D.intro.next.GetComponentInChildren<Interactable>()))yield return t;
            Check(D.intro.Step==1,"Pinching CONTINUE moves the guide on");
            foreach(var t in Click(D.intro.next.GetComponentInChildren<Interactable>()))yield return t;
            Check(D.intro.Step==2&&!D.intro.next.activeSelf,"The menu step waits for the menu itself");
            foreach(var t in Key(UnityEngine.InputSystem.Key.Tab))yield return t;
            Check(D.menu.IsOpen&&D.intro.Step==3,"Opening the menu completes that step");
            foreach(var t in Key(UnityEngine.InputSystem.Key.Tab))yield return t;
            foreach(var t in Click(D.intro.next.GetComponentInChildren<Interactable>()))yield return t;
            Check(!D.intro.IsShowing&&PlayerPrefs.GetInt(IntroGuide.Key)==1,"START closes the guide and it stays closed next time");
            // Seated view on, then every chapter from its arrival point. The first press can only clear the welcome message.
            for(int attempt=0;attempt<2&&!D.menu.IsOpen;attempt++)foreach(var t in Key(UnityEngine.InputSystem.Key.Tab))yield return t;
            foreach(var t in Click(D.menu.Button(ActionKind.SeatedMode)))yield return t;
            foreach(var t in Key(UnityEngine.InputSystem.Key.Tab))yield return t;
            Check(P.seatedMode&&!D.menu.IsOpen,"Seated view is on");

            D.Travel(1);yield return 1f;var seat=P.transform.position;
            for(int i=0;i<14;i++){foreach(var t in Click(Button(ActionKind.Row)))yield return t;yield return .7f;}
            Check(D.rooms[1].complete,"Ocean: fourteen strokes from the bench complete the crossing");
            Check(Moved(seat)<.05f,"Ocean: done without leaving the seat");

            D.Travel(2);yield return 1f;seat=P.transform.position;
            var bay=Target(x=>x.GetComponent<DropZone>());
            foreach(var box in D.Grabbables.Where(g=>!g.processed).ToArray())
            {
                foreach(var t in Send(box,bay))yield return t;
                Check(box.processed,"Heavy things: "+box.label+" goes to the truck from the seat");
            }
            Check(D.rooms[2].complete&&D.rooms[2].accepted==5,"Heavy things: all five boxes accepted once each");
            Check(Moved(seat)<.05f,"Heavy things: done without leaving the seat");

            D.Travel(3);yield return 1f;seat=P.transform.position;
            for(int i=0;i<2;i++){foreach(var t in Click(Button(ActionKind.Brew)))yield return t;yield return .9f;}
            Check(D.kitchen.mistakes==2&&D.kitchen.crowd.Count(c=>c.activeSelf)==2,"A small spill: the crowd appears where a seated player can see it");
            // Every watcher, not only the ones showing yet, stands within 60 degrees of the machine as seen from the seat.
            float widest=D.kitchen.crowd.Max(c=>Vector3.Angle(Vector3.ProjectOnPlane(D.kitchen.nozzle.position-P.Head.position,Vector3.up),Vector3.ProjectOnPlane(c.transform.position-P.Head.position,Vector3.up)));
            Check(widest<60,"A small spill: all eight watchers stand within "+widest.ToString("0")+" degrees of the machine, never behind the seat");
            Check(D.kitchen.murmur&&D.kitchen.murmur.volume>0,"A small spill: the murmur grows with the crowd");
            foreach(var t in Click(Button(ActionKind.Help)))yield return t;
            Check(D.kitchen.helped&&D.kitchen.murmur.volume==0,"A small spill: asking for help quiets the room");
            var spout=Target(x=>x.category=="mug");
            foreach(var t in Send(D.kitchen.cup,spout))yield return t;
            Check(Vector3.Distance(D.kitchen.cup.transform.position,D.kitchen.nozzle.position)<.44f&&Vector3.Angle(D.kitchen.cup.transform.up,Vector3.up)<10,"A small spill: the cup lands upright under the spout");
            for(int i=0;i<3;i++){foreach(var t in Click(Button(ActionKind.Brew)))yield return t;yield return 1.1f;}
            Check(D.rooms[3].complete&&D.kitchen.fills==3,"A small spill: three pours complete the kitchen from the seat");
            Check(Moved(seat)<.05f,"A small spill: done without leaving the seat");

            D.Travel(4);yield return 1f;seat=P.transform.position;
            var notes=D.Grabbables.Where(g=>!g.processed).ToArray();
            var wrong=notes.First();var wrongTray=Target(x=>x.GetComponent<DropZone>()&&x.GetComponent<DropZone>().category!=wrong.category);
            var home=wrong.transform.position;
            foreach(var t in Send(wrong,wrongTray))yield return t;yield return 1f;
            Check(!wrong.processed&&Vector3.Distance(wrong.transform.position,home)<.3f,"The infinite archive: a note sent to the wrong tray drifts back to the desk");
            foreach(var note in notes)
            {
                var tray=Target(x=>x.GetComponent<DropZone>()&&x.GetComponent<DropZone>().category==note.category);
                foreach(var t in Send(note,tray))yield return t;
                Check(note.processed,"The infinite archive: \""+note.label.Replace("\n"," ")+"\" filed under "+note.category+" from the seat");
            }
            Check(D.rooms[4].complete,"The infinite archive: all six notes filed");
            Check(Moved(seat)<.05f,"The infinite archive: done without leaving the seat");

            D.Travel(Shredder.Room);yield return 1f;seat=P.transform.position;
            var slot=Target(x=>x.GetComponent<Shredder>());
            foreach(var page in D.shredder.pages)
            {
                foreach(var t in Send(page,slot))yield return t;yield return 1.5f;
                Check(page.processed&&!page.gameObject.activeSelf,"The old résumé: \""+page.label+"\" shredded from the seat");
            }
            yield return 3.8f;
            Check(D.shredder.Offering,"The old résumé: a blank page offers four true lines");
            foreach(var t in Click(Button(ActionKind.ChooseLine)))yield return t;
            Check(D.rooms[Shredder.Room].complete&&D.shredder.line=="I learn fast.","The old résumé: choosing a line from the seat completes the chapter");
            Check(Moved(seat)<.05f,"The old résumé: done without leaving the seat");

            D.Travel(RageRoom.Room);yield return 1f;seat=P.transform.position;var rage=D.rage;
            // Every part is within a short bat swing of the right hand, and the monitor and keyboard of either hand.
            var forward=D.rooms[RageRoom.Room].spawn.forward;
            float widestRight=rage.parts.Max(x=>RageTesting.SeatedReach(P.Head.position,forward,.2f,x));
            float widestLeft=rage.parts.Take(2).Max(x=>RageTesting.SeatedReach(P.Head.position,forward,-.2f,x));
            Check(widestRight<.7f&&widestLeft<.7f,"The rage room: every part is within "+Mathf.Max(widestRight,widestLeft).ToString("0.00")+" m of a seated hand, inside the bat's 0.85 m");
            float widestExtra=rage.extras.Max(x=>Mathf.Min(RageTesting.SeatedReach(P.Head.position,forward,.2f,x),RageTesting.SeatedReach(P.Head.position,forward,-.2f,x)));
            Check(widestExtra<.8f,"The rage room: every desk thing is within "+widestExtra.ToString("0.00")+" m of a seated hand, inside the bat's 0.85 m");
            Look(RageTesting.BatMiddle);
            if(!Physics.Raycast(P.Head.position,P.Head.forward,out var batHit,14,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||!batHit.collider.transform.IsChildOf(rage.bat.transform))
                throw new Exception("Pointer target obstructed from the seat: the bat by "+(batHit.collider?batHit.collider.name:"nothing"));
            Press(true);yield return .3f;Press(false);yield return .3f;
            Check(rage.bat.held,"The rage room: pinch picks up the bat from the seat ("+Vector3.Distance(P.Head.position,RageTesting.BatMiddle).ToString("0.0")+" m away), and it stays in hand");
            var swings=new List<int>();
            foreach(var part in rage.extras.Concat(rage.parts))
            {
                foreach(var t in RageTesting.BreakPart(part,swings))yield return t;
                Check(part.Broken,"The rage room: short swings from the seat break "+part.label);
            }
            yield return 11.5f;
            Check(D.rooms[RageRoom.Room].complete&&rage.Calm,"The rage room: the quiet comes, and the chapter completes");
            foreach(var t in Click(rage.newComputer.GetComponentInChildren<Interactable>()))yield return t;yield return 1.8f;
            Check(rage.Everything.All(x=>x.damage==0),"The rage room: WHEEL IN A NEW ONE can be chosen from the seat");
            foreach(var t in Click(Button(ActionKind.PutBatBack)))yield return t;yield return 1f;
            Check(!rage.bat.held,"The rage room: PUT THE BAT BACK can be chosen from the seat");
            Check(Moved(seat)<.05f,"The rage room: done without leaving the seat");

            D.Travel(AmbushRoom.Room);yield return 1f;seat=P.transform.position;var amb=D.ambush;
            Check(amb.lightsOn&&!amb.dark&&Moved(seat)<.01f,"The ambush: the lights are on when you arrive, and you are sat at the table");
            var ambushRoot=D.rooms[AmbushRoom.Room].root.GetComponentsInChildren<Interactable>();
            Check(ambushRoot.Count(x=>x.kind==ActionKind.AmbushFeeling)==6&&ambushRoot.Count(x=>x.kind==ActionKind.AmbushReply)==5&&ambushRoot.Count(x=>x.kind==ActionKind.AmbushBalloon)==6&&ambushRoot.Count(x=>x.kind==ActionKind.AmbushNose)==2,"The ambush: six feeling cards, five replies, six balloons and two noses");
            foreach(var b in ambushRoot.Where(x=>x.kind!=ActionKind.Travel&&x.kind!=ActionKind.AmbushBalloon))AimAt(b);
            lines.Add("PASS: The ambush: every card, reply and nose can be pointed at from the seat");
            // Balloons float in two clusters of three, so one can hide another from the pointer: it is enough that the pointer reaches at least one in each cluster.
            var balloons=ambushRoot.Where(x=>x.kind==ActionKind.AmbushBalloon).ToArray();
            Check(balloons.Where(x=>x.value<3).Any(Reachable)&&balloons.Where(x=>x.value>=3).Any(Reachable),"The ambush: the pointer reaches a balloon in each cluster from the seat");
            foreach(var t in Click(ambushRoot.First(x=>x.kind==ActionKind.AmbushReply&&x.value==3)))yield return t;
            Check(amb.replies==1,"The ambush: a reply can be said from the seat");
            foreach(var t in Click(balloons.First(Reachable)))yield return t;
            Check(amb.balloonsPopped==1,"The ambush: a balloon can be popped from the seat");
            foreach(var t in Click(ambushRoot.First(x=>x.kind==ActionKind.AmbushNose&&x.value==1)))yield return t;
            Check(amb.honks==1,"The ambush: a nose can be honked from the seat");
            var clownChest=Target(x=>x==amb.clowns[0].aim);
            foreach(var t in Send(amb.papers[0],clownChest))yield return t;
            Check(amb.hits==1,"The ambush: a page is sent at the left clown from the seat, 8 metres away, and hits");
            yield return 2.6f;
            for(int i=0;i<AmbushRoom.Feelings;i++)
            {
                foreach(var t in Click(ambushRoot.First(x=>x.kind==ActionKind.AmbushFeeling&&x.value==i)))yield return t;
                Check(amb.named==i+1,"The ambush: feeling "+(i+1)+" of 6 named from the seat");
            }
            yield return 2.4f;
            Check(amb.standUpButton.activeSelf&&!D.rooms[AmbushRoom.Room].complete,"The ambush: STAND UP appears");
            foreach(var t in Click(Button(ActionKind.StandUp)))yield return t;yield return .5f;
            Check(amb.standing&&D.rooms[AmbushRoom.Room].complete,"The ambush: STAND UP completes the chapter from the seat");
            Check(Moved(seat)<.05f,"The ambush: done without leaving the seat");
            yield return 1.5f;
            var wayOut=amb.exitDoor.GetComponentsInChildren<Interactable>().First(x=>x.kind==ActionKind.Travel);
            foreach(var t in Click(wayOut))yield return t;yield return 1f;
            Check(D.currentRoom==0,"The ambush: the way out can be chosen from the seat");

            D.Travel(WebRoom.Room);yield return 1.2f;seat=P.transform.position;var web=D.web;
            Check(web.machete.held,"The NDA web: the machete is already in your hand");
            float widestWeb=web.webs.Max(x=>WebTesting.SeatedReach(P.Head.position,x));
            Check(widestWeb<.6f,"The NDA web: every web is within "+widestWeb.ToString("0.00")+" m of a seated hand, well inside the machete's 0.74 m");
            var fire=web.webs[0].room.GetComponentsInChildren<Interactable>().First(x=>x.kind==ActionKind.KillItWithFire);
            foreach(var t in WebTesting.TurnTo(fire.transform.position))yield return t;
            AimAt(fire);
            lines.Add("PASS: The NDA web: the unlabelled button can be pointed at from the seat, through the webs");
            foreach(var t in WebTesting.ClearAll())yield return t;
            Check(web.beaten&&D.rooms[WebRoom.Room].complete,"The NDA web: short chops from the seat clear every web before any grows back");
            foreach(var t in Click(Button(ActionKind.KillItWithFire)))yield return t;yield return WebRoom.BurnSeconds+.3f;
            Check(web.burned&&D.wardrobe.Has("flame-hat"),"The NDA web: the unlabelled button burns the spider from the seat");
            Check(Moved(seat)<.05f,"The NDA web: done without leaving the seat");
            D.Travel(FishbowlRoom.Room);yield return 1.2f;seat=P.transform.position;var bowl=D.fishbowl;
            Check(bowl.hammer.held,"The Fishbowl: the emergency hammer is already in your hand");
            float glassReach=Mathf.Max(FishbowlTesting.SeatedReach(1.45f),FishbowlTesting.SeatedReach(1.85f));
            Check(glassReach<FishbowlTesting.Hammer.head-.05f,"The Fishbowl: the glass in front is within "+glassReach.ToString("0.00")+" m of a seated hand, inside the hammer's "+FishbowlTesting.Hammer.head.ToString("0.00")+" m");
            foreach(var t in FishbowlTesting.BreakOut())yield return t;
            Check(bowl.broken,"The Fishbowl: short swings from the seat break the glass");
            yield return FishbowlRoom.Done+.4f;
            Check(bowl.faded&&D.rooms[FishbowlRoom.Room].complete,"The Fishbowl: the water drains and the giants fade without the player doing anything more");
            Check(Moved(seat)<.05f,"The Fishbowl: done without leaving the seat, and the flood never moves you");
            Check(D.CompletedCount==9,"All nine chapters completed seated, without moving");

            // The mirror: MIRROR on the desk brings a seated player to it, and every wardrobe button is in reach from there.
            D.Travel(0);yield return 1f;
            foreach(var t in Click(Button(ActionKind.GoToMirror)))yield return t;yield return .8f;
            Check(Vector2.Distance(new Vector2(P.Head.position.x,P.Head.position.z),new Vector2(D.mirrorSpot.position.x,D.mirrorSpot.position.z))<.15f&&Mathf.Abs(Mathf.DeltaAngle(P.Head.eulerAngles.y,D.mirrorSpot.eulerAngles.y))<1,"Mirror: MIRROR on the desk brings you to the glass, facing it");
            seat=P.transform.position;
            Check(D.wardrobe.avatar.reflection.gameObject.activeInHierarchy,"Mirror: your reflection appears");
            var wardrobeButtons=D.rooms[0].root.GetComponentsInChildren<Interactable>().Where(x=>x.kind==ActionKind.WardrobePrev||x.kind==ActionKind.WardrobeNext).ToArray();
            foreach(var b in wardrobeButtons)AimAt(b);
            Check(wardrobeButtons.Length==Wardrobe.Rows.Length*2,"Mirror: all "+Wardrobe.Rows.Length*2+" wardrobe buttons can be pointed at from the mirror spot");
            Look(D.wardrobe.avatar.head.position);
            Check(Vector3.Angle(P.Head.forward,D.mirrorSpot.forward)<25,"Mirror: your reflection's face is straight ahead (within 25 degrees)");
            var top=wardrobeButtons.First(x=>x.kind==ActionKind.WardrobeNext&&x.value==4);
            foreach(var t in Click(top))yield return t;
            Check(D.wardrobe.State.top=="shirt"&&D.wardrobe.avatar.Wearing("shirt"),"Mirror: TOP > puts on the next top, and the reflection wears it");
            Check(Moved(seat)<.05f,"Mirror: trying things on needs no movement");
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
            if(D)D.saveEnabled=false;TestInput.Release();if(mouse!=null)InputSystem.RemoveDevice(mouse);if(keyboard!=null)InputSystem.RemoveDevice(keyboard);
            for(int i=0;i<keys.Length;i++){if(!existed[i])PlayerPrefs.DeleteKey(keys[i]);else if(i==0)PlayerPrefs.SetString(keys[i],checkpoint);else if(keys[i]==Wardrobe.Key)PlayerPrefs.SetString(keys[i],wardrobe);else PlayerPrefs.SetInt(keys[i],values[i]);}PlayerPrefs.Save();
            Directory.CreateDirectory("Documentation");File.WriteAllLines("Documentation/Seated-reach-validation.txt",new[]{DateTime.UtcNow.ToString("u"),Status,"The airplane-seat test: the first-visit guide, then every chapter completed from its arrival point using only pointer presses and the menu key. The player never moves."}.Concat(lines));
            Debug.Log("Seated reach validation: "+Status);
        }
    }
}
