using Application.Checkout;
using Application.Payments;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.ErrorHandling;

// Maps known Application exceptions to problem details responses.
public sealed class ApplicationExceptionHandler : IExceptionHandler
{
    // Fixed text so internal gateway errors are not exposed.
    private const string PaymentProviderUnavailableDetail =
        "The payment provider could not be reached. Please try again later.";

    // Fixed text so JWT check details are not exposed.
    private const string InvalidNotificationDetail = "The notification could not be verified.";

    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<ApplicationExceptionHandler> _logger;

    public ApplicationExceptionHandler(
        IProblemDetailsService problemDetailsService, ILogger<ApplicationExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    // Writes a problem details response for known exceptions.
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ToProblemDetails(exception);
        if (problem is null)
        {
            return false;
        }

        // Handled exceptions are not logged by ASP.NET Core, so log here.
        Log(exception);

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    #region Private Methods
    // Maps an exception to problem details, or null if unknown.
    private static ProblemDetails? ToProblemDetails(Exception exception) => exception switch
    {
        CheckoutValidationException => new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid checkout request",
            Detail = exception.Message,
        },
        CheckoutInProgressException => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Checkout in progress",
            Detail = exception.Message,
        },
        PaymentGatewayException => new ProblemDetails
        {
            Status = StatusCodes.Status502BadGateway,
            Title = "Payment provider unavailable",
            Detail = PaymentProviderUnavailableDetail,
        },
        PaymentNotificationException => new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid notification",
            Detail = InvalidNotificationDetail,
        },
        _ => null,
    };

    // Logs the exception at a level that fits its type.
    private void Log(Exception exception)
    {
        if (exception is PaymentGatewayException)
        {
            _logger.LogError(exception, "Payment provider call failed");
            return;
        }

        if (exception is PaymentNotificationException)
        {
            // Possible forgery or wrong secret key.
            _logger.LogWarning(exception, "Rejected payment notification");
            return;
        }

        // Client error: no stack trace needed.
        _logger.LogInformation("Request rejected ({ExceptionType}): {Reason}", exception.GetType().Name, exception.Message);
    }
    #endregion
}
