namespace FesticalDoomsday.Server.Api;

public sealed class TelegramConfigurationRequest
{
    public string? BotToken { get; init; }
    public bool? DisableBot { get; init; }
    public IReadOnlyList<long>? SuperAdminIds { get; init; }
    public Dictionary<string, List<long>>? GroupManagerIds { get; init; }
}
