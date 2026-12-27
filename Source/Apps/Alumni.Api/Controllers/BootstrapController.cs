using Alumni.Api.ExtensionService;

namespace Alumni.Api.Controllers;

public sealed class BootstrapController : IEndpoint
{
    public void Add(IEndpointRouteBuilder app)
        => app.MapPost("/staff/bootstrap", BootstrapAsync)
            .AllowAnonymous()
            .RequireRateLimiting(InvitationRateLimiting.BootstrapPolicy)
            .Produces<StaffAdminBootstrapped>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status429TooManyRequests);

    private static async Task<IResult> BootstrapAsync(
        BootstrapStaffAdmin request,
        BootstrapStaffAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Execute(request, cancellationToken);
        return result is StaffAdminBootstrapped created
            ? Results.Json(created, statusCode: StatusCodes.Status201Created)
            : result.ToServerResult();
    }

}
