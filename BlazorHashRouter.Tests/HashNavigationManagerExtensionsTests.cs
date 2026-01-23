using BlazorHashRouter;
using Microsoft.AspNetCore.Components;

namespace BlazorHashRouter.Tests;

/// <summary>
/// Tests for HashNavigationManagerExtensions - validates hash path extraction,
/// query string parsing, and navigation methods.
/// </summary>
public class HashNavigationManagerExtensionsTests
{
    #region GetHashPath Tests

    [Theory]
    [InlineData("https://example.com/#/counter", "/counter")]
    [InlineData("https://example.com/#/products/123", "/products/123")]
    [InlineData("https://example.com/#/", "/")]
    [InlineData("https://example.com/#", "/")]
    [InlineData("https://example.com/", "/")]
    [InlineData("https://example.com", "/")]
    public void GetHashPath_ExtractsPathCorrectly(string uri, string expectedPath)
    {
        var navigationManager = CreateNavigationManager(uri);

        var result = navigationManager.GetHashPath();

        Assert.Equal(expectedPath, result);
    }

    [Theory]
    [InlineData("https://example.com/#/counter?id=5", "/counter")]
    [InlineData("https://example.com/#/page?query=1&foo=bar", "/page")]
    [InlineData("https://example.com/#/search?q=hello%20world", "/search")]
    public void GetHashPath_RemovesQueryString(string uri, string expectedPath)
    {
        var navigationManager = CreateNavigationManager(uri);

        var result = navigationManager.GetHashPath();

        Assert.Equal(expectedPath, result);
    }

    [Theory]
    [InlineData("https://example.com/#counter", "/counter")]
    [InlineData("https://example.com/#products/123", "/products/123")]
    public void GetHashPath_NormalizesPathWithoutLeadingSlash(string uri, string expectedPath)
    {
        var navigationManager = CreateNavigationManager(uri);

        var result = navigationManager.GetHashPath();

        Assert.Equal(expectedPath, result);
    }

    #endregion

    #region GetHashQueryString Tests

    [Theory]
    [InlineData("https://example.com/#/page?query=1", "query=1")]
    [InlineData("https://example.com/#/page?query=1&foo=bar", "query=1&foo=bar")]
    [InlineData("https://example.com/#/search?q=hello%20world", "q=hello%20world")]
    public void GetHashQueryString_ExtractsQueryStringCorrectly(string uri, string expectedQuery)
    {
        var navigationManager = CreateNavigationManager(uri);

        var result = navigationManager.GetHashQueryString();

        Assert.Equal(expectedQuery, result);
    }

    [Theory]
    [InlineData("https://example.com/#/page")]
    [InlineData("https://example.com/#/page?")]
    [InlineData("https://example.com/")]
    [InlineData("https://example.com/#")]
    public void GetHashQueryString_ReturnsNullWhenNoQueryString(string uri)
    {
        var navigationManager = CreateNavigationManager(uri);

        var result = navigationManager.GetHashQueryString();

        Assert.Null(result);
    }

    #endregion

    #region NavigateToHashRoute Tests

    [Theory]
    [InlineData("/counter", "#/counter")]
    [InlineData("counter", "#/counter")]
    [InlineData("/products/123", "#/products/123")]
    [InlineData("", "#/")]
    public void NavigateToHashRoute_NavigatesToCorrectHashPath(string inputPath, string expectedHashPath)
    {
        var navigationManager = new TrackingNavigationManager("https://example.com/");

        navigationManager.NavigateToHashRoute(inputPath);

        Assert.Equal(expectedHashPath, navigationManager.LastNavigatedUri);
    }

    [Fact]
    public void NavigateToHashRoute_PassesForceLoadParameter()
    {
        var navigationManager = new TrackingNavigationManager("https://example.com/");

        navigationManager.NavigateToHashRoute("/counter", forceLoad: true);

        Assert.True(navigationManager.LastForceLoad);
    }

    [Fact]
    public void NavigateToHashRoute_PassesReplaceParameter()
    {
        var navigationManager = new TrackingNavigationManager("https://example.com/");

        navigationManager.NavigateToHashRoute("/counter", replace: true);

        Assert.True(navigationManager.LastReplace);
    }

    #endregion

    #region GetHashFragment Tests

