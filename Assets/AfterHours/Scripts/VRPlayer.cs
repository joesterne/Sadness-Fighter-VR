using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.UI;
using TMPro;

namespace AfterHours
{
    public class VRPlayer : MonoBehaviour
    {
        public OVRCameraRig rig;
        public OVRHand leftHand, rightHand;
        public bool smoothMotion=true;
        public float moveSpeed=1.7f;
        public TextMeshPro hint;
        // A faint "Saved" in the corner of the view, shown for a moment after a room change. Clean mode never shows it.
        public TextMeshPro savedCue;
        public Image fade;
        public Material rayMaterial;
        public ComfortMenu menu;
        public Renderer vignette;
        public Transform Head => rig.centerEyeAnchor;
        public bool IsXR => UnityEngine.XR.XRSettings.isDeviceActive;
        public bool busy;
        // Roomscale is the first way to play: standing, walking around the play area at the headset's own tracked height. Seated play is
        // the second: a chosen eye height, teleports that turn you, and every chapter finishable from the arrival point.
        public bool seatedMode { get; private set; }
        public bool Roomscale => !seatedMode;
        // Rooms are laid out for roomscale only in a headset: the desktop has no play area, so it keeps the built (seated) layout, which
        // every other suite is written against. The roomscale suite switches this on to check the roomscale layouts from the desktop.
        public static bool RoomscaleLayoutOnDesktop;
        public bool UsesRoomscaleLayout => Roomscale && (IsXR || RoomscaleLayoutOnDesktop);
        public int seatedHeightIndex { get; private set; } = 1;
        static readonly float[] SeatedHeights={1.45f,1.65f,1.85f};
        public float SeatedEyeHeight => SeatedHeights[seatedHeightIndex];
        public bool comfortVignette { get; private set; } = true;
        // Clean mode: no signs, messages or guide, only the world and the menu. The menu button still opens the menu.
        public bool cleanMode { get; private set; }
        Vector3 rigHome, hintHome; bool comfortReady, wasMenu, turnedAround;
        float vignetteLevel; MaterialPropertyBlock vignetteBlock; static readonly int VignetteStrength=Shader.PropertyToID("_Strength");
        CharacterController body; Transform desktopGrip, desktopToolGrip;
        readonly Grabbable[] held=new Grabbable[2];
        readonly SendTarget[] aimedTarget=new SendTarget[2];
        readonly bool[] wasSelect=new bool[2], wasGrip=new bool[2];
        readonly LineRenderer[] rays=new LineRenderer[2];
        readonly Transform[] cursors=new Transform[2];
        readonly Vector3[] teleportPoint=new Vector3[2];
        readonly bool[] teleportReady=new bool[2];
        readonly bool[] teleportGesture=new bool[2], inputBlocked=new bool[2];
        readonly GameObject[] controllerModels=new GameObject[2];
        float turnReady, hintUntil, savedUntil; float pitch; bool wasHome;
        // Roomscale safety: when the head walks or leans into a wall or a piece of furniture, the view dims until it steps back out.
        public const float HeadRadius=.12f, WallDimMax=.9f;
        public float WallDim { get; private set; }
        public bool HeadInWall { get; private set; }
        readonly Collider[] headHits=new Collider[16];
        // Where the head was last frame, so a recentre from the headset can put the world back where it was.
        Vector3 lastHead; float lastHeadYaw; bool recenterHooked, headSeen;
        // What the headset sees this frame, for choosing the wording, and when the headset model was last asked.
        bool handSeen, controllerSeen; float nextProfileCheck;
        // Throwing needs real hands or controllers. Tests switch it on to run the whole path from the desktop.
        public static bool ThrowOnDesktop;
        public bool CanThrow=>IsXR||ThrowOnDesktop;
        public void ShowHint(string text,float duration=6){if(!hint)return;if(cleanMode){HideHint();return;}hint.text=text;hintUntil=Time.time+duration;}
        public void HideHint(){hintUntil=0;if(hint)hint.gameObject.SetActive(false);}
        public bool HintVisible=>hint&&!cleanMode&&Time.time<hintUntil;
        public const float SavedSeconds=1.4f;
        public void ShowSaved(){if(cleanMode||!savedCue)return;savedUntil=Time.time+SavedSeconds;}
        public bool SavedVisible=>savedCue&&savedCue.gameObject.activeSelf;
        void Awake()
        {
            // Interaction rays must never target the player's own capsule after a height change.
            gameObject.layer=2;
            rigHome=rig.transform.localPosition;
            seatedMode=PlayerPrefs.GetInt("AfterHours.Seated",0)==1;
            seatedHeightIndex=Mathf.Clamp(PlayerPrefs.GetInt("AfterHours.SeatedHeight",1),0,2);
            comfortVignette=PlayerPrefs.GetInt("AfterHours.Vignette",1)==1;cleanMode=PlayerPrefs.GetInt("AfterHours.Clean",0)==1;
            if(hint)hintHome=hint.transform.localPosition;if(vignette)vignette.enabled=false;
            body=GetComponent<CharacterController>(); desktopGrip=new GameObject("Desktop carry point").transform; desktopGrip.SetParent(Head,false);desktopGrip.localPosition=new Vector3(0,-.25f,1.35f);
            // On desktop a tool is held low and to the right of the view, like a first-person bat: looking down swings it.
            desktopToolGrip=new GameObject("Desktop tool grip").transform;desktopToolGrip.SetParent(Head,false);desktopToolGrip.localPosition=new Vector3(.14f,-.32f,.6f);
            for(int i=0;i<2;i++)
            {
                var go=new GameObject(i==0?"Left pointer":"Right pointer");go.transform.SetParent(transform,false);
                var line=go.AddComponent<LineRenderer>();line.sharedMaterial=rayMaterial;line.positionCount=2;line.startWidth=.005f;line.endWidth=.009f;line.useWorldSpace=true;rays[i]=line;
                var dot=GameObject.CreatePrimitive(PrimitiveType.Sphere);Object.Destroy(dot.GetComponent<Collider>());dot.GetComponent<MeshFilter>().sharedMesh=Geometry.Get(PrimitiveType.Sphere);dot.name="Pointer target";dot.transform.SetParent(transform,false);dot.transform.localScale=Vector3.one*.035f;dot.GetComponent<Renderer>().sharedMaterial=rayMaterial;cursors[i]=dot.transform;
                var model=GameObject.CreatePrimitive(PrimitiveType.Capsule);Object.Destroy(model.GetComponent<Collider>());model.GetComponent<MeshFilter>().sharedMesh=Geometry.Get(PrimitiveType.Capsule);model.name="Controller grip";model.transform.SetParent(i==0?rig.leftControllerAnchor:rig.rightControllerAnchor,false);model.transform.localScale=new Vector3(.045f,.065f,.045f);model.GetComponent<Renderer>().sharedMaterial=rayMaterial;controllerModels[i]=model;
            }
        }
        void Update()
        {
            bool menuOpen=menu&&menu.IsOpen;
            // Messages move above the open menu so it never hides them.
            if(hint){hint.gameObject.SetActive(Time.time<hintUntil);hint.transform.localPosition=menuOpen?hintHome+Vector3.up*.52f:hintHome;}
            // The "Saved" cue fades out over its last half second, and steps aside for the menu.
            if(savedCue){bool cue=!cleanMode&&!menuOpen&&Time.time<savedUntil;if(cue!=savedCue.gameObject.activeSelf)savedCue.gameObject.SetActive(cue);if(cue)savedCue.alpha=Mathf.Clamp01((savedUntil-Time.time)/.5f)*.85f;}
            rig.enabled=IsXR; if(!IsXR) DesktopPose();
            if(!comfortReady&&(!IsXR||Head.localPosition.y>.3f))ApplyHeight();
            bool home=IsXR?OVRInput.Get(OVRInput.Button.Two):Keyboard.current!=null&&Keyboard.current.escapeKey.isPressed;
            bool returnPressed=home&&!wasHome;wasHome=home;
            // The left controller's menu button. With tracked hands, Quest reports the left palm pinch as the same button.
            bool menuHeld=IsXR?OVRInput.Get(OVRInput.Button.Start):Keyboard.current!=null&&Keyboard.current.tabKey.isPressed;
            bool menuPressed=menuHeld&&!wasMenu;wasMenu=menuHeld;
            HookRecenter();
            if(busy){HideRays();SetVignette(0,true);ClearWallDim();UpdateHighlights();RememberHead();return;}
            if(menuPressed&&menu)
            {
                // With the menu open or a message showing, the button clears everything at once; otherwise it opens the menu.
                // The first-visit guide's own menu step still opens it, and while the guide shows its messages are the guide's.
                var d=GameDirector.Instance;bool guiding=d&&d.intro&&d.intro.IsShowing;
                if(menu.IsOpen||(HintVisible&&!guiding))CloseEverything();else menu.Toggle();
            }
            Move();
            if(returnPressed&&GameDirector.Instance)GameDirector.Instance.Travel(0);
            handSeen=controllerSeen=false;
            for(int i=0;i<2&&!busy;i++)Interact(i);
            if(IsXR)ObserveHardware();
            GuardHead();
            UpdateHighlights();
            RememberHead();
        }
        // ---- Roomscale safety
        // True when a sphere the size of a head at this point is inside the room itself: walls, counters, shelves, desks. Things that
        // move (anything with a rigidbody: props, held tools, doors), triggers, the player's own body and the menu never count.
        public bool HeadInside(Vector3 point)
        {
            int count=Physics.OverlapSphereNonAlloc(point,HeadRadius,headHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var c=headHits[i];
                if(!c||c.attachedRigidbody||c.transform.IsChildOf(transform))continue;
                if(menu&&c.transform.IsChildOf(menu.transform))continue;
                if(c.GetComponentInParent<Grabbable>())continue;
                return true;
            }
            return false;
        }
        void GuardHead()
        {
            bool inside=HeadInside(Head.position);
            if(inside&&!HeadInWall)ShowHint("Step back. Your head is inside the room.",3);
            HeadInWall=inside;
            float was=WallDim;WallDim=Mathf.MoveTowards(WallDim,inside?WallDimMax:0,Time.deltaTime*(inside?4:6));
            // The dim shares the fade screen with room changes, so it is only written while it is showing or clearing.
            if(fade&&(WallDim>0||was>0))fade.color=new Color(.025f,.04f,.07f,WallDim);
        }
        void ClearWallDim(){WallDim=0;HeadInWall=false;}
        void RememberHead(){lastHead=Head.position;lastHeadYaw=Head.eulerAngles.y;headSeen=true;}
        // Holding the headset's own button to recentre. The headset moves its tracking origin; the game then puts the world back so it
        // does not jump. Roomscale keeps the place and the facing exactly as they were. Seated play keeps the place, turns the room's
        // main view in front again and recalibrates the seated eye height, which is what a seated player recentres for.
        void HookRecenter()
        {
            if(recenterHooked||!IsXR||OVRManager.display==null)return;
            OVRManager.display.RecenteredPose+=OnRecentered;recenterHooked=true;
        }
        public void OnRecentered()
        {
            if(!headSeen||busy)return;
            var floor=new Vector3(lastHead.x,transform.position.y,lastHead.z);
            var d=GameDirector.Instance;
            float yaw=seatedMode&&d&&d.rooms!=null&&d.currentRoom<d.rooms.Length?d.rooms[d.currentRoom].spawn.eulerAngles.y:lastHeadYaw;
            // Only the view is put back: unlike a teleport, nothing in the hands is let go or moved, not even a block held by force.
            body.enabled=false;transform.RotateAround(Head.position,Vector3.up,yaw-Head.eulerAngles.y);
            Vector3 offset=Head.position-transform.position;offset.y=0;transform.position=floor-offset;body.enabled=true;
            if(seatedMode)comfortReady=false;
            RememberHead();
        }
        // What the headset says is in use. The runtime's own answer wins; when it gives none, whichever of hand or controller
        // is tracked alone decides, and tracking both at once says nothing.
        public static InputKind? SeenInput(OVRInput.Controller active,bool handTracked,bool controllerTracked)
        {
            if((active&OVRInput.Controller.Hands)!=0)return InputKind.Hands;
            if((active&OVRInput.Controller.Touch)!=0)return InputKind.Controllers;
            if(handTracked!=controllerTracked)return handTracked?InputKind.Hands:InputKind.Controllers;
            return null;
        }
        // With controllers, the trigger holds an object just as a pinch does, and so does the grip.
        public static bool ControllerGrab(float grip,float trigger)=>grip>.65f||trigger>.65f;
        // Which input the player is using, so every hint says the right thing, and which headset this is, so a Quest 2 gets a lighter picture
        // and every headset gets foveated rendering. Both are asked every frame or two (the headset every half second) until the runtime
        // answers, and never change how the game plays.
        void ObserveHardware()
        {
            Wording.Observe(SeenInput(OVRInput.GetActiveController(),handSeen,controllerSeen),Time.unscaledTime);
            if(!DeviceProfile.Settled&&Time.unscaledTime>nextProfileCheck){nextProfileCheck=Time.unscaledTime+.5f;DeviceProfile.TryApply();}
        }
        void DesktopPose()
        {
            rig.centerEyeAnchor.localPosition=new Vector3(0,1.65f,0);
            if(Mouse.current!=null&&Mouse.current.rightButton.isPressed)
            { var d=Mouse.current.delta.ReadValue();transform.Rotate(0,d.x*.12f,0);pitch=Mathf.Clamp(pitch-d.y*.12f,-65,65);Head.localRotation=Quaternion.Euler(pitch,0,0); }
            if(Keyboard.current!=null)
            {float turn=(Keyboard.current.eKey.isPressed?1:0)-(Keyboard.current.qKey.isPressed?1:0);transform.Rotate(0,turn*70*Time.deltaTime,0);}
        }
        void Move()
        {
            var local=transform.InverseTransformPoint(Head.position);body.height=Mathf.Clamp(local.y,.8f,2.2f);body.center=new Vector3(local.x,body.height/2,local.z);
            Vector2 left=OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick,OVRInput.Controller.LTouch);
            Vector2 right=OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick,OVRInput.Controller.RTouch);
            if(!IsXR&&Keyboard.current!=null)
            {var k=Keyboard.current;left=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));}
            var d=GameDirector.Instance;bool aboard=d&&d.currentRoom==1;
            bool walking=smoothMotion&&!aboard;float speed=0;
            if(walking)
            {
                var f=Vector3.ProjectOnPlane(Head.forward,Vector3.up).normalized;var r=Vector3.Cross(Vector3.up,f);
                var step=Vector3.ClampMagnitude(f*left.y+r*left.x,1);speed=step.magnitude;
                body.Move((step*moveSpeed+Vector3.down*2)*Time.deltaTime);
            }
            else if(!aboard)body.Move(Vector3.down*2*Time.deltaTime);
            // The comfort vignette softens the edges of the view only while the stick is walking.
            SetVignette(comfortVignette&&speed>.1f?Mathf.Lerp(.6f,1,speed):0,false);
            // Snap turns: the right stick always, and the left stick too whenever it is not walking (teleport only, or in the boat).
            // Pulling a turning stick straight back turns around, so a seated player never has to twist in the chair.
            var turn=right;if(!walking&&left.sqrMagnitude>right.sqrMagnitude)turn=left;
            if(Mathf.Abs(turn.x)>.7f&&Mathf.Abs(turn.x)>-turn.y&&Time.time>turnReady){SnapTurn(Mathf.Sign(turn.x)*30);turnReady=Time.time+.35f;}
            else if(turn.y<-.8f&&Mathf.Abs(turn.x)<.5f&&!turnedAround){SnapTurn(180);turnedAround=true;}
            if(Mathf.Abs(turn.x)<.2f)turnReady=0;
            if(turn.y>-.3f)turnedAround=false;
        }
        void SetVignette(float target,bool instant)
        {
            if(!vignette)return;
            vignetteLevel=instant?target:Mathf.MoveTowards(vignetteLevel,target,Time.deltaTime*(target>vignetteLevel?5:2.5f));
            bool show=vignetteLevel>.005f;if(vignette.enabled!=show)vignette.enabled=show;
            if(show){if(vignetteBlock==null)vignetteBlock=new MaterialPropertyBlock();vignetteBlock.SetFloat(VignetteStrength,vignetteLevel);vignette.SetPropertyBlock(vignetteBlock);}
        }
        void RotateAroundHead(float degrees){transform.RotateAround(Head.position,Vector3.up,degrees);}
        public void SnapTurn(float degrees){RotateAroundHead(degrees);var d=GameDirector.Instance;if(d)d.PlayUi(d.turn,.3f);}
        // Turns the player so the room's main view is straight ahead again, wherever the chair points.
        public void FaceForward()
        {
            var d=GameDirector.Instance;if(!d)return;RotateAroundHead(Mathf.DeltaAngle(Head.eulerAngles.y,d.rooms[d.currentRoom].spawn.eulerAngles.y));
            ShowHint("The room is in front of you again.",3);
        }
        // In seated view a teleport also turns the player to face where they pointed, so turning never needs the chair.
        public static float LandingYaw(Vector3 head,Vector3 point,float fallback)
        {var flat=Vector3.ProjectOnPlane(point-head,Vector3.up);return flat.sqrMagnitude>.09f?Quaternion.LookRotation(flat).eulerAngles.y:fallback;}
        public void ToggleSeated(){SetSeated(!seatedMode);}
        // PLAY MODE in the menu, and the first-visit guide's PLAY STANDING and PLAY SEATED.
        public void SetSeated(bool on,bool announce=true)
        {
            seatedMode=on;ApplyHeight();SaveComfort();
            if(GameDirector.Instance)GameDirector.Instance.PlayModeChanged();
            if(announce)ShowHint(seatedMode?"Seated play on. Eye height "+EyeText+". "+Wording.Turning:"Roomscale play on. Stand and walk around your space. The game uses your real height.");
        }
        public void CycleSeatedHeight()
        {
            // From standing, the first press switches on seated view at the saved height, and lays the room out for seated play as PLAY MODE does.
            bool wasSeated=seatedMode;
            if(seatedMode)seatedHeightIndex=(seatedHeightIndex+1)%3;else seatedMode=true;
            ApplyHeight();SaveComfort();
            if(!wasSeated&&GameDirector.Instance)GameDirector.Instance.PlayModeChanged();
            ShowHint("Seated eye height: "+EyeText+". Change it again whenever you like.");
        }
        public void ToggleVignette()
        {
            comfortVignette=!comfortVignette;SaveComfort();
            ShowHint(comfortVignette?"Comfort vignette on. The edges of your view soften while you walk with the stick.":"Comfort vignette off.",5);
        }
        // The menu, any message and any announcement still waiting its turn, all at once.
        void CloseEverything()
        {
            bool wasOpen=menu.IsOpen;var d=GameDirector.Instance;
            if(d)d.ClearMessages();else HideHint();
            if(wasOpen)menu.Close();
            if(d)d.PlayUi(d.menuClose,wasOpen?.45f:.3f);
        }
        public void ToggleClean()
        {
            cleanMode=!cleanMode;SaveComfort();
            var d=GameDirector.Instance;if(d)d.ApplyClean(cleanMode);
            if(!cleanMode)ShowHint("Clean mode off. Signs and messages are back.",5);
        }
        string EyeText=>SeatedEyeHeight.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" m";
        void ApplyHeight()
        {
            // Raise the entire tracked rig, including hands, while leaving the floor and collision body grounded.
            // Calibrate once per change; do not cancel the player's natural head movement each frame.
            float rawHeight=Head.position.y-transform.position.y-(rig.transform.localPosition.y-rigHome.y);
            float lift=seatedMode?Mathf.Clamp(SeatedEyeHeight-rawHeight,-1.2f,1.5f):0;
            rig.transform.localPosition=rigHome+Vector3.up*lift;comfortReady=true;
            if(GameDirector.Instance)GameDirector.Instance.RefreshComfort();
            // Keep an open menu at the same reach from the new eye height.
            if(menu&&menu.IsOpen)menu.Open();
        }
        void SaveComfort(){PlayerPrefs.SetInt("AfterHours.Seated",seatedMode?1:0);PlayerPrefs.SetInt("AfterHours.SeatedHeight",seatedHeightIndex);PlayerPrefs.SetInt("AfterHours.Vignette",comfortVignette?1:0);PlayerPrefs.SetInt("AfterHours.Clean",cleanMode?1:0);PlayerPrefs.Save();}
        void Interact(int index)
        {
            bool desktop=!IsXR;
            if(desktop&&index==0){rays[index].enabled=false;cursors[index].gameObject.SetActive(false);controllerModels[index].SetActive(false);return;}
            OVRHand hand=index==0?leftHand:rightHand;OVRInput.Controller controller=index==0?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch;
            bool trackedHand=!desktop&&hand&&hand.IsTracked&&hand.HandConfidence==OVRHand.TrackingConfidence.High;
            bool trackedController=!desktop&&OVRInput.IsControllerConnected(controller)&&OVRInput.GetControllerPositionTracked(controller);
            Transform grip=desktop?desktopGrip:trackedHand?hand.transform:index==0?rig.leftControllerAnchor:rig.rightControllerAnchor;
            Transform aim=desktop?Head:trackedHand&&hand.IsPointerPoseValid?hand.PointerPose:grip;
            bool valid=desktop||trackedHand||trackedController;
            if(trackedHand)handSeen=true;if(trackedController&&!trackedHand)controllerSeen=true;
            bool select=valid&&(desktop?(Mouse.current!=null&&Mouse.current.leftButton.isPressed):trackedHand?!hand.IsSystemGestureInProgress&&hand.GetFingerIsPinching(OVRHand.HandFinger.Index):OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger,controller)>.65f);
            bool grab=valid&&(trackedHand?select:desktop?select:ControllerGrab(OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger,controller),OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger,controller)));
            controllerModels[index].SetActive(trackedController&&!trackedHand);
            // A tool stays in the hand through a moment of lost tracking, which fast swings often cause.
            if(!valid){if(held[index]&&!held[index].tool){held[index].Release();held[index]=null;}aimedTarget[index]=null;wasGrip[index]=wasSelect[index]=false;teleportReady[index]=teleportGesture[index]=false;inputBlocked[index]=true;rays[index].enabled=false;cursors[index].gameObject.SetActive(false);return;}
            Vector3 origin=aim.position, direction=aim.forward;
            // Holding a tool leaves the pointer free: it still chooses buttons and picks nothing else up.
            bool carrying=held[index]&&!held[index].tool;
            bool hit=Physics.Raycast(origin,direction,out RaycastHit info,14,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            var target=hit?info.collider.GetComponentInParent<Interactable>():null;
            var item=hit?info.collider.GetComponentInParent<Grabbable>():null;
            // Aim assist: a thin hand ray rarely lands exactly on a box across the room, so a near miss still counts.
            if(!carrying&&!target&&(!item||item.held||item.processed))item=Assist(origin,direction);
            // While holding something, find where pointing would send it.
            aimedTarget[index]=carrying?FindTarget(origin,direction,held[index]):null;
            var sendTo=aimedTarget[index];
            Vector3 end=carrying?(sendTo?sendTo.LandingPoint:origin+direction*2.5f):item&&!hit?item.transform.position:hit?info.point:origin+direction*5;
            rays[index].enabled=true;rays[index].SetPosition(0,origin);rays[index].SetPosition(1,end);
            bool showCursor=carrying?sendTo:(hit||item);
            cursors[index].gameObject.SetActive(showCursor);if(showCursor)cursors[index].position=end;
            // A held trigger or pinch must be released after travel or tracking recovery before it can act again.
            if(inputBlocked[index])
            {wasSelect[index]=select;wasGrip[index]=grab;if(!select&&!grab)inputBlocked[index]=false;return;}
            // A tower block the tower would not give up slips out of the hand.
            if(held[index]&&held[index].physical&&held[index].Slipped){held[index].Release();held[index]=null;aimedTarget[index]=null;Pulse(controller);carrying=false;}
            // Pointing at another tool on the wall while holding one swaps them: the one in hand goes back to its place.
            if(held[index]&&held[index].tool&&grab&&!wasGrip[index]&&item&&item.tool&&!item.held&&item!=held[index]){held[index].Release();held[index]=null;}
            // A tool in the other hand changes hands when this one closes on it.
            if(!held[index]&&grab&&!wasGrip[index]&&!desktop&&held[1-index]&&held[1-index].tool&&Near(held[1-index],grip.position)<.23f)
            {
                var tool=held[1-index];held[1-index]=null;aimedTarget[1-index]=null;tool.held=false;
                if(tool.Take(grip,direction*.07f,false,ToolRotation(false,direction))){held[index]=tool;ShowHint(HoldHint(tool),4);Haptic(HapticPattern.Pickup,controller);}
                else{tool.held=true;held[1-index]=tool;}
            }
            else if(!held[index] && grab&&!wasGrip[index])
            {
                Grabbable nearby=null;float closest=.23f;
                // At the rooftop tower, blocks are packed tight: the one between the finger and thumb (or at the front of the controller) is taken.
                var tower=BlockTower.Playing;var block=!desktop&&tower?tower.Nearest(PinchPoint(index,trackedHand,grip),.04f):null;
                if(block)nearby=block.grab;
                else foreach(var col in Physics.OverlapSphere(grip.position,.23f,~0,QueryTriggerInteraction.Ignore))
                {var candidate=col.GetComponentInParent<Grabbable>();if(candidate&&!candidate.held&&!candidate.processed&&!candidate.physical){float d=Vector3.Distance(grip.position,col.ClosestPoint(grip.position));if(d<closest){nearby=candidate;closest=d;}}}
                var pick=nearby?nearby:item;
                // Close grabs hold the object where the hand closed on it. Distance grabs draw it along the pointer, just clear of the hand.
                Vector3? offset=desktop?grip.forward*.13f:nearby?(Vector3?)null:pick?direction*(.06f+Extent(pick,direction)):Vector3.zero;
                // A tool goes straight into a fixed grip: the handle in the palm, the bat pointing forward and up.
                bool takeTool=pick&&pick.tool;var holder=takeTool&&desktop?desktopToolGrip:grip;Quaternion? toolRotation=null;
                if(takeTool){offset=desktop?Vector3.zero:direction*.07f;toolRotation=ToolRotation(desktop,direction);}
                if(pick&&(nearby||Vector3.Distance(origin,pick.transform.position)<GrabRange)&&(pick.physical?pick.TakeBlock(holder,!nearby||desktop):pick.Take(holder,offset,!nearby,toolRotation)))
                {
                    held[index]=pick;ShowHint(HoldHint(pick),4);
                    var d=GameDirector.Instance;d.PlayAt(d.grab,pick.transform.position,.6f);Haptic(HapticPattern.Pickup,controller);
                }
            }
            bool floorTarget=hit&&info.collider.GetComponent<TeleportSurface>()&&info.normal.y>.85f&&GameDirector.Instance.currentRoom!=1;
            if(select&&!wasSelect[index])
            {
                // Lock the purpose of this press. A button that moves the view must never become a floor teleport.
                teleportGesture[index]=!held[index]&&!target&&floorTarget;
                if(!carrying&&target){var d=GameDirector.Instance;d.PlayUi(d.select,.5f);Pulse(controller);target.Activate();}
                else if(teleportGesture[index])ShowHint("Release to teleport",2);
            }
            if(teleportGesture[index]&&!busy)
            {
                teleportReady[index]=!held[index]&&floorTarget;
                if(teleportReady[index])teleportPoint[index]=info.point;
                if(!select&&wasSelect[index]&&teleportReady[index])StartCoroutine(Teleport(teleportPoint[index],seatedMode?LandingYaw(Head.position,teleportPoint[index],Head.eulerAngles.y):Head.eulerAngles.y));
            }
            if(!select){teleportReady[index]=false;teleportGesture[index]=false;}
            if(carrying&&held[index]&&!grab)
            {
                var letGo=held[index];held[index]=null;aimedTarget[index]=null;
                // A throwable box or résumé page let go while the hand is moving is thrown, bent toward the truck or the shredder if it was aimed
                // that way. Pointing at where it belongs and letting go still sends it there, which is what a seated player with a still hand does.
                // Paperwork and mugs can be tossed the same way, but only when nothing is pointed at, and they are never helped toward anything.
                bool tossing=(letGo.throwable||(letGo.tossable&&!sendTo))&&CanThrow;
                var flick=tossing?letGo.HandVelocity():Vector3.zero;
                if(tossing&&Throwing.IsThrow(flick))
                {
                    var from=letGo.transform.position;var thrownAt=letGo.throwable?ThrowTarget(from,flick,letGo):null;
                    letGo.Throw(Throwing.Launch(flick,from,thrownAt?(Vector3?)thrownAt.LandingPoint:null,out _));
                    var d=GameDirector.Instance;d.PlayAt(d.send,from,.7f);Pulse(controller);
                }
                else if(sendTo){sendTo.Clear(letGo);letGo.SendTo(sendTo.LandingPoint,Quaternion.Euler(0,letGo.transform.eulerAngles.y,0));var d=GameDirector.Instance;d.PlayAt(d.send,letGo.transform.position,.7f);Pulse(controller);}
                else letGo.Release();
            }
            wasSelect[index]=select;wasGrip[index]=grab;
        }
        const float GrabRange=10f,AssistAngle=4f;
        // How a tool sits in the hand when picked up: pointing the way the player points, raised 45 degrees.
        Quaternion ToolRotation(bool desktop,Vector3 direction)
        {
            if(desktop)return Head.rotation*Quaternion.Euler(-40,0,0);
            var flat=Vector3.ProjectOnPlane(direction,Vector3.up);if(flat.sqrMagnitude<.01f)flat=Vector3.ProjectOnPlane(Head.forward,Vector3.up);
            return Quaternion.LookRotation((flat.normalized+Vector3.up).normalized,Vector3.up);
        }
        string HoldHint(Grabbable item)
        {
            if(item.paddle)return "The oar turns at its lock. Push the handle forward to drive the blade back through the water, then draw it toward you. Or press ROW.";
            if(item.tool&&item.GetComponent<Machete>())return "The machete stays in your hand. Swing it through the webs: short chops count. "+Wording.Pick("Reach over and pinch it with your other hand to swap hands.","Reach over and squeeze it with your other controller to swap hands.");
            if(item.physical)return "Ease it out slowly. If it will not come, the tower is resting on it: let go and try another. Then lay it on top.";
            if(item.tool)return item.label+" stays in your hand. Swing at the old computer: short swings count. Point at another tool and "+Wording.PutBack+" to swap, or at the rack to put it back.";
            string toss=item.throwable&&CanThrow?" Or throw it.":item.tossable&&item.GetComponent<Mug>()&&CanThrow?" Or throw it: a mug will break.":"";
            foreach(var t in GameDirector.Instance.Targets)if(t&&t.Accepts(item))return item.label.Replace("\n"," ")+"  /  "+t.prompt+toss;
            return item.label.Replace("\n"," ")+"  /  Let go to place it.";
        }
        Grabbable Assist(Vector3 origin,Vector3 direction)
        {
            Grabbable best=null;float bestAngle=AssistAngle;
            foreach(var g in GameDirector.Instance.Grabbables)
            {
                // Tower blocks are packed too close for a near miss to mean one of them.
                if(!g||g.held||g.processed||g.sending||g.physical||!g.gameObject.activeInHierarchy)continue;
                var to=g.transform.position-origin;float distance=to.magnitude;if(distance>GrabRange||distance<.05f)continue;
                float angle=Vector3.Angle(direction,to);if(angle>=bestAngle)continue;
                if(Blocked(origin,g.transform.position,g.transform,null))continue;
                best=g;bestAngle=angle;
            }
            return best;
        }
        // The place a throw is aimed at: the nearest target, sideways, that would take this box and lies within the pull's cone.
        SendTarget ThrowTarget(Vector3 from,Vector3 hand,Grabbable item)
        {
            SendTarget best=null;float bestAngle=Throwing.NoAssistAngle;
            foreach(var t in GameDirector.Instance.Targets)
            {
                if(!t||!t.isActiveAndEnabled||!t.Accepts(item))continue;
                float angle=Throwing.Angle(hand,from,t.LandingPoint);if(angle>=bestAngle)continue;
                best=t;bestAngle=angle;
            }
            return best;
        }
        SendTarget FindTarget(Vector3 origin,Vector3 direction,Grabbable item)
        {
            SendTarget best=null;float bestAngle=float.MaxValue;
            foreach(var t in GameDirector.Instance.Targets)
            {
                if(!t||!t.isActiveAndEnabled||!t.Accepts(item))continue;
                var to=t.LandingPoint-origin;float distance=to.magnitude;if(distance<.25f)continue;
                // The cone widens for large targets nearby and never shrinks below a few degrees far away.
                float angle=Vector3.Angle(direction,to),allowed=Mathf.Max(5f,Mathf.Atan2(t.radius,distance)*Mathf.Rad2Deg);
                if(angle>allowed||angle>=bestAngle)continue;
                if(Blocked(origin,t.LandingPoint,item.transform,t.transform,t.seeThrough))continue;
                best=t;bestAngle=angle;
            }
            return best;
        }
        // True when solid scenery stands between the pointer and a point, ignoring the player, the object and the target.
        static readonly RaycastHit[] BlockHits=new RaycastHit[64];
        bool Blocked(Vector3 from,Vector3 to,Transform item,Transform target,bool seeThrough=false)
        {
            var path=to-from;float distance=path.magnitude;if(distance<.01f)return false;
            int hitCount=Physics.RaycastNonAlloc(from,path/distance,BlockHits,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<hitCount;i++)
            {var hit=BlockHits[i];
                var t=hit.collider.transform;
                if(t.IsChildOf(transform)||(item&&t.IsChildOf(item))||(target&&t.IsChildOf(target)))continue;
                if(seeThrough&&(t.GetComponentInParent<Interactable>()||t.GetComponentInParent<Grabbable>()))continue;
                if(hit.distance<distance-.25f)return true;
            }
            return false;
        }
        void UpdateHighlights()
        {
            var d=GameDirector.Instance;if(!d)return;
            foreach(var t in d.Targets)if(t)t.Show(!busy&&(t==aimedTarget[0]||t==aimedTarget[1]));
        }
        static float Extent(Grabbable item,Vector3 direction)
        {
            var bounds=new Bounds(item.transform.position,Vector3.zero);foreach(var c in item.GetComponentsInChildren<Collider>())bounds.Encapsulate(c.bounds);
            var e=bounds.extents;return Mathf.Abs(direction.x)*e.x+Mathf.Abs(direction.y)*e.y+Mathf.Abs(direction.z)*e.z;
        }
        // How far a point is from the nearest surface of an object.
        static float Near(Grabbable item,Vector3 point){float best=float.MaxValue;foreach(var c in item.GetComponentsInChildren<Collider>())if(!c.isTrigger)best=Mathf.Min(best,Vector3.Distance(point,c.ClosestPoint(point)));return best;}
        // The grip of a hand or controller that is tracked right now, or null.
        Transform GripOf(int index)
        {
            OVRHand hand=index==0?leftHand:rightHand;var controller=index==0?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch;
            if(hand&&hand.IsTracked&&hand.HandConfidence==OVRHand.TrackingConfidence.High)return hand.transform;
            if(OVRInput.IsControllerConnected(controller)&&OVRInput.GetControllerPositionTracked(controller))return index==0?rig.leftControllerAnchor:rig.rightControllerAnchor;
            return null;
        }
        // Puts a tool straight into a hand, in its fixed grip: the right hand if it is tracked, else the left. On desktop it is held low and to the right
        // of the view. False when no hand is tracked yet, or that hand is already holding something.
        public bool Give(Grabbable tool)
        {
            if(!tool||!tool.tool||tool.held||IsHolding(tool))return false;
            bool desktop=!IsXR;int index=1;Transform grip=desktop?desktopToolGrip:GripOf(1);
            if(!desktop&&(!grip||held[1])){index=0;grip=GripOf(0);}
            if(!grip||held[index])return false;
            var direction=desktop?Head.forward:grip.forward;
            if(!tool.Take(grip,desktop?Vector3.zero:direction*.07f,false,ToolRotation(desktop,direction)))return false;
            held[index]=tool;Haptic(HapticPattern.Pickup,index==0?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch);return true;
        }
        // Puts a held object down (a tool goes back to its rack).
        public void Drop(Grabbable item){for(int i=0;i<2;i++)if(item&&held[i]==item){item.Release();held[i]=null;aimedTarget[i]=null;}}
        public bool IsHolding(Grabbable item)=>item&&(held[0]==item||held[1]==item);
        public Grabbable HoldingIn(int index)=>held[index];
        // Where a hand takes hold: between the thumb and index fingertips of a tracked hand, or just in front of a controller.
        Vector3 PinchPoint(int index,bool trackedHand,Transform grip)
        {
            if(trackedHand&&FingerTips(index,out var indexTip,out var thumbTip))return (indexTip+thumbTip)*.5f;
            return grip.position+grip.rotation*new Vector3(0,-.01f,.05f);
        }
        readonly Transform[] indexTips=new Transform[2],thumbTips=new Transform[2];
        bool FingerTips(int index,out Vector3 indexTip,out Vector3 thumbTip)
        {
            indexTip=thumbTip=default;
            var hand=index==0?leftHand:rightHand;var skeleton=hand?hand.GetComponent<OVRSkeleton>():null;
            if(!skeleton||!skeleton.IsInitialized||!skeleton.IsDataValid||skeleton.Bones==null)return false;
            if(!indexTips[index]||!thumbTips[index])
                foreach(var bone in skeleton.Bones){if(bone==null||!bone.Transform)continue;var id=bone.Id.ToString();if(id.EndsWith("IndexTip"))indexTips[index]=bone.Transform;else if(id.EndsWith("ThumbTip"))thumbTips[index]=bone.Transform;}
            if(!indexTips[index]||!thumbTips[index])return false;
            indexTip=indexTips[index].position;thumbTip=thumbTips[index].position;return true;
        }
        // The fingertip that nudges tower blocks: a tracked hand's index fingertip, or the front of a controller. None while that hand
        // holds something or is pinching or squeezing (taking hold), and none on desktop.
        public bool TryFingertip(int index,out Vector3 tip)
        {
            tip=default;if(!IsXR||busy||held[index]||wasSelect[index]||wasGrip[index])return false;
            OVRHand hand=index==0?leftHand:rightHand;var controller=index==0?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch;
            if(hand&&hand.IsTracked&&hand.HandConfidence==OVRHand.TrackingConfidence.High){if(!FingerTips(index,out tip,out _))return false;return true;}
            if(OVRInput.IsControllerConnected(controller)&&OVRInput.GetControllerPositionTracked(controller))
            {var anchor=index==0?rig.leftControllerAnchor:rig.rightControllerAnchor;tip=anchor.position+anchor.rotation*new Vector3(0,-.015f,.055f);return true;}
            return false;
        }
        // A haptic pattern in one hand (0 left, 1 right), whatever it holds.
        public void PulseHand(int index,HapticPattern pattern,float strength=1)=>Haptic(pattern,index==0?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch,Mathf.Clamp01(strength));
        // A buzz in the controller holding this object, stronger for a harder hit: a thud for a hit, a crunch for a break, a snap for a cut.
        // Tracked hands have no haptics.
        public void PulseFor(Grabbable item,float strength,HapticPattern pattern=HapticPattern.Hit)
        {
            for(int i=0;i<2;i++)if(item&&held[i]==item)Haptic(pattern,i==0?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch,Mathf.Clamp01(strength));
        }
        // Lets go of everything. With sendHome (leaving a room) what was carried glides back to its place instead of falling where it was,
        // so a mug carried out of the kitchen is not left in the air to break as the player comes back. A tool always goes back to its rack.
        public void ReleaseAll(bool sendHome=false)
        {
            for(int i=0;i<2;i++)
            {
                var item=held[i];
                if(item){if(sendHome&&!item.tool&&!item.paddle&&!item.physical)item.ReturnHome();else item.Release();}
                held[i]=null;aimedTarget[i]=null;teleportReady[i]=teleportGesture[i]=false;inputBlocked[i]=true;
            }
        }
        void HideRays(){for(int i=0;i<2;i++){rays[i].enabled=false;cursors[i].gameObject.SetActive(false);}}
        // Moves the player. A teleport within a room keeps whatever is in the hands (the bat, the machete, a box or a mug travel with them);
        // anything else lets go first. A tower block is let go where it is: it is held by force, and would be dragged out of the tower after the hand.
        public void Place(Vector3 floor,float yaw,bool keepHeld=false)
        {
            if(!keepHeld)ReleaseAll();
            if(WallDim>0&&fade&&!busy)fade.color=new Color(.025f,.04f,.07f,0);
            ClearWallDim();
            body.enabled=false;float delta=yaw-Head.eulerAngles.y;transform.RotateAround(Head.position,Vector3.up,delta);
            Vector3 offset=Head.position-transform.position;offset.y=0;transform.position=floor-offset;body.enabled=true;
            if(keepHeld)for(int i=0;i<2;i++)if(held[i]){if(held[i].physical){held[i].Release();held[i]=null;aimedTarget[i]=null;}else held[i].Jumped();}
        }
        public void Shift(Vector3 delta){body.enabled=false;transform.position+=delta;body.enabled=true;}
        public void TeleportTo(Vector3 point,float yaw){StartCoroutine(Teleport(point,yaw));}
        // Where a tracked hand or controller is, for the mirror. False when neither is tracked, and on desktop.
        public bool TryGetHand(int index,out Vector3 position,out Quaternion rotation)
        {
            position=default;rotation=Quaternion.identity;if(!IsXR)return false;
            OVRHand hand=index==0?leftHand:rightHand;var controller=index==0?OVRInput.Controller.LTouch:OVRInput.Controller.RTouch;
            Transform source=null;
            if(hand&&hand.IsTracked&&hand.HandConfidence==OVRHand.TrackingConfidence.High)source=hand.transform;
            else if(OVRInput.IsControllerConnected(controller)&&OVRInput.GetControllerPositionTracked(controller))source=index==0?rig.leftControllerAnchor:rig.rightControllerAnchor;
            if(!source)return false;position=source.position;rotation=source.rotation;return true;
        }
        IEnumerator Teleport(Vector3 point,float yaw)
        {
            if(busy)yield break;
            // Capsule checks reject tables, props, and walls at the landing point.
            Vector3 feet=point+Vector3.up*.04f;
            foreach(var obstacle in Physics.OverlapCapsule(feet+Vector3.up*.24f,feet+Vector3.up*(Mathf.Max(body.height,1.1f)-.24f),.24f,~0,QueryTriggerInteraction.Ignore))
                if(!obstacle.transform.IsChildOf(transform))yield break;
            busy=true;var d=GameDirector.Instance;if(d)d.PlayUi(d.teleport,.45f);
            yield return Fade(1,.12f);Place(point+Vector3.up*.025f,yaw,true);yield return Fade(0,.18f);busy=false;
        }
        // Room changes also dim the sound, so ambience and music never cut off abruptly.
        public IEnumerator Fade(float target,float duration,bool dimAudio=false)
        {
            if(!fade)yield break;float from=fade.color.a;float t=0;
            while(t<duration){t+=Time.unscaledDeltaTime;float a=Mathf.Lerp(from,target,t/duration);fade.color=new Color(.025f,.04f,.07f,a);if(dimAudio)AudioListener.volume=1-a*.9f;yield return null;}
            fade.color=new Color(.025f,.04f,.07f,target);if(dimAudio)AudioListener.volume=1-target*.9f;
        }
        // Haptic patterns, kept soft for comfort. A tap answers a button, a throw or a send. A pickup is a firm tick that settles, so taking
        // hold of something feels different from pressing a button. A room change is three slow, rising beats in both hands while the view
        // fades. A hit is a deep thud, a smash a crunch that crackles away as the pieces go, a cut a quick swish that ends in a snap.
        // Each pattern is a clip in Resources/Haptics (written by Tools/make_haptics.js, in the .haptic format Meta Haptics Studio opens),
        // played through the Haptics SDK so it suits whichever controllers are in hand. If the SDK cannot start, a rough copy plays through
        // OVRInput instead: pairs of strength and seconds, where a strength of zero is a pause. Tracked hands have no haptics.
        public enum HapticPattern{None,Tap,Pickup,RoomChange,Hit,Smash,Cut}
        static readonly string[] ClipNames={null,"tap","pickup","room_change","hit","smash","cut"};
        static readonly float[] TapSteps={.3f,.06f};
        static readonly float[] PickupSteps={.4f,.04f, 0,.05f, .15f,.07f};
        static readonly float[] RoomChangeSteps={.12f,.07f, 0,.12f, .18f,.07f, 0,.12f, .25f,.09f};
        static readonly float[] HitSteps={1,.09f};
        static readonly float[] SmashSteps={1,.06f, .5f,.12f, .25f,.15f};
        static readonly float[] CutSteps={.5f,.03f, 1,.03f, .3f,.04f};
        static readonly float[] NoSteps=new float[0];
        public static float[] Steps(HapticPattern pattern)=>pattern switch
        {
            HapticPattern.Tap=>TapSteps,HapticPattern.Pickup=>PickupSteps,HapticPattern.RoomChange=>RoomChangeSteps,
            HapticPattern.Hit=>HitSteps,HapticPattern.Smash=>SmashSteps,HapticPattern.Cut=>CutSteps,_=>NoSteps
        };
        // Where a pattern's clip lives, for Resources.Load. Null for None.
        public static string ClipPath(HapticPattern pattern)=>ClipNames[(int)pattern]==null?null:"Haptics/"+ClipNames[(int)pattern];
        // The last pattern played, on desktop too, so the tests can see it.
        public HapticPattern LastHaptic{get;private set;}
        // How many room-change patterns have played. A room can hand you a tool as it opens, and that pickup tick then becomes the last pattern.
        public int RoomChanges{get;private set;}
        // How many times each pattern has played, in either hand, on desktop too.
        readonly int[] hapticCounts=new int[ClipNames.Length];
        public int HapticCount(HapticPattern pattern)=>hapticCounts[(int)pattern];
        void Pulse(OVRInput.Controller controller)=>Haptic(HapticPattern.Tap,controller);
        void Haptic(HapticPattern pattern,OVRInput.Controller controller,float strength=1)
        {
            LastHaptic=pattern;hapticCounts[(int)pattern]++;if(!IsXR)return;int side=controller==OVRInput.Controller.LTouch?0:1;
            if(!PlayClip(pattern,side,strength))StartCoroutine(Buzz(controller,Steps(pattern),strength));
        }
        public void RoomChangePulse(){RoomChanges++;Haptic(HapticPattern.RoomChange,OVRInput.Controller.LTouch);Haptic(HapticPattern.RoomChange,OVRInput.Controller.RTouch);}
        // One clip player per pattern and hand, made the first time it is needed. The newest clip in a hand takes it over: the one before
        // stops where it is. Null until first needed, and given up for good if the Haptics SDK cannot start.
        Oculus.Haptics.HapticClipPlayer[,] clipPlayers;bool clipsUnavailable;
        readonly Oculus.Haptics.HapticClipPlayer[] playing=new Oculus.Haptics.HapticClipPlayer[2];
        bool PlayClip(HapticPattern pattern,int side,float strength)
        {
            if(clipsUnavailable||ClipPath(pattern)==null)return false;
            try
            {
                if(clipPlayers==null)
                {
                    if(Oculus.Haptics.Haptics.Instance==null){clipsUnavailable=true;return false;}
                    clipPlayers=new Oculus.Haptics.HapticClipPlayer[2,ClipNames.Length];
                }
                var player=clipPlayers[side,(int)pattern];
                if(player==null)
                {
                    var clip=Resources.Load<Oculus.Haptics.HapticClip>(ClipPath(pattern));
                    if(!clip)return false;
                    player=clipPlayers[side,(int)pattern]=new Oculus.Haptics.HapticClipPlayer(clip);
                }
                if(playing[side]!=null&&playing[side]!=player)playing[side].Stop();
                player.amplitude=strength;player.Play(side==0?Oculus.Haptics.Controller.Left:Oculus.Haptics.Controller.Right);playing[side]=player;
                return true;
            }
            catch(System.Exception e){Debug.LogWarning("Haptic clips unavailable, using simple vibration: "+e.Message);clipsUnavailable=true;return false;}
        }
        void OnDestroy()
        {
            if(clipPlayers!=null)foreach(var player in clipPlayers)player?.Dispose();
            if(recenterHooked&&OVRManager.display!=null)OVRManager.display.RecenteredPose-=OnRecentered;
        }
        // The fallback buzz. The newest buzz in a hand takes it over: an older pattern stops where it is and never switches the newer one off.
        readonly int[] hapticTurn=new int[2];
        IEnumerator Buzz(OVRInput.Controller controller,float[] steps,float strength=1)
        {
            int side=controller==OVRInput.Controller.LTouch?0:1;int turn=++hapticTurn[side];
            for(int i=0;i+1<steps.Length;i+=2)
            {
                if(IsXR)OVRInput.SetControllerVibration(.25f,steps[i]*strength,controller);
                yield return new WaitForSeconds(steps[i+1]);
                if(hapticTurn[side]!=turn)yield break;
            }
            if(IsXR)OVRInput.SetControllerVibration(0,0,controller);
        }
        void OnGUI()
        {
            if(IsXR)return;
            if(!cleanMode)
            {
                GUI.color=new Color(.07f,.12f,.18f,.94f);GUI.DrawTexture(new Rect(0,Screen.height-46,Screen.width,46),Texture2D.whiteTexture);GUI.color=Color.white;
                GUI.Label(new Rect(20,Screen.height-36,Screen.width-30,30),"AFTER HOURS    |    WASD walk   •   Right mouse look / Q E turn   •   Click interact / hold to carry   •   Click floor to teleport   •   Tab menu (again: close everything)   •   Esc lobby");
            }
            GUI.color=Color.white;GUI.Label(new Rect(Screen.width/2-4,Screen.height/2-10,20,20),"+");
        }
    }
}
