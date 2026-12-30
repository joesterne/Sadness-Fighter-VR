using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
namespace AfterHours
{
    // The fun house, under a door in the lobby floor. Down there is the lobby again, the other way round: every wall, door, sign and
    // plant is where its mirror image would be, and every colour is turned inside out (cream floor to midnight, deep blue walls to
    // warm sand, gold to blue). It is a place to wander, not a chapter: nothing to finish, nothing to count, nothing to reset.
    // The builder makes the room as a mirrored copy of the finished lobby (see WorldBuilder.FunHouse), so it always matches it.
    // The signs down here say what the lobby's say right now (progress, CONTINUE, the mirror's count), copied over on each visit.
    // The door in the fun house floor, where the lobby's would be in a mirror, goes back up.
    // Lives on the room's root, so it is switched off with the room.
    public class FunHouseRoom : MonoBehaviour
    {
        public const int Room=11;
        public GameDirector director;
        // Lobby signs and their twins down here, in the same order. The way-back hatch has its own wording and is not in the list.
        public TextMeshPro[] lobbyTexts=Array.Empty<TextMeshPro>(), mirrorTexts=Array.Empty<TextMeshPro>();
        // The hatch you dropped through: its label here reads the way back.
        public Interactable wayBack;
        // The hatch's thud as you drop through it.
        public AudioClip drop;
        // Visits since the scene loaded, for the tests.
        [NonSerialized] public int Visits;
        public const string WayBackLabel="BACK UP  /  THE LOBBY";
        static readonly Regex ColourTag=new Regex("<color=#([0-9A-Fa-f]{6})([0-9A-Fa-f]{2})?>");

        // A colour turned inside out. Alpha stays, so see-through things stay see-through.
        public static Color Invert(Color c)=>new Color(1-c.r,1-c.g,1-c.b,c.a);
        // Colours written into a sign's words (<color=#ABC4C5>) are turned inside out too.
        public static string InvertTags(string text)
        {
            if(string.IsNullOrEmpty(text))return text;
            return ColourTag.Replace(text,m=>{ColorUtility.TryParseHtmlString("#"+m.Groups[1].Value,out var c);return "<color=#"+ColorUtility.ToHtmlStringRGB(Invert(c))+m.Groups[2].Value+">";});
        }
        public void OnArrive()
        {
            Visits++;Mirror();
            if(director)director.PlayUi(drop,.55f);
        }
        // Copies what the lobby's signs say now, with their colours turned inside out.
        public void Mirror()
        {
            int n=Mathf.Min(lobbyTexts.Length,mirrorTexts.Length);
            for(int i=0;i<n;i++)if(lobbyTexts[i]&&mirrorTexts[i])
            {
                var words=InvertTags(lobbyTexts[i].text);
                if(mirrorTexts[i].text!=words)mirrorTexts[i].text=words;
            }
        }
        public string Line()=>"The fun house. It is the lobby, the other way round, and every colour is turned inside out. Nothing to do here. Look around, then step on the hatch to go back up.";
        void OnEnable(){if(director&&director.currentRoom==Room)Mirror();}
    }
}
