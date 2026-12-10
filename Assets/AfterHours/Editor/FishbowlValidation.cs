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
    // Regression test for the ninth chapter, The Fishbowl: the bowl, the water and the giants all round it, the hammer in hand,
    // the glass that keeps a walking player in, cracking it, breaking it, the water draining and spreading, the giants fading,
    // the goldfish pin, walking out, coming back, TRY AGAIN, and leaving halfway through the flood.
    public static class FishbowlValidation
    {
        static IEnumerator<float> run;static double next;static float deadline;static Mouse mouse;static Keyboard keyboard;
        static readonly List<string> lines=new List<string>();
        static readonly string[] keys={CheckpointStore.Key,"AfterHours.Progress.v1","AfterHours.Seated","AfterHours.SeatedHeight","AfterHours.Vignette","AfterHours.Clean",OceanRoom.NightKey,IntroGuide.Key,Wardrobe.Key};
        static bool[] existed;static string checkpoint,wardrobe;static int[] values;
        public static string Status="Not run";
        static GameDirector D=>GameDirector.Instance;
        static VRPlayer P=>D.player;
        static FishbowlRoom F=>D.fishbowl;
        static MindRoom Room=>D.rooms[FishbowlRoom.Room];
        public static void Start()
        {
            if(!EditorApplication.isPlaying||!D||!D.player||D.player.IsXR)throw new InvalidOperationException("Start desktop Play Mode first.");
            if(run!=null)return;existed=keys.Select(PlayerPrefs.HasKey).ToArray();checkpoint=PlayerPrefs.GetString(keys[0]);wardrobe=PlayerPrefs.GetString(Wardrobe.Key);values=keys.Select(k=>k==Wardrobe.Key?0:PlayerPrefs.GetInt(k)).ToArray();
            foreach(var key in keys)PlayerPrefs.DeleteKey(key);PlayerPrefs.SetInt(IntroGuide.Key,1);D.saveEnabled=false;
            mouse=InputSystem.AddDevice<Mouse>("FishbowlValidationMouse");keyboard=InputSystem.AddDevice<Keyboard>("FishbowlValidationKeyboard");TestInput.Claim(mouse,keyboard);lines.Clear();Status="Running";run=Checks();deadline=0;
            EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=OnPlay;
        }
        static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Finish("Stopped");}
        static void Queue<T>(InputDevice device,T state) where T:struct,IInputStateTypeInfo{device.MakeCurrent();InputSystem.QueueStateEvent(device,state);}
        static void Check(bool value,string label){lines.Add((value?"PASS: ":"FAIL: ")+label);if(!value)throw new Exception(label);}
        static void Info(string text){lines.Add("INFO: "+text);}
        static void Aim(Interactable b)
        {
            P.Head.rotation=Quaternion.LookRotation(b.transform.position-P.Head.position);
            if(!Physics.Raycast(P.Head.position,P.Head.forward,out var hit,30,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.collider.GetComponentInParent<Interactable>()!=b)
                throw new Exception("Pointer target obstructed: "+b.name+" by "+(hit.collider?hit.collider.name:"nothing"));
        }
        static void Press(bool down){Queue(mouse,new MouseState().WithButton(MouseButton.Left,down));}
        static IEnumerable<float> Click(Interactable b){Check(b,"The button to press exists");Aim(b);Press(true);yield return .12f;Press(false);yield return .2f;}
        static IEnumerable<float> Tab(){Queue(keyboard,new KeyboardState(Key.Tab));yield return .1f;Queue(keyboard,new KeyboardState());yield return .15f;}
        static IEnumerable<float> OpenMenu(){for(int i=0;i<2&&!D.menu.IsOpen;i++)foreach(var t in Tab())yield return t;}
        static IEnumerable<float> Walk(float seconds){Queue(keyboard,new KeyboardState(Key.W));yield return seconds;Queue(keyboard,new KeyboardState());yield return .2f;}
        // How far the player stands from the bowl's middle, across the floor.
        static float FromMiddle=>Vector2.Distance(new Vector2(P.transform.position.x,P.transform.position.z),new Vector2(F.transform.position.x,F.transform.position.z));
        static Bounds GiantBounds=>F.giantParts.Where(r=>r).Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});

        static IEnumerator<float> Checks()
        {
            SceneManager.LoadScene("AfterHours");yield return .8f;
            var f=F;var lobby=D.rooms[0].root;
            // ---- What the scene holds
            Check(f&&D.rooms.Length==11&&Room.title=="The Fishbowl"&&f.director==D,"The game has eleven rooms, and room 10 is The Fishbowl");
            Check(GameDirector.Chapters.Length==9&&GameDirector.IsChapter(FishbowlRoom.Room)&&GameDirector.CanReset(FishbowlRoom.Room)&&Room.total==FishbowlRoom.Strikes,"The Fishbowl is the ninth chapter, broken out of in "+FishbowlRoom.Strikes+" strikes, and it can be reset");
            var door=lobby.GetComponentsInChildren<Interactable>().FirstOrDefault(x=>x.kind==ActionKind.Travel&&x.value==FishbowlRoom.Room);
            Check(door&&D.lobbyProgress.text.Contains("0 / 9"),"The lobby has a ninth door, and counts nine rooms");
            var pin=Outfits.Get("goldfish-pin");
            Check(pin.id=="goldfish-pin"&&pin.slot==OutfitSlot.Pin&&Outfits.Earned(pin)&&!pin.IsAddOn&&Outfits.ForChapter(FishbowlRoom.Room)=="goldfish-pin"&&Outfits.Earnable==15,"Breaking out earns the goldfish pin, a piece to earn and never to buy: one of fifteen");
            Check(D.wardrobe.avatar.looks.Any(l=>l.id=="goldfish-pin"),"The reflection can wear the goldfish pin");
            Check(f.cracks.Length==FishbowlRoom.Strikes-1&&f.walls.Length>=12&&f.giantParts.Length>0&&f.solidLooks.Length==f.giantParts.Length&&f.fadingLooks.Length==f.giantParts.Length,"The bowl has a crack for each strike before the last, a ring to keep a walking player in, and giants that can fade");
            Check(f.fadingLooks.All(m=>m&&m.renderQueue>=3000)&&f.solidLooks.All(m=>m&&m.renderQueue<3000),"Each giant look has a see-through twin to fade with");
            Check(f.glass.GetComponentsInChildren<Renderer>(true).All(r=>r.sharedMaterial.renderQueue>=3000)&&f.water.GetComponentInChildren<Renderer>(true).sharedMaterial.renderQueue>=3000,"The glass and the water are see-through");
            Check(f.walls.All(w=>!w.GetComponent<Renderer>()),"The ring that keeps you in is never drawn");

            // ---- Arriving
            D.Travel(FishbowlRoom.Room);yield return 1.2f;
            Check(D.currentRoom==FishbowlRoom.Room&&!P.busy,"Walking in");
            Check(f.hammer.held&&P.IsHolding(f.hammer),"The emergency hammer is already in your hand");
            Check(P.hint.text.Contains("hammer"),"The room says the hammer is in your hand");
            Check(f.Inside(P.Head.position+Vector3.down*1.2f)&&f.Inside(Room.spawn.position+Vector3.up*.5f),"You arrive inside the bowl");
            float waterAt=f.water.GetComponentInChildren<Renderer>().bounds.max.y-Room.root.transform.position.y;
            Check(f.glass.activeSelf&&f.water.gameObject.activeSelf&&Mathf.Abs(waterAt-FishbowlRoom.WaterLevel)<.05f,"The glass is whole and the water comes up to "+waterAt.ToString("0.00")+" m, about waist height");
            Check(P.Head.position.y-Room.root.transform.position.y>FishbowlRoom.WaterLevel+.3f,"Your eyes are well above the water");
            Check(f.giants.activeSelf&&Mathf.Approximately(f.GiantAlpha,1)&&f.giantParts.All(r=>r.sharedMaterial.renderQueue<3000),"The giants stand there, solid");
            var gb=GiantBounds;var origin=Room.root.transform.position;
            Check(gb.size.y>8f&&gb.max.y-origin.y>8f,"The giants are "+(gb.max.y-origin.y).ToString("0.0")+" m tall");
            Check(gb.size.x>9f&&gb.size.z>9f,"They stand all round the bowl ("+gb.size.x.ToString("0")+" by "+gb.size.z.ToString("0")+" m)");
            float reach=FishbowlTesting.SeatedReach(1.45f),reachHigh=FishbowlTesting.SeatedReach(1.85f);
            Check(Mathf.Max(reach,reachHigh)<FishbowlTesting.Hammer.head-.05f,"From the seat, the glass in front is "+reach.ToString("0.00")+" to "+reachHigh.ToString("0.00")+" m from a seated hand, inside the hammer's "+FishbowlTesting.Hammer.head.ToString("0.00")+" m");

            // ---- The glass keeps a walking player in
            var start=P.transform.position;P.smoothMotion=true;
            foreach(var t in FishbowlTesting.TurnTo(0,0))yield return t;
            foreach(var t in Walk(2.5f))yield return t;
            Check(FromMiddle<FishbowlRoom.BaseRadius+.2f&&f.strikes==0,"Walking into the glass goes nowhere ("+FromMiddle.ToString("0.00")+" m from the middle)");
            P.Place(start,Room.spawn.eulerAngles.y);yield return .3f;

            // ---- Striking
            foreach(var t in FishbowlTesting.TurnTo(80,0))yield return t;
            foreach(var t in FishbowlTesting.TurnTo(0,0))yield return t;
            Check(f.strikes==0,"Moving the hammer slowly through the glass does nothing");
            foreach(var t in FishbowlTesting.Strike(0))yield return t;
            Check(f.strikes==1&&f.cracks[0].activeSelf&&!f.broken,"A swing through the glass strikes it, and a crack shows");
            Check(Vector3.Distance(f.cracks[0].transform.position,f.LastStrike)<.01f&&!f.Inside(f.LastStrike+f.Outward(f.LastStrike)*.05f)&&f.Inside(f.LastStrike-f.Outward(f.LastStrike)*.05f),"The crack is on the glass, where the hammer went through");
            Check(Room.accepted==1&&Room.progress.text.Contains("1 / "+FishbowlRoom.Strikes)&&!Room.complete,"The heading counts 1 / "+FishbowlRoom.Strikes+" cracked, and the chapter waits");
            Check(P.hint.text.Contains("Crack"),"The room says so");
            for(int i=1;i<FishbowlRoom.Strikes-1;i++)foreach(var t in FishbowlTesting.Strike(FishbowlTesting.Spots[i]))yield return t;
            Check(f.strikes==FishbowlRoom.Strikes-1&&f.cracks.All(c=>c.activeSelf)&&!f.broken&&f.glass.activeSelf,FishbowlRoom.Strikes-1+" strikes, "+(FishbowlRoom.Strikes-1)+" cracks, and the glass still holds");
            Check(f.cracks.Select(c=>c.transform.position).Distinct().Count()==f.cracks.Length,"Each crack is somewhere new");

            // ---- Breaking out
            foreach(var t in FishbowlTesting.Strike(FishbowlTesting.Spots[FishbowlRoom.Strikes-1]))yield return t;
            Check(f.broken&&!f.glass.activeSelf&&f.cracks.All(c=>!c.activeSelf)&&f.walls.All(w=>!w.enabled),"The last strike breaks the glass, and nothing holds you in");
            Check(f.shards.particleCount>0&&f.spray.particleCount>0,"Glass and water fly out");
            Check(f.Spilling&&f.puddle.gameObject.activeSelf&&!Room.complete,"The water starts to spill");
            yield return FishbowlRoom.DrainSeconds+.2f;
            Check(!f.water.gameObject.activeSelf,"The water drains from round your legs in "+FishbowlRoom.DrainSeconds+" s");
            Check(f.puddle.localScale.x>FishbowlRoom.PuddleRadius*.6f,"And spreads across the floor ("+f.puddle.localScale.x.ToString("0.0")+" m out)");
            Check(P.transform.position.y-origin.y<FishbowlRoom.Bed+.2f,"You stay standing where you were: nothing moves you");
            yield return FishbowlRoom.FadeAfter+FishbowlRoom.FadeSeconds*.5f-FishbowlRoom.DrainSeconds-.2f;
            Check(f.GiantAlpha<.8f&&f.GiantAlpha>.2f&&f.giantParts.All(r=>r.sharedMaterial.renderQueue>=3000&&r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.Off),"Then the giants fade ("+Mathf.RoundToInt(f.GiantAlpha*100)+"% there)");
            Check(f.fadingLooks.All(m=>m&&Mathf.Approximately(m.GetColor("_BaseColor").a,1))&&f.giantParts.All(r=>!f.fadingLooks.Contains(r.sharedMaterial)),"Fading works on copies, so the saved looks never change");
            yield return FishbowlRoom.FadeSeconds*.5f+.4f;
            Check(f.faded&&!f.giants.activeSelf,"The giants are gone");
            Check(Room.complete&&D.CompletedCount==1&&PlayerPrefs.GetInt("AfterHours.Progress.v1")==(1<<FishbowlRoom.Room),"That finishes the chapter, saved as chapter 10's flag");
            Check(Room.progress.text.Contains("BREATHE")&&D.lobbyProgress.text.Contains("1 / 9"),"The heading and the lobby count it");
            Check(D.wardrobe.Has("goldfish-pin"),"And earns the goldfish pin");
            Check(f.puddle.gameObject.activeSelf&&Mathf.Approximately(f.puddle.localScale.x,FishbowlRoom.PuddleRadius),"The spilled water stays on the floor");

            // ---- Walking out
            foreach(var t in FishbowlTesting.TurnTo(0,0))yield return t;
            foreach(var t in Walk(2.5f))yield return t;
            Check(FromMiddle>FishbowlRoom.Bulge+.4f,"With the glass gone you can walk out across the floor ("+FromMiddle.ToString("0.0")+" m from where the bowl stood)");

            // ---- Leaving and coming back
            D.Travel(0);yield return 1f;
            Check(!f.hammer.held&&!P.IsHolding(f.hammer),"Leaving puts the hammer back on its hook");
            D.Travel(FishbowlRoom.Room);yield return 1.2f;
            Check(f.glass.activeSelf&&!f.broken&&f.strikes==0&&f.walls.All(w=>w.enabled)&&f.water.gameObject.activeSelf&&!f.puddle.gameObject.activeSelf,"Coming back, the bowl is whole and full again");
            Check(f.giants.activeSelf&&Mathf.Approximately(f.GiantAlpha,1)&&f.giantParts.All(r=>r.sharedMaterial.renderQueue<3000&&r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.On),"The giants are back, solid");
            Check(Room.complete&&f.hammer.held&&Room.progress.text.Contains("BREATHE"),"The chapter stays finished, and the hammer is in hand for another go");

            // ---- TRY AGAIN
            foreach(var t in FishbowlTesting.Strike(0))yield return t;
            foreach(var t in FishbowlTesting.Strike(20))yield return t;
            Check(f.strikes==2,"Two strikes before TRY AGAIN");
            foreach(var t in FishbowlTesting.TurnTo(0,0))yield return t;
            foreach(var t in OpenMenu())yield return t;
            // Aim first and let the hammer settle: snapping the view and pressing in one frame would swing it.
            var tryAgain=D.menu.Button(ActionKind.ResetRoom);
            {var look=Quaternion.LookRotation(tryAgain.transform.position-P.Head.position);while(Quaternion.Angle(P.Head.rotation,look)>.5f){P.Head.rotation=Quaternion.RotateTowards(P.Head.rotation,look,FishbowlTesting.SlowTurn*Time.deltaTime);yield return 0;}}
            yield return .3f;
            foreach(var t in Click(tryAgain))yield return t;yield return .5f;
            Check(f.strikes==0&&f.cracks.All(c=>!c.activeSelf)&&Room.accepted==0&&Room.complete&&f.hammer.held,"TRY AGAIN mends the glass, and the hammer stays in hand");

            // ---- Leaving halfway through the flood still finishes the chapter
            Room.complete=false;D.RefreshProgress();
            foreach(var t in FishbowlTesting.BreakOut())yield return t;
            Check(f.broken&&f.Spilling&&!Room.complete,"Broken out again, the chapter set back to unfinished for this check");
            D.Travel(0);yield return 1f;
            Check(Room.complete,"Leaving before the giants have gone still finishes the chapter");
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
            TestInput.Release();if(mouse!=null)InputSystem.RemoveDevice(mouse);if(keyboard!=null)InputSystem.RemoveDevice(keyboard);
            for(int i=0;i<keys.Length;i++){if(!existed[i])PlayerPrefs.DeleteKey(keys[i]);else if(i==0)PlayerPrefs.SetString(keys[i],checkpoint);else if(keys[i]==Wardrobe.Key)PlayerPrefs.SetString(keys[i],wardrobe);else PlayerPrefs.SetInt(keys[i],values[i]);}PlayerPrefs.Save();
            Directory.CreateDirectory("Documentation");File.WriteAllLines("Documentation/Fishbowl-validation.txt",new[]{DateTime.UtcNow.ToString("u"),Status,"The bowl, the water and the giants, the hammer in hand, the glass that keeps you in, cracking and breaking it, the water draining and spreading, the giants fading, the goldfish pin, walking out, coming back, TRY AGAIN."}.Concat(lines));Debug.Log("Fishbowl validation: "+Status);
        }
    }
}
