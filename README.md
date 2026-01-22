# BlazorHashRouter

A drop-in replacement for Blazor's built-in `Router` component that enables hash-based client-side routing (e.g., `#/counter` instead of `/counter`). This is ideal for deploying Blazor WebAssembly applications to static hosting providers like GitHub Pages, Azure Static Web Apps, or any environment where server-side URL rewriting isn't available.

## Why Hash-Based Routing?

Standard Blazor routing uses path-based URLs (`/counter`, `/products/123`). While this works great with proper server configuration, it causes issues on static hosts:

- **GitHub Pages**: Refreshing `/counter` returns a 404 because there's no `counter.html` file
- **Static file servers**: Deep links don't work without URL rewrite rules
- **CDN hosting**: Often lacks server-side routing capabilities

Hash-based routing solves this by keeping everything after the `#`:
- `https://example.com/#/counter` → The server always serves `index.html`
- The hash fragment is handled entirely client-side
- Refresh and deep links work without server configuration

## Features

- ✅ **Drop-in replacement** for the built-in `Router` component
- ✅ **Route parameters** - Full support for `{id}`, `{id:int}`, `{*catchAll}` patterns
- ✅ **Query parameters** - Parse query strings within the hash fragment
- ✅ **NavigationLock** - Works with Blazor's `<NavigationLock>` component
- ✅ **Programmatic navigation** - Extension methods for `NavigationManager`
- ✅ **HashNavLink component** - Drop-in replacement for `NavLink`
- ✅ **Active link detection** - Proper highlighting of current route
- ✅ **Browser history** - Back/forward navigation works correctly

## Installation

Add a reference to the `BlazorHashRouter` project or NuGet package:

```xml
<ProjectReference Include="..\BlazorHashRouter\BlazorHashRouter.csproj" />
```

## Quick Start

### 1. Update `App.razor`

Replace the standard `Router` with `HashRouter`:

```razor
@using BlazorHashRouter

<HashRouter AppAssembly="@typeof(App).Assembly">
    <Found Context="routeData">
        <RouteView RouteData="@routeData" DefaultLayout="@typeof(MainLayout)" />
        <FocusOnNavigate RouteData="@routeData" Selector="h1" />
    </Found>
    <NotFound>
        <PageTitle>Not found</PageTitle>
        <LayoutView Layout="@typeof(MainLayout)">
            <p role="alert">Sorry, there's nothing at this address.</p>
        </LayoutView>
    </NotFound>
</HashRouter>
```

### 2. Update Navigation Links

Replace `NavLink` with `HashNavLink` in your navigation:

```razor
@using BlazorHashRouter

<HashNavLink href="/" Match="NavLinkMatch.All">Home</HashNavLink>
<HashNavLink href="/counter">Counter</HashNavLink>
<HashNavLink href="/products">Products</HashNavLink>
```

### 3. (Optional) Register Services

If using the extension methods for query parameter parsing:

```csharp
builder.Services.AddHashRouting();
```

## Components

### HashRouter

The main router component. Drop-in replacement for Blazor's `Router`.

```razor
<HashRouter AppAssembly="@typeof(App).Assembly"
            AdditionalAssemblies="additionalAssemblies"
            OnNavigateAsync="@OnNavigateAsync">
    <Found Context="routeData">
        <RouteView RouteData="@routeData" DefaultLayout="@typeof(MainLayout)" />
    </Found>
    <NotFound>
        <p>Page not found</p>
    </NotFound>
</HashRouter>
```

**Parameters:**
| Parameter | Type | Description |
|-----------|------|-------------|
| `AppAssembly` | `Assembly` | Required. The assembly containing routable components |
| `AdditionalAssemblies` | `IEnumerable<Assembly>` | Additional assemblies to scan for routes |
| `Found` | `RenderFragment<RouteData>` | Required. Content to display when a route matches |
| `NotFound` | `RenderFragment` | Content to display when no route matches |
| `NotFoundPage` | `Type` | Component type to display for 404s |
| `OnNavigateAsync` | `EventCallback<HashNavigationContext>` | Callback before navigation |

### HashNavLink

Navigation link component that generates hash-based URLs.

