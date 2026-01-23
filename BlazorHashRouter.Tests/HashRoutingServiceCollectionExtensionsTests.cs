using BlazorHashRouter;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorHashRouter.Tests;

/// <summary>
/// Tests for HashRoutingServiceCollectionExtensions - validates DI registration.
/// </summary>
public class HashRoutingServiceCollectionExtensionsTests
{
    [Fact]
    public void AddHashRouting_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();

        var result = services.AddHashRouting();

        Assert.Same(services, result);
    }

    [Fact]
    public void AddHashRouting_DoesNotThrow()
    {
        var services = new ServiceCollection();

        var exception = Record.Exception(() => services.AddHashRouting());

        Assert.Null(exception);
    }

    [Fact]
    public void AddHashRouting_MultipleCalls_DoNotThrow()
    {
        var services = new ServiceCollection();

        var exception = Record.Exception(() =>
        {
            services.AddHashRouting();
            services.AddHashRouting();
            services.AddHashRouting();
        });

        Assert.Null(exception);
    }
}
