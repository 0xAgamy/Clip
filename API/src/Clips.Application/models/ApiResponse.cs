using System;
using System.Text.Json.Serialization;

namespace Clips.Application.models;

public class ApiResponse
{

    public bool Success { get; init; }

    public string Message { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, string[]>? Errors { get; init; }

    [JsonIgnore]
    public ApiErrorType ErrorType { get; init; } = ApiErrorType.None;

    public static ApiResponse Ok(
        string message = "Operation completed successfully.")
    {
        return new ApiResponse
        {
            Success = true,
            Message = message
        };
    }

    public static ApiResponse Fail(
        string message,
        ApiErrorType errorType = ApiErrorType.None,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        return new ApiResponse
        {
            Success = false,
            Message = message,
            ErrorType = errorType,
            Errors = errors
        };
    }

    
}
