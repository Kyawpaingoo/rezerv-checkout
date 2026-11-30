using Application.Checkout;
using Application.Payments;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.ErrorHandling;

// Turns the exceptions Application throws on purpose into RFC 7807 problem details with a fitting
// status code. Any other exception returns false, so UseExceptionHandler writes its generic 500.
public sealed class ApplicationExceptionHandler : IExceptionHandler
{
    // The exception message describes our integration (HTTP status, timeout), not something the
    // client can act on, so the response gets this fixed text instead.
    private const string PaymentProviderUnavailableDetail =
        "The payment provider could not be reached. Please try again later.";

    // The exception message describes our JWT checks; the sender only needs to know it was rejected.
    private const string InvalidNotificationDetail = "The notification could not be verified.";

    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<ApplicationExceptionHandler> _logger;

    public ApplicationExceptionHandler(
        IProblemDetailsService problemDetailsService, ILogger<ApplicationExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = ToProblemDetails(exception);
        if (problem is null)
        {
            return false;
        }

        // When a handler returns true, ASP.NET Core no longer logs the exception, so log it here.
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

    private void Log(Exception exception)
    {
        if (exception is PaymentGatewayException)
        {
            _logger.LogError(exception, "Payment provider call failed");
            return;
        }

        if (exception is PaymentNotificationException)
        {
            // A forgery attempt or a wrong secret key: worth a warning with the cause.
            _logger.LogWarning(exception, "Rejected payment notification");
            return;
        }

        // A client error, not a fault in the API: no stack trace needed.
        _logger.LogInformation("Request rejected ({ExceptionType}): {Reason}", exception.GetType().Name, exception.Message);
    }
    #endregion
}
