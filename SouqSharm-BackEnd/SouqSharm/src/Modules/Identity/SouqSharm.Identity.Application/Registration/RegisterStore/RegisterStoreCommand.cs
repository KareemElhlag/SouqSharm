using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Application.Registration.RegisterStore;

/// <summary>
/// Body of POST /api/identity/register/store. The store is the account: its name (per language, e.g. {"ar":"…","en":"…"})
/// and its first activity; the owner's name is recorded. Store number, status and verification are set by the server.
/// </summary>
public sealed record RegisterStoreCommand(
    string Email,
    string Phone,
    string Password,
    IReadOnlyDictionary<string, string> StoreName,
    string OwnerName,
    string Activity,
    string PreferredLanguage,
    bool AcceptTerms,
    string TermsVersion,
    string? CaptchaToken = null) : ICommand<RegisterStoreResponse>
{
    internal RegistrationInput ToInput() =>
        new(Email, Phone, Password, PreferredLanguage, AcceptTerms, TermsVersion, CaptchaToken);

    public override string ToString() => $"{nameof(RegisterStoreCommand)} {{ Email = {Email} }}";
}

public sealed record RegisterStoreResponse(Guid UserId, string StoreNumber, string VerificationStatus, bool IsVerified);
