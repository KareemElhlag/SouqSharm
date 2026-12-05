using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Application.Abstractions;

public interface IMerchantRepository : IRepository<Merchant, UserId>;
