using Alumni.Auth;
using Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Alumni.IntegrationTests.Staff;

[Collection("PostgreSQL")]
public sealed class BootstrapStaffAdminTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    public ValueTask InitializeAsync() => new(fixture.ResetAsync());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Execute_WhenFirstAdministrator_PersistsLinkedNormalizedProfileAndAccount()
    {
        await SeedAdminRoleAsync();
        using var provider = CreateServices();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<BootstrapStaffAdminHandler>();
        var request = ValidRequest() with { Email = "  ADMIN@Example.COM  ", FirstName = "  Alice  " };

        var result = await handler.Execute(request, TestContext.Current.CancellationToken);

        var response = Assert.IsType<StaffAdminBootstrapped>(result.Value);
        await using var verification = fixture.CreateContext();
        var staff = await verification.StaffMembers.SingleAsync(TestContext.Current.CancellationToken);
        var user = await verification.Users.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(response.FacultyId, staff.FacultyId);
        Assert.Equal(response.UserId, user.Id);
        Assert.Equal(user.Id, staff.AuthUserId);
        Assert.Equal("admin@example.com", staff.Email);
        Assert.Equal(staff.Email, response.Email);
        Assert.Equal(staff.Email, user.Email);
        Assert.Equal("Alice", staff.FirstName);
        Assert.Equal(AccountStatus.Active, user.Status);
        Assert.False(user.EmailConfirmed);
        Assert.NotNull(user.PasswordHash);
        Assert.True(new PasswordHasher<AuthUser>().VerifyHashedPassword(user, user.PasswordHash, request.Password)
            != PasswordVerificationResult.Failed);
        var assignment = await verification.UserRoles.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(user.Id, assignment.UserId);
        Assert.Equal(AuthRoles.FacultyAdmin, assignment.RoleId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Execute_WhenAccountOrRoleCreationFails_RollsBackProfileAndAccount(bool weakPassword)
    {
        if (weakPassword)
        {
            await SeedAdminRoleAsync();
        }
        using var provider = CreateServices();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<BootstrapStaffAdminHandler>();
        var request = ValidRequest() with { Password = weakPassword ? "aaaaaaaa" : "ValidPassword123!" };

        var result = await handler.Execute(request, TestContext.Current.CancellationToken);

        var failure = Assert.IsType<ErrorType>(result.Value);
        Assert.Equal(weakPassword ? ResponseStatus.BadRequest : ResponseStatus.InternalError, failure.Status);
        Assert.DoesNotContain(request.Password, failure.Message, StringComparison.Ordinal);
        await using var verification = fixture.CreateContext();
        Assert.Empty(await verification.StaffMembers.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.Users.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.UserRoles.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(scope.ServiceProvider.GetRequiredService<ApplicationContext>().ChangeTracker.Entries());
    }

    [Fact]
    public async Task Execute_WhenFinalProfileSaveFails_RollsBackAccountRoleAndProfileAndSanitizesError()
    {
        await SeedAdminRoleAsync();
        using var provider = CreateServices();
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<ApplicationContext>();
        var staffContext = new FailingStaffDbContext(context,
            _ => throw new InvalidOperationException("Provider failure containing fake-password-secret"));
        var handler = CreateHandler(services, staffContext);

        var result = await handler.Execute(ValidRequest(), TestContext.Current.CancellationToken);

        var failure = Assert.IsType<ErrorType>(result.Value);
        Assert.Equal(ResponseStatus.InternalError, failure.Status);
        Assert.DoesNotContain("fake-password-secret", failure.Message, StringComparison.Ordinal);
        Assert.Empty(context.ChangeTracker.Entries());
        await using var verification = fixture.CreateContext();
        Assert.Empty(await verification.StaffMembers.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.Users.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.UserRoles.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Execute_WhenCanceledDuringFinalProfileSave_PropagatesCancellationAndRollsBackAllRows()
    {
        await SeedAdminRoleAsync();
        using var provider = CreateServices();
        using var scope = provider.CreateScope();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var services = scope.ServiceProvider;
        var context = services.GetRequiredService<ApplicationContext>();
        var staffContext = new FailingStaffDbContext(context, token =>
        {
            cancellation.Cancel();
            throw new OperationCanceledException(token);
        });
        var handler = CreateHandler(services, staffContext);

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => handler.Execute(ValidRequest(), cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.Empty(context.ChangeTracker.Entries());
        await using var verification = fixture.CreateContext();
        Assert.Empty(await verification.StaffMembers.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.Users.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.UserRoles.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(AccountStatus.PendingActivation)]
    [InlineData(AccountStatus.Disabled)]
    public async Task Execute_WhenExistingAdminIsPendingOrDisabled_RejectsBootstrap(AccountStatus status)
    {
        await SeedAdminRoleAsync();
        await using (var context = fixture.CreateContext())
        {
            var user = new AuthUser
            {
                Email = "existing@example.com",
                NormalizedEmail = "EXISTING@EXAMPLE.COM",
                UserName = "EXISTING@EXAMPLE.COM",
                NormalizedUserName = "EXISTING@EXAMPLE.COM",
                Status = status,
                CreatedAt = DateTimeOffset.UtcNow
            };
            context.Users.Add(user);
            context.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = AuthRoles.FacultyAdmin });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        using var provider = CreateServices();
        using var scope = provider.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<BootstrapStaffAdminHandler>()
            .Execute(ValidRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(ResponseStatus.Conflict, Assert.IsType<ErrorType>(result.Value).Status);
        await using var verification = fixture.CreateContext();
        Assert.Single(await verification.Users.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.StaffMembers.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Execute_WhenStaffProfileAlreadyExists_ReturnsConflictWithoutCreatingAccount()
    {
        await SeedAdminRoleAsync();
        using var provider = CreateServices();
        using (var seedScope = provider.CreateScope())
        {
            var result = await seedScope.ServiceProvider.GetRequiredService<AddStaffMemberHandler>().Execute(new AddStaffMember
            {
                Email = "admin@example.com",
                FirstName = "Alice",
                LastName = "Example",
                Extension = "+91",
                MobileNo = 9876543210
            }, TestContext.Current.CancellationToken);
            Assert.IsType<StaffMemberResponse>(result.Value);
        }
        using var scope = provider.CreateScope();

        var resultBootstrap = await scope.ServiceProvider.GetRequiredService<BootstrapStaffAdminHandler>()
            .Execute(ValidRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(ResponseStatus.Conflict, Assert.IsType<ErrorType>(resultBootstrap.Value).Status);
        await using var verification = fixture.CreateContext();
        Assert.Single(await verification.StaffMembers.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.Users.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Execute_WhenLoginEmailAlreadyExists_RollsBackNewStaffProfile()
    {
        await SeedAdminRoleAsync();
        await using (var context = fixture.CreateContext())
        {
            context.Users.Add(new AuthUser
            {
                Email = "admin@example.com",
                NormalizedEmail = "ADMIN@EXAMPLE.COM",
                UserName = "admin@example.com",
                NormalizedUserName = "ADMIN@EXAMPLE.COM",
                Status = AccountStatus.PendingActivation,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        using var provider = CreateServices();
        using var scope = provider.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<BootstrapStaffAdminHandler>()
            .Execute(ValidRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(ResponseStatus.Conflict, Assert.IsType<ErrorType>(result.Value).Status);
        await using var verification = fixture.CreateContext();
        Assert.Single(await verification.Users.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await verification.StaffMembers.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Execute_WhenConcurrentBootstrapRequests_OnlyOneAdministratorIsCreated()
    {
        await SeedAdminRoleAsync();
        using var provider = CreateServices();
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<BootstrapStaffAdminHandler>();
        var second = secondScope.ServiceProvider.GetRequiredService<BootstrapStaffAdminHandler>();

        var results = await Task.WhenAll(
            first.Execute(ValidRequest(), TestContext.Current.CancellationToken),
            second.Execute(ValidRequest() with { Email = "second@example.com" }, TestContext.Current.CancellationToken));

        Assert.Single(results, result => result is StaffAdminBootstrapped);
        var rejected = Assert.Single(results, result => result is ErrorType);
        Assert.Equal(ResponseStatus.Conflict, Assert.IsType<ErrorType>(rejected.Value).Status);
        await using var verification = fixture.CreateContext();
        var user = Assert.Single(await verification.Users.ToListAsync(TestContext.Current.CancellationToken));
        var staff = Assert.Single(await verification.StaffMembers.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(user.Id, staff.AuthUserId);
        Assert.Single(await verification.UserRoles.ToListAsync(TestContext.Current.CancellationToken));
    }

    private async Task SeedAdminRoleAsync()
    {
        await using var context = fixture.CreateContext();
        context.Roles.Add(new AuthRole
        {
            Id = AuthRoles.FacultyAdmin,
            Name = AuthRoles.FacultyAdmin,
            NormalizedName = AuthRoles.FacultyAdmin.ToUpperInvariant(),
            ConcurrencyStamp = Guid.NewGuid().ToString()
        });
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private ServiceProvider CreateServices()
    {
        using var context = fixture.CreateContext();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(new TestSettings
        {
            Environment = "Development",
            DatabaseSetting = new DatabaseSetting { Connection = context.Database.GetConnectionString()!, Password = "" }
        });
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static BootstrapStaffAdminHandler CreateHandler(IServiceProvider services, IStaffDbContext staffContext) => new(
        staffContext,
        services.GetRequiredService<IAuthDbContext>(),
        services.GetRequiredService<IHandler<CreateAuthUser, AuthUserCreated>>(),
        services.GetRequiredService<IStaffBootstrapTransaction>(),
        services.GetRequiredService<TimeProvider>());

    private sealed class FailingStaffDbContext(
        ApplicationContext context,
        Func<CancellationToken, Task<int>> saveChanges) : IStaffDbContext
    {
        public DbSet<StaffMemberEntity> StaffMembers => context.StaffMembers;

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => saveChanges(cancellationToken);
    }

    private static BootstrapStaffAdmin ValidRequest() =>
        new("admin@example.com", "ValidPassword123!", "Alice", "Example", "+91", 9876543210);

    private sealed class TestSettings : ISettingService
    {
        public required string Environment { get; init; }
        public required DatabaseSetting DatabaseSetting { get; init; }
        public bool IsDevelopment => true;
    }
}
