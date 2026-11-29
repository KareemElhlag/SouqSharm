using System.Text.Json.Serialization;
using SouqSharm.SharedKernel.Messaging;

namespace SouqSharm.Identity.Application.Passwords;

/// <summary>Body of POST /api/identity/password/forgot. The code goes to the email or phone that was typed.</summary>
public sealed record ForgotPasswordCommand(string Identifier) : ICommand;

/// <summary>Body of POST /api/identity/password/reset.</summary>
public sealed record ResetPasswordCommand(string Identifier, string Code, string NewPassword) : ICommand
{
    public override string ToString() => nameof(ResetPasswordCommand);
}

/// <summary>Body of POST /api/identity/password/change (signed in). User and session come from the token.</summary>
public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : ICommand
{
    [JsonIgnore]
    public Guid UserId { get; init; }

    [JsonIgnore]
    public Guid SessionId { get; init; }

    public override string ToString() => nameof(ChangePasswordCommand);
}
