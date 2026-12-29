using System;
using System.Collections.Generic;
using UnityEngine;
namespace AfterHours
{
    // Roomscale first, seated second, room by room. A room can be laid out twice: as built (seated, where everything is pointed at from the
    // arrival point) and for roomscale, where the things to handle are brought into a play area of about 2 m by 2 m so the player walks a
    // step or two and reaches for them, and where the player can arrive at a spot of its own, closer to the room's work.
    // The director lays a room out as the player arrives, and again when PLAY MODE changes inside it. Things that can be picked up keep their
    // home with the layout: one resting at home moves with it, one held, delivered or in the air stays where it is and goes home to the new place.
    public class RoomLayout : MonoBehaviour
    {
        [Serializable] public class Move
        {
            public Transform target;
            public Vector3 seated, roomscale;
            public Quaternion seatedRotation=Quaternion.identity, roomscaleRotation=Quaternion.identity;
        }
        public List<Move> moves=new List<Move>();
        // Where a roomscale player arrives, if not at the room's own arrival point.
        public Transform roomscaleArrival;
        public bool RoomscaleApplied { get; private set; }
        public void Apply(bool roomscale)
        {
            foreach(var m in moves)
            {
                if(!m.target)continue;
                var parent=m.target.parent;var local=roomscale?m.roomscale:m.seated;var turn=roomscale?m.roomscaleRotation:m.seatedRotation;
                var position=parent?parent.TransformPoint(local):local;var rotation=parent?parent.rotation*turn:turn;
                var item=m.target.GetComponent<Grabbable>();
                if(item)item.MoveHome(position,rotation);else m.target.SetPositionAndRotation(position,rotation);
            }
            RoomscaleApplied=roomscale;Physics.SyncTransforms();
        }
    }
}
