namespace SouqSharm.Identity.Application.Registration.Common;

/// <summary>Throw-away inbox providers (accounts made with them can never be reached again). Subdomains are matched too.</summary>
internal static class DisposableEmailDomains
{
    private static readonly HashSet<string> Domains = new(StringComparer.OrdinalIgnoreCase)
    {
        "mailinator.com", "guerrillamail.com", "guerrillamail.net", "guerrillamail.org", "sharklasers.com", "grr.la",
        "10minutemail.com", "10minutemail.net", "tempmail.com", "temp-mail.org", "temp-mail.io", "tempmail.net",
        "tempmailo.com", "tempr.email", "throwawaymail.com", "yopmail.com", "yopmail.net", "yopmail.fr",
        "trashmail.com", "trashmail.de", "getnada.com", "nada.email", "dispostable.com", "maildrop.cc",
        "mailnesia.com", "mintemail.com", "mohmal.com", "emailondeck.com", "fakeinbox.com", "spamgourmet.com",
        "mailcatch.com", "moakt.com", "burnermail.io", "inboxkitten.com", "minuteinbox.com", "mail.tm",
        "dropmail.me", "emailfake.com", "fakemail.net", "tempinbox.com", "spambox.us", "33mail.com",
    };

    public static bool IsDisposable(string domain)
    {
        var current = domain;
        while (true)
        {
            if (Domains.Contains(current))
            {
                return true;
            }

            var dot = current.IndexOf('.', StringComparison.Ordinal);
            if (dot < 0 || current.IndexOf('.', dot + 1) < 0)
            {
                return false;
            }

            current = current[(dot + 1)..];
        }
    }
}
