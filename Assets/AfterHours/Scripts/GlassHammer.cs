using UnityEngine;
namespace AfterHours
{
    // The emergency hammer in The Fishbowl. Like the bat and the machete, any swing of its head faster than a slow wave counts,
    // so short swings from a seat count as fully as big ones. A swing strikes the glass where the head passes through the bowl's
    // wall, going out or coming back in; passing out through the open top of the bowl strikes nothing. It is put in the player's
    // hand on arrival, and either hand can take it.
    [DefaultExecutionOrder(100)]
    public class GlassHammer : MonoBehaviour
    {
        public FishbowlRoom room;
        public Grabbable grabbable;
        // Along the hammer from the grip: where its head is.
        public float head=.42f;
        public const float MinSpeed=1.1f, WhooshSpeed=2.4f;
        public float Speed{get;private set;}
        public Vector3 Velocity{get;private set;}
        Vector3 last;bool tracking;float nextWhoosh;bool whooshArmed=true;int jumps;
        public Vector3 Head=>transform.TransformPoint(0,0,head);
        void LateUpdate()
        {
            if(!grabbable||!grabbable.held||!room){tracking=false;Speed=0;Velocity=Vector3.zero;return;}
            // A teleport carries it across the room in one frame: that is not a swing, and nothing on the way is struck.
            if(grabbable.Jumps!=jumps){jumps=grabbable.Jumps;tracking=false;Velocity=Vector3.zero;}
            var now=Head;float dt=Mathf.Max(Time.deltaTime,1e-4f);
            if(tracking)
            {
                // Smoothed over a few frames, so tracking jitter is never mistaken for a swing.
                var instant=(now-last)/dt;Velocity=Vector3.Lerp(Velocity,instant,1-Mathf.Exp(-dt/.03f));Speed=Velocity.magnitude;
                if(Speed>=MinSpeed&&!room.broken){var at=room.Crossing(last,now);if(at.HasValue)room.Strike(at.Value,Speed);}
                if(Speed>WhooshSpeed&&whooshArmed&&Time.time>nextWhoosh){room.PlaySwing(now,Speed);nextWhoosh=Time.time+.35f;whooshArmed=false;}
                if(Speed<WhooshSpeed*.5f)whooshArmed=true;
            }
            last=now;tracking=true;
        }
    }
}
