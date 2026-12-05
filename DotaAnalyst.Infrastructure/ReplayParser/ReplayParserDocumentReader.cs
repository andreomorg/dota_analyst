using System.Text.Json;
using DotaAnalyst.Domain.Matches;

namespace DotaAnalyst.Infrastructure.ReplayParser;

internal static class ReplayParserDocumentReader
{
    // The document must belong to the requested match; otherwise the parser response is not usable.
    internal static ReplayParserMatchResponse Read(string document, MatchId matchId)
    {
        using var parsed = JsonDocument.Parse(document);
        if (parsed.RootElement.ValueKind != JsonValueKind.Object
            || !parsed.RootElement.TryGetProperty("match", out var match) || match.ValueKind != JsonValueKind.Object
            || !match.TryGetProperty("matchId", out var id) || id.ValueKind != JsonValueKind.String
            || id.GetString() != matchId.ToString())
            throw new InvalidDataException("The replay document belongs to a different or unknown match.");
        return JsonSerializer.Deserialize<ReplayParserMatchResponse>(document, ReplayJson.Options)
            ?? throw new InvalidDataException("Missing replay document.");
    }
}
