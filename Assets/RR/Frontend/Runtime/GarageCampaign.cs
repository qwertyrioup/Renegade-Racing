using System;

namespace RR.Frontend
{
    public sealed class CampaignStage
    {
        public readonly int Level, PlaceTarget, BonusTarget, BonusCoins;
        public readonly string Title, BonusType, BonusCar;
        public int Next => Level == GarageCampaign.OriginalCount ? 0 : Level < GarageCampaign.Count ? Level + 1 : 0;

        public CampaignStage(int level, string title, int place, string bonus, int target, int coins, string car)
        {
            Level = level;
            Title = title;
            PlaceTarget = place;
            BonusType = bonus;
            BonusTarget = target;
            BonusCoins = coins;
            BonusCar = car;
        }

        public string Requirement => PlaceTarget == 1 ? "Win the race" : $"Finish {GarageCampaign.Ordinal(PlaceTarget)} or better";
        public bool Qualifies(int place) => place > 0 && place <= PlaceTarget;
        public bool BonusQualifies(float progress) => BonusTarget > 0 &&
            (BonusType == "position" ? progress > 0 && progress <= BonusTarget : progress >= BonusTarget);
        public string BonusRequirement => BonusType switch
        {
            "position" => $"Finish {GarageCampaign.Ordinal(BonusTarget)} or better",
            "frontFlips" => $"Perform {BonusTarget} front flips",
            "backFlips" => $"Perform {BonusTarget} backflips",
            "comboTotal" => $"Perform {BonusTarget} combos",
            "comboBest" => $"Earn a combo x{BonusTarget}",
            "invertTotal" => $"Perform {BonusTarget} inversions",
            "backWheelieTotalTime" => $"Back wheelie for {BonusTarget} s total",
            "frontWheelieTotalTime" => $"Front wheelie for {BonusTarget} s total",
            "SmashBoxes" => $"Smash {BonusTarget} boxes",
            "SmashGlass" => $"Smash {BonusTarget} glass panes",
            "SmashSnowMen" => $"Smash {BonusTarget} snowmen",
            "KnockOverCollidables" => $"Knock over {BonusTarget} props",
            "CollectPeople" => $"Collect {BonusTarget} passengers with Routemaster",
            "SellIceCream" => $"Sell {BonusTarget} ice creams with Mr Whiffy",
            "TrafficLights" => $"Pass {BonusTarget} green lights",
            "turboLevelBest" => $"Reach turbo level {BonusTarget}",
            _ => ""
        };
    }

    public static class GarageCampaign
    {
        // Flash XML stores internal IDs in a different order. Rows below use
        // the published level numbers and their matching Unity scene numbers.
        public const int Count = 24;
        public const int OriginalCount = 18;
        private static readonly CampaignStage[] Stages =
        {
            new CampaignStage(1, "Start Your Engines", 6, "frontFlips", 5, 200, ""),
            new CampaignStage(2, "Storm Chasing", 6, "backFlips", 10, 0, "the_duke"),
            new CampaignStage(3, "Park Life", 6, "SmashBoxes", 35, 100, ""),
            new CampaignStage(4, "Moonlighting", 5, "backWheelieTotalTime", 5, 0, "micro_machine"),
            new CampaignStage(5, "Stunt Caves", 5, "comboTotal", 4, 110, ""),
            new CampaignStage(6, "Snow Drifting", 5, "SmashSnowMen", 17, 0, "mr_whiffy"),
            new CampaignStage(7, "Loop The Loop", 4, "KnockOverCollidables", 20, 120, ""),
            new CampaignStage(8, "Humpback Hills", 4, "SmashGlass", 60, 0, "death_ink"),
            new CampaignStage(9, "Hill Start", 4, "TrafficLights", 5, 130, ""),
            new CampaignStage(10, "Going Underground", 3, "position", 6, 0, "routemaster"),
            new CampaignStage(11, "The Bus Lane", 6, "CollectPeople", 16, 140, ""),
            new CampaignStage(12, "Ski Jumps", 3, "comboBest", 2, 0, "big_blue"),
            new CampaignStage(13, "Half-Pipe City", 2, "invertTotal", 6, 150, ""),
            new CampaignStage(14, "Crossroads", 2, "frontWheelieTotalTime", 15, 0, "the_delorean"),
            new CampaignStage(15, "In The Country", 2, "SellIceCream", 16, 165, ""),
            new CampaignStage(16, "Downhill Dash", 2, "turboLevelBest", 10, 0, "bandit"),
            new CampaignStage(17, "Rocky Road", 2, "TrafficLights", 6, 180, ""),
            new CampaignStage(18, "Stump Cross Caverns", 1, "KnockOverCollidables", 20, 200, ""),
            new CampaignStage(19, "Desert Stunt Run", 6, "frontFlips", 5, 0, ""),
            new CampaignStage(20, "Canyon Breaker", 6, "frontFlips", 5, 0, ""),
            new CampaignStage(21, "Desert Immortal", 6, "frontFlips", 5, 0, ""),
            new CampaignStage(22, "Thunder Ridge Intro", 6, "frontFlips", 5, 0, ""),
            new CampaignStage(23, "Ridgebreaker Pass", 6, "frontFlips", 5, 0, ""),
            new CampaignStage(24, "Storm Summit", 6, "frontFlips", 5, 0, ""),
        };
        public static CampaignStage Stage(int level) => level >= 1 && level <= Count ? Stages[level - 1] : null;
        private static readonly string[] ClassicBriefings =
        {
            "Start your engine and be prepared for the race of your life",
            "Action packed level with a giant jump and stormy weather",
            "Picnic time",
            "A twisty turny level, with a giant loop the loop",
            "Speed your way down to the depths of the stunt caves, watch our for the giant rock falls!",
            "A slippy slidey level. Try and squish the snowmen!",
            "A totally loopy level with little room for error, make sure you get a good start",
            "The hills are alive with the sound of engines!",
            "A storm is brewing. Get to the finish line as fast as possible, but don't forget to stop at the traffic lights",
            "Try not to flip your car as you travel deep underground in this tricky level",
            "Get ready on the jump button. This level has lots of obstacles in the road to navigate",
            "Two Giant Ski jumps and a whole heap of fun. Can you get a perfect landing?",
            "Half-Pipes as far as the eye can see. Choose a fast car to get clean over the jumps",
            "Find the fastest route and avoid the cracks in the road",
            "Time for a quiet drive in the country",
            "Make a dash for the finish line in this action packed level",
            "Lots of roadworks and bumps in the road, get ready on that jump button",
            "Hard level with lots of twists and turns, use small cars with a fast spin speed",
        };

        public static string Briefing(int level) => level is >= 1 and <= 18 ? ClassicBriefings[level - 1] : "";

        private static readonly int[] PlacePrizes = { 60, 40, 30, 20, 10, 5 };
        public static int PlacePrize(int place) => place >= 1 && place <= PlacePrizes.Length
            ? PlacePrizes[place - 1] : 0;

        public static string Ordinal(int number)
        {
            int ones = number % 10;
            string suffix = number % 100 is >= 11 and <= 13 ? "th" :
                ones == 1 ? "st" : ones == 2 ? "nd" : ones == 3 ? "rd" : "th";
            return number + suffix;
        }
    }
}
