using BlazorHashRouter;

namespace BlazorHashRouter.Tests;

/// <summary>
/// Tests for HashPath utility class - validates path normalization,
/// href generation, and URI parsing.
/// </summary>
public class HashPathTests
{
    #region Normalize Tests

    [Theory]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("/", "/")]
    [InlineData("/counter", "/counter")]
    [InlineData("counter", "/counter")]
    [InlineData("#/counter", "/counter")]
    [InlineData("#counter", "/counter")]
    [InlineData("/counter?id=5", "/counter")]
    [InlineData("#/counter?id=5", "/counter")]
    [InlineData("/products/123", "/products/123")]
    public void Normalize_ReturnsNormalizedPath(string? input, string expected)
    {
        var result = HashPath.Normalize(input);
        Assert.Equal(expected, result);
    }

    #endregion

    #region ToHref Tests

    [Theory]
    [InlineData(null, "#/")]
    [InlineData("", "#/")]
    [InlineData("/", "#/")]
    [InlineData("/counter", "#/counter")]
    [InlineData("counter", "#/counter")]
    [InlineData("/products/123", "#/products/123")]
    public void ToHref_GeneratesCorrectHashHref(string? input, string expected)
    {
        var result = HashPath.ToHref(input);
        Assert.Equal(expected, result);
    }

    #endregion

    #region FromUri Tests

    [Theory]
    [InlineData("https://example.com/#/counter", "/counter")]
    [InlineData("https://example.com/#/counter?id=5", "/counter")]
    [InlineData("https://example.com/#counter", "/counter")]
    [InlineData("https://example.com/#/", "/")]
    [InlineData("https://example.com/#", "/")]
    [InlineData("https://example.com/", "/")]
    [InlineData("", "/")]
    [InlineData("https://example.com/#/products/123", "/products/123")]
    public void FromUri_ExtractsPath(string uri, string expected)
    {
        var result = HashPath.FromUri(uri);
        Assert.Equal(expected, result);
    }

    #endregion

    #region FragmentFromUri Tests

    [Theory]
    [InlineData("https://example.com/#/counter?query=1", "/counter?query=1")]
    [InlineData("https://example.com/#/page", "/page")]
    [InlineData("https://example.com/#counter", "/counter")]
    [InlineData("https://example.com/", "/")]
    [InlineData("https://example.com/#", "/")]
    [InlineData("", "/")]
    public void FragmentFromUri_ReturnsFullFragment(string uri, string expected)
    {
        var result = HashPath.FragmentFromUri(uri);
        Assert.Equal(expected, result);
    }

    #endregion

    #region QueryStringFromUri Tests

    [Theory]
    [InlineData("https://example.com/#/page?query=1", "query=1")]
    [InlineData("https://example.com/#/page?query=1&foo=bar", "query=1&foo=bar")]
    [InlineData("https://example.com/#/page", null)]
    [InlineData("https://example.com/#/page?", null)]
    [InlineData("https://example.com/", null)]
    [InlineData("", null)]
    public void QueryStringFromUri_ExtractsQueryString(string uri, string? expected)
    {
        var result = HashPath.QueryStringFromUri(uri);
        Assert.Equal(expected, result);
    }

    #endregion
}
