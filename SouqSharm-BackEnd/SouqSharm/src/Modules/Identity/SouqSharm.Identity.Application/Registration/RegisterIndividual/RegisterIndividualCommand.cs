using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Application.Registration.RegisterIndividual;

/// <summary>
/// Body of POST /api/identity/register/individual. Only these fields are read: account type, status, verification
/// and confirmation flags are decided by the server (extra JSON fields are ignored).
/// </summary>
public sealed record RegisterIndividualCommand(
    string Email,
    string Phone,
    string Password,
    string FirstName,
    string LastName,
    string PreferredLanguage,
    bool AcceptTerms,
    string TermsVersion,
    string? CaptchaToken = null) : ICommand<RegisterIndividualResponse>
{
    internal RegistrationInput ToInput() =>
        new(Email, Phone, Password, PreferredLanguage, AcceptTerms, TermsVersion, CaptchaToken);

    /// <summary>Never print the password (records include every property in ToString).</summary>
    public override string ToString() => $"{nameof(RegisterIndividualCommand)} {{ Email = {Email} }}";
}

public sealed record RegisterIndividualResponse(Guid UserId, bool IsVerified);
