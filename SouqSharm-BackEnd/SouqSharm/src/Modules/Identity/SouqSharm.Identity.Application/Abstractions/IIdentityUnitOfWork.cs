using SouqSharm.SharedKernel.Abstractions;

namespace SouqSharm.Identity.Application.Abstractions;

/// <summary>The Identity module's unit of work (one per module, so handlers never get another module's).</summary>
public interface IIdentityUnitOfWork : IUnitOfWork;
