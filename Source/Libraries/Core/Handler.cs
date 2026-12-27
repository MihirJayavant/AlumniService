using FluentValidation;

namespace Core;

public interface IHandler<TRequest, TResponse>
{
    public AbstractValidator<TRequest> Validator { get; }
    public Task<HandlerResult<TResponse>> Handle(TRequest request, CancellationToken cancellationToken = default);
}

public static class HandlerExtensions
{
    public static async Task<HandlerResult<TResponse>> Execute<TRequest, TResponse>(
        this IHandler<TRequest, TResponse> handler,
        TRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var validationResult = await handler.Validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                return new ErrorType
                {
                    Message = validationResult.Errors.First().ErrorMessage,
                    Status = ResponseStatus.BadRequest,
                };
            }

            var result = await handler.Handle(request, cancellationToken);
            return result is null
                ? new ErrorType { Message = "The handler returned no result." }
                : result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new ErrorType { Message = ex.Message };
        }
    }
}
