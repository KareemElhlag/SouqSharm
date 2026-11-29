using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class ResultTests
{
    private static readonly Error SampleError = new("TEST.Sample.Failed");

    [Fact]
    public void Success_HasNoError()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Failure_CarriesTheError()
    {
        var result = Result.Failure(SampleError);

        Assert.True(result.IsFailure);
        Assert.Equal(SampleError, result.Error);
    }

    [Fact]
    public void Failure_WithNoneError_Throws()
    {
        Assert.Throws<ArgumentException>(() => Result.Failure(Error.None));
    }

    [Fact]
    public void ImplicitValue_CreatesSuccess()
    {
        Result<int> result = 42;

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void ImplicitNull_CreatesNullValueFailure()
    {
        string? value = null;

        Result<string> result = value;

        Assert.True(result.IsFailure);
        Assert.Equal(SharedKernelErrorCodes.General.NullValue, result.Error.Code);
    }

    [Fact]
    public void ImplicitError_CreatesFailure()
    {
        Result<int> result = SampleError;

        Assert.True(result.IsFailure);
        Assert.Equal(SampleError, result.Error);
    }

    [Fact]
    public void Value_OnFailure_Throws()
    {
        Result<int> result = SampleError;

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Match_UsesTheRightBranch()
    {
        Result<int> success = 5;
        Result<int> failure = SampleError;

        Assert.Equal("5", success.Match(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture), e => e.Code));
        Assert.Equal(SampleError.Code, failure.Match(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture), e => e.Code));
    }
}
