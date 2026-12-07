using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SouqSharm.Bookables.Application.Abstractions;
using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Bookables.Infrastructure.Services;

/// <summary>
/// Settings: the team's runtime values first (GET/PUT /api/admin/settings: one WhatsApp number for orders and bookings,
/// the booking message templates), then configuration ("Bookables" section): Bookables:WhatsAppNumber
/// (empty = Commerce:WhatsAppNumber), Bookables:MessageTemplates:{ar|en|ru}, Bookables:RequestedExpiryHours (default 48).
/// </summary>
internal sealed class ConfigurationBookablesSettings(IConfiguration configuration, IPlatformSettingsOverrides overrides) : IBookablesSettings
{
    public const string SectionName = "Bookables";

    public Task<BookablesSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var section = configuration.GetSection(SectionName);
        var templates = section.GetSection("MessageTemplates").GetChildren()
            .Where(c => !string.IsNullOrWhiteSpace(c.Value))
            .ToDictionary(c => c.Key, c => c.Value!, StringComparer.OrdinalIgnoreCase);
        var hours = int.TryParse(section["RequestedExpiryHours"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var h) && h > 0 ? h : 48;
        var number = section["WhatsAppNumber"];
        if (string.IsNullOrWhiteSpace(number))
        {
            number = configuration["Commerce:WhatsAppNumber"];
        }

        var runtime = overrides.Current;
        return Task.FromResult(new BookablesSettings(
            runtime.WhatsAppNumber ?? number ?? string.Empty,
            runtime.BookingMessageTemplates is { Count: > 0 } stored ? new Dictionary<string, string>(stored, StringComparer.OrdinalIgnoreCase) : templates,
            TimeSpan.FromHours(hours)));
    }
}

/// <summary>Every 15 minutes: cancels booking requests left in Requested past the expiry.</summary>
internal sealed partial class BookingExpiryJob(IServiceScopeFactory scopes, ILogger<BookingExpiryJob> logger) : BackgroundService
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
                var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<ExpireStaleBookingsCommand, int>>();
                var result = await handler.HandleAsync(new ExpireStaleBookingsCommand(), stoppingToken).ConfigureAwait(false);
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Expired {Count} booking request(s) left in Requested.")]
    private partial void LogExpired(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Booking request expiry failed; retrying at the next tick.")]
    private partial void LogFailed(Exception exception);
}
