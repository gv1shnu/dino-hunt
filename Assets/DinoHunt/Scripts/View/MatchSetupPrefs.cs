using DinoHunt.Arena;
using DinoHunt.Core;
using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>
    /// Remembers the last match setup between sessions. Loading goes through the MatchSetup
    /// constructor, so a stale or hand-edited value can never start an illegal match.
    /// </summary>
    public static class MatchSetupPrefs
    {
        public const string SoldiersKey = "DinoHunt.Setup.SoldiersPerTeam";
        public const string EggsKey = "DinoHunt.Setup.Eggs";
        public const string RaptorsKey = "DinoHunt.Setup.Raptors";

        /// <summary>A new key: choices saved before the fallen base became the usual map no longer count.</summary>
        public const string MapKey = "DinoHunt.Setup.MapChoice";

        public static ArenaMap LoadMap() =>
            PlayerPrefs.GetInt(MapKey, (int)ArenaMap.FallenBase) == (int)ArenaMap.Random ? ArenaMap.Random : ArenaMap.FallenBase;

        public static void SaveMap(ArenaMap map)
        {
            PlayerPrefs.SetInt(MapKey, (int)map);
            PlayerPrefs.Save();
        }

        public static MatchSetup Load()
        {
            MatchSetup d = MatchSetup.Default;
            return new MatchSetup(
                PlayerPrefs.GetInt(SoldiersKey, d.SoldiersPerTeam),
                PlayerPrefs.GetInt(EggsKey, d.Eggs),
                PlayerPrefs.GetInt(RaptorsKey, d.Raptors));
        }

        public static void Save(MatchSetup setup)
        {
            PlayerPrefs.SetInt(SoldiersKey, setup.SoldiersPerTeam);
            PlayerPrefs.SetInt(EggsKey, setup.Eggs);
            PlayerPrefs.SetInt(RaptorsKey, setup.Raptors);
            PlayerPrefs.Save(); // a browser tab can close without a clean quit, so write now
        }
    }
}
