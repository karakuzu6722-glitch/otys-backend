namespace StudentCommunity.Business.Exceptions;

public abstract class BusinessException(string code, string message, int statusCode) : Exception(message)
{
    public string Code { get; } = code;
    public int StatusCode { get; } = statusCode;
}

public sealed class ValidationFailedException : BusinessException
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationFailedException(
        IReadOnlyDictionary<string, string[]> errors,
        string code = ErrorCodes.ValidationFailed,
        string message = ErrorMessages.ValidationFailed)
        : base(code, message, 400)
    {
        Errors = errors;
    }

    public ValidationFailedException(string code, string message)
        : base(code, message, 400)
    {
        Errors = new Dictionary<string, string[]>();
    }

    public ValidationFailedException(string field, string fieldError, string code = ErrorCodes.ValidationFailed, string? message = null)
        : base(code, message ?? fieldError, 400)
    {
        Errors = new Dictionary<string, string[]> { [field] = [fieldError] };
    }
}

public sealed class NotFoundException(string code, string message)
    : BusinessException(code, message, 404);

public sealed class ForbiddenException(string code = ErrorCodes.Forbidden, string message = ErrorMessages.Forbidden)
    : BusinessException(code, message, 403);

public sealed class ConflictException(string code, string message)
    : BusinessException(code, message, 409);

public sealed class FeatureDisabledException()
    : BusinessException(ErrorCodes.FeatureDisabled, ErrorMessages.FeatureDisabled, 404);

public sealed class AuthenticationFailedException(
    string code = ErrorCodes.InvalidCredentials,
    string message = ErrorMessages.InvalidCredentials)
    : BusinessException(code, message, 401);
