namespace Clips.Application.models;

public sealed class ApiResponseGeneric<T> :ApiResponse
{
    public T? Data { get; init; }

    public static ApiResponseGeneric<T> Ok(
        T data,
        string message = "Operation completed successfully.")
    {
        return new ApiResponseGeneric<T>
        {
            Success = true,
            Message = message,
            Data = data
        };
    }

    public new static ApiResponseGeneric<T> Fail(
        string message,
        ApiErrorType errorType = ApiErrorType.None,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        return new ApiResponseGeneric<T>
        {
            Success = false,
            Message = message,
            ErrorType = errorType,
            Errors = errors,
            Data = default
        };
    }
}
