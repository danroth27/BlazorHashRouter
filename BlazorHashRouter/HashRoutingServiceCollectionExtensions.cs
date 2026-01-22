using Microsoft.Extensions.DependencyInjection;

namespace BlazorHashRouter;

/// <summary>
/// Extension methods for configuring hash routing services.
/// </summary>
public static class HashRoutingServiceCollectionExtensions
{
    /// <summary>
    /// Adds hash routing services to the service collection.
    /// Note: This is primarily a marker method for future extensibility.
    /// The HashRouter component works with the standard NavigationManager.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddHashRouting(this IServiceCollection services)
    {
        // Currently, HashRouter works with the existing NavigationManager
        // and doesn't require additional service registrations.
        // This method is provided for future extensibility and as a 
        // conventional entry point for setup.
        return services;
    }
}
