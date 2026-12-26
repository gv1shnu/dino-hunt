using DinoHunt.Arena;
using DinoHunt.Core;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>The side a person plays on.</summary>
    public enum PlayerSide { Blue, Red, Raptors }

    /// <summary>
    /// Remembers the last match setup between sessions. Loading goes through the MatchSetup
    /// constructor, so a stale or hand-edited value can never start an illegal match.
    /// </summary>
    public static class MatchSetupPrefs
    {
        public const string SoldiersKey = "DinoHunt.Setup.SoldiersPerTeam";
        public const string EggsKey = "DinoHunt.Setup.Eggs";
        public const string RaptorsKey = "DinoHunt.Setup.Raptors";

        public const string RoundsKey = "DinoHunt.Setup.Rounds";
        public const string AimKey = "DinoHunt.Setup.Aim";

        public const string TeamKey = "DinoHunt.Setup.Team";

        /// <summary>A new key: choices saved before the fallen base became the usual map no longer count.</summary>
        public const string MapKey = "DinoHunt.Setup.MapChoice";

        public static ArenaMap LoadMap() =>
            PlayerPrefs.GetInt(MapKey, (int)ArenaMap.FallenBase) == (int)ArenaMap.Random ? ArenaMap.Random : ArenaMap.FallenBase;

        public static void SaveMap(ArenaMap map)
        {
            PlayerPrefs.SetInt(MapKey, (int)map);
            PlayerPrefs.Save();
        }

        /// <summary>The side the player fights on.</summary>
        public static PlayerSide LoadSide()
        {
            int side = PlayerPrefs.GetInt(TeamKey, 0);
            return side == 1 ? PlayerSide.Red : side == 2 ? PlayerSide.Raptors : PlayerSide.Blue;
        }

        public static void SaveSide(PlayerSide side)
        {
            PlayerPrefs.SetInt(TeamKey, (int)side);
            PlayerPrefs.Save();
        }

        /// <summary>Soldiers and raptors are each taught once, by a first match or by a real one.</summary>
        public static bool Knows(PlayerSide side) => PlayerPrefs.GetInt(KnowsKey(side), 0) == 1;

        public static void SaveKnows(PlayerSide side)
        {
            PlayerPrefs.SetInt(KnowsKey(side), 1);
            PlayerPrefs.Save();
        }

        private static string KnowsKey(PlayerSide side) => side == PlayerSide.Raptors ? "DinoHunt.Knows.Raptor" : "DinoHunt.Knows.Soldier";

        public static MatchSetup Load()
        {
            MatchSetup d = MatchSetup.Default;
            return new MatchSetup(
                PlayerPrefs.GetInt(SoldiersKey, d.SoldiersPerTeam),
                PlayerPrefs.GetInt(EggsKey, d.Eggs),
                PlayerPrefs.GetInt(RaptorsKey, d.Raptors),
                PlayerPrefs.GetInt(RoundsKey, d.Rounds),
                (AimLevel)PlayerPrefs.GetInt(AimKey, (int)AimLevel.Easy)); // someone's first match is an easy one
        }

        public static void Save(MatchSetup setup)
        {
            PlayerPrefs.SetInt(SoldiersKey, setup.SoldiersPerTeam);
            PlayerPrefs.SetInt(EggsKey, setup.Eggs);
            PlayerPrefs.SetInt(RaptorsKey, setup.Raptors);
            PlayerPrefs.SetInt(RoundsKey, setup.Rounds);
            PlayerPrefs.SetInt(AimKey, (int)setup.Aim);
            PlayerPrefs.Save(); // a browser tab can close without a clean quit, so write now
        }
    }
}
