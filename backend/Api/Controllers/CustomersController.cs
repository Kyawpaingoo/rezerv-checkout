using Application.Abstractions.IServices;
using Application.CustomerCards;
using Application.Customers;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/customers")]
public class CustomersController : ControllerBase
{
    private readonly ICustomerService _customerService;
    private readonly ICustomerCardService _customerCardService;

    public CustomersController(ICustomerService customerService, ICustomerCardService customerCardService)
    {
        _customerService = customerService;
        _customerCardService = customerCardService;
    }

    /// <summary>Lists all customers (seeded data), ordered by id.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CustomerResponse>>(StatusCodes.Status200OK, "application/json")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var customers = await _customerService.GetAllAsync(cancellationToken);
        return Ok(customers);
    }

    /// <summary>Gets one customer by id.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var customer = await _customerService.GetByIdAsync(id, cancellationToken);
        if (customer is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Customer not found",
                detail: $"Customer {id} does not exist.");
        }

        return Ok(customer);
    }

    /// <summary>Lists a customer's saved cards (masked), newest first. Empty when they have none.</summary>
    [HttpGet("{id:int}/cards")]
    [ProducesResponseType<IReadOnlyList<CustomerCardResponse>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> GetCards(int id, CancellationToken cancellationToken)
    {
        var cards = await _customerCardService.GetByCustomerIdAsync(id, cancellationToken);
        if (cards is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Customer not found",
                detail: $"Customer {id} does not exist.");
        }

        return Ok(cards);
    }
}
