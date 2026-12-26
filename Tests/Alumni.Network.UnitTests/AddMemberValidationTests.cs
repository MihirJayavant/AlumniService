using Core;
using Xunit;

namespace Alumni.Network.UnitTests;

public sealed class AddMemberValidationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    [InlineData("member")]
    [InlineData("member@")]
    [InlineData("@example.com")]
    [InlineData("member@example")]
    [InlineData("member..name@example.com")]
    [InlineData("member name@example.com")]
    [InlineData("member@-example.com")]
    public async Task Execute_WhenEmailIsMissingOrMalformed_ReturnsBadRequestWithoutDatabaseAccess(string? email)
    {
        var context = new RejectingMemberDbContext();
        var handler = new AddMemberHandler(context);
        var request = MemberTestData.ValidAddMember() with { Email = email! };

        var validation = handler.Validator.Validate(request);
        var result = await handler.Execute(request, TestContext.Current.CancellationToken);

        var error = Assert.Single(validation.Errors);
        Assert.Equal(nameof(AddMember.Email), error.PropertyName);
        var failure = Assert.IsType<ErrorType>(result.Value);
        Assert.Equal(ResponseStatus.BadRequest, failure.Status);
        Assert.Equal(error.ErrorMessage, failure.Message);
        Assert.Equal(0, context.QueryAccessCount);
        Assert.Equal(0, context.SaveChangesCount);
    }

    [Theory]
    [InlineData("Member.Name@Example.COM")]
    [InlineData("  Member.Name@Example.COM \t")]
    [InlineData("member.name+alumni@example.com")]
    [InlineData("member@xn--bcher-kva.example")]
    public void Validate_WhenEmailMeetsPolicy_AcceptsWithoutMutatingInput(string email)
    {
        var context = new RejectingMemberDbContext();
        var request = MemberTestData.ValidAddMember() with { Email = email };

        var result = new AddMemberHandler(context).Validator.Validate(request);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.Equal(email, request.Email);
        Assert.Equal(0, context.QueryAccessCount);
        Assert.Equal(0, context.SaveChangesCount);
    }

    [Theory]
    [InlineData(100, false, true)]
    [InlineData(100, true, true)]
    [InlineData(101, false, false)]
    [InlineData(101, true, false)]
    public async Task Validate_WhenEmailLengthIsAtBoundary_UsesNormalizedLength(int length, bool padded, bool valid)
    {
        var email = new string('a', 64) + "@" + new string('b', length - 69) + ".com";
        _ = new Email(email);
        var request = MemberTestData.ValidAddMember() with { Email = padded ? $"  {email} \t" : email };
        var context = new RejectingMemberDbContext();
        var handler = new AddMemberHandler(context);

        var result = handler.Validator.Validate(request);

        Assert.Equal(valid, result.IsValid);
        if (!valid)
        {
            var error = Assert.Single(result.Errors);
            Assert.Equal(nameof(AddMember.Email), error.PropertyName);
            Assert.Equal("Email must be at most 100 characters.", error.ErrorMessage);
            var response = await handler.Execute(request, TestContext.Current.CancellationToken);
            var failure = Assert.IsType<ErrorType>(response.Value);
            Assert.Equal(ResponseStatus.BadRequest, failure.Status);
            Assert.Equal(error.ErrorMessage, failure.Message);
        }

        Assert.Equal(0, context.QueryAccessCount);
        Assert.Equal(0, context.SaveChangesCount);
    }
}
