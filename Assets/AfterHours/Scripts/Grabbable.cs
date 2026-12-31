using System.Collections;
using UnityEngine;
namespace AfterHours
{
    public class Grabbable : MonoBehaviour
    {
        public string label;
        public string category;
        public int room;
        public bool held;
        public bool processed;
        public bool paddle;
        // Held level, turning only with the hand's heading. A cup of coffee stays upright and lands standing.
        public bool upright;
        // A tool (the bat) is held in a fixed grip, stays in the hand when the pinch opens, and goes back to its rack when put down.
        public bool tool;
        // The boxes in the heavy room and the old résumé pages can be thrown: let go while the hand is moving and it flies on, helped toward
        // the truck or the shredder. One that misses goes back to its stand (a page that hits the floor bursts into confetti first).
        public bool throwable;
        // The ambush's paperwork and the kitchen's mugs can be tossed, as a quiet extra: let go while the hand is moving and with nothing pointed at,
        // and it flies on. It is never helped toward a target, and it stays wherever it lands.
        public bool tossable;
        // The rooftop tower's blocks are held by force, not carried: the hand pulls the block toward itself about as hard as a pinch can,
        // and the block stays under physics, so the tower pushes back. A block the tower is pressing down on will not come, and if the
        // hand gets too far ahead the block slips out of it (Slipped). Held close, it follows the hand's position and turn. Taken from
        // across the room with a pointer it only slides, keeping its turn, so it can be drawn straight out of the tower.
        public bool physical;
        public const float HoldForce=7,HoldSpeed=2,HoldSpin=12,HoldSpinAcceleration=400,SlipDistance=.1f;
        public bool Slipped { get; private set; }
        // How far a physically held block is from where the hand wants it.
        public float HoldError { get; private set; }
        bool farHold;Vector3 farFrom,farHand;Quaternion farRotation;float slipTime;
        public Transform Holder { get; private set; }
        // When the hand last closed on it (game clock). A box drawn in from across the room is moving fast for a moment; that is not a slam.
        public float TakenAt { get; private set; } = -10;
        // Gliding to a send target (or back home after a wrong tray). Drop zones wait until it lands.
        public bool sending { get; private set; }
        // In the air or rolling after a throw, until it is caught, picked up again or sent home.
        public bool thrown { get; private set; }
        public Rigidbody Body { get; private set; }
        Vector3 homePosition; Quaternion homeRotation;
        // Where the held box has been over the last moments, for the speed of a throw.
        const int Trail=24;
        readonly Vector3[] trailPosition=new Vector3[Trail];readonly float[] trailTime=new float[Trail];int trailHead,trailCount;
        Transform catchSlot; static float nextMissMessage;
        float nextStroke;Oar oar;
        Vector3 holdPosition; Quaternion holdRotation; float holdYaw;
        Vector3 pullFrom, sendPoint; Quaternion pullFromRotation, sendRotation; float pullStart=-1;
        const float PullTime=.18f;
        float nextImpact;
        void Awake() { Initialize(); }
        public void Initialize(){if(Body)return;Body=GetComponent<Rigidbody>();oar=GetComponent<Oar>();homePosition=transform.position;homeRotation=transform.rotation;}
        // With no offset the object stays exactly where the hand closed on it. A distance grab passes the world offset
        // from the hand at which to hold it. Either way it keeps its orientation relative to the hand.
        public bool Take(Transform holder,Vector3? worldOffset=null,bool pull=false,Quaternion? worldRotation=null)
        {
            Initialize();
            if(held || processed) return false;
            if(sending){StopAllCoroutines();sending=false;}
            thrown=false;trailCount=0;TakenAt=Time.time;
            Holder=holder;held=true;if(!Body.isKinematic)Body.linearVelocity=Vector3.zero;Body.isKinematic=true;IgnorePlayer(true);
            var inverse=Quaternion.Inverse(holder.rotation);holdRotation=inverse*(worldRotation??transform.rotation);holdPosition=inverse*(worldOffset??transform.position-holder.position);
            // A held tool must never catch the hand's own pointer ray.
            if(tool)SetLayer(2);
            holdYaw=Mathf.DeltaAngle(holder.eulerAngles.y,transform.eulerAngles.y);
            // A distance grab draws the object to the hand over a moment instead of snapping it there.
            pullStart=pull?Time.time:-1;pullFrom=transform.position;pullFromRotation=transform.rotation;
            return true;
        }
        // Takes a tower block (see physical). far: drawn with the pointer, so it only slides with the hand.
        public bool TakeBlock(Transform holder,bool far)
        {
            Initialize();if(held||processed||!physical)return false;
            if(sending){StopAllCoroutines();sending=false;}
            thrown=false;trailCount=0;pullStart=-1;TakenAt=Time.time;Slipped=false;slipTime=0;HoldError=0;
            Holder=holder;held=true;Body.isKinematic=false;Body.WakeUp();IgnorePlayer(true);
            var inverse=Quaternion.Inverse(holder.rotation);holdRotation=inverse*transform.rotation;holdPosition=inverse*(transform.position-holder.position);
            farHold=far;farFrom=Body.position;farHand=holder.position;farRotation=Body.rotation;
            return true;
        }
        void FixedUpdate()
        {
            if(!physical||!held||!Holder||Body.isKinematic)return;
            Vector3 target;Quaternion turn;
            if(farHold){target=farFrom+(Holder.position-farHand);turn=farRotation;}
            else{target=Holder.position+Holder.rotation*holdPosition;turn=Holder.rotation*holdRotation;}
            float dt=Time.fixedDeltaTime;var error=target-Body.position;HoldError=error.magnitude;
            // Toward the hand, no faster than a hand moves a block, with no more force than a pinch. Its weight is carried too.
            var wanted=Vector3.ClampMagnitude(error/dt*.5f,HoldSpeed);
            Body.AddForce(Vector3.ClampMagnitude(Body.mass*((wanted-Body.linearVelocity)/dt-Physics.gravity),HoldForce));
            (turn*Quaternion.Inverse(Body.rotation)).ToAngleAxis(out float angle,out Vector3 axis);
            if(angle>180)angle-=360;
            var spin=float.IsNaN(axis.x)||float.IsInfinity(axis.x)?Vector3.zero:Vector3.ClampMagnitude(axis*(angle*Mathf.Deg2Rad/dt*.5f),HoldSpin);
            Body.AddTorque(Vector3.ClampMagnitude((spin-Body.angularVelocity)/dt,HoldSpinAcceleration),ForceMode.Acceleration);
            if(HoldError>SlipDistance){slipTime+=dt;if(slipTime>.15f)Slipped=true;}else slipTime=0;
        }
        public void Release()
        {
            if(physical)
            {
                // A block let go keeps the hand's movement, no faster than a gentle toss.
                held=false;Holder=null;IgnorePlayer(false);HoldError=0;
                if(!processed){Body.isKinematic=false;Body.linearVelocity=Vector3.ClampMagnitude(Body.linearVelocity,2.5f);}
                return;
            }
            held=false;Holder=null;IgnorePlayer(false);
            if(tool){SetLayer(0);ReturnHome();return;}
            // An oar stays in its lock and eases back to rest by itself.
            if(paddle) { if(oar)oar.LetGo();Body.isKinematic=true; }
            else if(!processed) Body.isKinematic=false;
        }
        void LateUpdate()
        {
            if(held && Holder && !physical)
            {
                // An oar turns about its lock to follow the hand. Each push through the water is one stroke.
                if(paddle&&oar)
                {
                    oar.Aim(Holder.position);
                    if(oar.TakeStroke()&&Time.time>nextStroke){GameDirector.Instance.ocean.Stroke();nextStroke=Time.time+.65f;}
                    return;
                }
                Vector3 position;Quaternion rotation;
                position=Holder.position+Holder.rotation*holdPosition;rotation=upright?Quaternion.Euler(0,Holder.eulerAngles.y+holdYaw,0):Holder.rotation*holdRotation;
                if(pullStart>=0&&Time.time<pullStart+PullTime)
                {float s=Mathf.SmoothStep(0,1,(Time.time-pullStart)/PullTime);position=Vector3.Lerp(pullFrom,position,s);rotation=Quaternion.Slerp(pullFromRotation,rotation,s);}
                transform.SetPositionAndRotation(position,rotation);
                // The first moments of a distance grab are the box being drawn in, not a throw.
                if(throwable||tossable){if(pullStart>=0&&Time.time<pullStart+PullTime)trailCount=0;else Record();}
            }
            // A tower block dropped off the roof is laid on the table beside the tower: its old place in the tower may be another block's now.
            if(!held&&!processed&&transform.position.y < -3){if(physical&&TryGetComponent(out TowerBlock block)&&block.tower)block.tower.Recover(block);else ResetObject();}
        }
        // The player teleported with this in hand. Where it was a moment ago is not part of a throw or a swing, and a distance grab
        // still drawing it in finishes at once. Jumps lets the bat and the machete forget their last position too.
        public int Jumps { get; private set; }
        public void Jumped(){trailCount=0;pullStart=-1;Jumps++;}
        void Record()
        {
            trailPosition[trailHead]=transform.position;trailTime[trailHead]=Time.time;
            trailHead=(trailHead+1)%Trail;if(trailCount<Trail)trailCount++;
        }
        int TrailIndex(int j)=>(trailHead-trailCount+j+Trail*2)%Trail;
        // How fast the hand was moving in the last moments before letting go: the quickest stretch of about two frames in the
        // last fifth of a second. Zero when nothing was recorded (a distance grab just begun, or a box that is not throwable).
        public Vector3 HandVelocity()
        {
            Vector3 best=Vector3.zero;float bestSpeed=0,now=Time.time;
            for(int j=2;j<trailCount;j++)
            {
                int a=TrailIndex(j-2),b=TrailIndex(j);float span=trailTime[b]-trailTime[a];
                if(span<.015f||now-trailTime[b]>.2f)continue;
                var v=(trailPosition[b]-trailPosition[a])/span;float speed=v.magnitude;
                if(speed>bestSpeed){bestSpeed=speed;best=v;}
            }
            return best;
        }
        // Lets go with a velocity. The box flies under physics, ignoring the player's own body for a moment so it clears the chest.
        public void Throw(Vector3 velocity)
        {
            Initialize();if(processed)return;
            StopAllCoroutines();held=false;Holder=null;sending=false;pullStart=-1;thrown=true;
            Body.isKinematic=false;Body.linearVelocity=velocity;
            var spin=Vector3.Cross(Vector3.up,velocity);Body.angularVelocity=spin.sqrMagnitude>.001f?spin.normalized*Mathf.Min(2.5f,velocity.magnitude*.25f):Vector3.zero;
            StartCoroutine(Flight());
        }
        IEnumerator Flight()
        {
            float start=Time.time,rest=-1;
            yield return new WaitForSeconds(Throwing.IgnoreBody);
            if(held||processed||sending){thrown=false;yield break;}
            IgnorePlayer(false);
            while(true)
            {
                yield return null;
                // Caught by the truck, picked up again, or sent somewhere: the throw is over.
                if(held||processed||sending){thrown=false;yield break;}
                bool still=Time.time-start>.8f&&Body.linearVelocity.sqrMagnitude<.09f;
                if(!still)rest=-1;else if(rest<0)rest=Time.time;else if(Time.time-rest>=Throwing.RestToReturn)break;
                if(Time.time-start>14f)break;
            }
            thrown=false;
            // Something tossed stays where it fell. A box or page that missed goes back to its stand, with no penalty.
            if(!throwable)yield break;
            var d=GameDirector.Instance;
            if(d&&Time.time>nextMissMessage){d.Say("Not quite. That one is back on its stand. There is no penalty, and you can still point and let go.");nextMissMessage=Time.time+12;}
            ReturnHome();
        }
        // For the easter eggs: gone at once, in flight, in the hand or lying on the floor. BringBack puts it on its stand again.
        public void Vanish()
        {
            Initialize();StopAllCoroutines();sending=false;thrown=false;held=false;Holder=null;pullStart=-1;trailCount=0;
            if(!Body.isKinematic){Body.linearVelocity=Vector3.zero;Body.angularVelocity=Vector3.zero;}
            Body.isKinematic=true;gameObject.SetActive(false);
        }
        // The easter eggs' way home: back on its stand after Vanish, set down gently. The body wakes where the thing last lay, so it is told where the stand
        // is as well, or it springs back to where it lay for a moment.
        public void BringBack()
        {
            gameObject.SetActive(true);ResetObject();
            if(Body){Body.position=transform.position;Body.rotation=transform.rotation;if(!Body.isKinematic){Body.linearVelocity=Vector3.zero;Body.angularVelocity=Vector3.zero;}}
        }
        // A thrown box that reaches the truck is drawn into its place in a moment, rather than snapping there.
        public void Catch(Transform slot)
        {
            Initialize();if(processed||held)return;
            StopAllCoroutines();Holder=null;thrown=false;IgnorePlayer(false);
            if(!Body.isKinematic){Body.linearVelocity=Vector3.zero;Body.angularVelocity=Vector3.zero;}
            Body.isKinematic=true;processed=true;sending=true;catchSlot=slot;
            StartCoroutine(Settle());
        }
        IEnumerator Settle()
        {
            Vector3 from=transform.position;Quaternion fromRotation=transform.rotation;var slot=catchSlot;
            for(float t=0;t<1;)
            {
                t=Mathf.Min(1,t+Time.deltaTime/.22f);float s=Mathf.SmoothStep(0,1,t);
                Snap(Vector3.Lerp(from,slot.position,s),Quaternion.Slerp(fromRotation,slot.rotation,s));
                yield return null;
            }
            Snap(slot.position,slot.rotation);
            sending=false;catchSlot=null;
            var d=GameDirector.Instance;if(d&&isActiveAndEnabled)d.PlayAt(d.place,transform.position,.5f);
        }
        // Glides along a low arc to a resting point, then hands the object back to physics.
        public void SendTo(Vector3 point,Quaternion rotation)
        {
            Initialize();if(processed)return;
            StopAllCoroutines();held=false;Holder=null;IgnorePlayer(false);
            sending=true;sendPoint=point;sendRotation=rotation;Body.isKinematic=true;StartCoroutine(Glide());
        }
        public void ReturnHome(){SendTo(homePosition,homeRotation);}
        public Vector3 Home{get{Initialize();return homePosition;}}
        // The room was laid out again for the other play mode (RoomLayout): this lives somewhere else now. Resting at home, it moves there
        // at once; already gliding home (let go as the mode changed), it glides to the new home instead; held, delivered or in the air, it
        // stays put and goes to the new home when it next goes home.
        public void MoveHome(Vector3 position,Quaternion rotation)
        {
            Initialize();
            bool resting=!held&&!processed&&!sending&&!thrown&&(transform.position-homePosition).sqrMagnitude<.0025f;
            bool goingHome=sending&&!processed&&!catchSlot&&(sendPoint-homePosition).sqrMagnitude<.0025f;
            homePosition=position;homeRotation=rotation;
            if(goingHome){sendPoint=position;sendRotation=rotation;return;}
            if(!resting)return;
            if(Body&&!Body.isKinematic){Body.linearVelocity=Vector3.zero;Body.angularVelocity=Vector3.zero;}
            Snap(position,rotation);
        }
        IEnumerator Glide()
        {
            Vector3 from=transform.position;Quaternion fromRotation=transform.rotation;
            float distance=Vector3.Distance(from,sendPoint),duration=Mathf.Clamp(.25f+distance*.06f,.3f,.8f),arc=Mathf.Clamp(distance*.12f,.08f,.9f);
            for(float t=0;t<1;)
            {
                t=Mathf.Min(1,t+Time.deltaTime/duration);float s=Mathf.SmoothStep(0,1,t);
                transform.SetPositionAndRotation(Vector3.Lerp(from,sendPoint,s)+Vector3.up*(arc*4*s*(1-s)),Quaternion.Slerp(fromRotation,sendRotation,s));
                yield return null;
            }
            Land();
        }
        void Land()
        {
            sending=false;if(processed)return;
            // A tool rests on its rack; everything else lands and settles under physics.
            if(tool){Body.isKinematic=true;}else{Body.isKinematic=false;Body.linearVelocity=Vector3.zero;Body.angularVelocity=Vector3.zero;}
            var d=GameDirector.Instance;if(d&&isActiveAndEnabled)d.PlayAt(d.place,transform.position,.45f);
        }
        // Leaving the room mid-glide: finish the move at once so the object never stays frozen in the air.
        void OnDisable()
        {
            if(catchSlot){StopAllCoroutines();Snap(catchSlot.position,catchSlot.rotation);catchSlot=null;sending=false;}
            else if(sending){StopAllCoroutines();transform.SetPositionAndRotation(sendPoint,sendRotation);Land();}
            // A box still in the air when the room closes keeps nothing of its flight.
            if(thrown){thrown=false;IgnorePlayer(false);if(Body&&!Body.isKinematic){Body.linearVelocity=Vector3.zero;Body.angularVelocity=Vector3.zero;}}
        }
        void OnCollisionEnter(Collision collision)
        {
            if(held||paddle||physical||Time.time<nextImpact)return;float speed=collision.relativeVelocity.magnitude;if(speed<.6f)return;
            nextImpact=Time.time+.15f;var d=GameDirector.Instance;if(d)d.PlayAt(d.place,transform.position,Mathf.Clamp01(speed/3f)*.7f);
        }
        public void MarkProcessed(Transform destination)
        {
            Initialize();
            if(held||processed)return; processed=true;Body.isKinematic=true;Snap(destination.position,destination.rotation);
        }
        void IgnorePlayer(bool ignore) { var d=GameDirector.Instance; if(!d||!d.player)return; var playerCollider=d.player.GetComponent<CharacterController>(); if(!playerCollider)return; foreach(var c in GetComponentsInChildren<Collider>())Physics.IgnoreCollision(c,playerCollider,ignore); }
        public void ResetObject()
        {
            Initialize();
            StopAllCoroutines();sending=false;pullStart=-1;thrown=false;catchSlot=null;trailCount=0;
            held=false;processed=false;Holder=null;IgnorePlayer(false);if(!Body.isKinematic){Body.linearVelocity=Vector3.zero;Body.angularVelocity=Vector3.zero;}Body.isKinematic=true;Snap(homePosition,homeRotation);if(oar)oar.ResetPose();
            if(tool)SetLayer(0);else if(!paddle)Body.isKinematic=false;
        }
        // A body that draws itself between its last two physics poses must be given a pose set by hand as well, or it springs back to the older pose a moment later.
        void Snap(Vector3 position,Quaternion rotation){transform.SetPositionAndRotation(position,rotation);if(Body){Body.position=position;Body.rotation=rotation;}}
        void SetLayer(int layer){foreach(var t in GetComponentsInChildren<Transform>(true))t.gameObject.layer=layer;}
    }
}


