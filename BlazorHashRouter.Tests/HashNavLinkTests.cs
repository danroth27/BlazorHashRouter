using BlazorHashRouter;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BlazorHashRouter.Tests;

/// <summary>
/// Tests for HashNavLink component - validates rendering, active state detection,
/// and navigation behavior.
/// </summary>
public class HashNavLinkTests : BunitContext
{
    public HashNavLinkTests()
    {
        // Set up default navigation manager with a hash-based URL
        Services.AddSingleton<NavigationManager>(new TestableNavigationManager("https://example.com/#/"));
    }

    #region Rendering Tests

    [Fact]
    public void Render_WithHref_RendersAnchorWithHashHref()
    {
        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        Assert.Equal("#/counter", anchor.GetAttribute("href"));
        Assert.Equal("Counter", anchor.TextContent);
    }

    [Fact]
    public void Render_WithHrefWithoutLeadingSlash_RendersCorrectHashHref()
    {
        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "counter")
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        Assert.Equal("#/counter", anchor.GetAttribute("href"));
    }

    [Fact]
    public void Render_WithRootHref_RendersHashRoot()
    {
        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/")
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Home")));

        var anchor = cut.Find("a");
        // Refactored implementation consistently generates "#/" for root path
        Assert.Equal("#/", anchor.GetAttribute("href"));
    }

    [Fact]
    public void Render_WithEmptyHref_RendersHashRoot()
    {
        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "")
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Home")));

        var anchor = cut.Find("a");
        // Refactored implementation consistently generates "#/" for empty path
        Assert.Equal("#/", anchor.GetAttribute("href"));
    }

    [Fact]
    public void Render_WithChildContent_RendersContent()
    {
        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/page")
            .Add(p => p.ChildContent, builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddContent(1, "Nested Content");
                builder.CloseElement();
            }));

        var span = cut.Find("a > span");
        Assert.Equal("Nested Content", span.TextContent);
    }

    [Fact]
    public void Render_WithAdditionalAttributes_RendersAttributes()
    {
        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/page")
            .Add(p => p.AdditionalAttributes, new Dictionary<string, object>
            {
                ["data-test"] = "test-value",
                ["aria-label"] = "Page Link"
            })
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Page")));

        var anchor = cut.Find("a");
        Assert.Equal("test-value", anchor.GetAttribute("data-test"));
        Assert.Equal("Page Link", anchor.GetAttribute("aria-label"));
    }

    #endregion

    #region Active State Tests

    [Fact]
    public void ActiveState_WhenRouteMatchesExactly_AppliesActiveClass()
    {
        SetCurrentUri("https://example.com/#/counter");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.Match, NavLinkMatch.All)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        Assert.Contains("active", anchor.GetAttribute("class") ?? "");
    }

    [Fact]
    public void ActiveState_WhenRouteDoesNotMatch_DoesNotApplyActiveClass()
    {
        SetCurrentUri("https://example.com/#/other");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.Match, NavLinkMatch.All)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        var classAttr = anchor.GetAttribute("class");
        Assert.True(string.IsNullOrEmpty(classAttr) || !classAttr.Contains("active"));
    }

    [Fact]
    public void ActiveState_WithPrefixMatch_MatchesPrefix()
    {
        SetCurrentUri("https://example.com/#/products/123");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/products")
            .Add(p => p.Match, NavLinkMatch.Prefix)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Products")));

        var anchor = cut.Find("a");
        Assert.Contains("active", anchor.GetAttribute("class") ?? "");
    }

    [Fact]
    public void ActiveState_WithPrefixMatch_DoesNotMatchPartialSegment()
    {
        SetCurrentUri("https://example.com/#/productslist");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/products")
            .Add(p => p.Match, NavLinkMatch.Prefix)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Products")));

        var anchor = cut.Find("a");
        var classAttr = anchor.GetAttribute("class");
        Assert.True(string.IsNullOrEmpty(classAttr) || !classAttr.Contains("active"));
    }

    [Fact]
    public void ActiveState_WithAllMatch_DoesNotMatchSubPath()
    {
        SetCurrentUri("https://example.com/#/counter/details");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.Match, NavLinkMatch.All)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        var classAttr = anchor.GetAttribute("class");
        Assert.True(string.IsNullOrEmpty(classAttr) || !classAttr.Contains("active"));
    }

    [Fact]
    public void ActiveState_IgnoresQueryString()
    {
        SetCurrentUri("https://example.com/#/counter?id=5");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.Match, NavLinkMatch.All)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        Assert.Contains("active", anchor.GetAttribute("class") ?? "");
    }

    [Fact]
    public void ActiveState_IsCaseInsensitive()
    {
        SetCurrentUri("https://example.com/#/COUNTER");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.Match, NavLinkMatch.All)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        Assert.Contains("active", anchor.GetAttribute("class") ?? "");
    }

    [Fact]
    public void ActiveState_RootPathMatchesOnlyRoot()
    {
        SetCurrentUri("https://example.com/#/");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/")
            .Add(p => p.Match, NavLinkMatch.Prefix)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Home")));

        var anchor = cut.Find("a");
        Assert.Contains("active", anchor.GetAttribute("class") ?? "");
    }

    [Fact]
    public void ActiveState_RootPathDoesNotMatchSubPaths()
    {
        SetCurrentUri("https://example.com/#/counter");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/")
            .Add(p => p.Match, NavLinkMatch.Prefix)
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Home")));

        var anchor = cut.Find("a");
        var classAttr = anchor.GetAttribute("class");
        Assert.True(string.IsNullOrEmpty(classAttr) || !classAttr.Contains("active"));
    }

    #endregion

    #region Custom ActiveClass Tests

    [Fact]
    public void ActiveClass_WhenActive_AppliesCustomActiveClass()
    {
        SetCurrentUri("https://example.com/#/counter");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.Match, NavLinkMatch.All)
            .Add(p => p.ActiveClass, "nav-active")
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        Assert.Contains("nav-active", anchor.GetAttribute("class") ?? "");
    }

    [Fact]
    public void ActiveClass_WithExistingClass_AppendsActiveClass()
    {
        SetCurrentUri("https://example.com/#/counter");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.Match, NavLinkMatch.All)
            .Add(p => p.AdditionalAttributes, new Dictionary<string, object>
            {
                ["class"] = "nav-link"
            })
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        var classAttr = anchor.GetAttribute("class");
        Assert.Contains("nav-link", classAttr ?? "");
        Assert.Contains("active", classAttr ?? "");
    }

    [Fact]
    public void ActiveClass_WhenNotActive_PreservesExistingClass()
    {
        SetCurrentUri("https://example.com/#/other");

        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.Match, NavLinkMatch.All)
            .Add(p => p.AdditionalAttributes, new Dictionary<string, object>
            {
                ["class"] = "nav-link"
            })
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var anchor = cut.Find("a");
        var classAttr = anchor.GetAttribute("class");
        Assert.Equal("nav-link", classAttr);
    }

    #endregion

    #region Disposal Tests

    [Fact]
    public void Dispose_WhenCalledMultipleTimes_DoesNotThrow()
    {
        var cut = Render<HashNavLink>(parameters => parameters
            .Add(p => p.Href, "/counter")
            .Add(p => p.ChildContent, builder => builder.AddContent(0, "Counter")));

        var component = cut.Instance;

        // Should not throw
        component.Dispose();
        component.Dispose();
    }

    #endregion

    #region Helpers

    private void SetCurrentUri(string uri)
    {
        Services.AddSingleton<NavigationManager>(new TestableNavigationManager(uri));
    }

    #endregion
}

/// <summary>
/// Testable NavigationManager that allows setting URI for tests.
/// </summary>
public class TestableNavigationManager : NavigationManager
{
    public TestableNavigationManager(string uri)
    {
        Initialize(GetBaseUri(uri), uri);
    }

    public void SetUri(string uri)
    {
        Uri = uri;
        NotifyLocationChanged(false);
    }

    protected override void NavigateToCore(string uri, bool forceLoad)
    {
        // Update the URI and notify
        Uri = NavigateToCore_ResolveUri(uri);
        NotifyLocationChanged(false);
    }

    private string NavigateToCore_ResolveUri(string uri)
    {
        if (uri.StartsWith("http://") || uri.StartsWith("https://"))
        {
            return uri;
        }
        return ToAbsoluteUri(uri).AbsoluteUri;
    }

    private static string GetBaseUri(string uri)
    {
        var uriObj = new Uri(uri);
        return $"{uriObj.Scheme}://{uriObj.Authority}/";
    }
}
