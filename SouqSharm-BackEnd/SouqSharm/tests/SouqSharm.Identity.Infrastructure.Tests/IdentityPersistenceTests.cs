using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.JobSeekers;
using SouqSharm.Identity.Domain.Stores;
using SouqSharm.Identity.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Infrastructure.Tests;

/// <summary>The Identity schema on real PostgreSQL: TPT mapping, value objects, children, constraints, seed, sequence.</summary>
public sealed class IdentityPersistenceTests(IdentityDatabaseFixture fixture) : IClassFixture<IdentityDatabaseFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Schema_HasOneTablePerType()
    {
        await using var scope = Scope();
        var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();

        var tables = await db.Database
            .SqlQuery<string>($"SELECT table_name::text AS \"Value\" FROM information_schema.tables WHERE table_schema = {AccountsDbContext.SchemaName}")
            .ToListAsync(Ct);

        Assert.Equal(
            ["activity_types", "individual_addresses", "individuals", "job_seeker_profiles", "merchants", "one_time_codes", "refresh_tokens", "staff_members", "store_activities", "stores", "user_sessions", "users"],
            tables.Order());
    }

    [Fact]
    public async Task ActivityTypes_AreSeeded_AndAllNeedApproval()
    {
        await using var scope = Scope();
        var types = await scope.ServiceProvider.GetRequiredService<IActivityTypeReader>().ListActiveAsync(Ct);

        Assert.Equal(["retail", "restaurant", "services", "rentals", "hotel", "tours"], types.Select(t => t.Code.Value));
        Assert.All(types, t => Assert.True(t.RequiresApproval));
        Assert.Equal("مطعم", types[1].Name.Get(LanguageCode.Arabic));
        Assert.Null(await scope.ServiceProvider.GetRequiredService<IActivityTypeReader>().GetActiveAsync(TestData.Activity("unknown"), Ct));
    }

    [Fact]
    public async Task Individual_WithAddressesAndJobSeekerProfile_RoundTrips()
    {
        var individual = TestData.NewIndividual("roundtrip@example.com");
        Assert.True(individual.AddAddress(new AddressDetails("Home", "Sharm El Sheikh", "Naama Bay", "Main St", "12", 27.91, 34.33)).IsSuccess);
        Assert.True(individual.AddAddress(new AddressDetails("Work", "Sharm El Sheikh", "Hadaba", "Second St", null, null, null)).IsSuccess);
        var salary = Money.Create(15_000m, Currency.EGP).Value;
        Assert.True(individual.StartJobSeeking(
            new JobSeekerDetails("Hotel receptionist", "Receptionist", "Bio", 3, salary, Availability.Immediately, null, ["Opera PMS", "English"], ["ar", "en"], true),
            TestData.Now).IsSuccess);

        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(individual);
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        await using (var scope = Scope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IIndividualRepository>().GetByIdAsync(individual.Id, Ct);

            Assert.NotNull(loaded);
            Assert.Equal("Mona", loaded.FirstName);
            Assert.Equal(LanguageCode.Arabic, loaded.PreferredLanguage);
            Assert.Equal(2, loaded.Addresses.Count);
            Assert.Single(loaded.Addresses, a => a.IsDefault && a.Label == "Home");
            Assert.NotNull(loaded.JobSeekerProfile);
            Assert.Equal(["Opera PMS", "English"], loaded.JobSeekerProfile.Skills);
            Assert.Equal(salary, loaded.JobSeekerProfile.ExpectedSalary);
            Assert.NotEqual(default, loaded.CreatedAtUtc);
        }
    }

    [Fact]
    public async Task Email_IsCaseInsensitive_AndUnique()
    {
        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(TestData.NewIndividual("Unique.User@Example.com"));
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        await using (var scope = Scope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            Assert.True(await users.EmailExistsAsync(TestData.EmailOf("unique.user@example.COM"), Ct));

            var found = await users.GetByEmailAsync(TestData.EmailOf("UNIQUE.USER@example.com"), Ct);
            Assert.IsType<Individual>(found);
        }

        await using (var scope = Scope())
        {
            scope.ServiceProvider.GetRequiredService<IIndividualRepository>().Add(TestData.NewIndividual("unique.user@example.com"));
            var violation = await Assert.ThrowsAsync<UniqueConstraintException>(() => scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct));
            Assert.Equal(IdentityConstraints.UniqueEmail, violation.ConstraintName);
        }
    }

    [Fact]
    public async Task Store_WithNumberFromSequence_AndActivities_RoundTrips()
    {
        Store store;
        await using (var scope = Scope())
        {
            var stores = scope.ServiceProvider.GetRequiredService<IStoreRepository>();
            var first = await stores.NextStoreNumberAsync(Ct);
            var second = await stores.NextStoreNumberAsync(Ct);
            Assert.Matches(@"^SS-\d{6,}$", first.Value);
            Assert.True(long.Parse(second.Value[3..], System.Globalization.CultureInfo.InvariantCulture)
                > long.Parse(first.Value[3..], System.Globalization.CultureInfo.InvariantCulture));

            store = TestData.NewStore("store.roundtrip@example.com", second);
            Assert.True(store.AddActivity(TestData.Activity("hotel"), TestData.Now).IsSuccess);
            stores.Add(store);
            await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct);
        }

        await using (var scope = Scope())
        {
            var loaded = await scope.ServiceProvider.GetRequiredService<IStoreRepository>().GetByStoreNumberAsync(store.StoreNumber, Ct);

            Assert.NotNull(loaded);
            Assert.Equal("محل منى", loaded.StoreName.Get(LanguageCode.Arabic));
            Assert.Equal(StoreVerificationStatus.Draft, loaded.VerificationStatus);
            Assert.Equal(["hotel", "retail"], loaded.Activities.Select(a => a.Code.Value).Order());

            // Through the polymorphic repository the same row comes back as a Store.
            var asUser = await scope.ServiceProvider.GetRequiredService<IUserRepository>().GetByIdAsync(store.Id, Ct);
            Assert.IsType<Store>(asUser);
        }
    }

    [Fact]
    public async Task StoreActivity_MustBeAKnownActivityType()
    {
        await using var scope = Scope();
        var stores = scope.ServiceProvider.GetRequiredService<IStoreRepository>();
        stores.Add(TestData.NewStore("store.unknown@example.com", await stores.NextStoreNumberAsync(Ct), activity: "space-travel"));

        await Assert.ThrowsAsync<DbUpdateException>(() => scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Transaction_FailedResult_LeavesNoStore()
    {
        Store? store = null;
        await using (var scope = Scope())
        {
            var stores = scope.ServiceProvider.GetRequiredService<IStoreRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();

            var result = await uow.ExecuteInTransactionAsync(async ct =>
            {
                store = TestData.NewStore("store.rollback@example.com", await stores.NextStoreNumberAsync(ct));
                stores.Add(store);
                await uow.SaveChangesAsync(ct);
                return Result.Failure(StoreErrors.NotActive);
            }, cancellationToken: Ct);

            Assert.True(result.IsFailure);
        }

        await using (var check = Scope())
        {
            Assert.Null(await check.ServiceProvider.GetRequiredService<IStoreRepository>().GetByIdAsync(store!.Id, Ct));
        }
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
