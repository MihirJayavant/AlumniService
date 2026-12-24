using Microsoft.Extensions.Logging.Abstractions;

namespace Alumni.Api.UnitTests.Auth;

public class CreateAuthUserTests
{
    [Theory]
    [InlineData("not-an-email", "ValidPassword123!", AuthRoles.FacultyAdmin)]
    [InlineData("user@example.com", "short", AuthRoles.Member)]
    [InlineData("user@example.com", "ValidPassword123!", "UnknownRole")]
    public async Task Execute_WhenCredentialsOrRoleAreInvalid_RejectsBeforeIdentityAccess(string email, string password, string role)
    {
        var handler = new CreateAuthUserHandler(null!, TimeProvider.System, NullLogger<CreateAuthUserHandler>.Instance);

        var result = await handler.Execute(new CreateAuthUser(email, password, role), TestContext.Current.CancellationToken);

        Assert.True(result.IsT1);
        Assert.Equal(ResponseStatus.BadRequest, result.AsT1.Status);
    }

    [Fact]
    public void CreateAuthUser_WhenFormatted_DoesNotExposePassword()
    {
        var request = new CreateAuthUser("user@example.com", "secret-new-password", AuthRoles.Member);

        Assert.DoesNotContain(request.Password, request.ToString(), StringComparison.Ordinal);
    }
}
