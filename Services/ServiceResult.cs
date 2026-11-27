namespace AcxiomCRM.Services;

public enum ServiceErrorType { None, Validation, NotFound, Forbidden, Conflict }

public class ServiceResult<T>
{
    public bool Succeeded => ErrorType == ServiceErrorType.None;
    public T? Value { get; init; }
    public ServiceErrorType ErrorType { get; init; }
    /// <summary>Field name → message. Empty key = summary error.</summary>
    public Dictionary<string, string> Errors { get; init; } = new();

    public string FirstError => Errors.Values.FirstOrDefault() ?? ErrorType.ToString();

    public static ServiceResult<T> Ok(T value) => new() { Value = value };
    public static ServiceResult<T> Invalid(string field, string message) =>
        new() { ErrorType = ServiceErrorType.Validation, Errors = new() { [field] = message } };
    public static ServiceResult<T> Invalid(Dictionary<string, string> errors) =>
        new() { ErrorType = ServiceErrorType.Validation, Errors = errors };
    public static ServiceResult<T> Conflict(string field, string message) =>
        new() { ErrorType = ServiceErrorType.Conflict, Errors = new() { [field] = message } };
    public static ServiceResult<T> NotFound() => new() { ErrorType = ServiceErrorType.NotFound };
    public static ServiceResult<T> Forbidden() => new() { ErrorType = ServiceErrorType.Forbidden };

    /// <summary>Re-type a failed result (errors carried over).</summary>
    public ServiceResult<TOut> As<TOut>() => new() { ErrorType = ErrorType, Errors = Errors };
}
