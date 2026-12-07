using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Application.Orders;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Commerce.Infrastructure.Services;

/// <summary>
/// Commerce settings: the team's runtime values first (GET/PUT /api/admin/settings: WhatsApp number, message templates),
/// then configuration ("Commerce" section): Commerce:WhatsAppNumber, Commerce:MessageTemplates:{ar|en|ru},
/// Commerce:RequestedExpiryHours (default 48, configuration only).
/// </summary>
internal sealed class ConfigurationCommerceSettings(IConfiguration configuration, IPlatformSettingsOverrides overrides) : ICommerceSettings
{
    public const string SectionName = "Commerce";

    public Task<CommerceSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var section = configuration.GetSection(SectionName);
        var templates = section.GetSection("MessageTemplates").GetChildren()
            .Where(c => !string.IsNullOrWhiteSpace(c.Value))
            .ToDictionary(c => c.Key, c => c.Value!, StringComparer.OrdinalIgnoreCase);
        var hours = int.TryParse(section["RequestedExpiryHours"], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var h) && h > 0 ? h : 48;

        var runtime = overrides.Current;
        return Task.FromResult(new CommerceSettings(
            runtime.WhatsAppNumber ?? section["WhatsAppNumber"] ?? string.Empty,
            runtime.OrderMessageTemplates is { Count: > 0 } stored ? new Dictionary<string, string>(stored, StringComparer.OrdinalIgnoreCase) : templates,
            TimeSpan.FromHours(hours)));
    }
}

/// <summary>Every 15 minutes: cancels requests left in Requested past the expiry (Q9) and gives their stock back.</summary>
internal sealed partial class OrderExpiryJob(IServiceScopeFactory scopes, ILogger<OrderExpiryJob> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<ExpireStaleOrdersCommand, int>>();
                var result = await handler.HandleAsync(new ExpireStaleOrdersCommand(), stoppingToken).ConfigureAwait(false);
                if (result.IsSuccess && result.Value > 0)
                {
                    LogExpired(result.Value);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Expired {Count} purchase request(s) left in Requested.")]
    private partial void LogExpired(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Purchase request expiry failed; retrying at the next tick.")]
    private partial void LogFailed(Exception exception);
}
