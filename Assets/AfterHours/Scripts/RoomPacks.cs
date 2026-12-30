using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace AfterHours
{
    // Room packs: extra rooms sold as durable add-ons on the Meta Horizon Store. Every chapter, the lobby, the mirror and the rooftop
    // stay free (Joe's call, 2026-12-13: only cosmetics and the fun house are sold). A paid room's way in has a stand beside it with
    // TRY (a short look that keeps nothing) and BUY (the store's checkout).
    // Pack ids are saved on the headset and SKUs live in the Meta dashboard, so neither may ever be renamed. Which chapters are paid is
    // this list alone: add or remove a line, and create (or retire) its add-on in the dashboard.
    public static class RoomPacks
    {
        public struct Pack { public string id, name, sku; public int room; }
        // A pack's SKU is "room_" and its id, with dashes as underscores.
        static Pack P(string id,string name,int room)=>new Pack{id=id,name=name,room=room,sku="room_"+id.Replace('-','_')};
        // A list, not an array, so the checks can add a pack for a while.
        public static readonly List<Pack> All=new List<Pack>
        {
            P("fun-house","The fun house",FunHouseRoom.Room),
        };
        public static bool IsPaid(int room)=>All.Any(p=>p.room==room);
        public static Pack For(int room)=>All.FirstOrDefault(p=>p.room==room);
        public static Pack Get(string id)=>All.FirstOrDefault(p=>p.id==id);
        public static bool Exists(string id)=>All.Any(p=>p.id==id);
        public static IEnumerable<string> Skus=>All.Select(p=>p.sku);
        // The packs a SKU gives: one for a single pack, every room in a bundle, none for an unknown SKU.
        public static IEnumerable<string> ForSku(string sku)
        {
            var pack=All.FirstOrDefault(p=>p.sku==sku);
            if(pack.id!=null)return new[]{pack.id};
            var bundle=Outfits.Bundles.FirstOrDefault(b=>b.sku==sku);
            return bundle.allRooms?All.Select(p=>p.id):Enumerable.Empty<string>();
        }
        // How long TRY lets a player look around a paid room before the lobby fades back in.
        public const float PreviewSeconds=120;
    }

    // Which room packs this headset owns. Like the wardrobe's bought list, it is the headset's copy of what the store says, so doors open at
    // once and offline. It lives on its own key, which SaveBackup never copies: a pack is only ever put back by the store itself.
    public class RoomAccess
    {
        public const string Key="AfterHours.RoomPacks.v1";
        [Serializable] class Saved { public int version=1; public List<string> owned=new List<string>(); }
        readonly List<string> owned=new List<string>();
        // The editor opens every room, so play-testing and the other checks never meet a locked door. The add-on checks, and
        // After Hours → Add-ons → Lock room packs in Play Mode, turn locking on.
        public static bool LockInEditor;
        public event Action Changed;
        public IReadOnlyList<string> Owned=>owned;

        public void Load()
        {
            owned.Clear();Saved saved=null;
            if(PlayerPrefs.HasKey(Key))try{saved=JsonUtility.FromJson<Saved>(PlayerPrefs.GetString(Key));}catch(ArgumentException){}
            if(saved!=null&&saved.version==1&&saved.owned!=null)owned.AddRange(saved.owned.Where(RoomPacks.Exists).Distinct());
        }
        void Save(){PlayerPrefs.SetString(Key,JsonUtility.ToJson(new Saved{owned=new List<string>(owned)}));PlayerPrefs.Save();}
        public bool OwnsPack(string id)=>owned.Contains(id);
        // Whether a room's door opens: free rooms always, paid ones once bought.
        public bool Owns(int room)
        {
            if(!RoomPacks.IsPaid(room))return true;
            if(Application.isEditor&&!LockInEditor)return true;
            return owned.Contains(RoomPacks.For(room).id);
        }
        // The packs the store says are owned. With replace, anything missing was refunded and is taken away; without it (a purchase,
        // or the headset's offline copy) packs are only added. Returns the packs new to this headset.
        public List<string> SetOwned(IEnumerable<string> ids,bool replace)
        {
            var now=ids.Where(RoomPacks.Exists).Distinct().ToList();
            var added=now.Where(id=>!owned.Contains(id)).ToList();
            var removed=replace?owned.Where(id=>!now.Contains(id)).ToList():new List<string>();
            if(added.Count==0&&removed.Count==0)return added;
            owned.AddRange(added);foreach(var id in removed)owned.Remove(id);
            Save();Changed?.Invoke();return added;
        }
        // Forgets every pack, for the checks.
        public void Clear(){owned.Clear();PlayerPrefs.DeleteKey(Key);Changed?.Invoke();}
    }
}
