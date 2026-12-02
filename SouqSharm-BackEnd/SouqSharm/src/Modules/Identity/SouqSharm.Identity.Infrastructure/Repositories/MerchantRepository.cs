using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Infrastructure.Persistence;

namespace SouqSharm.Identity.Infrastructure.Repositories;

internal sealed class MerchantRepository(AccountsDbContext context)
    : EfRepository<AccountsDbContext, Merchant, UserId>(context), IMerchantRepository;
