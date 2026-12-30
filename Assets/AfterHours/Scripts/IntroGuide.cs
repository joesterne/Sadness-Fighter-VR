using TMPro;
using UnityEngine;
namespace AfterHours
{
    // The first visit: a content note that also asks how to play (standing roomscale, the default, or seated), then pinching and the menu,
    // each taught by doing it once. Shown until finished or skipped.
    public class IntroGuide : MonoBehaviour
    {
        public GameDirector director;
        public TextMeshPro title, body, nextLabel;
        public GameObject next, skip, seated;
        public const string Key="AfterHours.IntroDone";
        public int Step { get; private set; } = -1;
        public bool IsShowing=>gameObject.activeSelf;
        const int MenuStep=2;
        static readonly string[] titles={"Before you begin","Point and pinch","Your menu","Begin anywhere"};
        bool OnDesktop=>director&&director.player&&!director.player.IsXR;
        string Title(int step)=>Title(step,OnDesktop);
        public static string Title(int step,bool desktop)=>step==1&&Wording.Controllers&&!desktop?"Point and squeeze":titles[step];
        static readonly string[] buttons={"PLAY STANDING","GOT IT","","START"};
        string Body(int step)=>Body(step,OnDesktop);
        // The wording for a step, for a desktop mouse or for a headset (hands or controllers, whichever is in use).
        public static string Body(int step,bool desktop)
        {
            switch(step)
            {
                case 0: return "After Hours is about losing a job: the shame, the worry, and what is still true.\nTake a break whenever you like. It is a gentle experience, not a substitute for professional support.\nPlay standing in your space, or seated.";
                case 1: return desktop?"Point with the mouse and click to choose.\nTry it on the button below.":Wording.Choose+"\nTry it on the button below.";
                case 2: return desktop?"Press Tab to open the menu.\nIt has play mode, turning, comfort options and the lobby.":Wording.OpenMenu+"\nIt has play mode, turning, comfort options and the lobby.";
                default: return "Point at a door and choose ENTER, or CONTINUE at the desk.\nEvery small step saves, and earns things to wear at the MIRROR. Stop whenever you like.";
            }
        }
        public void Begin(){Step=0;Show();gameObject.SetActive(true);}
        // On the first card the next button is PLAY STANDING: roomscale, the way the game is made to be played first.
        public void Next(){if(Step<0)return;if(Step==0)Choose(false);Step++;if(Step>=titles.Length)Finish();else Show();}
        // PLAY SEATED on the first card: seated play at the saved eye height, then on to the next card.
        public void ChooseSeated(){if(Step!=0)return;Choose(true);Step++;Show();}
        void Choose(bool seatedPlay){var p=director?director.player:null;if(p&&p.seatedMode!=seatedPlay)p.SetSeated(seatedPlay,false);}
        public void Skip(){Finish();}
        // Leaving the lobby counts as having found your way: the guide closes for good.
        public void Dismiss(){if(!IsShowing)return;gameObject.SetActive(false);Step=-1;PlayerPrefs.SetInt(Key,1);PlayerPrefs.Save();}
        // Hides the guide without marking it done (automated tests).
        public void Hide(){gameObject.SetActive(false);Step=-1;}
        int seenVersion;
        // If the player picks up controllers (or puts them down) while a step is showing, the step's words follow.
        void Update(){if(Step==MenuStep&&director&&director.menu&&director.menu.IsOpen)Next();else if(Step>=0&&seenVersion!=Wording.Version)Show();}
        void Show()
        {
            seenVersion=Wording.Version;title.text=Title(Step);body.text=Body(Step);
            next.SetActive(buttons[Step].Length>0);if(nextLabel)nextLabel.text=buttons[Step];
            // The first card offers the two ways to play in place of SKIP; the later cards can be skipped.
            skip.SetActive(Step>0&&Step<titles.Length-1);if(seated)seated.SetActive(Step==0);
        }
        void Finish()
        {
            gameObject.SetActive(false);Step=-1;PlayerPrefs.SetInt(Key,1);PlayerPrefs.Save();
            if(director)director.Say("Welcome to After Hours. A few minutes is enough. Progress saves after each small step.");
        }
    }
}
