using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AfterHours.Editor
{
    // Add-ons against the editor's test store: the catalog (a free piece in every slot, a look for every add-on), trying on
    // at the mirror, BUY (cancelled and finished), a bundle, a reload with the store offline, and a refund. Then the fun house as a
    // room pack (locked, TRY, BUY, offline, refund, never in the backup copy) and the two bundles, EVERY OUTFIT and EVERYTHING.
    // The Meta store itself can only be tried on a headset.
    public static class AddOnValidation
    {
        static IEnumerator<float> run;static double next,deadline;
        static readonly List<string> lines=new List<string>();
        static readonly string[] keys={CheckpointStore.Key,Wardrobe.Key,RoomAccess.Key};
        static bool[] existed;static string[] values;static bool introExisted;static int intro;
        public static string Status="Not run";
        const string Hoodie="midnight-hoodie";
        static GameDirector D=>GameDirector.Instance;
        static Wardrobe W=>D.wardrobe;
        static AddOnShop S=>D.shop;
        public static void Start()
        {
            if(!EditorApplication.isPlaying||!D||!D.player||D.player.IsXR)throw new InvalidOperationException("Start desktop Play Mode first.");
            if(run!=null)return;
            existed=keys.Select(PlayerPrefs.HasKey).ToArray();values=keys.Select(k=>PlayerPrefs.GetString(k)).ToArray();
            introExisted=PlayerPrefs.HasKey(IntroGuide.Key);intro=PlayerPrefs.GetInt(IntroGuide.Key);
            foreach(var key in keys)PlayerPrefs.DeleteKey(key);PlayerPrefs.SetInt(IntroGuide.Key,1);D.saveEnabled=false;TestAddOnStore.Reset();RoomAccess.LockInEditor=true;
            lines.Clear();Status="Running";run=Checks();deadline=0;
            EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=OnPlay;
        }
        static void OnPlay(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Finish("Stopped");}
        static void Check(bool value,string label){lines.Add((value?"PASS: ":"FAIL: ")+label);if(!value)throw new Exception(label);}
        // Waits for a store call, a frame at a time.
        static IEnumerable<float> Wait<T>(System.Threading.Tasks.Task<T> task){for(int i=0;i<300&&!task.IsCompleted;i++)yield return .02f;if(!task.IsCompleted)throw new Exception("The store did not answer");}
        static IEnumerable<float> Reload(){D.saveEnabled=false;SceneManager.LoadScene("AfterHours");yield return 1f;for(int i=0;i<100&&!S.Ready;i++)yield return .05f;}
        // Steps an outfit row forward until it shows the piece, the way the > button does.
        static void StepTo(string id){var slot=Outfits.Get(id).slot;for(int i=0;i<40&&W.Shown(slot)!=id;i++)W.Cycle((int)slot+4,1);}
        static IEnumerator<float> Checks()
        {
            foreach(var t in Reload())yield return t;
            // The catalog: free to play, so every slot has a free piece, and every add-on has its own SKU and its own look.
            var slots=Enum.GetValues(typeof(OutfitSlot)).Cast<OutfitSlot>().ToList();
            Check(slots.All(slot=>Outfits.All.Any(p=>p.slot==slot&&p.starter)),"Every outfit slot has a free starter piece, so nothing needs buying");
            Check(Wardrobe.Rows.Length==4+slots.Count,"The wardrobe has a row for every outfit slot ("+slots.Count+")");
            var addOns=Outfits.AddOns.ToList();
            Check(addOns.Count>=20&&Outfits.Skus.Distinct().Count()==Outfits.Skus.Count()&&addOns.All(p=>p.sku=="outfit_"+p.id.Replace('-','_')),"Every add-on has its own SKU, named after its id ("+addOns.Count+" add-ons)");
            int Selling(OutfitSlot slot)=>addOns.Count(p=>p.slot==slot);
            Check(Selling(OutfitSlot.Top)>=4&&Selling(OutfitSlot.Head)>=4&&Selling(OutfitSlot.Legs)>=6&&Selling(OutfitSlot.Hands)>=3&&Selling(OutfitSlot.Feet)>=4,"Several add-ons each for tops, hats, trousers and skirts, gloves and shoes");
            var looks=W.avatar.looks.Select(l=>l.id).ToList();
            var bare=new[]{"no-hat","no-neck","no-pin","no-gloves"};
            Check(Outfits.All.Where(p=>!bare.Contains(p.id)).All(p=>looks.Contains(p.id)),"Every piece but the bare ones is built on the reflection");
            Check(W.avatar.looks.Where(l=>Outfits.Get(l.id).slot==OutfitSlot.Legs||Outfits.Get(l.id).slot==OutfitSlot.Hands).All(l=>l.extra!=null&&l.extra.Length>=1),"Trousers, skirts and gloves are built on both legs or both hands");
            Check(Outfits.Earnable==15&&addOns.All(p=>!Outfits.Earned(p)),"Add-ons are not among the fifteen pieces to earn");
            Check(S.Ready&&S.State==StoreStart.Ready&&S.store is TestAddOnStore,"In the editor the shop starts against the test store");
            Check(addOns.All(p=>S.OnSale(p.id)&&!string.IsNullOrEmpty(S.Price(p.id))),"The catalog lists every add-on with a price");
            Check(addOns.All(p=>!W.Has(p.id))&&slots.All(slot=>W.Owned(slot).All(p=>!p.IsAddOn)),"A new player owns no add-ons");
            Check(!W.toFind||addOns.All(p=>!W.toFind.text.Contains(p.name)),"The STILL TO FIND board never lists an add-on");
            Check(!W.Unlock(Hoodie)&&!W.Has(Hoodie),"An add-on cannot be earned by playing");
            Check(W.State.legs=="trousers"&&W.State.hands=="no-gloves"&&W.State.feet=="plain-shoes"&&W.avatar.Wearing("trousers")&&W.avatar.Wearing("plain-shoes"),"A new player wears the free trousers and shoes");

            // Trying on: an outfit row steps onto add-ons, the reflection wears them, and nothing is saved.
            Check(!W.buyButton.activeSelf&&W.status.gameObject.activeSelf,"BUY is hidden until something is tried on");
            StepTo(Hoodie);yield return .2f;
            // The row passes the free work shirt on the way, and a piece you own is put on as you step onto it, so the shirt is what you wear.
            Check(W.TryingOn==Hoodie&&W.State.top=="shirt"&&W.avatar.Wearing(Hoodie)&&!W.avatar.Wearing("shirt")&&!W.avatar.Wearing("tee"),"TOP > steps onto the hoodie: the reflection tries it on, the free shirt it passed stays what you own and wear");
            Check(W.values[4].text.Contains("Midnight hoodie")&&W.values[4].text.Contains(S.Price(Hoodie)),"The row shows the hoodie and its price");
            Check(W.buyButton.activeSelf&&W.buyLabel.text.Contains("MIDNIGHT HOODIE")&&!W.status.gameObject.activeSelf,"BUY appears with the piece's name, over the status board");
            StepTo("pleated-skirt");StepTo("wellies");yield return .2f;
            Check(W.avatar.Wearing(Hoodie)&&W.avatar.Wearing("pleated-skirt")&&W.avatar.Wearing("wellies")&&!W.avatar.Wearing("trousers")&&W.TryingOn=="wellies","Several pieces can be tried on together; BUY is for the latest");
            Check(W.State.legs=="trousers"&&W.State.feet=="plain-shoes"&&!PlayerPrefs.GetString(Wardrobe.Key).Contains("wellies"),"Nothing tried on is saved");
            StepTo("plain-shoes");yield return .2f;
            Check(!W.avatar.Wearing("wellies")&&W.TryingOn=="pleated-skirt","Stepping back onto a piece you own ends that try-on, and BUY moves to the skirt");

            // Buying at the mirror.
            // The hoodie is still on from earlier, so StepTo alone would stay put and BUY would stay with the skirt. Step off it and back to make it the latest.
            StepTo(Hoodie);W.Cycle((int)OutfitSlot.Top+4,-1);StepTo(Hoodie);TestAddOnStore.CancelNext=true;D.BuyTryingOn();yield return .5f;
            Check(!W.Has(Hoodie)&&W.TryingOn==Hoodie&&D.player.hint.text.Contains("Nothing was bought"),"Closing the checkout buys nothing, and you can keep trying it on");
            D.BuyTryingOn();yield return .5f;
            Check(W.Has(Hoodie)&&W.State.top==Hoodie&&W.avatar.Wearing(Hoodie)&&D.player.hint.text.Contains("Midnight hoodie is yours"),"BUY: once the store confirms, the hoodie is yours and on");
            Check(W.TryingOn=="pleated-skirt"&&W.buyLabel.text.Contains("PLEATED SKIRT"),"BUY moves on to the next piece still being tried on");
            var again=S.Buy(Hoodie);foreach(var t in Wait(again))yield return t;
            Check(again.Result==PurchaseResult.AlreadyOwned,"Buying it again is refused: it is already owned");
            Check(W.Offered(OutfitSlot.Top).Count(p=>p.id==Hoodie)==1&&W.Owned(OutfitSlot.Top).Any(p=>p.id==Hoodie),"The hoodie now steps like any piece you own");

            // Leaving the lobby takes off what was only tried on.
            D.Travel(1);yield return 1.2f;D.Travel(0);yield return 1.2f;
            Check(W.TryingOn==null&&!W.buyButton.activeSelf&&W.avatar.Wearing("trousers")&&!W.avatar.Wearing("pleated-skirt")&&W.avatar.Wearing(Hoodie),"Leaving the lobby ends every try-on; what you bought stays on");

            // A bundle: one SKU, several pieces.
            Outfits.Bundles.Add(new Outfits.Bundle{id="test-bundle",name="Test bundle",sku="outfit_bundle_test",pieces=new[]{"jeans","boots"}});
            var load=S.LoadCatalog();for(int i=0;i<300&&!load.IsCompleted;i++)yield return .02f;
            var bundle=S.BuyBundle("test-bundle");foreach(var t in Wait(bundle))yield return t;
            Check(bundle.Result==PurchaseResult.Bought&&W.Has("jeans")&&W.Has("boots")&&!string.IsNullOrEmpty(S.BundlePrice("test-bundle")),"A bundle gives every piece in it");

            // A reload with the store unreachable keeps everything, from the headset's own copy.
            TestAddOnStore.Offline=true;
            foreach(var t in Reload())yield return t;
            Check(W.Has(Hoodie)&&W.Has("jeans")&&W.State.top==Hoodie&&W.avatar.Wearing(Hoodie),"With the store offline, a reload still has the hoodie on and the bundle's pieces");
            TestAddOnStore.Offline=false;

            // A refund: the store no longer lists the hoodie, so the next restore takes it off and the starter top goes back on.
            TestAddOnStore.Bought.Remove(Outfits.Get(Hoodie).sku);var restore=S.Restore();
            for(int i=0;i<300&&!restore.IsCompleted;i++)yield return .02f;
            yield return .1f;
            Check(!W.Has(Hoodie)&&W.State.top=="tee"&&!W.avatar.Wearing(Hoodie)&&W.avatar.Wearing("tee")&&W.Has("jeans"),"After a refund the hoodie is gone and the plain tee is back on; the bundle stays");
            Check(W.FoundCount==0&&W.Owned(OutfitSlot.Top).Count==2,"Earned pieces are untouched by buying and refunding");

            // Room packs: only the fun house is sold. Every chapter and the rooftop stay free.
            const int Fun=FunHouseRoom.Room;
            Check(RoomPacks.All.Count==1&&RoomPacks.For(Fun).sku=="room_fun_house"&&GameDirector.Chapters.All(c=>!RoomPacks.IsPaid(c))&&!RoomPacks.IsPaid(5)&&!RoomPacks.IsPaid(0),"The fun house is the only room pack (room_fun_house); every chapter, the rooftop and the lobby are free");
            Check(Outfits.Bundles.Any(b=>b.id==Outfits.AllOutfitsBundle&&b.sku=="bundle_all_outfits")&&Outfits.Bundles.Any(b=>b.id==Outfits.EverythingBundle&&b.sku=="bundle_everything")&&Outfits.Skus.Distinct().Count()==Outfits.Skus.Count(),"Two bundles, EVERY OUTFIT and EVERYTHING, each with its own SKU");
            Check(GameDirector.Chapters.All(D.access.Owns)&&!D.access.Owns(Fun)&&!D.CanEnter(Fun),"A new player has every chapter and not the fun house");
            RoomPackStand Stand()=>D.rooms[0].root.GetComponentsInChildren<RoomPackStand>(true).First(x=>x.room==Fun);
            D.RefreshStands();
            Check(Stand().Showing&&Stand().buyButton.activeSelf&&Stand().buyLabel.text.Contains(S.RoomPrice(Fun))&&Stand().bundleButton.activeSelf,"By the hatch, a stand offers TRY, BUY with the price, and EVERYTHING");
            Check(!D.rooms[Fun].root.GetComponentsInChildren<Transform>(true).Any(x=>x.name=="Room pack stand"),"The fun house's mirrored lobby has no stand of its own");
            D.Travel(Fun);yield return 1.2f;
            Check(D.currentRoom==0&&D.player.hint.text.Contains("room pack"),"Stepping onto the hatch, or choosing it, doesn't open a room pack not owned");
            D.TryRoom(Fun);yield return 1.4f;
            Check(D.currentRoom==Fun&&D.InPreview&&D.lastRoom!=Fun,"TRY: a look round the fun house, which CONTINUE doesn't remember");
            D.previewLeft=.3f;yield return 2f;
            Check(D.currentRoom==0&&D.previewRoom<0&&!D.access.Owns(Fun),"When TRY's time is up the lobby fades back in, and the fun house stays shut");
            TestAddOnStore.CancelNext=true;D.BuyRoom(Fun);yield return .5f;
            Check(!D.access.Owns(Fun)&&Stand().Showing&&D.player.hint.text.Contains("Nothing was bought"),"Closing the checkout at the stand buys nothing");
            D.BuyRoom(Fun);yield return .5f;
            Check(D.access.Owns(Fun)&&!Stand().Showing&&D.player.hint.text.Contains("is yours"),"BUY: once the store confirms, the fun house is open and its stand goes");
            D.Travel(Fun);yield return 1.4f;
            Check(D.currentRoom==Fun&&!D.InPreview&&D.lastRoom==Fun,"Bought, the hatch takes you down like any room");
            D.Travel(0);yield return 1.4f;
            // The backup copy of the save sits where anyone with the headset on USB can edit it, so it never holds a room pack.
            var backup=Path.Combine(Path.GetTempPath(),"AfterHours-addon-check-backup.json");SaveBackup.PathOverride=backup;SaveBackup.Delete();
            bool wrote=SaveBackup.Write();string copied=File.Exists(backup)?File.ReadAllText(backup):"";SaveBackup.Delete();SaveBackup.PathOverride=null;
            Check(wrote&&PlayerPrefs.HasKey(RoomAccess.Key)&&!copied.Contains(RoomAccess.Key)&&!copied.Contains("fun-house"),"The backup copy of the save never holds a room pack");
            TestAddOnStore.Offline=true;
            foreach(var t in Reload())yield return t;
            Check(D.access.Owns(Fun)&&!Stand().Showing,"With the store offline, a reload still has the fun house open");
            TestAddOnStore.Offline=false;
            TestAddOnStore.Bought.Remove(RoomPacks.For(Fun).sku);restore=S.Restore();
            for(int i=0;i<300&&!restore.IsCompleted;i++)yield return .02f;
            yield return .1f;
            Check(!D.access.Owns(Fun)&&Stand().Showing,"After a refund the fun house is shut again and its stand is back");

            // EVERY OUTFIT at the mirror, under BUY, while something is tried on.
            D.GoToMirror();yield return 1f;
            StepTo("polo");yield return .2f;
            Check(W.TryingOn=="polo"&&W.bundleButton.activeSelf&&W.bundleLabel.text.Contains(S.BundlePrice(Outfits.AllOutfitsBundle)),"Trying an add-on on shows EVERY OUTFIT with its price under BUY");
            D.BuyBundle(Outfits.AllOutfitsBundle);yield return .5f;
            Check(addOns.All(p=>W.Has(p.id))&&!D.access.Owns(Fun)&&!S.BundleWorthBuying(Outfits.AllOutfitsBundle)&&!W.bundleButton.activeSelf,"EVERY OUTFIT gives every outfit add-on and nothing else");
            Check(S.BundleWorthBuying(Outfits.EverythingBundle)&&Stand().bundleButton.activeSelf,"EVERYTHING is still offered while the fun house is shut");
            var everything=S.BuyBundle(Outfits.EverythingBundle);foreach(var t in Wait(everything))yield return t;yield return .1f;
            Check(everything.Result==PurchaseResult.Bought&&D.access.Owns(Fun)&&!Stand().Showing&&!S.BundleWorthBuying(Outfits.EverythingBundle),"EVERYTHING opens the fun house too");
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
            if(D)D.saveEnabled=false;TestAddOnStore.Reset();Outfits.Bundles.RemoveAll(b=>b.id=="test-bundle");RoomAccess.LockInEditor=false;SaveBackup.PathOverride=null;
            for(int i=0;i<keys.Length;i++){if(existed[i])PlayerPrefs.SetString(keys[i],values[i]);else PlayerPrefs.DeleteKey(keys[i]);}
            if(introExisted)PlayerPrefs.SetInt(IntroGuide.Key,intro);else PlayerPrefs.DeleteKey(IntroGuide.Key);
            PlayerPrefs.Save();
            Directory.CreateDirectory("Documentation");File.WriteAllLines("Documentation/AddOn-validation.txt",new[]{DateTime.UtcNow.ToString("u"),Status,"Add-ons against the editor's test store: outfits (catalog, trying on, BUY, a bundle, an offline reload and a refund), the fun house room pack and the two bundles."}.Concat(lines));
            Debug.Log("Add-on validation: "+Status);
        }
    }

    // Try add-ons by hand in Play Mode without the Meta store: the test store sells every add-on for nothing until the editor closes.
    static class AddOnTestStoreMenu
    {
        const string Buy="After Hours/Add-ons/Buy every add-on in the test store (Play Mode)",Refund="After Hours/Add-ons/Refund the test store's add-ons (Play Mode)";
        [MenuItem(Buy,false,2100)] static async void BuyAll(){try{foreach(var p in Outfits.AddOns.ToList())Debug.Log("Test store: "+p.name+": "+await GameDirector.Instance.shop.Buy(p.id));}catch(Exception e){Debug.LogException(e);}}
        [MenuItem(Refund,false,2101)] static async void RefundAll(){try{TestAddOnStore.Bought.Clear();await GameDirector.Instance.shop.Restore();Debug.Log("Test store: add-ons and room packs refunded");}catch(Exception e){Debug.LogException(e);}}
        // Play the game as a player who hasn't bought the fun house: its stand appears and the hatch stays shut.
        const string Lock="After Hours/Add-ons/Lock room packs in Play Mode";
        [MenuItem(Lock,false,2102)] static void ToggleLock(){RoomAccess.LockInEditor=!RoomAccess.LockInEditor;if(GameDirector.Instance)GameDirector.Instance.RefreshStands();}
        [MenuItem(Lock,true)] static bool LockShown(){Menu.SetChecked(Lock,RoomAccess.LockInEditor);return true;}
        [MenuItem(Buy,true)][MenuItem(Refund,true)] static bool Ready()=>EditorApplication.isPlaying&&GameDirector.Instance&&GameDirector.Instance.shop!=null&&GameDirector.Instance.shop.store is TestAddOnStore;
    }
}
