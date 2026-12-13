using TMPro;
using UnityEngine;
namespace AfterHours
{
    // The small stand beside a paid room's way in (the fun house's door in the lobby floor). It shows only while the room is not owned:
    // TRY for a two-minute look round, BUY with the store's price, and EVERYTHING (every outfit and every room pack) when that bundle is on
    // sale and would add something. If the store hasn't listed the pack, BUY gives way to a note and TRY still works.
    public class RoomPackStand : MonoBehaviour
    {
        public GameDirector director;
        public int room;
        // The whole stand, switched off once the room is owned.
        public GameObject body;
        public GameObject buyButton, bundleButton;
        public TextMeshPro buyLabel, bundleLabel, note;
        public bool Showing=>body&&body.activeSelf;

        public void Refresh()
        {
            if(!director||!body)return;
            bool locked=!director.access.Owns(room);
            if(body.activeSelf!=locked)body.SetActive(locked);
            if(!locked)return;
            var shop=director.shop;
            string price=shop!=null?shop.RoomPrice(room):null;
            Show(buyButton,price!=null);
            if(price!=null)Label(buyButton,buyLabel,"BUY  "+price);
            string bundlePrice=shop!=null?shop.BundlePrice(Outfits.EverythingBundle):null;
            bool bundle=bundlePrice!=null&&shop.BundleWorthBuying(Outfits.EverythingBundle);
            Show(bundleButton,bundle);
            if(bundle)Label(bundleButton,bundleLabel,"EVERYTHING  /  ALL OUTFITS + ROOMS  "+bundlePrice);
            if(note)
            {
                note.text=price!=null?"":"NOT IN THE STORE YET";
                if(note.gameObject.activeSelf!=(price==null))note.gameObject.SetActive(price==null);
            }
        }
        static void Show(GameObject go,bool on){if(go&&go.activeSelf!=on)go.SetActive(on);}
        static void Label(GameObject button,TextMeshPro label,string text)
        {
            if(label&&label.text!=text)label.text=text;
            var press=button?button.GetComponentInChildren<Interactable>(true):null;if(press)press.prompt=text;
        }
    }
}
