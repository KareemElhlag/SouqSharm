using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Application.Abstractions;

public interface IIndividualRepository : IRepository<Individual, UserId>;
