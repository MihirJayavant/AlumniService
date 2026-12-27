using Core;
using Xunit;

namespace Alumni.Staff.UnitTests;

public sealed class FacultyPaginationValidationTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(2, 10)]
    [InlineData(int.MaxValue, 1)]
    [InlineData(21474837, 100)]
    public void Validate_WhenPaginationIsWithinLimits_AcceptsRequest(int pageNumber, int pageSize)
    {
        var result = new GetStaffMembersValidator().Validate(
            new GetStaffMembers { PageNumber = pageNumber, PageSize = pageSize });

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData(0, 10, "PageNumber")]
    [InlineData(-1, 10, "PageNumber")]
    [InlineData(int.MinValue, 10, "PageNumber")]
    [InlineData(1, 0, "PageSize")]
    [InlineData(1, -1, "PageSize")]
    [InlineData(1, 101, "PageSize")]
    [InlineData(1, int.MaxValue, "PageSize")]
    public void Validate_WhenPaginationIsOutsideLimits_RejectsRelevantField(
        int pageNumber, int pageSize, string propertyName)
    {
        var result = new GetStaffMembersValidator().Validate(
            new GetStaffMembers { PageNumber = pageNumber, PageSize = pageSize });

        Assert.False(result.IsValid);
        Assert.Equal(propertyName, Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(21474838, 100)]
    [InlineData(int.MaxValue, 2)]
    public void Validate_WhenPageOffsetWouldOverflow_RejectsRequest(int pageNumber, int pageSize)
    {
        var result = new GetStaffMembersValidator().Validate(
            new GetStaffMembers { PageNumber = pageNumber, PageSize = pageSize });

        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(GetStaffMembers.PageNumber), error.PropertyName);
        Assert.Equal("The requested page offset is too large.", error.ErrorMessage);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 101)]
    [InlineData(21474838, 100)]
    public async Task Execute_WhenPaginationIsInvalid_ReturnsBadRequestWithoutDatabaseAccess(
        int pageNumber, int pageSize)
    {
        var context = new RejectingFacultyDbContext();
        var handler = new GetStaffMembersHandler(context);
        var request = new GetStaffMembers { PageNumber = pageNumber, PageSize = pageSize };

        var result = await handler.Execute(request, TestContext.Current.CancellationToken);

        var failure = Assert.IsType<ErrorType>(result.Value);
        Assert.Equal(ResponseStatus.BadRequest, failure.Status);
        Assert.Equal(handler.Validator.Validate(request).Errors[0].ErrorMessage, failure.Message);
        Assert.Equal(0, context.QueryAccessCount);
        Assert.Equal(0, context.SaveChangesCount);
    }
}
