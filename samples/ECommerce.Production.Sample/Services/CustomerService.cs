using ECommerce.Production.Sample.Infrastructure;

namespace ECommerce.Production.Sample.Services;

/// <summary>
/// Service for customer business logic.
/// </summary>
public class CustomerService
{
    private readonly ECommerceDbContext _context;
    private readonly ILogger<CustomerService> _logger;

    /// <summary>Initializes a new instance of the <see cref="CustomerService"/> class.</summary>
    public CustomerService(ECommerceDbContext context, ILogger<CustomerService> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Validate customer data before persistence.
    /// </summary>
    public bool ValidateCustomer(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains("@"))
        {
            _logger.LogWarning("Invalid email format: {Email}", email);
            return false;
        }

        return true;
    }
}
