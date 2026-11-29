namespace SouqSharm.SharedKernel.Results;

/// <summary>
/// Outcome of an operation that can fail for a business reason.
/// Exceptions are reserved for programming errors and infrastructure failures.
/// </summary>
public class Result
{
    protected Result(bool isSuccess, Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        if (isSuccess && error != Error.None)
        {
            throw new ArgumentException("A successful result cannot carry an error.", nameof(error));
        }

        if (!isSuccess && error == Error.None)
        {
            throw new ArgumentException("A failed result must carry an error.", nameof(error));
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public Error Error { get; }

    public static Result Success() => new(true, Error.None);

    public static Result Failure(Error error) => new(false, error);

    public static Result<TValue> Success<TValue>(TValue value) => new(value, true, Error.None);

    public static Result<TValue> Failure<TValue>(Error error) => new(default, false, error);

    /// <summary>
    /// Success if every result succeeded; otherwise the single error,
    /// or a <see cref="ValidationError"/> holding all errors when there are several.
    /// </summary>
    public static Result Combine(params IEnumerable<Result> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        var errors = results.Where(r => r.IsFailure).Select(r => r.Error).ToArray();
        return errors.Length switch
        {
            0 => Success(),
            1 => Failure(errors[0]),
            _ => Failure(new ValidationError(errors)),
        };
    }

    public static implicit operator Result(Error error) => Failure(error);
}

/// <summary>Result that carries a value on success.</summary>
public class Result<TValue> : Result
{
    private readonly TValue? _value;

    protected internal Result(TValue? value, bool isSuccess, Error error)
        : base(isSuccess, error)
    {
        _value = value;
    }

    /// <summary>The value. Throws if the result is a failure — check <see cref="Result.IsSuccess"/> first.</summary>
    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot access the value of a failed result.");

    public TOut Match<TOut>(Func<TValue, TOut> onSuccess, Func<Error, TOut> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        return IsSuccess ? onSuccess(_value!) : onFailure(Error);
    }

    public static implicit operator Result<TValue>(TValue? value) =>
        value is null ? Failure<TValue>(Error.NullValue) : Success(value);

    public static implicit operator Result<TValue>(Error error) => Failure<TValue>(error);
}
