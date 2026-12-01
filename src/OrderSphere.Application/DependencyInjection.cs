using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using OrderSphere.Application.Common.Behaviors;

namespace OrderSphere.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers Application layer services: MediatR handlers, FluentValidation validators,
    /// and pipeline behaviors.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(assembly);

            // Order of pipeline execution matters: Logging wraps Validation wraps Handlers
            configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly);

        return services;
    }
}
