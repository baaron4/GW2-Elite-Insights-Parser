using System.Diagnostics.CodeAnalysis;
using static GW2EIEvtcParser.LogLogic.LogCategories;
using static GW2EIEvtcParser.MapIDs;
using static GW2EIEvtcParser.ParserHelpers.LogImages;

namespace GW2EIEvtcParser.LogLogic;

internal sealed record DungeonMapInfo(
    string Name,
    SubLogCategory SubCategory,
    string Icon,
    string ReplayMapImage,
    (int width, int height) ReplayMapImageSize,
    (double minX, double minY, double maxX, double maxY) MapRect);

internal static class DungeonMaps
{
    private static readonly Dictionary<int, DungeonMapInfo> _dungeonsByMapID = BuildDungeons();

    private static Dictionary<int, DungeonMapInfo> BuildDungeons()
    {
        var dungeons = new Dictionary<int, DungeonMapInfo>();

        void Register(DungeonMapInfo info, params int[] mapIDs)
        {
            foreach (int mapID in mapIDs)
            {
                dungeons.Add(mapID, info);
            }
        }

        Register(new(
            "Ascalonian Catacombs",
            SubLogCategory.AscalonianCatacombs,
            InstanceIconAscalonianCatacombs,
            CombatReplayAscalonianCatacombs,
            (1319, 1047),
            (-15360, -12288, 15360, 12288)),
            AscalonianCatacombsStory,
            AscalonianCatacombsExplorable);
        Register(new(
            "Caudecus's Manor",
            SubLogCategory.CaudecusManor,
            InstanceIconCaudecusManor,
            CombatReplayCaudecusManor,
            (1058, 670),
            (-12288, -12288, 12288, 12288)),
            CaudecusManorStory,
            CaudecusManorExplorable);
        Register(new(
            "Citadel of Flame",
            SubLogCategory.CitadelOfFlame,
            InstanceIconCitadelOfFlame,
            CombatReplayCitadelOfFlame,
            (1321, 1334),
            (-15360, -15360, 15360, 15360)),
            CitadelOfFlameStory,
            CitadelOfFlameExplorable);
        Register(new(
            "Crucible of Eternity",
            SubLogCategory.CrucibleOfEternity,
            InstanceIconCrucibleOfEternity,
            CombatReplayCrucibleOfEternity,
            (975, 1178),
            (-12288, -15360, 12288, 15360)),
            CrucibleOfEternityStory,
            CrucibleOfEternityExplorable);
        Register(new(
            "Honor of the Waves",
            SubLogCategory.HonorOfTheWaves,
            InstanceIconHonorOfTheWaves,
            CombatReplayHonorOfTheWaves,
            (1230, 780),
            (-15360, -12288, 15360, 15360)),
            HonorOfTheWavesStory,
            HonorOfTheWavesExplorable);
        Register(new(
            "The Ruined City of Arah",
            SubLogCategory.RuinedCityOfArah,
            InstanceIconRuinedCityOfArah,
            CombatReplayRuinedCityOfArah,
            (2540, 2584),
            (-24576, -24576, 24576, 24576)),
            RuinedCityOfArah);
        Register(new(
            "Sorrow's Embrace",
            SubLogCategory.SorrowsEmbrace,
            InstanceIconSorrowsEmbrace,
            CombatReplaySorrowsEmbrace,
            (1410, 1417),
            (-18432, -18432, 18432, 18432)),
            SorrowsEmbraceStory,
            SorrowsEmbraceExplorable);
        Register(new(
            "Twilight Arbor",
            SubLogCategory.TwilightArbor,
            InstanceIconTwilightArbor,
            CombatReplayTwilightArbor,
            (1524, 1328),
            (-15360, -12288, 15360, 12288)),
            TwilightArborStory,
            TwilightArborExplorable);

        return dungeons;
    }

    internal static bool TryGetDungeon(int mapID, [NotNullWhen(true)] out DungeonMapInfo? info)
    {
        return _dungeonsByMapID.TryGetValue(mapID, out info);
    }
}