    [Theory]
    [InlineData("https://example.com/#/counter?query=1", "/counter?query=1")]
    [InlineData("https://example.com/#/page", "/page")]
    [InlineData("https://example.com/#counter", "/counter")]
    [InlineData("https://example.com/", "/")]
    [InlineData("https://example.com/#", "/")]
    public void GetHashFragment_ReturnsFullFragment(string uri, string expectedFragment)
    {
        var navigationManager = CreateNavigationManager(uri);

        var result = navigationManager.GetHashFragment();

        Assert.Equal(expectedFragment, result);
    }

    #endregion

    #region GetHashQueryParameters Tests

    [Fact]
    public void GetHashQueryParameters_ParsesMultipleParameters()
    {
        var navigationManager = CreateNavigationManager("https://example.com/#/page?foo=bar&baz=qux");

        var result = navigationManager.GetHashQueryParameters();

        Assert.Equal(2, result.Count);
        Assert.Equal("bar", result["foo"]);
        Assert.Equal("qux", result["baz"]);
    }

    [Fact]
    public void GetHashQueryParameters_DecodesUrlEncodedValues()
    {
        var navigationManager = CreateNavigationManager("https://example.com/#/page?name=John%20Doe&city=New%20York");

        var result = navigationManager.GetHashQueryParameters();

        Assert.Equal("John Doe", result["name"]);
        Assert.Equal("New York", result["city"]);
    }

    [Fact]
    public void GetHashQueryParameters_HandlesEmptyValue()
    {
        var navigationManager = CreateNavigationManager("https://example.com/#/page?flag=&name=test");

        var result = navigationManager.GetHashQueryParameters();

        Assert.Equal("", result["flag"]);
        Assert.Equal("test", result["name"]);
    }

    [Fact]
    public void GetHashQueryParameters_ReturnsEmptyDictionaryWhenNoQueryString()
    {
        var navigationManager = CreateNavigationManager("https://example.com/#/page");

        var result = navigationManager.GetHashQueryParameters();

        Assert.Empty(result);
    }

    [Fact]
    public void GetHashQueryParameters_IsCaseInsensitive()
    {
        var navigationManager = CreateNavigationManager("https://example.com/#/page?Name=John");

        var result = navigationManager.GetHashQueryParameters();

        Assert.Equal("John", result["name"]);
        Assert.Equal("John", result["NAME"]);
        Assert.Equal("John", result["Name"]);
    }

    [Fact]
    public void GetHashQueryParameters_HandlesParameterWithoutValue()
    {
        var navigationManager = CreateNavigationManager("https://example.com/#/page?flag");

        var result = navigationManager.GetHashQueryParameters();

        Assert.Equal("", result["flag"]);
    }

    #endregion

    #region Helpers

    private static NavigationManager CreateNavigationManager(string uri)
    {
        return new TestNavigationManager(uri);
    }

    #endregion
}

/// <summary>
/// Test implementation of NavigationManager for unit testing.
/// </summary>
public class TestNavigationManager : NavigationManager
{
    public TestNavigationManager(string uri)
    {
        Initialize(GetBaseUri(uri), uri);
    }

    protected override void NavigateToCore(string uri, bool forceLoad)
    {
        // No-op for testing
    }

    private static string GetBaseUri(string uri)
    {
        var uriObj = new Uri(uri);
        return $"{uriObj.Scheme}://{uriObj.Authority}/";
    }
}

/// <summary>
/// NavigationManager that tracks navigation calls for testing.
/// </summary>
public class TrackingNavigationManager : NavigationManager
{
    public string? LastNavigatedUri { get; private set; }
    public bool LastForceLoad { get; private set; }
    public bool LastReplace { get; private set; }

    public TrackingNavigationManager(string uri)
    {
        Initialize(GetBaseUri(uri), uri);
    }

    protected override void NavigateToCore(string uri, bool forceLoad)
    {
        LastNavigatedUri = uri;
        LastForceLoad = forceLoad;
    }

    protected override void NavigateToCore(string uri, NavigationOptions options)
    {
        LastNavigatedUri = uri;
        LastForceLoad = options.ForceLoad;
        LastReplace = options.ReplaceHistoryEntry;
    }

    private static string GetBaseUri(string uri)
    {
        var uriObj = new Uri(uri);
        return $"{uriObj.Scheme}://{uriObj.Authority}/";
    }
}
