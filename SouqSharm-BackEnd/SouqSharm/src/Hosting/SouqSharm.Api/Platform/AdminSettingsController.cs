using Microsoft.AspNetCore.Mvc;
using SouqSharm.Api.Shared.Controllers;
using SouqSharm.Api.Shared.Security;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Api.Platform;

/// <summary>Team dashboard: platform settings that can change without a deploy.</summary>
[Route("api/admin/settings")]
[RequirePermission(StaffPermissions.SettingsManage)]
public sealed class AdminSettingsController : ApiControllerBase
{
    [EndpointSummary("Get the runtime platform settings.")]
    [EndpointDescription("Who: staff with settings.manage. The team WhatsApp number (orders and bookings), the purchase and booking request message per language, and the enabled languages. Each value says where it comes from: database (changed here) or appsettings (the default), with when and by whom it was changed. supportedLanguages lists the languages that can be enabled. Secrets (JWT keys, signing keys, SMTP) are never stored or shown here.")]
    [HttpGet]
    [ProducesResponseType<PlatformSettingsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get([FromServices] PlatformSettingsService settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Ok(await settings.GetAsync(cancellationToken));
    }

    [EndpointSummary("Change runtime platform settings.")]
    [EndpointDescription("Who: staff with settings.manage. Only the fields sent change (null leaves a setting as it is); reset lists settings to remove from the database so the appsettings value applies again (whatsAppNumber, orderMessageTemplates, bookingMessageTemplates, languages). Rules: whatsAppNumber in international format (+ then 8-15 digits); languages at least one, only from supportedLanguages; message templates per supported language, 1-1000 characters, with {orders} (purchase) or {bookings} (booking) and optionally {name}, no other placeholder. The new values apply at once on this server and within a minute on the others. Every change is audited with its old and new value. Returns the settings as GET does. Body example: {\"whatsAppNumber\":\"+201001234567\",\"languages\":[\"ar\",\"en\"]}.")]
    [HttpPut]
    [ProducesResponseType<PlatformSettingsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Update(
        UpdatePlatformSettingsBody body,
        [FromServices] PlatformSettingsService settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(settings);
        return FromResult(await settings.UpdateAsync(body, User.UserId(), cancellationToken), value => Ok(value));
    }
}
