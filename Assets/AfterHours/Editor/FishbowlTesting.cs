using System.Collections.Generic;
using UnityEngine;
namespace AfterHours.Editor
{
    // Desktop stand-ins for swinging the emergency hammer in The Fishbowl. On desktop a tool is held low and to the right of the view,
    // so turning the view swings it. Looking well down, the hammer's head is inside the bowl; looking straight ahead it is out past the
    // glass in front. So a strike is: turn the view down slowly (nothing counts that slowly), then flick it back up to level, which
    // carries the head out through the glass.
    public static class FishbowlTesting
    {
        static GameDirector D=>GameDirector.Instance;
        public static GlassHammer Hammer=>D.fishbowl.hammer.GetComponent<GlassHammer>();
        // Degrees per second at which turning the view moves the hammer's head well under its striking speed.
        public const float SlowTurn=20f;
        const float Down=80f;
        static float Forward=>D.rooms[FishbowlRoom.Room].spawn.eulerAngles.y;
        // Turns the view to a pitch and yaw slowly enough to strike nothing.
        public static IEnumerable<float> TurnTo(float pitch,float yaw)
        {
            var head=D.player.Head;var look=Quaternion.Euler(pitch,Forward+yaw,0);
            while(Quaternion.Angle(head.rotation,look)>.5f){head.rotation=Quaternion.RotateTowards(head.rotation,look,SlowTurn*Time.deltaTime);yield return 0;}
            head.rotation=look;yield return .1f;
        }
        // One strike: the view turns slowly down (the head comes back inside the bowl), then sweeps up to level in `seconds`,
        // `yaw` degrees right of straight ahead, carrying the head out through the glass. Yields game-time waits; zero means the next frame.
        public static IEnumerable<float> Strike(float yaw=0,float seconds=.15f)
        {
            foreach(var t in TurnTo(Down,yaw))yield return t;
            var head=D.player.Head;float start=Time.time;
            while(Time.time<start+seconds){head.rotation=Quaternion.Euler(Mathf.Lerp(Down,0,(Time.time-start)/seconds),Forward+yaw,0);yield return 0;}
            head.rotation=Quaternion.Euler(0,Forward+yaw,0);yield return .15f;
        }
        // Five strikes round the front of the bowl, each somewhere new on the glass, a little over StrikeGap apart.
        public static readonly float[] Spots={0,-25,25,-12,12};
        public static IEnumerable<float> BreakOut(){foreach(var yaw in Spots)foreach(var t in Strike(yaw))yield return t;}
        // How far a seated player's hand (about 45 cm below the eye and 25 cm forward) is from the glass straight ahead, at the hand's height.
        public static float SeatedReach(float eyeHeight)
        {
            var spawn=D.rooms[FishbowlRoom.Room].spawn;var root=D.fishbowl.transform;
            var eye=spawn.position+Vector3.up*eyeHeight;var hand=eye+Vector3.down*.45f+spawn.forward*.25f;
            var local=root.InverseTransformPoint(hand);
            float across=Mathf.Abs(local.x),glass=Mathf.Sqrt(Mathf.Max(0,FishbowlRoom.RadiusAt(local.y)*FishbowlRoom.RadiusAt(local.y)-across*across));
            return glass-local.z;
        }
    }
}
