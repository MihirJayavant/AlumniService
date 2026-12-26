using Alumni.Api.GraphQL;
using HotChocolate;

namespace Alumni.Api.UnitTests.GraphQL;

public class GraphQLResultTests
{
    [Fact]
    public void Unwrap_WhenSuccessful_ReturnsOriginalPayload()
    {
        var payload = new object();
        HandlerResult<object> result = payload;

        Assert.Same(payload, GraphQLResult.Unwrap(result));
    }

    [Fact]
    public void Unwrap_WhenObjectResultContainsError_ThrowsGraphQLException()
    {
        HandlerResult<object> result = new ErrorType { Status = ResponseStatus.NotFound, Message = "Missing" };

        var exception = Assert.Throws<GraphQLException>(() => GraphQLResult.Unwrap(result));

        Assert.Equal("NOT_FOUND", Assert.Single(exception.Errors).Code);
    }

    [Theory]
    [InlineData(ResponseStatus.BadRequest, "BAD_REQUEST")]
    [InlineData(ResponseStatus.NotFound, "NOT_FOUND")]
    [InlineData(ResponseStatus.Conflict, "CONFLICT")]
    [InlineData(ResponseStatus.Unauthorized, "UNAUTHORIZED")]
    [InlineData(ResponseStatus.Forbidden, "FORBIDDEN")]
    public void Unwrap_WhenExpectedFailure_PreservesMessageAndMapsCode(ResponseStatus status, string code)
    {
        HandlerResult<string> result = new ErrorType { Status = status, Message = "Specific failure" };

        var exception = Assert.Throws<GraphQLException>(() => GraphQLResult.Unwrap(result));

        var error = Assert.Single(exception.Errors);
        Assert.Equal(code, error.Code);
        Assert.Equal("Specific failure", error.Message);
    }

    [Theory]
    [InlineData(ResponseStatus.InternalError)]
    [InlineData(ResponseStatus.ServiceUnavailable)]
    [InlineData((ResponseStatus)0)]
    [InlineData((ResponseStatus)599)]
    public void Unwrap_WhenUnexpectedFailure_HidesInternalDetails(ResponseStatus status)
    {
        HandlerResult<string> result = new ErrorType
        {
            Status = status,
            Message = "Private connection string and provider details"
        };

        var exception = Assert.Throws<GraphQLException>(() => GraphQLResult.Unwrap(result));

        var error = Assert.Single(exception.Errors);
        Assert.Equal("INTERNAL_ERROR", error.Code);
        Assert.DoesNotContain("Private", error.Message);
        Assert.False(string.IsNullOrWhiteSpace(error.Message));
    }
}
