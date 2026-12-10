using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace AfterHours
{
    // The ninth chapter: The Fishbowl. Every move you made at work was watched, and now you can see it.
    // You arrive standing in a goldfish bowl, in water up to your waist, with giant people standing all around it looking in.
    // An emergency hammer is already in your hand. Everything here is done from the seat:
    //   - BREAK THE GLASS: swing the hammer through the glass. Each strike cracks it a little more; the fifth breaks it.
    //   - THE WATER GOES: the bowl gives way, the water floods out across the floor and drains away from round your legs.
    //   - THE GIANTS FADE: once the water has gone, the people who were watching fade away to nothing, and the chapter is done.
    // Comfort: nothing moves the player or the view. The water only drains downward and spreads outward across the floor,
    // slowly and at floor level; the giants never step or lean, they only fade. Nothing is thrown toward the player's face.
    // Lives on the room's root, so it is switched off with the room. The bowl stands at the room's origin.
    public class FishbowlRoom : MonoBehaviour
    {
        public const int Room=10;
        // Strikes it takes to break the glass. Each one shows a new crack; the last one breaks it.
        public const int Strikes=5;
        // The bowl's outline, in the room's own space: a flat base of BaseRadius at the floor, widest (Bulge) at BulgeHeight,
        // closing back to BaseRadius at the rim (Rim, twice BulgeHeight). The gravel bed fills the base up to Bed.
        public const float BaseRadius=.75f,Bulge=1.15f,BulgeHeight=1f,Rim=2f,Bed=.1f;
        // The water fills the bowl up to here.
        public const float WaterLevel=1.05f;
        // After the glass breaks: the water drains for DrainSeconds and spreads across the floor for SpreadSeconds, out to
        // PuddleRadius. FadeAfter seconds in, the giants start to fade, and are gone FadeSeconds later.
        public const float DrainSeconds=2.5f,SpreadSeconds=4f,PuddleRadius=7f,FadeAfter=2f,FadeSeconds=4f;
        // A strike needs at least this long since the last one, so the hammer passing back through a crack does not count twice.
        public const float StrikeGap=.3f;
        public static float Done=>FadeAfter+FadeSeconds;
        static readonly string[] StrikeLines={"Crack. The glass is not as strong as it looks.","Another crack. Keep going, or rest. Both are fine.","It is giving way. They are still watching, for now.","One more."};

        public GameDirector director;
        // Everything that moves or switches on and off while playing is built under this one object, and kept out of the merged scenery.
        public Transform changing;
        public Grabbable hammer;
        // The glass: the bowl itself, its rim, and the crack shown for each strike.
        public GameObject glass;
        public GameObject[] cracks=Array.Empty<GameObject>();
        // The invisible ring that keeps a walking player inside the bowl until it breaks.
        public Collider[] walls=Array.Empty<Collider>();
        // The water in the bowl (scaled down from its floor as it drains) and the puddle it leaves (scaled out across the floor).
        public Transform water, puddle;
        // The giants: their merged meshes, each with its solid look and the matching see-through look it fades with.
        public GameObject giants;
        public Renderer[] giantParts=Array.Empty<Renderer>();
        public Material[] solidLooks=Array.Empty<Material>(), fadingLooks=Array.Empty<Material>();
        public ParticleSystem shards, spray;
        public AudioClip crackSound,breakSound,rushSound,swingSound,calmSound;

        // For tests and the heading.
        public int strikes{get;private set;}
        public bool broken{get;private set;}
        public bool faded{get;private set;}
        public bool Spilling=>spilling!=null;
        public float GiantAlpha{get;private set;}=1;
        public Vector3 LastStrike{get;private set;}
        Coroutine spilling;float nextStrike;Vector3 waterHome;bool known;Material[] runtimeFading;

        // ---- The bowl's shape (room space)
        public static float RadiusAt(float y){float u=(y-BulgeHeight)/BulgeHeight;return Bulge-(Bulge-BaseRadius)*u*u;}
        // Inside the bowl: between its floor and its rim, and closer to its axis than the glass.
        public bool Inside(Vector3 world)
        {
            var p=transform.InverseTransformPoint(world);
            return p.y>0&&p.y<Rim&&new Vector2(p.x,p.z).magnitude<RadiusAt(p.y);
        }
        // Straight out through the glass at a point.
        public Vector3 Outward(Vector3 world){var p=transform.InverseTransformPoint(world);p.y=0;return transform.TransformDirection(p.sqrMagnitude>1e-6f?p.normalized:Vector3.forward);}
        // Where a path from inside to outside (or back) crosses the glass, or null if it leaves through the open top or the floor.
        public Vector3? Crossing(Vector3 from,Vector3 to)
        {
            bool start=Inside(from);if(start==Inside(to))return null;
            Vector3 a=from,b=to;for(int i=0;i<12;i++){var m=(a+b)*.5f;if(Inside(m)==start)a=m;else b=m;}
            var at=(a+b)*.5f;float y=transform.InverseTransformPoint(at).y;
            if(y>Rim-.03f||y<Bed)return null;
            return at;
        }

        // ---- Coming and going
        // Called as the player arrives. Every visit starts with the bowl whole and full, the giants watching and the hammer in hand.
        public void OnArrive()
        {
            if(!director)return;
            Remember();Restore();Give();
        }
        void Remember()
        {
            if(known)return;known=true;
            if(water)waterHome=water.localPosition;
            runtimeFading=new Material[fadingLooks.Length];
            for(int i=0;i<fadingLooks.Length;i++)runtimeFading[i]=fadingLooks[i]?new Material(fadingLooks[i]):null;
        }
        void Restore()
        {
            StopSpilling();strikes=0;broken=false;faded=false;nextStrike=0;
            if(glass)glass.SetActive(true);
            foreach(var c in cracks)if(c)c.SetActive(false);
            foreach(var w in walls)if(w)w.enabled=true;
            if(water){water.gameObject.SetActive(true);water.localPosition=waterHome;water.localScale=Vector3.one;}
            if(puddle){puddle.gameObject.SetActive(false);puddle.localScale=new Vector3(BaseRadius,1,BaseRadius);}
            if(shards)shards.Clear();if(spray)spray.Clear();
            ShowGiants(1,false);if(giants)giants.SetActive(true);
            Count();
        }
        // The hammer is always in a hand while you are here. If neither hand can take it yet (tracking has not found one), it waits on its hook.
        void Give(){if(hammer&&!hammer.held&&!hammer.sending&&director.player&&!director.player.busy)director.player.Give(hammer);}
        public string Line()
        {
            if(broken)return "The glass is gone and nobody is watching. Stay a while, or go when you are ready.";
            return "You are in a fishbowl, and they are all watching. The hammer is in your hand: swing it at the glass. Short swings count.";
        }

        // ---- Each frame
        void Update()
        {
            if(!director||director.currentRoom!=Room)return;
            Give();
            // The water's surface rises and falls by a few millimetres, slowly. Never more: a moving horizon at waist height is no comfort.
            if(water&&!broken)water.localPosition=waterHome+Vector3.up*(Mathf.Sin(Time.time*.7f)*.004f);
        }

        // ---- Striking the glass
        public void PlaySwing(Vector3 at,float speed){if(director)director.PlayAt(swingSound,at,Mathf.Clamp(.25f+speed/10f,.25f,.55f));}
        public bool Strike(Vector3 point,float speed)
        {
            if(broken||!director||director.currentRoom!=Room||Time.time<nextStrike)return false;
            nextStrike=Time.time+StrikeGap;strikes++;LastStrike=point;
            if(director.player)director.player.PulseFor(hammer,Mathf.Clamp(.4f+speed/6f,.4f,1f),strikes>=Strikes?VRPlayer.HapticPattern.Smash:VRPlayer.HapticPattern.Hit);
            director.SmallStep();
            if(strikes>=Strikes){Break(point);return true;}
            var crack=strikes-1<cracks.Length?cracks[strikes-1]:null;
            if(crack){crack.transform.position=point;crack.transform.rotation=Quaternion.LookRotation(Outward(point),Vector3.up);crack.SetActive(true);}
            director.PlayAt(crackSound,point,Mathf.Clamp(.6f+speed/8f,.6f,1f));
            Count();
            director.Say(StrikeLines[Mathf.Min(strikes-1,StrikeLines.Length-1)]);
            return true;
        }
        void Count()
        {
            if(!director)return;
            director.rooms[Room].accepted=broken?Strikes:strikes;director.RefreshProgress();
        }

        // ---- The glass breaks
        void Break(Vector3 point)
        {
            broken=true;Count();
            if(glass)glass.SetActive(false);
            foreach(var c in cracks)if(c)c.SetActive(false);
            foreach(var w in walls)if(w)w.enabled=false;
            director.PlayAt(breakSound,point,1f);director.PlayAt(rushSound,transform.position+Vector3.up*.5f,.9f);
            Scatter();
            director.Say("The glass gives way. The water floods out across the floor.");
            spilling=StartCoroutine(Spill());
        }
        // Pieces of glass all round the bowl, and water bursting out low through the gaps, all of it thrown outward, away from the player.
        void Scatter()
        {
            var random=new System.Random(Time.frameCount);float R()=>(float)random.NextDouble();
            if(shards)shards.Play();if(spray)spray.Play();
            if(shards)for(int i=0;i<160;i++)
            {
                float a=R()*Mathf.PI*2,y=Mathf.Lerp(Bed+.05f,Rim-.05f,R());var out_=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var at=transform.TransformPoint(out_*RadiusAt(y)+Vector3.up*y);
                shards.Emit(new ParticleSystem.EmitParams{position=at,velocity=transform.TransformDirection(out_*Mathf.Lerp(.6f,2.2f,R())+Vector3.up*Mathf.Lerp(-.2f,1f,R())),applyShapeToPosition=false},1);
            }
            if(spray)for(int i=0;i<220;i++)
            {
                float a=R()*Mathf.PI*2,y=Mathf.Lerp(Bed+.05f,WaterLevel-.05f,R());var out_=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var at=transform.TransformPoint(out_*RadiusAt(y)+Vector3.up*y);
                spray.Emit(new ParticleSystem.EmitParams{position=at,velocity=transform.TransformDirection(out_*Mathf.Lerp(1.2f,3.4f,R())+Vector3.up*Mathf.Lerp(0,1.2f,R())),applyShapeToPosition=false},1);
            }
        }
        IEnumerator Spill()
        {
            if(puddle){puddle.gameObject.SetActive(true);puddle.localScale=new Vector3(BaseRadius,1,BaseRadius);}
            bool fading=false;
            for(float t=0;t<Done;t+=Time.deltaTime)
            {
                // The water slumps and drains from round the player's legs; it never rises toward the eyes.
                float drain=Mathf.Clamp01(t/DrainSeconds),s=Mathf.SmoothStep(0,1,drain);
                if(water){water.localPosition=waterHome;water.localScale=new Vector3(1+.5f*s,Mathf.Lerp(1,.02f,s),1+.5f*s);if(drain>=1&&water.gameObject.activeSelf)water.gameObject.SetActive(false);}
                // The puddle runs out fast at first and slows as it thins: the water spreading across the floor.
                float spread=1-Mathf.Pow(1-Mathf.Clamp01(t/SpreadSeconds),3);
                if(puddle){float r=Mathf.Lerp(BaseRadius,PuddleRadius,spread);puddle.localScale=new Vector3(r,1,r);}
                if(t>=FadeAfter)
                {
                    if(!fading){fading=true;director.Say("And with the water gone, so are they. Nobody is watching now.");}
                    ShowGiants(1-Mathf.Clamp01((t-FadeAfter)/FadeSeconds),true);
                }
                yield return null;
            }
            if(water)water.gameObject.SetActive(false);
            if(puddle)puddle.localScale=new Vector3(PuddleRadius,1,PuddleRadius);
            Finish();
        }
        void Finish()
        {
            spilling=null;ShowGiants(0,true);if(giants)giants.SetActive(false);faded=true;
            if(!director)return;
            director.PlayUi(calmSound,.5f);
            if(!director.rooms[Room].complete)director.CompleteRoom(Room);
            else director.Say("The glass is broken again, and nobody is watching. You can come back to this as often as you like.");
        }
        // The giants at full presence (1) or gone (0). Fading swaps each part to its see-through look; at full presence they are solid again.
        void ShowGiants(float alpha,bool fading)
        {
            GiantAlpha=alpha;if(runtimeFading==null)return;
            for(int i=0;i<giantParts.Length;i++)
            {
                var r=giantParts[i];if(!r)continue;
                var see=i<runtimeFading.Length?runtimeFading[i]:null;
                // See-through, they would still throw solid shadows, so fading parts throw none.
                if(!fading||!see){if(i<solidLooks.Length&&solidLooks[i])r.sharedMaterial=solidLooks[i];r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;continue;}
                if(r.sharedMaterial!=see){r.sharedMaterial=see;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
                var c=see.HasProperty("_BaseColor")?see.GetColor("_BaseColor"):see.color;c.a=alpha;
                if(see.HasProperty("_BaseColor"))see.SetColor("_BaseColor",c);else see.color=c;
            }
        }
        void StopSpilling(){if(spilling!=null){StopCoroutine(spilling);spilling=null;}}

        // ---- TRY AGAIN: the bowl is whole and full again, the giants are back, and the chapter stays finished.
        public void ResetRoom()
        {
            if(director&&director.currentRoom==Room&&isActiveAndEnabled)OnArrive();
            else{Remember();Restore();}
        }
        // Leaving halfway through the flood still finishes the chapter: the glass was broken, and that is what counts.
        void OnDisable()
        {
            if(!Application.isPlaying)return;
            if(spilling!=null){StopSpilling();if(director&&broken&&!director.rooms[Room].complete)director.CompleteRoom(Room);}
        }
        void OnDestroy(){if(runtimeFading!=null)foreach(var m in runtimeFading)if(m)Destroy(m);}
    }
}
