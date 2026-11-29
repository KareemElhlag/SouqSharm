using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class ResultExtensionsTests
{
    private static readonly Error Failed = new("TEST.Step.Failed");
    private static readonly Error Other = new("TEST.Step.Other");

    [Fact]
    public void Map_TransformsSuccess_AndPassesFailureThrough()
    {
        Result<int> success = 2;
        Result<int> failure = Failed;

        Assert.Equal(4, success.Map(v => v * 2).Value);
        Assert.Equal(Failed, failure.Map(v => v * 2).Error);
    }

    [Fact]
    public void Bind_StopsAtFirstFailure()
    {
        var called = false;
        Result<int> failure = Failed;

        var result = failure.Bind(v =>
        {
            called = true;
            return Result.Success(v.ToString(System.Globalization.CultureInfo.InvariantCulture));
        });

        Assert.False(called);
        Assert.Equal(Failed, result.Error);
    }

    [Fact]
    public void Bind_ChainsOperationsThatCanFail()
    {
        Result<int> start = 5;

        var result = start.Bind(v => v > 3 ? Result.Failure<int>(Other) : Result.Success(v));

        Assert.Equal(Other, result.Error);
    }

    [Fact]
    public void Bind_OnValuelessResult()
    {
        Assert.Equal(7, Result.Success().Bind(() => Result.Success(7)).Value);
        Assert.Equal(Failed, Result.Failure(Failed).Bind(() => Result.Success()).Error);
    }

    [Fact]
    public void Tap_RunsOnlyOnSuccess_AndReturnsSameResult()
    {
        var seen = 0;
        Result<int> success = 3;
        Result<int> failure = Failed;

        Assert.Same(success, success.Tap(v => seen += v));
        Assert.Same(failure, failure.Tap(v => seen += v));
        Assert.Equal(3, seen);
    }

    [Fact]
    public void Ensure_FailsWhenPredicateIsFalse()
    {
        Result<int> value = 10;

        Assert.True(value.Ensure(v => v > 5, Failed).IsSuccess);
        Assert.Equal(Failed, value.Ensure(v => v > 50, Failed).Error);
    }

    [Fact]
    public async Task Async_Variants_Work()
    {
        Result<int> start = 2;

        var mapped = await start.MapAsync(v => Task.FromResult(v + 1));
        var bound = await start.BindAsync(v => Task.FromResult(Result.Failure<int>(Failed)));

        Assert.Equal(3, mapped.Value);
        Assert.Equal(Failed, bound.Error);
    }

    [Fact]
    public void Combine_ReturnsSuccess_SingleError_OrValidationErrorForMany()
    {
        Assert.True(Result.Combine(Result.Success(), Result.Success()).IsSuccess);
        Assert.Equal(Failed, Result.Combine(Result.Success(), Result.Failure(Failed)).Error);

        var many = Result.Combine(Result.Failure(Failed), Result.Failure(Other)).Error;

        var validation = Assert.IsType<ValidationError>(many);
        Assert.Equal(SharedKernelErrorCodes.General.Validation, validation.Code);
        Assert.Equal(new[] { Failed, Other }, validation.Errors);
    }
}
