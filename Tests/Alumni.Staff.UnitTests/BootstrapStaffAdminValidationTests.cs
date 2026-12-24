using Core;
using Xunit;

namespace Alumni.Staff.UnitTests;

public class BootstrapStaffAdminValidationTests
{
    [Theory]
    [InlineData("", "Example", "+91", 9876543210)]
    [InlineData("Alice", " ", "+91", 9876543210)]
    [InlineData("Alice", "Example", "", 9876543210)]
    [InlineData("Alice", "Example", "+91", 0)]
    [InlineData("Alice", "Example", "+91", -1)]
    public async Task Execute_WhenProfileIsInvalid_RejectsBeforeStartingTransaction(
        string firstName, string lastName, string extension, long mobileNo)
    {
        var handler = new BootstrapStaffAdminHandler(null!, null!, null!, null!, TimeProvider.System);
        var request = new BootstrapStaffAdmin("admin@example.com", "ValidPassword123!", firstName, lastName, extension, mobileNo);

        var result = await handler.Execute(request, TestContext.Current.CancellationToken);

        Assert.True(result.IsT1);
        Assert.Equal(ResponseStatus.BadRequest, result.AsT1.Status);
    }

    [Fact]
    public async Task Execute_WhenProfileEmailExceedsStorageLimit_RejectsBeforeStartingTransaction()
    {
        var handler = new BootstrapStaffAdminHandler(null!, null!, null!, null!, TimeProvider.System);
        var email = $"{new string('a', 60)}@{new string('b', 40)}.com";
        var request = new BootstrapStaffAdmin(email, "ValidPassword123!", "Alice", "Example", "+91", 9876543210);

        var result = await handler.Execute(request, TestContext.Current.CancellationToken);

        Assert.True(result.IsT1);
        Assert.Equal(ResponseStatus.BadRequest, result.AsT1.Status);
    }
}
