using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Registration.RegisterStore;

internal sealed class RegisterStoreHandler(
    AccountRegistrar registrar,
    IStoreRepository stores,
    IActivityTypeReader activityTypes,
    IClock clock) : ICommandHandler<RegisterStoreCommand, RegisterStoreResponse>
{
    public async Task<Result<RegisterStoreResponse>> HandleAsync(RegisterStoreCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var fieldErrors = new List<Error>();

        var storeName = ParseStoreName(command.StoreName);
        if (storeName.IsFailure)
        {
            fieldErrors.Add(storeName.Error.ForField("storeName"));
        }

        var activity = await CheckActivityAsync(command.Activity, cancellationToken).ConfigureAwait(false);
        if (activity.IsFailure)
        {
            fieldErrors.Add(activity.Error.ForField("activity"));
        }

        var credentials = await registrar.PrepareAsync(command.ToInput(), fieldErrors, cancellationToken).ConfigureAwait(false);
        if (credentials.IsFailure)
        {
            return Result.Failure<RegisterStoreResponse>(credentials.Error);
        }

        var created = await registrar.CreateAsync(
            credentials.Value,
            async ct =>
            {
                // Taken inside the transaction; a rollback leaves a gap in the numbers, never a duplicate.
                var storeNumber = await stores.NextStoreNumberAsync(ct).ConfigureAwait(false);
                var store = Store.Register(
                    credentials.Value.Email,
                    credentials.Value.Phone,
                    credentials.Value.PasswordHash,
                    credentials.Value.Language,
                    storeNumber,
                    storeName.Value,
                    command.OwnerName,
                    activity.Value,
                    clock.UtcNow);

                if (store.IsFailure)
                {
                    var field = store.Error.Code == IdentityErrorCodes.Store.NameReserved ? "storeName" : "ownerName";
                    return Result.Failure<Store>(store.Error.ForField(field));
                }

                stores.Add(store.Value);
                return store;
            },
            cancellationToken).ConfigureAwait(false);

        return created.Map(store => new RegisterStoreResponse(
            store.Id.Value,
            store.StoreNumber.Value,
            store.VerificationStatus.ToString(),
            store.IsVerified));
    }

    private static Result<LocalizedText> ParseStoreName(IReadOnlyDictionary<string, string>? values)
    {
        var parsed = new Dictionary<LanguageCode, string>();
        foreach (var (iso, text) in values ?? new Dictionary<string, string>())
        {
            if (!LanguageCodeExtensions.TryParseIsoCode(iso, out var language))
            {
                return Result.Failure<LocalizedText>(LocalizedTextErrors.UnsupportedLanguage);
            }

            parsed[language] = text;
        }

        return LocalizedText.Create(parsed);
    }

    private async Task<Result<ActivityCode>> CheckActivityAsync(string? value, CancellationToken cancellationToken)
    {
        var code = ActivityCode.Create(value);
        if (code.IsFailure)
        {
            return code;
        }

        var type = await activityTypes.GetActiveAsync(code.Value, cancellationToken).ConfigureAwait(false);
        return type is null
            ? Result.Failure<ActivityCode>(new Error(IdentityErrorCodes.Activity.NotAvailable, ("activity", code.Value.Value)))
            : code;
    }
}
