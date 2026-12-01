using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Infrastructure.Auditing;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Infrastructure.Tests;

/// <summary>Users are [Audited]: every change is written to audit.audit_entries in the same transaction, secrets masked.</summary>
public sealed class AuditTrailTests(IdentityDatabaseFixture fixture) : IClassFixture<IdentityDatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CreatingAndChangingAnAccount_IsAudited_WithoutThePasswordHash()
    {
        var individual = TestData.NewIndividual("audit-trail@example.com");
        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(individual);
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        await using (var scope = Scope())
        {
            var user = await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(individual.Id, Ct);
            user!.ChangePassword("new-hash-value", TestData.Now);
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        var rows = await RowsAsync(individual.Id.Value.ToString());
        var created = Assert.Single(rows, r => r.Action == "individual.created");
        var updated = Assert.Single(rows, r => r.Action == "individual.updated");
        Assert.Equal("Individual", created.EntityType);
        Assert.Contains("PasswordHash", updated.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("new-hash-value", updated.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("\"hash\"", created.Details, StringComparison.Ordinal);
        Assert.Contains(SensitiveData.Redacted, created.Details, StringComparison.Ordinal);
        Assert.Contains("au***@example.com", created.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RolledBackChange_LeavesNoAuditRow()
    {
        var individual = TestData.NewIndividual("audit-rollback@example.com");
        await using (var scope = Scope())
        {
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();
            var outcome = await unitOfWork.ExecuteInTransactionAsync(
                async ct =>
                {
                    scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(individual);
                    await unitOfWork.SaveChangesAsync(ct);
                    return Result.Failure(new Error("TEST.RolledBack"));
                },
                cancellationToken: Ct);
            Assert.True(outcome.IsFailure);
        }

        Assert.Empty(await RowsAsync(individual.Id.Value.ToString()));
    }

    private async Task<List<AuditEntry>> RowsAsync(string entityId)
    {
        await using var scope = Scope();
        return await scope.ServiceProvider.GetRequiredService<AuditDbContext>().Entries.AsNoTracking()
            .Where(e => e.EntityId == entityId)
            .ToListAsync(Ct);
    }

    private AsyncServiceScope Scope()
    {
        if (fixture.SkipReason is not null)
        {
            Assert.Skip(fixture.SkipReason);
        }

        return fixture.Services!.CreateAsyncScope();
    }
}