```razor
<HashNavLink href="/counter" 
             Match="NavLinkMatch.Prefix"
             ActiveClass="active"
             class="nav-link">
    Counter
</HashNavLink>
```

**Parameters:**
| Parameter | Type | Description |
|-----------|------|-------------|
| `href` | `string` | The path to navigate to (without `#`) |
| `Match` | `NavLinkMatch` | How to match for active state (`All` or `Prefix`) |
| `ActiveClass` | `string` | CSS class when active (default: `"active"`) |
| `ChildContent` | `RenderFragment` | Link content |

## Extension Methods

### NavigationManager Extensions

```csharp
@inject NavigationManager NavigationManager

// Get the current hash path (e.g., "/counter")
var path = NavigationManager.GetHashPath();

// Get query string from hash (e.g., "name=value&foo=bar")
var query = NavigationManager.GetHashQueryString();

// Get parsed query parameters as dictionary
var queryParams = NavigationManager.GetHashQueryParameters();
// queryParams["name"] == "value"

// Navigate to a hash route
NavigationManager.NavigateToHashRoute("/products");
NavigationManager.NavigateToHashRoute("/products", replace: true);
```

## How It Works

### Architecture

```
┌─────────────────────────────────────────────────────────┐
│                    Browser URL                          │
│         https://example.com/#/products/123              │
└─────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────┐
│                    HashRouter                           │
│  1. Intercepts history.pushState/replaceState           │
│  2. Listens for hashchange and popstate events          │
│  3. Extracts path from hash fragment                    │
└─────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────┐
│              Route Matching (via Reflection)            │
│  Uses Blazor's internal RouteTableFactory to match      │
│  "/products/123" against @page directives               │
└─────────────────────────────────────────────────────────┘
                           │
                           ▼
┌─────────────────────────────────────────────────────────┐
│                   Render Component                      │
│  Products.razor with ProductId = 123                    │
└─────────────────────────────────────────────────────────┘
```

### Key Implementation Details

1. **JavaScript Interop**: The router uses JavaScript to intercept `history.pushState` and `history.replaceState` calls, as Blazor's `NavigationManager` doesn't fire `LocationChanged` events for hash-only URL changes.

2. **Reflection-Based Route Matching**: Uses Blazor's internal `RouteTableFactory` via reflection to leverage the same route matching logic as the built-in router. This ensures full compatibility with route constraints (`{id:int}`), optional parameters, and catch-all routes.

3. **NavigationLock Support**: Because the router hooks into Blazor's navigation system before changing routes, `<NavigationLock>` components work correctly to prevent navigation with unsaved changes.

## URL Format

| Standard Blazor | HashRouter |
|-----------------|------------|
| `/` | `/#/` or `/#` |
| `/counter` | `/#/counter` |
| `/products/123` | `/#/products/123` |
| `/search?q=test` | `/#/search?q=test` |

## Page Components

Page components work exactly the same as with standard Blazor routing:

```razor
@page "/products"
@page "/products/{ProductId:int}"

<h1>Products</h1>

@if (ProductId.HasValue)
{
    <p>Viewing product @ProductId</p>
}

@code {
    [Parameter]
    public int? ProductId { get; set; }
}
```

The `@page` directives define routes as normal - HashRouter automatically maps hash URLs to these routes.

## Sample Application

The `BlazorHashRouter.Sample` project demonstrates all features:

- **Home** - Basic navigation
- **Counter** - Simple page with state
- **Products** - Route parameters (`#/products/123`)
- **Query Params** - Query string parsing (`#/query-demo?name=value`)
- **NavigationLock** - Form with unsaved changes protection

Run the sample:

```bash
cd BlazorHashRouter.Sample
dotnet run
```

Then open `http://localhost:5121`

## Limitations

- **SEO**: Hash-based URLs are not indexed by search engines. For SEO-critical applications, use server-side rendering or static site generation.
- **Reflection Warnings**: The library uses reflection to access internal Blazor types, which generates IL2080 trimming warnings. These are expected and the library works correctly with default trimming settings.

## Browser Support

Works in all modern browsers that support:
- ES6 JavaScript
- WebAssembly
- History API

## License

MIT License - See LICENSE file for details.

## Contributing

Contributions are welcome! Please open an issue or pull request on GitHub.
