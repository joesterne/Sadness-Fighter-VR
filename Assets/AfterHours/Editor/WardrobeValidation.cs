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
    // The mirror, the avatar and the wardrobe: what earns each piece, trying pieces on with the pointer, the reflection
    // following the player, and everything surviving a reload and TRY AGAIN.
    public static class WardrobeValidation
    {
        static IEnumerator<float> run;static double next,deadline;static Mouse mouse;
        static readonly List<string> lines=new List<string>();
        static readonly string[] intKeys={"AfterHours.Progress.v1","AfterHours.Seated","AfterHours.SeatedHeight","AfterHours.Vignette","AfterHours.Clean",IntroGuide.Key};
        static readonly string[] stringKeys={CheckpointStore.Key,Wardrobe.Key};
        static bool[] intExisted,stringExisted;static int[] intValues;static string[] stringValues;
        public static string Status="Not run";
        static GameDirector D=>GameDirector.Instance;
        static VRPlayer P=>D.player;
        static Wardrobe W=>D.wardrobe;
        public static void Start()
        {
            if(!EditorApplication.isPlaying||!D||!D.player||D.player.IsXR)throw new InvalidOperationException("Start desktop Play Mode first.");
            if(run!=null)return;
            intExisted=intKeys.Select(PlayerPrefs.HasKey).ToArray();intValues=intKeys.Select(k=>PlayerPrefs.GetInt(k)).ToArray();
            stringExisted=stringKeys.Select(PlayerPrefs.HasKey).ToArray();stringValues=stringKeys.Select(k=>PlayerPrefs.GetString(k)).ToArray();
            foreach(var key in intKeys.Concat(stringKeys))PlayerPrefs.DeleteKey(key);PlayerPrefs.SetInt(IntroGuide.Key,1);D.saveEnabled=false;
            // Nothing bought in the test store: the counts below are for a player with no add-ons.
            TestAddOnStore.Reset();TestAddOnStore.NothingForSale=true;
            mouse=InputSystem.AddDevice<Mouse>("WardrobeValidationMouse");TestInput.Claim(mouse);
            lines.Clear();Status="Running";run=Checks();deadline=0;
            EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=OnPlay;
        }
        static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Finish("Stopped");}
        static void Check(bool value,string label){lines.Add((value?"PASS: ":"FAIL: ")+label);if(!value)throw new Exception(label);}
        static void Queue<T>(InputDevice device,T state) where T:struct,IInputStateTypeInfo{device.MakeCurrent();InputSystem.QueueStateEvent(device,state);}
        static void Press(bool down){Queue(mouse,new MouseState().WithButton(MouseButton.Left,down));}
        static IEnumerable<float> Click(Interactable button)
        {
            P.Head.rotation=Quaternion.LookRotation(button.transform.position-P.Head.position);
            if(!Physics.Raycast(P.Head.position,P.Head.forward,out var hit,14,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||hit.collider.GetComponentInParent<Interactable>()!=button)
                throw new Exception("Pointer target obstructed: "+button.name+" by "+(hit.collider?hit.collider.name:"nothing"));
            Press(true);yield return .12f;Press(false);yield return .25f;
        }
        static Interactable Lobby(ActionKind kind,int value=-1)=>D.rooms[0].root.GetComponentsInChildren<Interactable>().First(x=>x.kind==kind&&(value<0||x.value==value));
        static IEnumerable<float> Step(int row,int times=1){for(int i=0;i<times;i++)foreach(var t in Click(Lobby(ActionKind.WardrobeNext,row)))yield return t;}
        static IEnumerable<float> ToMirror()
        {
            if(D.currentRoom!=0){D.Travel(0);yield return .9f;}
            P.Place(D.rooms[0].spawn.position,0);yield return .2f;
            foreach(var t in Click(Lobby(ActionKind.GoToMirror)))yield return t;yield return .8f;
        }
        // The point a mirror on this plane shows for a point in the lobby.
        static Vector3 Mirrored(Vector3 world){var plane=W.avatar.transform;var local=plane.InverseTransformPoint(world);local.z=-local.z;return plane.TransformPoint(local);}
        // A still from a given point, rendered by a copy of the player's camera. A failure here only costs the picture.
        static void Snap(string name,Vector3 from,Vector3 to)
        {
            GameObject go=null;RenderTexture rt=null;var previous=RenderTexture.active;
            try
            {
                go=new GameObject("X-ray camera"){hideFlags=HideFlags.HideAndDontSave};var cam=go.AddComponent<Camera>();
                cam.CopyFrom(P.Head.GetComponent<Camera>());cam.fieldOfView=78;
                cam.transform.SetPositionAndRotation(from,Quaternion.LookRotation(to-from));
                rt=new RenderTexture(1600,1000,24);cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                var image=new Texture2D(1600,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,1000),0,0);image.Apply();
                Directory.CreateDirectory("Documentation/Previews");File.WriteAllBytes("Documentation/Previews/"+name+".png",image.EncodeToPNG());UnityEngine.Object.Destroy(image);
            }
            catch(Exception e){Debug.LogWarning("[WardrobeValidation] Could not save "+name+": "+e.Message);}
            finally{RenderTexture.active=previous;if(go)UnityEngine.Object.DestroyImmediate(go);if(rt)UnityEngine.Object.DestroyImmediate(rt);}
        }
        static bool Announced(string name)=>P.hint.gameObject.activeSelf&&P.hint.text.Contains(name);
        static IEnumerator<float> Checks()
        {
            SceneManager.LoadScene("AfterHours");yield return 1f;
            Check(W.FoundCount==0&&W.Owned(OutfitSlot.Top).Count==2&&W.Owned(OutfitSlot.Head).Count==1,"A new player owns only the starter pieces: two tops and no hat");
            Check(D.mirrorLabel.text.Contains("YOUR WARDROBE")&&W.nameplate.text=="YOUR WARDROBE","The desk's MIRROR sign and the mirror's nameplate start plain");
            foreach(var t in ToMirror())yield return t;
            Check(Vector2.Distance(new Vector2(P.Head.position.x,P.Head.position.z),new Vector2(D.mirrorSpot.position.x,D.mirrorSpot.position.z))<.15f,"MIRROR on the desk brings you to the mirror");
            Check(Mathf.Abs(Mathf.DeltaAngle(P.Head.eulerAngles.y,D.mirrorSpot.eulerAngles.y))<1,"You arrive facing the glass");
            var avatar=W.avatar;
            Check(avatar.reflection.gameObject.activeInHierarchy,"Your reflection shows in the mirror");
            P.Head.rotation=Quaternion.LookRotation(D.mirrorSpot.forward);yield return .2f;
            var expected=Mirrored(P.Head.position+P.Head.rotation*new Vector3(0,.03f,-.08f));
            Check(Vector3.Distance(avatar.head.position,expected)<.03f,"The reflection's head is exactly where a mirror would show yours ("+Vector3.Distance(avatar.head.position,expected).ToString("0.000")+" m)");
            Check(avatar.transform.InverseTransformPoint(avatar.head.position).z<0,"The reflection stands behind the glass");
            // Turn the head: a reflection turns the other way.
            P.Head.rotation=Quaternion.LookRotation(Quaternion.Euler(0,30,0)*D.mirrorSpot.forward);yield return .2f;
            var plane=avatar.transform;var look=P.Head.forward;var mirroredLook=look-2*Vector3.Dot(look,plane.forward)*plane.forward;
            Check(Vector3.Angle(avatar.head.TransformVector(Vector3.forward).normalized,mirroredLook)<2,"Turning your head turns the reflection's head the mirrored way");
            P.Head.rotation=Quaternion.LookRotation(D.mirrorSpot.forward);yield return .1f;
            // Step closer and the reflection comes closer too.
            float before=Vector3.Distance(P.Head.position,avatar.head.position);P.Shift(D.mirrorSpot.forward*.5f);yield return .2f;
            Check(Mathf.Abs(before-Vector3.Distance(P.Head.position,avatar.head.position)-1)<.05f,"Half a metre closer to the glass brings the reflection a metre closer");
            P.Shift(-D.mirrorSpot.forward*.5f);yield return .1f;

            // The mirror's secret: three taps on the glass turn the reflection into a glowing skeleton on a dark backdrop, and three more turn it back.
            var glass=Lobby(ActionKind.MirrorTap);
            Check(avatar.xray.Length>=8&&avatar.halos.Length>30&&avatar.body.Length>40&&avatar.backdrop&&!avatar.Xray&&!avatar.backdrop.activeSelf&&avatar.xray.All(g=>!g.activeSelf),"A skeleton is built into the reflection and starts switched off ("+avatar.xray.Length+" parts, "+avatar.halos.Length+" glows)");
            Check(avatar.scanOn&&avatar.scanOff,"The X-ray has its two sounds");
            foreach(var t in Click(glass))yield return t;
            foreach(var t in Click(glass))yield return t;
            Check(!avatar.Xray&&avatar.body.All(r=>r.enabled),"Two taps on the glass change nothing");
            foreach(var t in Click(glass))yield return t;
            Check(avatar.Xray,"Three taps on the glass turn the X-ray on");
            Check(avatar.xray.All(g=>g.activeSelf)&&avatar.backdrop.activeSelf&&avatar.body.All(r=>!r.enabled),"The skeleton shows over a dark backdrop and the body is hidden");
            Check(avatar.xray.SelectMany(g=>g.GetComponentsInChildren<Renderer>()).All(r=>r.sharedMaterial&&r.sharedMaterial.name.Contains("X-ray")),"Every part of the skeleton is drawn with the X-ray's own glow materials");
            // The pieces share one transparent queue, so sorting orders keep the bones from being dimmed by the backdrop: backdrop, glow, bones, hollows.
            int Order(Renderer r)=>r.sharedMaterial.name.Contains("glow")?1:r.sharedMaterial.name.Contains("bone")?2:3;
            Check(avatar.backdrop.GetComponent<Renderer>().sortingOrder==0&&avatar.xray.SelectMany(g=>g.GetComponentsInChildren<Renderer>()).All(r=>r.sortingOrder==Order(r)),"The backdrop draws first, then the glow, then the bones, then the dark hollows");
            Check(Announced("X-RAY"),"The first X-ray says how to leave it");
            yield return .2f;
            var bounds=new Bounds();bool first=true;
            foreach(var r in avatar.xray.SelectMany(g=>g.GetComponentsInChildren<Renderer>())){if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);}
            Check(bounds.size.y>1.45f&&bounds.size.y<2.05f&&bounds.min.y<P.transform.position.y+.12f,"The skeleton is as tall as you are and stands on the floor ("+bounds.size.y.ToString("0.00")+" m)");
            // Two stills for the previews, taken once the renderer has caught up with the switch: the whole figure, then closer.
            var seen=P.Head.position;var ahead=D.mirrorSpot.forward;
            Snap("Mirror - X-ray",seen,seen+ahead*3+Vector3.down*.3f);
            Snap("Mirror - X-ray close",seen+ahead*1.15f+Vector3.down*.1f,seen+ahead*3.4f+Vector3.down*.4f);
            // Taps spread out over more than a couple of seconds each do not add up.
            foreach(var t in Click(glass))yield return t;yield return 2.8f;
            foreach(var t in Click(glass))yield return t;yield return 2.8f;
            foreach(var t in Click(glass))yield return t;yield return 2.8f;
            Check(avatar.Xray,"Slow taps do not add up to three");
            foreach(var t in Click(glass))yield return t;
            foreach(var t in Click(glass))yield return t;
            foreach(var t in Click(glass))yield return t;
            Check(!avatar.Xray&&avatar.body.All(r=>r.enabled)&&avatar.xray.All(g=>!g.activeSelf)&&!avatar.backdrop.activeSelf,"Three more taps bring the body back and clear the backdrop");
            Check(avatar.halos.All(h=>h.sharedMaterial==avatar.haloMaterial),"The glow returns to its saved material");
            // Leaving the lobby ends it.
            yield return 2.8f;
            foreach(var t in Click(glass))yield return t;
            foreach(var t in Click(glass))yield return t;
            foreach(var t in Click(glass))yield return t;
            Check(avatar.Xray,"Three taps turn it on again");
            D.Travel(2);yield return 1f;
            Check(!avatar.Xray&&avatar.body.All(r=>r.enabled),"Leaving the lobby ends the X-ray");
            foreach(var t in ToMirror())yield return t;
            Check(!avatar.Xray&&avatar.reflection.gameObject.activeInHierarchy,"Coming back, the reflection is ordinary again");

            // How you look: each row steps through its choices and the reflection follows.
            foreach(var t in Step(0))yield return t;
            Check(W.State.skin==3&&avatar.skin.All(r=>r.sharedMaterial==avatar.skins[3]),"SKIN TONE > changes the reflection's skin");
            foreach(var t in Step(1))yield return t;
            Check(W.State.hair==1&&avatar.hairStyles[1].activeSelf&&avatar.hairStyles.Count(h=>h.activeSelf)==1,"HAIR > changes the hair style");
            foreach(var t in Step(2))yield return t;
            Check(W.State.hairColour==2&&avatar.hairStyles[1].GetComponentsInChildren<Renderer>().All(r=>r.sharedMaterial==avatar.hairs[2]),"HAIR COLOUR > changes the hair colour");
            float width=avatar.torso.localScale.x;foreach(var t in Step(3))yield return t;yield return .1f;
            Check(W.State.build==2&&avatar.torso.localScale.x>width,"BUILD > broadens the shoulders");
            foreach(var t in Click(Lobby(ActionKind.WardrobePrev,3)))yield return t;
            Check(W.State.build==1,"BUILD < steps back");
            foreach(var t in Step(4))yield return t;
            Check(W.State.top=="shirt"&&avatar.Wearing("shirt")&&!avatar.Wearing("tee"),"TOP > swaps the plain tee for the work shirt");
            foreach(var t in Step(5))yield return t;
            Check(W.State.head=="no-hat","With no hats earned, HAT stays on no hat");

            // What earns each piece. Pieces arrive once, are announced, and wait at the mirror.
            D.Travel(1);yield return 1f;D.ocean.Stroke();yield return 1f;
            Check(W.Has("step-pin"),"One oar stroke, a first small step, earns the small step pin");
            yield return 4.2f;Check(Announced("Small step pin"),"The new piece is announced");
            D.Travel(3);yield return 1f;D.kitchen.AskForHelp();
            Check(W.Has("scarf"),"Asking for help earns the kind scarf");
            // The kitchen's hidden orange mug: open the fifth cupboard, put the mug under the spout and brew into it.
            Check(!W.Has("orange-pin"),"The orange mug pin waits for the hidden mug");
            D.kitchen.ToggleCabinet(KitchenRoom.OrangeCabinet);yield return .3f;
            Check(D.kitchen.orangeSeen&&!W.Has("orange-pin"),"Opening the cupboard only shows the mug");
            var hiddenMug=D.kitchen.orangeMug;hiddenMug.item.Initialize();hiddenMug.transform.position=D.kitchen.nozzle.position+Vector3.up*.09f;hiddenMug.item.Body.position=hiddenMug.transform.position;hiddenMug.item.Body.linearVelocity=Vector3.zero;yield return .6f;
            D.kitchen.Brew();yield return .3f;
            Check(D.kitchen.orangeFilled&&hiddenMug.level==1&&W.Has("orange-pin"),"Brewing into the orange mug earns the orange mug pin");
            yield return 4.2f;Check(Announced("Kind scarf")||Announced("Orange mug pin"),"A new piece is announced");
            yield return 4.2f;Check(Announced("Orange mug pin"),"The orange mug pin is announced, after the scarf");
            Check(!W.Has("jumper"),"The ocean's piece waits until the ocean is finished");
            D.ocean.RestoreProgress(13);D.Travel(1);yield return 1f;D.ocean.Stroke();yield return 1.2f;
            Check(D.rooms[1].complete&&W.Has("jumper"),"Reaching the shore earns the harbour jumper");
            foreach(int room in new[]{2,3,4})D.CompleteRoom(room);
            Check(W.Has("cap")&&W.Has("cardigan")&&W.Has("true-pin"),"Heavy things, A small spill and the archive earn the cap, the cardigan and the still true pin");
            Check(!W.Has("jacket"),"The jacket waits for all nine chapters");
            D.Travel(Shredder.Room);yield return 1f;
            foreach(var page in D.shredder.pages)D.shredder.ShredNow(page);
            Check(D.shredder.Offering&&!W.Has("lanyard"),"The lanyard waits for a true line");
            D.shredder.Choose(1);
            Check(W.Has("lanyard")&&W.State.line=="I care about people."&&!W.Has("jacket"),"Choosing a line earns the lanyard; the jacket still waits for the rage room");
            D.Travel(RageRoom.Room);yield return 1f;
            Check(!W.Has(RageRoom.PaperJamPin),"The Paper Jam pin waits for the copier");
            while(!D.rage.copier.Broken){D.rage.HitNow(D.rage.copier);yield return .05f;}
            Check(W.Has(RageRoom.PaperJamPin)&&D.rage.Jams==1,"Breaking the copier for good jams it: the Paper Jam easter egg earns its pin");
            foreach(var part in D.rage.parts)while(!part.Broken){D.rage.HitNow(part);yield return .05f;}
            Check(!W.Has("letitout-pin"),"The let it out pin waits for the quiet after the last break");
            yield return 11.5f;
            Check(W.Has("letitout-pin")&&!W.Has("jacket"),"The quiet after the whole computer earns the let it out pin; the jacket still waits for the ambush");
            D.darkOpening=false;D.Travel(AmbushRoom.Room);yield return 1f;
            for(int i=0;i<AmbushRoom.Feelings;i++)D.ambush.Feel(i);
            Check(D.ambush.named==6&&!W.Has("standup-pin")&&!W.Has("jacket"),"Naming all six feelings is not yet standing up: the stood-up pin and the jacket wait");
            D.ambush.StandUp();
            Check(W.Has("standup-pin")&&!W.Has("jacket"),"Standing up earns the stood-up pin; the jacket still waits for the NDA web");
            D.Travel(WebRoom.Room);yield return 1.2f;
            Check(!W.Has("flame-hat"),"The hat of flames waits for the unlabelled button");
            D.web.Burn();yield return WebRoom.BurnSeconds+.3f;
            Check(W.Has("flame-hat")&&D.web.burned&&!W.Has("jacket"),"Burning the spider earns the hat of flames, but does not finish the chapter");
            foreach(var web in D.web.webs)D.web.Cut(web,3,web.transform.position);
            Check(D.rooms[WebRoom.Room].complete&&!W.Has("jacket"),"Clearing every web finishes the NDA web; the jacket waits for the Fishbowl");
            D.Travel(FishbowlRoom.Room);yield return 1.2f;
            var glassAt=D.fishbowl.transform.TransformPoint(new Vector3(0,1,FishbowlRoom.Bulge));
            for(int i=0;i<FishbowlRoom.Strikes;i++){D.fishbowl.Strike(glassAt,3);yield return FishbowlRoom.StrikeGap+.05f;}
            Check(D.fishbowl.broken&&!W.Has("goldfish-pin"),"Breaking the glass is not yet the end: the goldfish pin waits for the giants to go");
            yield return FishbowlRoom.Done+.3f;
            Check(D.rooms[FishbowlRoom.Room].complete&&W.Has("goldfish-pin")&&W.Has("jacket"),"Breaking out of the Fishbowl earns the goldfish pin and finishes all nine chapters: the sunrise jacket");
            D.Travel(5);yield return 10f;
            Check(!W.Has("beanie"),"Ten seconds on the rooftop is not yet a rest");
            yield return 12f;
            Check(W.Has("beanie")&&W.FoundCount==Outfits.Earnable,"Resting on the rooftop earns the evening beanie: every piece found");
            int fresh=W.State.fresh.Count;
            Check(fresh==Outfits.Earnable&&D.mirrorLabel.text.Contains(fresh+" NEW"),"The desk's MIRROR sign counts the new pieces ("+fresh+")");

            // Trying them on.
            foreach(var t in ToMirror())yield return t;
            Check(W.nameplate.text.Contains("I care about people."),"The mirror's nameplate shows the line you kept");
            foreach(var t in Step(4))yield return t;
            Check(W.State.top=="jumper"&&avatar.Wearing("jumper")&&!avatar.Wearing("shirt")&&!W.State.fresh.Contains("jumper"),"TOP > reaches the harbour jumper, and it is no longer new");
            Check(avatar.sleeveFore[0].sharedMaterial==avatar.sleeveUpper[0].sharedMaterial&&!avatar.skins.Contains(avatar.sleeveFore[0].sharedMaterial),"The jumper has long sleeves");
            foreach(var t in Step(5))yield return t;
            Check(W.State.head=="cap"&&avatar.Wearing("cap"),"HAT > puts on the mover's cap");
            Check(avatar.hairStyles[1].GetComponentsInChildren<Renderer>(true).Where(r=>r.name.StartsWith("Crown")).All(r=>!r.gameObject.activeSelf),"Curls tuck under the cap");
            foreach(var t in Step(6,2))yield return t;
            Check(W.State.neck=="lanyard"&&avatar.Wearing("lanyard")&&!avatar.Wearing("scarf"),"NECK > twice: past the scarf to your own lanyard");
            foreach(var t in Step(7))yield return t;
            Check(W.State.pin=="step-pin"&&avatar.Wearing("step-pin"),"PIN > pins on the small step pin");
            foreach(var t in Step(7,2))yield return t;
            Check(W.State.pin=="letitout-pin"&&avatar.Wearing("letitout-pin")&&!avatar.Wearing("step-pin"),"PIN > twice more reaches the let it out pin");
            foreach(var t in Step(7))yield return t;
            Check(W.State.pin=="orange-pin"&&avatar.Wearing("orange-pin")&&!avatar.Wearing("letitout-pin"),"PIN > once more reaches the orange mug pin");
            foreach(var t in Click(Lobby(ActionKind.WardrobePrev,7)))yield return t;
            Check(W.State.pin=="letitout-pin"&&avatar.Wearing("letitout-pin")&&!avatar.Wearing("orange-pin"),"PIN < steps back to the let it out pin");
            foreach(var t in Step(7,2))yield return t;
            Check(W.State.pin=="standup-pin"&&avatar.Wearing("standup-pin")&&!avatar.Wearing("orange-pin"),"PIN > twice more reaches the stood-up pin");
            foreach(var t in Click(Lobby(ActionKind.WardrobePrev,7)))yield return t;foreach(var t in Click(Lobby(ActionKind.WardrobePrev,7)))yield return t;
            Check(W.State.pin=="letitout-pin"&&avatar.Wearing("letitout-pin"),"PIN < twice returns to the let it out pin");

            // Nothing is lost: TRY AGAIN keeps pieces, and a reload keeps everything.
            D.Travel(2);yield return 1f;D.RestartCurrentRoom();
            Check(W.Has("cap")&&W.FoundCount==Outfits.Earnable,"TRY AGAIN in a chapter keeps every piece");
            D.saveEnabled=false;SceneManager.LoadScene("AfterHours");yield return 1f;
            var s=D.wardrobe.State;
            Check(D.wardrobe.FoundCount==Outfits.Earnable&&s.top=="jumper"&&s.head=="cap"&&s.neck=="lanyard"&&s.pin=="letitout-pin"&&s.skin==3&&s.hair==1&&s.hairColour==2,"After a reload: every piece, everything you wore and how you look");
            Check(D.wardrobe.avatar.Wearing("jumper")&&D.wardrobe.avatar.Wearing("cap")&&D.wardrobe.nameplate.text.Contains("I care about people."),"After a reload the reflection is dressed the same and the nameplate keeps your line");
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
            if(D)D.saveEnabled=false;TestAddOnStore.Reset();TestInput.Release();if(mouse!=null)InputSystem.RemoveDevice(mouse);
            for(int i=0;i<intKeys.Length;i++){if(intExisted[i])PlayerPrefs.SetInt(intKeys[i],intValues[i]);else PlayerPrefs.DeleteKey(intKeys[i]);}
            for(int i=0;i<stringKeys.Length;i++){if(stringExisted[i])PlayerPrefs.SetString(stringKeys[i],stringValues[i]);else PlayerPrefs.DeleteKey(stringKeys[i]);}
            PlayerPrefs.Save();
            Directory.CreateDirectory("Documentation");File.WriteAllLines("Documentation/Wardrobe-validation.txt",new[]{DateTime.UtcNow.ToString("u"),Status,"The mirror, the avatar and the wardrobe: pointer input at the mirror, the real unlock events, and a scene reload."}.Concat(lines));
            Debug.Log("Wardrobe validation: "+Status);
        }
    }
}
