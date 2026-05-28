using CleanArchitecture.Sample.Application.UseCases.Customers;
using Microsoft.Extensions.DependencyInjection;

namespace CleanArchitecture.Sample.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<CreateCustomerUseCase>();
        services.AddScoped<GetCustomerUseCase>();
        services.AddScoped<ListCustomersUseCase>();
        services.AddScoped<EraseCustomerUseCase>();
        return services;
    }
}
