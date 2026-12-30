using UnityEditor;
namespace AfterHours.Editor
{
    // Runs the automated checks from the After Hours menu. Each one needs desktop Play Mode, with no headset runtime active.
    public static class AfterHoursTests
    {
        const string Smoke="After Hours/Tests/Run gameplay journey (Play Mode)",Comfort="After Hours/Tests/Run menu and seated checks (Play Mode)",Navigation="After Hours/Tests/Run navigation checks (Play Mode)",Seat="After Hours/Tests/Run airplane-seat checks (Play Mode)",Mirror="After Hours/Tests/Run mirror and wardrobe checks (Play Mode)",Ocean="After Hours/Tests/Run ocean, clean mode and night checks (Play Mode)",Throw="After Hours/Tests/Run throwing, controllers and Quest 2 checks (Play Mode)",Text="After Hours/Tests/Run text visibility checks (Play Mode)",Ambush="After Hours/Tests/Run ambush chapter checks (Play Mode)",AddOns="After Hours/Tests/Run outfit add-on checks (Play Mode)",Web="After Hours/Tests/Run NDA web chapter checks (Play Mode)",Tower="After Hours/Tests/Run rooftop block tower checks (Play Mode)",Reset="After Hours/Tests/Run room reset and binder menu checks (Play Mode)",Fishbowl="After Hours/Tests/Run Fishbowl chapter checks (Play Mode)",FunHouse="After Hours/Tests/Run fun house checks (Play Mode)",Roomscale="After Hours/Tests/Run roomscale and play mode checks (Play Mode)";
        [MenuItem(Smoke,false,2000)] static void RunSmoke()=>AfterHoursSmoke.Start();
        [MenuItem(Comfort,false,2001)] static void RunComfort()=>ComfortValidation.Start();
        [MenuItem(Navigation,false,2002)] static void RunNavigation()=>NavigationValidation.Start();
        [MenuItem(Seat,false,2003)] static void RunSeat()=>SeatedReachValidation.Start();
        [MenuItem(Mirror,false,2004)] static void RunMirror()=>WardrobeValidation.Start();
        [MenuItem(Ocean,false,2005)] static void RunOcean()=>OceanValidation.Start();
        [MenuItem(Throw,false,2006)] static void RunThrow()=>ThrowValidation.Start();
        [MenuItem(Text,false,2007)] static void RunText()=>TextVisibilityValidation.Start();
        [MenuItem(Ambush,false,2008)] static void RunAmbush()=>AmbushValidation.Start();
        [MenuItem(AddOns,false,2009)] static void RunAddOns()=>AddOnValidation.Start();
        [MenuItem(Web,false,2010)] static void RunWeb()=>WebValidation.Start();
        [MenuItem(Tower,false,2011)] static void RunTower()=>TowerValidation.Start();
        [MenuItem(Reset,false,2012)] static void RunReset()=>ResetValidation.Start();
        [MenuItem(Fishbowl,false,2013)] static void RunFishbowl()=>FishbowlValidation.Start();
        [MenuItem(FunHouse,false,2014)] static void RunFunHouse()=>FunHouseValidation.Start();
        [MenuItem(Roomscale,false,2015)] static void RunRoomscale()=>RoomscaleValidation.Start();
        [MenuItem(Smoke,true)][MenuItem(Comfort,true)][MenuItem(Navigation,true)][MenuItem(Seat,true)][MenuItem(Mirror,true)][MenuItem(Ocean,true)][MenuItem(Throw,true)][MenuItem(Text,true)][MenuItem(Ambush,true)][MenuItem(AddOns,true)][MenuItem(Web,true)][MenuItem(Tower,true)][MenuItem(Reset,true)][MenuItem(Fishbowl,true)][MenuItem(FunHouse,true)][MenuItem(Roomscale,true)] static bool InPlayMode()=>EditorApplication.isPlaying;
    }
}
