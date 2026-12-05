using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.Commerce.Application.Abstractions;
using SouqSharm.Commerce.Application.Orders;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedServices.Contracts.ExchangeRates;

namespace SouqSharm.Commerce.Infrastructure.Services;

/// <summary>
/// Commerce settings from configuration ("Commerce" section) until the settings store (S2) exists:
/// Commerce:WhatsAppNumber, Commerce:MessageTemplates:{ar|en|ru}, Commerce:RequestedExpiryHours (default 48).
/// </summary>
internal sealed class ConfigurationCommerceSettings(IConfiguration configuration) : ICommerceSettings
{
    public const string SectionName = "Commerce";

    public Task<CommerceSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var section = configuration.GetSection(SectionName);
        var templates = section.GetSection("MessageTemplates").GetChildren()
            .Where(c => !string.IsNullOrWhiteSpace(c.Value))
            .ToDictionary(c => c.Key, c => c.Value!, StringComparer.OrdinalIgnoreCase);
        var hours = int.TryParse(section["RequestedExpiryHours"], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var h) && h > 0 ? h : 48;

        return Task.FromResult(new CommerceSettings(section["WhatsAppNumber"] ?? string.Empty, templates, TimeSpan.FromHours(hours)));
    }
}

/// <summary>No exchange-rate provider chosen yet: every estimate is skipped (purchases are never blocked).</summary>
internal sealed class NoExchangeRates : IExchangeRates
{
    public Task<ExchangeRate?> GetAsync(Currency from, Currency to, CancellationToken cancellationToken = default) =>
        Task.FromResult<ExchangeRate?>(null);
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
