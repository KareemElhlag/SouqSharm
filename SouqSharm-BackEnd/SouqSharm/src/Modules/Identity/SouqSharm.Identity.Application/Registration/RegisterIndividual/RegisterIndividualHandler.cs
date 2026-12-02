using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Registration.Common;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Registration.RegisterIndividual;

internal sealed class RegisterIndividualHandler(
    AccountRegistrar registrar,
    IIndividualRepository individuals,
    IClock clock) : ICommandHandler<RegisterIndividualCommand, RegisterIndividualResponse>
{
    public async Task<Result<RegisterIndividualResponse>> HandleAsync(RegisterIndividualCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var name = PersonName.Create(command.FirstName, command.LastName);
        Error[] nameErrors = name.IsFailure ? [name.Error.ForField("firstName")] : [];

        var credentials = await registrar.PrepareAsync(command.ToInput(), nameErrors, cancellationToken).ConfigureAwait(false);
        if (credentials.IsFailure)
        {
            return Result.Failure<RegisterIndividualResponse>(credentials.Error);
        }

        var created = await registrar.CreateAsync(
            credentials.Value,
            _ =>
            {
                var individual = Individual.Register(
                    credentials.Value.Email!,
                    credentials.Value.Phone!,
                    credentials.Value.PasswordHash,
                    name.Value,
                    credentials.Value.Language,
                    clock.UtcNow);
                individuals.Add(individual);
                return Task.FromResult(Result.Success(individual));
            },
            cancellationToken).ConfigureAwait(false);

        return created.Map(individual => new RegisterIndividualResponse(individual.Id.Value, individual.IsVerified));
    }
}
