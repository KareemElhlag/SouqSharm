using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.SharedServices.Contracts.Notifications;
using SouqSharm.SharedServices.Contracts.Providers;
using SouqSharm.SharedServices.Notifications.Development;
using SouqSharm.SharedServices.Notifications.Email;
using SouqSharm.SharedServices.Notifications.Queue;

namespace SouqSharm.SharedServices.Notifications;

public static class NotificationsServiceCollectionExtensions
{
    /// <summary>
    /// Outgoing email/SMS: background queue + dispatcher and the providers.
    /// <c>Notifications:UseDevelopmentSenders=true</c> (Development) registers the "log" senders and the message log.
    /// Otherwise SMTP is registered when <c>Notifications:Smtp:Host</c> is set (startup fails without an email provider).
    /// SMS is optional until phone verification is enabled (docs/build/09-otp-and-passwords.md).
    /// Pick providers with Providers:EmailSender:Default / Providers:SmsSender:Default when several exist.
    /// </summary>
    public static IServiceCollection AddNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton<ChannelOutgoingMessageQueue>();
        services.AddSingleton<IOutgoingMessageQueue>(sp => sp.GetRequiredService<ChannelOutgoingMessageQueue>());
        services.AddHostedService<OutgoingMessageDispatcher>();

        if (configuration.GetValue<bool>("Notifications:UseDevelopmentSenders"))
        {
            services.AddSingleton<DevelopmentMessageLog>();
            services.AddProvider<IEmailSender, LogEmailSender>();
            services.AddProvider<ISmsSender, LogSmsSender>();
        }

        services.Configure<SmtpSettings>(configuration.GetSection(SmtpSettings.SectionName));
        if (!string.IsNullOrWhiteSpace(configuration[$"{SmtpSettings.SectionName}:Host"]))
        {
            services.AddProvider<IEmailSender, SmtpEmailSender>();
        }

        return services;
    }
}
