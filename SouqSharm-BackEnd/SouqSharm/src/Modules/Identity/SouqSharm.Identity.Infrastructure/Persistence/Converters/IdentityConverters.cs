using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SouqSharm.Identity.Domain.Sessions;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Infrastructure.Persistence.Converters;

// Value objects are stored as their primitive value. Reading back re-runs the domain validation:
// a row that no longer passes it is a data bug and must fail loudly, never be silently accepted.

internal sealed class SessionIdConverter() : ValueConverter<SessionId, Guid>(id => id.Value, value => new SessionId(value));

internal sealed class UserIdConverter() : ValueConverter<UserId, Guid>(id => id.Value, value => new UserId(value));

internal sealed class EmailConverter() : ValueConverter<Email, string>(email => email.Value, value => Read.Value(Email.Create(value), value));

internal sealed class PhoneNumberConverter() : ValueConverter<PhoneNumber, string>(phone => phone.Value, value => Read.Value(PhoneNumber.Create(value), value));

internal sealed class StoreNumberConverter() : ValueConverter<StoreNumber, string>(number => number.Value, value => Read.Value(StoreNumber.Create(value), value));

internal sealed class ActivityCodeConverter() : ValueConverter<ActivityCode, string>(code => code.Value, value => Read.Value(ActivityCode.Create(value), value));

internal static class Read
{
    public static T Value<T>(Result<T> result, string stored) =>
        result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException($"Stored value '{stored}' is not a valid {typeof(T).Name}: {result.Error.Code}");
}
