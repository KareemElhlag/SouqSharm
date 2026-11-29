using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Individuals.Events;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Domain.UnitTests;

public sealed class IndividualTests
{
    [Fact]
    public void Register_RaisesEvent_AndIsNotAJobSeekerYet()
    {
        var individual = TestData.NewIndividual();

        Assert.IsType<IndividualRegistered>(Assert.Single(individual.DomainEvents));
        Assert.False(individual.IsJobSeeker);
        Assert.Equal("Ahmed", individual.FirstName);
    }

    [Fact]
    public void FirstAddress_IsDefault_AndRemovingDefault_PromotesNext()
    {
        var individual = TestData.NewIndividual();
        var home = individual.AddAddress(TestData.Address("Home")).Value;
        var work = individual.AddAddress(TestData.Address("Work")).Value;

        Assert.True(home.IsDefault);
        Assert.False(work.IsDefault);

        Assert.True(individual.RemoveAddress(home.Id).IsSuccess);
        Assert.True(Assert.Single(individual.Addresses).IsDefault);
    }

    [Fact]
    public void SetDefaultAddress_LeavesExactlyOneDefault()
    {
        var individual = TestData.NewIndividual();
        individual.AddAddress(TestData.Address("Home"));
        var work = individual.AddAddress(TestData.Address("Work")).Value;

        individual.SetDefaultAddress(work.Id);

        Assert.Equal(work.Id, Assert.Single(individual.Addresses, a => a.IsDefault).Id);
        Assert.Equal(IdentityErrorCodes.Address.NotFound, individual.SetDefaultAddress(Guid.NewGuid()).Error.Code);
    }

    [Fact]
    public void Addresses_AreLimited_AndValidated()
    {
        var individual = TestData.NewIndividual();
        for (var i = 0; i < Individual.MaxAddresses; i++)
        {
            individual.AddAddress(TestData.Address($"A{i}"));
        }

        Assert.Equal(IdentityErrorCodes.Address.LimitReached, individual.AddAddress(TestData.Address()).Error.Code);
        Assert.Equal(
            IdentityErrorCodes.Address.Invalid,
            TestData.NewIndividual().AddAddress(TestData.Address() with { Latitude = 120 }).Error.Code);
    }

    [Fact]
    public void StartJobSeeking_CreatesProfileOnce_WithCleanSkills()
    {
        var individual = TestData.NewIndividual();

        Assert.True(individual.StartJobSeeking(TestData.JobSeeker(), TestData.Now).IsSuccess);
        Assert.True(individual.IsJobSeeker);
        Assert.Equal(individual.Id, individual.JobSeekerProfile!.Id);
        Assert.Equal(2, individual.JobSeekerProfile!.Skills.Count);
        Assert.Contains(individual.DomainEvents, e => e is JobSeekerProfileCreated);

        Assert.Equal(IdentityErrorCodes.JobSeeker.AlreadyExists, individual.StartJobSeeking(TestData.JobSeeker(), TestData.Now).Error.Code);
    }

    [Fact]
    public void JobSeekerProfile_IsValidated()
    {
        var individual = TestData.NewIndividual();

        Assert.Equal(IdentityErrorCodes.JobSeeker.HeadlineRequired, individual.StartJobSeeking(TestData.JobSeeker(headline: " "), TestData.Now).Error.Code);
        Assert.Equal(IdentityErrorCodes.JobSeeker.InvalidExperience, individual.StartJobSeeking(TestData.JobSeeker(years: 70), TestData.Now).Error.Code);
        Assert.False(individual.IsJobSeeker);
        Assert.Equal(IdentityErrorCodes.JobSeeker.NotFound, individual.UpdateJobSeekerProfile(TestData.JobSeeker()).Error.Code);
    }

    [Fact]
    public void UpdateProfile_ChangesNameAndCity()
    {
        var individual = TestData.NewIndividual();

        individual.UpdateProfile(PersonName.Create("Mona", "Hassan").Value, new DateOnly(1999, 1, 1), " Cairo ");

        Assert.Equal("Mona", individual.FirstName);
        Assert.Equal("Cairo", individual.City);
    }
}
