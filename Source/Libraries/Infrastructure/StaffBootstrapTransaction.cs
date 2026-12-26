using Core;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Infrastructure;

// Owns the scope's unit of work. Future invitation and role/status writes must use
// the same transaction-level advisory lock to coordinate with bootstrap.
public sealed partial class StaffBootstrapTransaction(
    ApplicationContext context,
    ILogger<StaffBootstrapTransaction> logger) : IStaffBootstrapTransaction
{
    public async Task<HandlerResult<StaffAdminBootstrapped>> ExecuteAsync(
        Func<CancellationToken, Task<HandlerResult<StaffAdminBootstrapped>>> operation,
        CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is not null || context.ChangeTracker.HasChanges())
        {
            return new ErrorType
            {
                Message = "Bootstrap requires a dedicated unit of work.",
                Status = ResponseStatus.InternalError
            };
        }

        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(71422024001)", cancellationToken);
            var result = await operation(cancellationToken);
            if (result is StaffAdminBootstrapped)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            // Disposing an uncommitted transaction rolls back Identity's intermediate saves.
            return result;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return new ErrorType { Message = "An account or staff profile already exists.", Status = ResponseStatus.Conflict };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogBootstrapFailure(logger, exception.GetType().Name);
            return new ErrorType { Message = "Administrator bootstrap could not be completed.", Status = ResponseStatus.InternalError };
        }
        finally
        {
            context.ChangeTracker.Clear();
        }
    }

    [LoggerMessage(EventId = 1008, Level = LogLevel.Error, Message = "Staff administrator bootstrap failed ({ExceptionType}).")]
    private static partial void LogBootstrapFailure(ILogger logger, string exceptionType);
}
