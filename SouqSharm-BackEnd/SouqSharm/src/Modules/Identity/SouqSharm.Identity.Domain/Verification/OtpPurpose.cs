namespace SouqSharm.Identity.Domain.Verification;

/// <summary>What a one-time code proves. A code for one purpose is useless for another.</summary>
public enum OtpPurpose
{
    EmailVerification = 1,
    PhoneVerification = 2,
    PasswordReset = 3,
}

public enum OtpChannel
{
    Email = 1,
    Sms = 2,
}
