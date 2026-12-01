using Microsoft.EntityFrameworkCore;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Repositories;

internal sealed class IndividualRepository(AccountsDbContext context)
    : EfRepository<AccountsDbContext, Individual, UserId>(context), IIndividualRepository
{
    protected override IQueryable<Individual> QueryForLoad => Set
        .Include(i => i.Addresses)
        .Include(i => i.JobSeekerProfile)
        .AsSplitQuery();
}
