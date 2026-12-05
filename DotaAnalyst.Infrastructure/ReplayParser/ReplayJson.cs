using System.Text.Json;

namespace DotaAnalyst.Infrastructure.ReplayParser;

public static class ReplayJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
}
