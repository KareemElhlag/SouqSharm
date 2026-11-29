namespace SouqSharm.Identity.Application.Registration.Common;

/// <summary>
/// Most common leaked passwords (international + local patterns), compared case-insensitively.
/// Short on purpose: the length rule already removes most weak ones; this blocks the famous 8+ character ones.
/// </summary>
internal static class CommonPasswords
{
    private static readonly HashSet<string> Values = new(StringComparer.OrdinalIgnoreCase)
    {
        "12345678", "123456789", "1234567890", "12341234", "11223344", "123123123", "87654321", "01234567",
        "00000000", "11111111", "12121212", "88888888", "99999999", "147258369", "123456789a", "1q2w3e4r",
        "1q2w3e4r5t", "qwertyui", "qwertyuiop", "qwerty123", "qwerty1234", "asdfghjk", "asdfghjkl", "zxcvbnm1",
        "password", "password1", "password12", "password123", "passw0rd", "p@ssw0rd", "p@ssword", "pass1234",
        "iloveyou", "iloveyou1", "sunshine", "princess", "football", "baseball", "superman", "starwars",
        "welcome1", "welcome123", "letmein1", "trustno1", "dragon123", "monkey123", "abc12345", "abcd1234",
        "aa123456", "a1234567", "admin123", "administrator", "changeme", "computer", "internet", "whatever",
        "michael1", "jennifer", "1qaz2wsx", "zaq12wsx", "q1w2e3r4", "q1w2e3r4t5", "azerty123", "123qweasd",
        "qweasdzxc", "1234qwer", "qwer1234", "default1", "master123", "shadow123",
        // Local patterns
        "egypt123", "egypt2026", "misr1234", "cairo123", "ahmed123", "ahmed1234", "mohamed123", "mohamed1234",
        "mahmoud123", "mostafa123", "mohammed123", "allah1234", "allahakbar", "bismillah", "alhamdulillah",
        "sharm123", "sharm2026", "souqsharm", "souqsharm1", "souqsharm123", "01000000000", "01010101",
        "riyadh123", "saudi123", "ksa12345",
    };

    public static bool Contains(string password) => Values.Contains(password);
}
