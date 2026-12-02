namespace DocFlowAI.Shared.Common;

public class Result
{
    public bool Succeeded { get; }
    public string? Error { get; }
    public string? ErrorCode { get; }

    protected Result(bool succeeded, string? error, string? errorCode = null)
    {
        Succeeded = succeeded;
        Error = error;
        ErrorCode = errorCode;
    }

    public static Result Success() => new(true, null);
    public static Result Failure(string error, string? errorCode = null) => new(false, error, errorCode);
}

public sealed class Result<T> : Result
{
    public T? Value { get; }

    private Result(bool succeeded, T? value, string? error, string? errorCode = null)
        : base(succeeded, error, errorCode)
    {
        Value = value;
    }

    public static Result<T> Success(T value) => new(true, value, null);
    public new static Result<T> Failure(string error, string? errorCode = null) => new(false, default, error, errorCode);
}
