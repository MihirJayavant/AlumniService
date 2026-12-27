using Alumni.Auth;

namespace Alumni.Staff;

public sealed record BootstrapStaffAdmin(
    string Email, string Password, string FirstName, string LastName, string Extension, long MobileNo)
{
    public override string ToString() => $"BootstrapStaffAdmin {{ Email = {Email}, Password = [REDACTED] }}";
}

public sealed record StaffAdminBootstrapped(Guid FacultyId, string UserId, string Email);

file sealed class BootstrapStaffAdminValidator : AbstractValidator<BootstrapStaffAdmin>
{
    public BootstrapStaffAdminValidator()
    {
        RuleFor(request => request.Email).ValidEmail(maximumLength: 100);
        RuleFor(request => request.Password).Cascade(CascadeMode.Stop).NotEmpty().MinimumLength(8).MaximumLength(256);
        RuleFor(request => request.FirstName).RequiredText(100);
        RuleFor(request => request.LastName).RequiredText(100);
        RuleFor(request => request.Extension).RequiredText(10);
        RuleFor(request => request.MobileNo).GreaterThan(0);
    }
}

public interface IStaffBootstrapTransaction
{
    public Task<HandlerResult<StaffAdminBootstrapped>> ExecuteAsync(
        Func<CancellationToken, Task<HandlerResult<StaffAdminBootstrapped>>> operation,
        CancellationToken cancellationToken);
}

public sealed class BootstrapStaffAdminHandler(
    IStaffDbContext context,
    IAuthDbContext authContext,
    IHandler<CreateAuthUser, AuthUserCreated> createAuthUser,
    IStaffBootstrapTransaction transaction,
    TimeProvider timeProvider) : IHandler<BootstrapStaffAdmin, StaffAdminBootstrapped>
{
    public AbstractValidator<BootstrapStaffAdmin> Validator { get; } = new BootstrapStaffAdminValidator();

    public Task<HandlerResult<StaffAdminBootstrapped>> Handle(BootstrapStaffAdmin request, CancellationToken cancellationToken)
        => transaction.ExecuteAsync(token => BootstrapAsync(request, token), cancellationToken);

    private async Task<HandlerResult<StaffAdminBootstrapped>> BootstrapAsync(BootstrapStaffAdmin request, CancellationToken cancellationToken)
    {
        var administratorExists = await (
            from assignment in authContext.UserRoles
            join role in authContext.Roles on assignment.RoleId equals role.Id
            where role.Name == AuthRoles.FacultyAdmin
            select assignment.UserId).AnyAsync(cancellationToken);
        if (administratorExists)
        {
            return new ErrorType { Message = "An administrator already exists.", Status = ResponseStatus.Conflict };
        }

        var email = new Email(request.Email).Value;
        if (await context.StaffMembers.AnyAsync(staff => staff.Email == email, cancellationToken))
        {
            return new ErrorType { Message = "Faculty with this email already exists.", Status = ResponseStatus.Conflict };
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var staff = new StaffMemberEntity
        {
            Id = 0,
            FacultyId = Guid.NewGuid(),
            Email = email,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Extension = request.Extension.Trim(),
            MobileNo = request.MobileNo,
            CreatedAt = now,
            UpdatedAt = now
        };
        context.StaffMembers.Add(staff);

        var account = await createAuthUser.Execute(new CreateAuthUser(email, request.Password, AuthRoles.FacultyAdmin), cancellationToken);
        if (account is ErrorType error)
        {
            return error;
        }

        if (account is not AuthUserCreated created)
        {
            return new ErrorType { Message = "Account creation could not be completed." };
        }

        staff.AuthUserId = created.UserId;
        await context.SaveChangesAsync(cancellationToken);
        return new StaffAdminBootstrapped(staff.FacultyId, created.UserId, email);
    }
}
