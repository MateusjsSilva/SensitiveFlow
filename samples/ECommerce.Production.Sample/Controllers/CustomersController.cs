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
    /// <remarks>
    /// Returns all non-deleted customers with sensitive fields automatically masked or omitted:
    /// - FullName: masked as first initial + asterisks
    /// - Email: masked as first char + asterisks + domain
    /// - Phone: masked except last 2 digits
    /// - Address: completely omitted
    /// - CreditCard: masked except last 4 digits
    /// </remarks>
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
    /// <remarks>
    /// Returns a single customer including their orders. Same redaction rules apply as GET /api/customers.
    /// Navigation cycles (Customer.Orders.Customer) are automatically handled.
    /// </remarks>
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
    /// <param name="request">Customer creation request payload.</param>
    /// <remarks>
    /// Creates a new customer and automatically records the change in the audit trail.
    /// All annotated fields ([PersonalData], [SensitiveData]) are tracked.
    /// Email is required; other fields are optional.
    /// </remarks>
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
            CreditCard = request.CreditCard,
            Profile = new CustomerProfile
            {
                DateOfBirth = request.Profile?.DateOfBirth,
                PreferredLanguage = request.Profile?.PreferredLanguage ?? request.PreferredLanguage ?? "en-US",
                OptInMarketing = request.Profile?.OptInMarketing ?? request.OptInMarketing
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
    /// <remarks>
    /// Updates one or more customer fields. The audit interceptor records before/after values for all annotated fields.
    /// Partial updates are supported: omitted fields are not changed.
    /// </remarks>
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

        _context.Customers.Update(customer);
        await _context.SaveChangesAsync();

        _logger.LogInformation("Customer {CustomerId} updated", customer.Id);

        return Ok(customer);
    }

    /// <summary>
    /// Soft delete customer (data retained for audit trail).
    /// </summary>
    /// <param name="id">Customer identifier</param>
    /// <remarks>
    /// Performs a soft delete: sets DeletedAt timestamp and records the change in the audit trail.
    /// The customer record is not removed from the database, allowing GDPR compliance and audit recovery.
    /// </remarks>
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

    /// <summary>Gets or sets the customer's credit card number.</summary>
    public string? CreditCard { get; set; }

    /// <summary>Gets or sets the customer's profile.</summary>
    public CustomerProfileRequest? Profile { get; set; }

    /// <summary>Gets or sets the preferred language (legacy flat field).</summary>
    public string? PreferredLanguage { get; set; }

    /// <summary>Gets or sets marketing opt-in (legacy flat field).</summary>
    public bool OptInMarketing { get; set; }
}

/// <summary>Profile section of the create customer request.</summary>
public class CustomerProfileRequest
{
    /// <summary>Gets or sets the date of birth.</summary>
    public DateTime? DateOfBirth { get; set; }

    /// <summary>Gets or sets the preferred language.</summary>
    public string? PreferredLanguage { get; set; }

    /// <summary>Gets or sets marketing opt-in preference.</summary>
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
