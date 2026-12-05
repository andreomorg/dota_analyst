using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DotaAnalyst.Domain.Analysis;
using DotaAnalyst.Domain.Matches;
using DotaAnalyst.Domain.Replays;
using DotaAnalyst.Domain.Stats;

namespace DotaAnalyst.Infrastructure.ReplayParser;

// Each hero's position samples with vitals and facing when available.
internal static partial class ReplayParserMappings
{
    // Shared adapter for the Go position contract.
    internal static IReadOnlyList<HeroPositions> ReadPositions(ReplayParserMatchResponse response)
    {
        var heroOf = Required(response.Players, "players").Select(p => p ?? throw Empty("player"))
            .ToDictionary(p => p.Player ?? throw Missing("players.player"), p => p.HeroId ?? throw Missing("players.heroId"));
        return Required(response.Timelines?.Positions, "timelines.positions")
            .Select(entry => entry ?? throw Empty("positions entry"))
            .Select(entry => new HeroPositions(
                heroOf.TryGetValue(entry.Player ?? throw Missing("positions.player"), out var hero)
                    ? hero : throw new InvalidDataException($"Unknown player {entry.Player}."),
                WithFacing(WithVitals(Required(entry.Samples, "positions.samples").Select(ToPositionSample).ToList(),
                    entry.Vitals), entry.Facing)))
            .ToArray();
    }

    // X29: integer yaw degrees (or null) parallel to the samples; older documents have none.
    private static List<PositionSample> WithFacing(List<PositionSample> samples, IReadOnlyList<JsonElement>? facing)
    {
        if (facing is null)
        {
            return samples;
        }

        if (facing.Count != samples.Count)
        {
            throw new InvalidDataException("positions.facing needs one entry per sample.");
        }

        return samples.Zip(facing, (sample, yaw) => yaw.ValueKind switch
        {
            JsonValueKind.Null => sample,
            JsonValueKind.Number when yaw.TryGetInt32(out var degrees) && degrees is >= 0 and < 360 => sample with { Facing = degrees },
            _ => throw new InvalidDataException("A facing is not an integer 0–359 or null."),
        }).ToList();
    }

    // Older documents have no vitals: the samples stay as they are. Newer ones have one per sample, in the same order.
    private static List<PositionSample> WithVitals(List<PositionSample> samples, IReadOnlyList<JsonElement>? vitals)
    {
        if (vitals is null)
        {
            return samples;
        }

        if (vitals.Count != samples.Count)
        {
            throw new InvalidDataException("positions.vitals needs one entry per sample.");
        }

        return samples.Zip(vitals, (sample, tuple) => sample with { Vitals = ToVitals(tuple) }).ToList();
    }

    // [health, maxHealth, mana, maxMana, visibleToEnemies (0/1), unitState, gold], each a whole number or null.
    private static HeroVitals ToVitals(JsonElement tuple)
    {
        if (tuple.ValueKind != JsonValueKind.Array || tuple.GetArrayLength() != 7
            || tuple.EnumerateArray().Any(value => value.ValueKind is not (JsonValueKind.Number or JsonValueKind.Null)))
        {
            throw new InvalidDataException(
                "A vitals entry is not [health, maxHealth, mana, maxMana, visibleToEnemies, unitState, gold].");
        }

        int? At(int index) => tuple[index].ValueKind == JsonValueKind.Null ? null : (int)Math.Round(tuple[index].GetDouble());
        if (At(0) is < 0 || At(1) is < 0 || At(2) is < 0 || At(3) is < 0 || At(6) is < 0 || At(4) is not (null or 0 or 1))
        {
            throw new InvalidDataException("Health, mana and gold can't be negative; visibleToEnemies is 0 or 1.");
        }

        return new HeroVitals(At(0), At(1), At(2), At(3), At(4) is { } seen ? seen == 1 : null, At(5), At(6));
    }

    // [t, x, y] -> a position sample.
    private static PositionSample ToPositionSample(JsonElement tuple)
    {
        if (tuple.ValueKind != JsonValueKind.Array || tuple.GetArrayLength() != 3
            || tuple.EnumerateArray().Any(value => value.ValueKind != JsonValueKind.Number))
        {
            throw new InvalidDataException("A position is not [t, x, y].");
        }

        return new PositionSample(
            (int)Math.Round(tuple[0].GetDouble()), (int)Math.Round(tuple[1].GetDouble()), (int)Math.Round(tuple[2].GetDouble()));
    }
}
