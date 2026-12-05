using InformadoRSS.Storage;
using Microsoft.AspNetCore.Mvc;

namespace InformadoRSS.Api;

public static class ConfigEndpoints
{
    /// <summary>
    /// Maps <c>GET /api/config/export</c>: the feeds, routes, destinations and settings as an indented JSON download.
    /// Settings that <see cref="SettingsEndpoints.IsSecret"/> flags as credentials are left out.
    /// </summary>
    public static IEndpointRouteBuilder MapConfigApi(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/config/export", ExportAsync);
        return endpoints;
    }

    private static async Task<IResult> ExportAsync(
        [FromServices] ConfigurationTransfer transfer,
        [FromServices] IEnumerable<SettingDefinition> definitions,
        CancellationToken cancellationToken)
    {
        var snapshot = await transfer.ExportAsync(cancellationToken);
        var byKey = definitions.GroupBy(d => d.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var settings = snapshot.Settings
            .Where(pair => !SettingsEndpoints.IsSecret(pair.Key, byKey.GetValueOrDefault(pair.Key)))
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            snapshot with { Settings = settings }, StorageJsonContext.Default.ConfigurationSnapshot);
        return Results.File(bytes, "application/json", $"informadorss-config-{DateTime.UtcNow:yyyy-MM-dd}.json");
    }
}
