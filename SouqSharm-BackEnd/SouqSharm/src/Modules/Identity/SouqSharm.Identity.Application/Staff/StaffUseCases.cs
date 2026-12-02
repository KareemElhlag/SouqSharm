using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Staff;

/// <summary>Body of POST /api/admin/staff. The account is created with a confirmed email.</summary>
public sealed record CreateStaffCommand(
    string Email,
    string Phone,
    string Password,
    string FirstName,
    string LastName,
    string PreferredLanguage,
    IReadOnlyList<string> Permissions) : ICommand<CreateStaffResponse>
{
    /// <summary>Never print the password.</summary>
    public override string ToString() => $"{nameof(CreateStaffCommand)} {{ Email = {Email} }}";
}

public sealed record CreateStaffResponse(Guid UserId);

public sealed record SetStaffPermissionsCommand(Guid StaffId, IReadOnlyList<string> Permissions) : ICommand;

public sealed record ListStaffQuery : IQuery<IReadOnlyList<StaffResponse>>;

public sealed record GetStaffMeQuery(Guid UserId) : IQuery<StaffResponse>;

public sealed record StaffResponse(Guid Id, string Name, string Email, string Status, IReadOnlyList<string> Permissions)
{
    internal static StaffResponse From(StaffMember staff) =>
        new(staff.Id.Value, staff.DisplayName, staff.Email?.Value ?? string.Empty, staff.Status.ToString(), staff.Permissions);
}

internal sealed class CreateStaffHandler(
    IStaffRepository staff,
    IIdentityUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IPhoneNumberParser phoneParser,
    ISupportedLanguages languages) : ICommandHandler<CreateStaffCommand, CreateStaffResponse>
{
    public async Task<Result<CreateStaffResponse>> HandleAsync(CreateStaffCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var errors = new List<Error>();
        var email = Email.Create(command.Email);
        if (email.IsFailure)
        {
            errors.Add(email.Error.ForField("email"));
        }

        var phone = phoneParser.Parse(command.Phone);
        if (phone.IsFailure)
        {
            errors.Add(phone.Error.ForField("phone"));
        }

        var name = PersonName.Create(command.FirstName, command.LastName);
        if (name.IsFailure)
        {
            errors.Add(name.Error.ForField("firstName"));
        }

        if (!LanguageCode.TryParse(command.PreferredLanguage, out var language) || !languages.IsSupported(language))
        {
            errors.Add(new Error(IdentityErrorCodes.Registration.LanguageUnsupported).ForField("preferredLanguage"));
        }

        var password = PasswordPolicy.Validate(
            command.Password,
            email.IsSuccess ? email.Value.Value : command.Email,
            phone.IsSuccess ? phone.Value.Value : null);
        if (password.IsFailure)
        {
            errors.Add(password.Error.ForField("password"));
        }

        if (errors.Count > 0)
        {
            return Result.Failure<CreateStaffResponse>(new ValidationError(errors));
        }

        var created = StaffMember.Create(
            email.Value, phone.Value, passwordHasher.Hash(command.Password), name.Value, language, command.Permissions ?? []);
        if (created.IsFailure)
        {
            return Result.Failure<CreateStaffResponse>(created.Error.ForField("permissions"));
        }

        // A taken email or phone: the unique index answers (ID.User.EmailTaken / PhoneTaken, 409).
        staff.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new CreateStaffResponse(created.Value.Id.Value);
    }
}

internal sealed class SetStaffPermissionsHandler(
    IStaffRepository staff,
    IIdentityUnitOfWork unitOfWork,
    IStaffPermissionReader permissions) : ICommandHandler<SetStaffPermissionsCommand>
{
    public async Task<Result> HandleAsync(SetStaffPermissionsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await staff.GetByIdAsync(new UserId(command.StaffId), cancellationToken).ConfigureAwait(false);
        if (member is null)
        {
            return StaffErrors.NotFound;
        }

        var set = member.SetPermissions(command.Permissions ?? []);
        if (set.IsFailure)
        {
            return set.Error.ForField("permissions");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        permissions.Forget(command.StaffId);
        return Result.Success();
    }
}

internal sealed class ListStaffHandler(IStaffRepository staff) : IQueryHandler<ListStaffQuery, IReadOnlyList<StaffResponse>>
{
    public async Task<Result<IReadOnlyList<StaffResponse>>> HandleAsync(ListStaffQuery query, CancellationToken cancellationToken)
    {
        var list = await staff.ListAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success<IReadOnlyList<StaffResponse>>(list.Select(StaffResponse.From).ToList());
    }
}

internal sealed class GetStaffMeHandler(IStaffRepository staff) : IQueryHandler<GetStaffMeQuery, StaffResponse>
{
    public async Task<Result<StaffResponse>> HandleAsync(GetStaffMeQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var member = await staff.GetByIdAsync(new UserId(query.UserId), cancellationToken).ConfigureAwait(false);
        return member is null ? Result.Failure<StaffResponse>(StaffErrors.NotFound) : StaffResponse.From(member);
    }
}
