using ECommerce.Production.Sample.Infrastructure;
using ECommerce.Production.Sample.Models;
using ECommerce.Production.Sample.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Production.Sample.Controllers;

/// <summary>
/// Customer management controller with automatic audit trail.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class CustomersController : ControllerBase
{
    private readonly ECommerceDbContext _context;
    private readonly CustomerService _customerService;
    private readonly ILogger<CustomersController> _logger;

    /// <summary>Initializes a new instance of the <see cref="CustomersController"/> class.</summary>
    public CustomersController(
        ECommerceDbContext context,
        CustomerService customerService,
        ILogger<CustomersController> logger)
    {
        _context = context;
        _customerService = customerService;
        _logger = logger;
    }

    /// <summary>
    /// Get all customers (response is redacted by role).
    /// </summary>
    /// <returns>List of customers with sensitive data redacted.</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<Customer>>> GetCustomers()
    {
        _logger.LogInformation("Fetching all customers");
        var customers = await _context.Customers
            .Where(c => c.DeletedAt == null)
            .ToListAsync();

        return Ok(customers);
    }

    /// <summary>
    /// Get customer by ID (response is redacted by role).
    /// </summary>
    /// <param name="id">Customer identifier</param>
    /// <returns>Customer details with sensitive data redacted.</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Customer>> GetCustomer(string id)
    {
        var customer = await _context.Customers
            .Include(c => c.Orders)
            .FirstOrDefaultAsync(c => c.Id == id && c.DeletedAt == null);

        if (customer == null)
        {
            _logger.LogWarning("Customer {CustomerId} not found", id);
            return NotFound();
        }

        return Ok(customer);
    }

    /// <summary>
    /// Create a new customer (automatically audited).
    /// </summary>
    /// <param name="customer">Customer data</param>
    /// <returns>Created customer with assigned ID.</returns>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Customer>> CreateCustomer([FromBody] CreateCustomerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            return BadRequest("Email is required");

        var customer = new Customer
        {
            Id = Guid.NewGuid().ToString(),
            FullName = request.FullName,
            Email = request.Email,
            Phone = request.Phone,
            Address = request.Address,
            Profile = new CustomerProfile
            {
                PreferredLanguage = request.PreferredLanguage ?? "en-US",
                OptInMarketing = request.OptInMarketing
            }
        };

        _context.Customers.Add(customer);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Customer {CustomerId} created", customer.Id);

        return CreatedAtAction(nameof(GetCustomer), new { id = customer.Id }, customer);
    }

    /// <summary>
    /// Update customer (changes are automatically audited).
    /// </summary>
    /// <param name="id">Customer identifier</param>
    /// <param name="request">Updated customer data</param>
    /// <returns>Updated customer.</returns>
    [HttpPut("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Customer>> UpdateCustomer(string id, [FromBody] UpdateCustomerRequest request)
    {
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == id && c.DeletedAt == null);

        if (customer == null)
            return NotFound();

        // Update fields (audit interceptor will capture these changes)
        customer.FullName = request.FullName ?? customer.FullName;
        customer.Email = request.Email ?? customer.Email;
        customer.Phone = request.Phone ?? customer.Phone;
        customer.Address = request.Address ?? customer.Address;
        customer.UpdatedAt = DateTime.UtcNow;

        _context.Customers.Update(customer);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Customer {CustomerId} updated", customer.Id);

        return Ok(customer);
    }

    /// <summary>
    /// Soft delete customer (data retained for audit trail).
    /// </summary>
    /// <param name="id">Customer identifier</param>
    /// <returns>No content on success.</returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCustomer(string id)
    {
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == id && c.DeletedAt == null);

        if (customer == null)
            return NotFound();

        customer.DeletedAt = DateTime.UtcNow;

        _context.Customers.Update(customer);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Customer {CustomerId} deleted (soft delete)", id);

        return NoContent();
    }
}

/// <summary>
/// Request model for creating a customer.
/// </summary>
public class CreateCustomerRequest
{
    /// <summary>Gets or sets the customer's full name.</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Gets or sets the customer's email address.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Gets or sets the customer's phone number.</summary>
    public string? Phone { get; set; }

    /// <summary>Gets or sets the customer's address.</summary>
    public string? Address { get; set; }

    /// <summary>Gets or sets the preferred language.</summary>
    public string? PreferredLanguage { get; set; }

    /// <summary>Gets or sets marketing opt-in.</summary>
    public bool OptInMarketing { get; set; }
}

/// <summary>
/// Request model for updating a customer.
/// </summary>
public class UpdateCustomerRequest
{
    /// <summary>Gets or sets the customer's full name.</summary>
    public string? FullName { get; set; }

    /// <summary>Gets or sets the customer's email address.</summary>
    public string? Email { get; set; }

    /// <summary>Gets or sets the customer's phone number.</summary>
    public string? Phone { get; set; }

    /// <summary>Gets or sets the customer's address.</summary>
    public string? Address { get; set; }
}
