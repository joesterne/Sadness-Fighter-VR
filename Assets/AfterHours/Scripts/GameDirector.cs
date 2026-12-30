using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AfterHours
{
    [Serializable] public class MindRoom
    {
        public string title;
        public GameObject root;
        public Transform spawn;
        public TextMeshPro progress;
        public bool complete;
        public int accepted;
        public int total;
    }
    public class GameDirector : MonoBehaviour
    {
        public static GameDirector Instance { get; private set; }
        public VRPlayer player;
        public MindRoom[] rooms;
        public OceanRoom ocean;
        public KitchenRoom kitchen;
        public TextMeshPro lobbyProgress, ending;
        public TextMeshPro resumeLabel;
        public ComfortMenu menu;
        public IntroGuide intro;
        public Shredder shredder; public BoxBlast boxBlast;
        public RageRoom rage;
        public AmbushRoom ambush;
        public WebRoom web;
        public FishbowlRoom fishbowl;
        public FunHouseRoom funHouse;
        public RooftopRoom rooftop;
        public ArchiveRoom archive;
        public Wardrobe wardrobe;
        public Music music;
        // Add-ons from the store (outfits, room packs, bundles). Started at launch, so the store's ownership check runs in the first seconds.
        [NonSerialized] public AddOnShop shop;
        // The room packs this headset owns (RoomPacks), and the stands that sell them.
        [NonSerialized] public RoomAccess access=new RoomAccess();
        RoomPackStand[] stands=Array.Empty<RoomPackStand>();
        // TRY at a room pack's stand: the room being looked around (-1 for none) and the seconds left. Nothing done in it is kept.
        [NonSerialized] public int previewRoom=-1;
        [NonSerialized] public float previewLeft;
        public bool InPreview=>previewRoom>=0&&currentRoom==previewRoom;
        float lockedSay=-10;
        public TextMeshPro mirrorLabel;
        public Transform mirrorSpot;
        public AudioClip select, grab, send, place, menuOpen, menuClose, teleport, turn, row, spill, pour, shred, unlock;
        // The menu's binder: a paper page turned over its rings.
        public AudioClip pageTurn;
        // The nine chapters. The lobby is 0 and the rooftop, open from the start, is 5. The fun house (11), under the lobby floor, is no chapter either.
        public static readonly int[] Chapters={1,2,3,4,6,7,8,9,10};
        public static bool IsChapter(int room)=>Array.IndexOf(Chapters,room)>=0;
        // Rooms that can be put back the way they started: the nine chapters and the rooftop. Not the lobby, whose mirror and wardrobe hold no room state.
        public static readonly int[] Resettable={1,2,3,4,5,6,7,8,9,10};
        public static bool CanReset(int room)=>Array.IndexOf(Resettable,room)>=0;
        // How many rooms have been reset since the scene loaded, for the tests.
        [NonSerialized] public int RoomResets;
        const float RestForBeanie=20;
        float restTime, lastSay=-10;
        readonly Queue<string> news=new Queue<string>();
        SendTarget[][] targets; Grabbable[][] grabbables; Guidance[][] guidance;
        // Send targets and movable objects in the current room, for pointing and aim assist.
        public SendTarget[] Targets=>targets!=null&&currentRoom<targets.Length?targets[currentRoom]:System.Array.Empty<SendTarget>();
        public Grabbable[] Grabbables=>grabbables!=null&&currentRoom<grabbables.Length?grabbables[currentRoom]:System.Array.Empty<Grabbable>();
        // Every movable object in one room, as found when the scene woke. Saving walks these instead of searching the scene.
        public Grabbable[] GrabbablesOf(int room)=>grabbables!=null&&room>=0&&room<grabbables.Length?grabbables[room]:System.Array.Empty<Grabbable>();
        public int lastRoom;
        bool ready;
        // Set when room ownership changes, so Update rechecks access once the player isn't busy.
        bool recheckAccess;
        [NonSerialized] public bool saveEnabled=true;
        public int currentRoom;
        public bool gentleAudience;
        // The ambush's two options: smaller, upright clowns from the start, and whether the room opens in the dark.
        public bool gentleAmbush;
        public bool darkOpening=true;
        public AudioSource audioSource;
        public AudioClip acknowledge, completeSound;
        const string SaveKey=CheckpointStore.ProgressKey;
        // Saving happens by itself: as the player leaves a room, as they arrive in the next one, and now and then in between.
        // The quiet saves show nothing. A room change shows a brief "Saved".
        public const float AutosaveSeconds=45;
        [NonSerialized] public float autosaveClock;
        void Awake()
        {
            Instance=this;
            targets=new SendTarget[rooms.Length][];grabbables=new Grabbable[rooms.Length][];guidance=new Guidance[rooms.Length][];
            for(int i=0;i<rooms.Length;i++){targets[i]=rooms[i].root.GetComponentsInChildren<SendTarget>(true);grabbables[i]=rooms[i].root.GetComponentsInChildren<Grabbable>(true);guidance[i]=rooms[i].root.GetComponentsInChildren<Guidance>(true);}
            if(wardrobe)wardrobe.Load();
            access.Load();access.Changed+=OnRoomsChanged;
            stands=rooms[0].root.GetComponentsInChildren<RoomPackStand>(true);
            shop=new AddOnShop(AddOnShop.ForThisDevice(),this);shop.Changed+=()=>{if(wardrobe)wardrobe.Refresh();RefreshStands();};_=shop.Begin();
            RefreshStands();
        }
        public void PlayUi(AudioClip clip,float volume){if(audioSource&&clip)audioSource.PlayOneShot(clip,volume);}
        public void PlayAt(AudioClip clip,Vector3 position,float volume){if(clip)AudioSource.PlayClipAtPoint(clip,position,volume);}
        void Start()
        {
            int mask=PlayerPrefs.GetInt(SaveKey,0);foreach(int i in Chapters)rooms[i].complete=(mask&(1<<i))!=0;
            for(int i=0;i<rooms.Length;i++)rooms[i].root.SetActive(i==0);
            currentRoom=0;player.Place(rooms[0].spawn.position,rooms[0].spawn.eulerAngles.y);CheckpointStore.Load(this);ready=true;RefreshProgress();RefreshComfort();
            // Progress from before the wardrobe existed still earns its pieces.
            foreach(int i in Chapters)if(rooms[i].complete)Earn(Outfits.ForChapter(i));
            if(CompletedCount==Chapters.Length)Earn("jacket");if(kitchen.helped)Earn("scarf");
            ApplyClean(player.cleanMode);
            if(intro&&PlayerPrefs.GetInt(IntroGuide.Key,0)==0&&!player.cleanMode)intro.Begin();
            else Say("Welcome back. A few minutes is enough. Progress saves after each small step. "+Wording.Pick("A left palm pinch","The menu button")+" opens play mode, roomscale or seated, and comfort options.");
        }
        void Update()
        {
            // Resting on the rooftop for a little while earns the evening beanie.
            if(currentRoom==5&&!player.busy){restTime+=Time.deltaTime;if(restTime>=RestForBeanie)Earn("beanie");}else restTime=0;
            // TRY's time runs while the player is in the room, and then the lobby fades back in.
            if(InPreview&&!player.busy){previewLeft-=Time.deltaTime;if(previewLeft<=0)Travel(0);}
            // A refund that came in while the player was busy (fading between rooms, mid-teleport) is acted on once they're free.
            if(recheckAccess&&!player.busy){recheckAccess=false;if(currentRoom!=0&&!CanEnter(currentRoom))Travel(0);}
            // The quiet timer. Nothing is written unless something changed since the last save, so it never causes a hitch.
            if(ready&&saveEnabled){autosaveClock+=Time.deltaTime;if(autosaveClock>=AutosaveSeconds&&!player.busy)Autosave(false);}
            // New pieces are announced one at a time, after whatever the room has just said.
            if(news.Count>0&&!player.busy&&Time.time>lastSay+4){Say(news.Dequeue());PlayUi(unlock,.6f);}
        }
        // Unlocks a wardrobe piece the first time it is earned, and announces it.
        public void Earn(string id)
        {
            if(InPreview)return;
            if(!wardrobe||!wardrobe.Unlock(id))return;
            Announce(id);
        }
        // BUY at the mirror: the store's checkout for the add-on being tried on. Once bought it is put on straight away.
        bool buying;
        public async void BuyTryingOn()
        {
            if(buying||!wardrobe||shop==null||wardrobe.TryingOn==null)return;
            var id=wardrobe.TryingOn;var name=Outfits.Get(id).name;buying=true;PurchaseResult result;
            try{result=await shop.Buy(id);}catch{result=PurchaseResult.Failed;}finally{buying=false;}
            if(!this||!wardrobe)return;
            switch(result)
            {
                case PurchaseResult.Bought:case PurchaseResult.AlreadyOwned:wardrobe.Wear(id);Say(name+" is yours. It is on now, and stays in your wardrobe.");PlayUi(unlock,.6f);break;
                case PurchaseResult.Cancelled:Say("Nothing was bought. You can keep trying it on.");break;
                default:Say("The store could not be reached just now. Nothing was charged.");break;
            }
        }
        public void Announce(string id){news.Enqueue("New to wear: "+Outfits.Get(id).name+". Try it on at the mirror in the lobby.");}
        public void AnnounceRoom(string packId){var p=RoomPacks.Get(packId);news.Enqueue(p.name+" is yours. Its way in from the lobby is open.");}
        // Whether the player may go into a room now: always for free rooms, once bought for paid ones, and during its TRY.
        public bool CanEnter(int room)=>access.Owns(room)||room==previewRoom;
        public void RefreshStands(){foreach(var s in stands)if(s)s.Refresh();}
        void OnRoomsChanged()
        {
            RefreshStands();
            // A refund while in the room: back to the lobby. If the player is busy (mid-move), Update checks again once they're free.
            if(currentRoom!=0&&!CanEnter(currentRoom)&&player&&!player.busy)Travel(0);else recheckAccess=true;
        }
        // TRY at a room pack's stand: a short look round a paid room. Owned or free rooms just open.
        public void TryRoom(int room)
        {
            if(room<0||room>=rooms.Length||!rooms[room].root||player.busy)return;
            if(access.Owns(room)){Travel(room);return;}
            previewRoom=room;previewLeft=RoomPacks.PreviewSeconds;
            Travel(room);
        }
        // BUY at a room pack's stand. Once the store confirms it, the way in is open.
        public async void BuyRoom(int room)
        {
            if(buying||shop==null||!RoomPacks.IsPaid(room))return;
            var name=RoomPacks.For(room).name;buying=true;PurchaseResult result;
            try{result=await shop.BuyRoom(room);}catch{result=PurchaseResult.Failed;}finally{buying=false;}
            if(!this)return;
            switch(result)
            {
                case PurchaseResult.Bought:case PurchaseResult.AlreadyOwned:Say(name+" is yours. Its way in is open now, and stays open.");PlayUi(unlock,.6f);break;
                case PurchaseResult.Cancelled:Say("Nothing was bought. TRY still gives you a look round.");break;
                default:Say("The store could not be reached just now. Nothing was charged.");break;
            }
            RefreshStands();
        }
        // A bundle button (every outfit at the mirror, everything at a room pack's stand).
        public async void BuyBundle(string bundleId)
        {
            if(buying||shop==null)return;
            var bundle=Outfits.GetBundle(bundleId);if(bundle.sku==null)return;
            buying=true;PurchaseResult result;
            try{result=await shop.BuyBundle(bundleId);}catch{result=PurchaseResult.Failed;}finally{buying=false;}
            if(!this)return;
            switch(result)
            {
                case PurchaseResult.Bought:case PurchaseResult.AlreadyOwned:
                    Say(bundle.name+": all of it is yours now."+(bundle.allOutfits?" Every outfit is in your wardrobe.":"")+(bundle.allRooms?" Every room pack is open.":""));PlayUi(unlock,.6f);break;
                case PurchaseResult.Cancelled:Say("Nothing was bought.");break;
                default:Say("The store could not be reached just now. Nothing was charged.");break;
            }
            if(wardrobe)wardrobe.Refresh();RefreshStands();
        }
        // Other news (a tool unlocked in the rage room) waits its turn the same way, with the same chime.
        public void Queue(string text){news.Enqueue(text);}
        // The first small step anywhere earns a pin. Every step still counts the same.
        public void SmallStep(){Earn("step-pin");}
        public void GoToMirror()
        {
            if(player.busy||currentRoom!=0||!mirrorSpot)return;
            player.TeleportTo(mirrorSpot.position,mirrorSpot.eulerAngles.y);
        }
        public void RefreshMirrorButton()
        {
            if(!mirrorLabel||!wardrobe)return;int fresh=wardrobe.State.fresh.Count;
            mirrorLabel.text=fresh>0?"MIRROR  /  "+fresh+" NEW TO WEAR":"MIRROR  /  YOUR WARDROBE";
        }
        public void Travel(int room)
        {
            if(room<0||room>=rooms.Length||player.busy||room==currentRoom)return;
            // A paid room that isn't owned stays shut (walking onto its way in, CONTINUE after a refund). Its stand offers TRY and BUY.
            if(!CanEnter(room))
            {
                if(Time.time>lockedSay+3){lockedSay=Time.time;Say(rooms[room].title+" is a room pack. Its stand in the lobby offers TRY for a two-minute look, or BUY to keep it.");}
                return;
            }
            if(room>0&&access.Owns(room))lastRoom=room;SaveCheckpoint();
            if(currentRoom==0&&wardrobe)wardrobe.StopTrying();
            StartCoroutine(ChangeRoom(room));
        }
        IEnumerator ChangeRoom(int room)
        {
            player.busy=true;player.ReleaseAll(true);player.RoomChangePulse();if(menu)menu.Close();if(intro)intro.Dismiss();if(currentRoom==1&&ocean)ocean.OnDepart();yield return player.Fade(1,.2f,true);
            int from=currentRoom;if(from==0&&wardrobe&&wardrobe.avatar)wardrobe.avatar.SetXray(false);rooms[currentRoom].root.SetActive(false);
            // The sea's night sky and light belong to the ocean room alone. They go before the next room switches on, so a room that
            // takes the scene's light as it opens (the rooftop) takes the day's, not the sea's.
            if(from==1&&ocean)ocean.SetEnvironment(false);
            // Leaving a TRY: it ends, and the room is put back the way it started, so nothing done in it is kept.
            string looked=null;
            if(previewRoom>=0&&from==previewRoom){looked=rooms[previewRoom].title;int was=previewRoom;previewRoom=-1;ResetRoom(was);}
            currentRoom=room;rooms[room].root.SetActive(true);
            LayOut(room);var arrival=ArrivalFor(room);player.Place(arrival.position,arrival.eulerAngles.y);
            if(room==1&&ocean)ocean.OnArrive();
            if(room==AmbushRoom.Room&&ambush)ambush.OnArrive();
            if(room==WebRoom.Room&&web)web.OnArrive();
            if(room==FishbowlRoom.Room&&fishbowl)fishbowl.OnArrive();
            if(room==FunHouseRoom.Room&&funHouse)funHouse.OnArrive();
            yield return player.Fade(0,.35f,true);player.busy=false;
            Autosave(true);
            string[] messages={"Your progress is saved. Continue when you want to, or stop here for today.","Hold either oar and push it forward through the water, then draw it back. Or press ROW. The horizon will wait.","These feelings can travel with you. "+Wording.Pick("Pinch","Squeeze the trigger on")+" a box to pick it up. Point at the truck and let go, or throw it. Five boxes.","Pick up a cup, point at the spout and let go. Then try BREW. You can ask for help at any point. The menu can hide the watching crowd.","Sort six notes into FACT, FEAR, and STILL TRUE: pick one up, point at its tray and let go. A thought does not have to become a verdict.","Stay as long as you like. Your next chapter does not need a title yet.","Pick up an old résumé, point at the shredder and let go, or throw it. When they are gone, keep one true line.","Point at the bat and "+Wording.Pick("pinch","squeeze the trigger")+" to pick it up. It stays in your hand. Swing at the old computer: short swings count, and nothing here can be hurt. Breaking things unlocks more tools on the wall.","","","",""};
            if(room==AmbushRoom.Room&&ambush)ambush.Announce();else if(room==WebRoom.Room&&web)Say(web.Line());else if(room==FishbowlRoom.Room&&fishbowl)Say(fishbowl.Line());else if(room==FunHouseRoom.Room&&funHouse)Say(funHouse.Line());else Say(messages[room]);
            // During TRY the arrival line says what it is instead.
            if(InPreview)Say("A two-minute look round "+rooms[room].title+". Nothing here is kept. BUY at its stand in the lobby opens it for good.");
            else if(looked!=null)Say("That was a look round "+looked+". Its stand in the lobby can open it for good.");
        }
        public void Say(string text){if(player)player.ShowHint(text,9);lastSay=Time.time;}
        // ---- Roomscale first, seated second (RoomLayout)
        public RoomLayout LayoutOf(int room)=>room>=0&&room<rooms.Length&&rooms[room].root?rooms[room].root.GetComponent<RoomLayout>():null;
        // Where the player arrives in a room: its roomscale spot when the room has one and is laid out for roomscale, otherwise its arrival point.
        public Transform ArrivalFor(int room)
        {
            var layout=LayoutOf(room);
            return layout&&layout.roomscaleArrival&&player&&player.UsesRoomscaleLayout?layout.roomscaleArrival:rooms[room].spawn;
        }
        void LayOut(int room){var layout=LayoutOf(room);if(layout&&player)layout.Apply(player.UsesRoomscaleLayout);}
        // PLAY MODE changed. A room with two layouts is laid out again around the player, behind a short fade, and the player stands at
        // the new mode's arrival spot.
        public void PlayModeChanged()
        {
            if(!ready||!player||player.busy)return;
            var layout=LayoutOf(currentRoom);
            if(layout&&layout.RoomscaleApplied!=player.UsesRoomscaleLayout)StartCoroutine(Relayout());
        }
        IEnumerator Relayout()
        {
            player.busy=true;player.ReleaseAll(true);if(menu)menu.Close();
            yield return player.Fade(1,.2f);
            LayOut(currentRoom);var arrival=ArrivalFor(currentRoom);player.Place(arrival.position,arrival.eulerAngles.y);
            yield return player.Fade(0,.3f);player.busy=false;
        }
        public void AcceptItem(int room,string label,string message=null)
        {
            var r=rooms[room];r.accepted++;Play(acknowledge);RefreshProgress();
            Say(message??(room==2?label+" has a place. You do not have to carry everything at once.":"Filed: "+label));
            SmallStep();
            // The shredder room finishes when a true line is chosen, not when the last page goes.
            if(room!=Shredder.Room&&room!=AmbushRoom.Room&&r.accepted>=r.total)CompleteRoom(room);
            SaveCheckpoint();
        }
        public void CompleteRoom(int room)
        {
            if(room==previewRoom){Say("That is the whole of "+rooms[room].title+". Nothing from a look round is kept: BUY at its stand in the lobby to keep it.");return;}
            bool first=!rooms[room].complete;rooms[room].complete=true;
            int mask=0;foreach(int i in Chapters)if(rooms[i].complete)mask|=1<<i;
            PlayerPrefs.SetInt(SaveKey,mask);PlayerPrefs.Save();RefreshProgress();if(first)Play(completeSound);
            string[] lines={"","You crossed a feeling. It was never the whole ocean.","Processed does not mean erased. You made room to carry on.","A broken machine is not a broken person. Help belongs here.","Losing a role did not erase what is still true about you.","","The old pages are gone. What you bring with you is still yours.","You let some of it out. What you lost mattered. So do you.","You named it, and then you stood up. Leaving a room like that is allowed. So is coming back.","You cut through every clause. What happened to you is yours to talk about.","They were never as big as they looked. Nobody is watching now, and you are out."};Say(lines[room]+"  The menu takes you back to the lobby whenever you are ready.");
            Earn(Outfits.ForChapter(room));if(CompletedCount==Chapters.Length)Earn("jacket");
            SaveCheckpoint();
        }
        public int CompletedCount { get {int n=0;foreach(int i in Chapters)if(rooms[i].complete)n++;return n;} }
        public void RefreshProgress()
        {
            if(resumeLabel)resumeLabel.text=lastRoom>0?"CONTINUE / "+rooms[lastRoom].title.ToUpperInvariant():"BEGIN / OCEAN OF SHAME";
            if(lobbyProgress)lobbyProgress.text=CompletedCount+" / "+Chapters.Length+"   ROOMS EXPLORED\n<color=#ABC4C5>Your pace. No score. No deadline.</color>";
            foreach(int i in Chapters)if(rooms[i].progress)rooms[i].progress.text=rooms[i].complete?"A LITTLE MORE ROOM TO BREATHE":(i==2||i==4)?rooms[i].accepted+" / "+rooms[i].total+"   GIVEN A PLACE":i==Shredder.Room?rooms[i].accepted+" / "+rooms[i].total+"   LET GO":i==RageRoom.Room?rooms[i].accepted+" / "+rooms[i].total+"   BROKEN":i==AmbushRoom.Room?rooms[i].accepted+" / "+rooms[i].total+"   NAMED":i==WebRoom.Room?rooms[i].accepted+" / "+rooms[i].total+"   CUT AWAY":i==FishbowlRoom.Room?rooms[i].accepted+" / "+rooms[i].total+"   CRACKED":"TAKE YOUR TIME";
            if(ending)ending.text=CompletedCount==Chapters.Length?"You are more\nthan your job.":"You can rest\nbefore you are ready.";
        }
        // TRY AGAIN in the menu: the room the player is standing in.
        public void RestartCurrentRoom()
        {
            if(!IsChapter(currentRoom))return;
            ResetRoom(currentRoom);RefreshProgress();SaveCheckpoint();Say("This room is ready for another try. Your completed chapters stay saved.");
        }
        // Puts one room back the way it started, whether the player is in it or not: every object home, every tray and drop zone empty, and the
        // room's own state reset (the clowns big again in the ambush, a whole computer in the rage room, a new tower on the roof, the fishbowl whole and full, and so on).
        // Finished chapters stay finished, and so does what has been earned (wardrobe pieces, rage-room tools). Saving is left to the caller.
        public bool ResetRoom(int room)
        {
            if(!CanReset(room)||rooms==null||room>=rooms.Length||!rooms[room].root)return false;
            var root=rooms[room].root;
            if(room==currentRoom&&player)player.ReleaseAll();
            foreach(var g in root.GetComponentsInChildren<Grabbable>(true))g.ResetObject();
            foreach(var z in root.GetComponentsInChildren<DropZone>(true))z.ResetZone();
            rooms[room].accepted=0;
            if(room==1&&ocean)ocean.ResetRoom();
            if(room==3&&kitchen)kitchen.ResetRoom();
            // Preparing a tower that was never set up already stacks one; only stack again if it didn't.
            if(room==5&&rooftop&&rooftop.tower){var tower=rooftop.tower;int towers=tower.Towers;tower.Prepare();if(tower.Towers==towers)tower.NewTower(false);}
            if(room==Shredder.Room&&shredder)shredder.ResetRoom();
            if(room==BoxBlast.Room&&boxBlast)boxBlast.ResetRoom();
            if(room==RageRoom.Room&&rage)rage.ResetComputer();
            if(room==AmbushRoom.Room&&ambush)ambush.ResetRoom();
            if(room==WebRoom.Room&&web)web.ResetRoom();
            if(room==FishbowlRoom.Room&&fishbowl)fishbowl.ResetRoom();
            RoomResets++;
            return true;
        }
        // The door buttons and the menu's reset page: one or more rooms at once, then one save and one message.
        public int ResetRooms(IEnumerable<int> list)
        {
            var done=new List<string>();
            foreach(int room in list)if(ResetRoom(room))done.Add(rooms[room].title);
            if(done.Count==0)return 0;
            RefreshProgress();SaveCheckpoint();PlayUi(acknowledge,.45f);
            string which=done.Count==Resettable.Length?"Every room is":done.Count==1?done[0]+" is":string.Join(", ",done.GetRange(0,done.Count-1))+" and "+done[done.Count-1]+" are";
            Say(which+" back the way it started. Your finished chapters stay saved.");
            return done.Count;
        }
        public void RefreshComfort(){if(menu)menu.Refresh();}
        // Clean mode: every sign that only guides or reassures goes, along with spoken lines and the first-visit guide.
        public void ApplyClean(bool clean)
        {
            if(guidance!=null)foreach(var room in guidance)foreach(var g in room)if(g)g.Apply(clean);
            if(clean){if(player)player.HideHint();if(intro&&intro.IsShowing)intro.Hide();news.Clear();}
            RefreshComfort();
        }
        // The menu button's second job: clear every message at once, including announcements still waiting their turn.
        public void ClearMessages(){news.Clear();if(player)player.HideHint();}
        // Nothing is saved during a TRY. The lobby saves again once it is over.
        public void SaveCheckpoint(){if(!ready||!saveEnabled||InPreview)return;autosaveClock=0;CheckpointStore.Save(this);RefreshProgress();}
        // A snapshot with nothing else to refresh. With cue set it also shows the player a faint "Saved".
        public void Autosave(bool cue){if(!ready||!saveEnabled||InPreview)return;autosaveClock=0;CheckpointStore.Save(this);if(cue&&player)player.ShowSaved();}
        void OnApplicationPause(bool paused){if(paused)SaveCheckpoint();}
        void OnApplicationFocus(bool focused){if(!focused)SaveCheckpoint();}
        void OnApplicationQuit(){SaveCheckpoint();}
        void Play(AudioClip clip){if(audioSource&&clip)audioSource.PlayOneShot(clip,.5f);}
    }
}
