using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Alumni.Auth;

public sealed record CreateAuthUser(string Email, string Password, string Role)
{
    public override string ToString() => $"CreateAuthUser {{ Email = {Email}, Role = {Role}, Password = [REDACTED] }}";
}

public sealed record AuthUserCreated(string UserId, string Email);

file sealed class CreateAuthUserValidator : AbstractValidator<CreateAuthUser>
{
    public CreateAuthUserValidator()
    {
        RuleFor(request => request.Email).ValidEmail(maximumLength: 254);
        RuleFor(request => request.Password).Cascade(CascadeMode.Stop).NotEmpty().MinimumLength(8).MaximumLength(256);
        RuleFor(request => request.Role).Must(role => role is AuthRoles.Member or AuthRoles.FacultyReader
            or AuthRoles.FacultyEditor or AuthRoles.FacultyAdmin).WithMessage("Unknown account role.");
    }
}

// The caller owns the transaction encompassing account, role and domain-profile writes.
// This internal command must only be exposed through an authorized provisioning use case.
public sealed partial class CreateAuthUserHandler(
    UserManager<AuthUser> users,
    TimeProvider timeProvider,
    ILogger<CreateAuthUserHandler> logger) : IHandler<CreateAuthUser, AuthUserCreated>
{
    public AbstractValidator<CreateAuthUser> Validator { get; } = new CreateAuthUserValidator();

    public async Task<OneOf<AuthUserCreated, ErrorType>> Handle(CreateAuthUser request, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var email = new Email(request.Email).Value;
            var account = new AuthUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = false,
                Status = AccountStatus.Active,
                CreatedAt = timeProvider.GetUtcNow()
            };

            var created = await users.CreateAsync(account, request.Password);
            if (!created.Succeeded)
            {
                var passwordErrors = created.Errors.Where(error => error.Code.StartsWith("Password", StringComparison.Ordinal)).ToArray();
                return new ErrorType
                {
                    Message = passwordErrors.Length > 0
                        ? string.Join(", ", passwordErrors.Select(error => error.Description))
                        : "Account creation could not be completed.",
                    Status = created.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName")
                        ? ResponseStatus.Conflict : ResponseStatus.BadRequest
                };
            }

            cancellationToken.ThrowIfCancellationRequested();
            var assigned = await users.AddToRoleAsync(account, request.Role);
            if (!assigned.Succeeded)
            {
                return new ErrorType
                {
                    Message = "Account creation could not be completed.",
                    Status = ResponseStatus.InternalError
                };
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new AuthUserCreated(account.Id, email);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Provider exceptions can contain account or credential values.
            LogAccountCreationFailure(logger, exception.GetType().Name);
            return new ErrorType { Message = "Account creation could not be completed.", Status = ResponseStatus.InternalError };
        }
    }

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error, Message = "Account creation failed ({ExceptionType}).")]
    private static partial void LogAccountCreationFailure(ILogger logger, string exceptionType);
}
