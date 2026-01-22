// HashRouter JavaScript interop for handling hashchange events
export function initialize(dotNetHelper) {
    window.addEventListener('hashchange', function () {
        dotNetHelper.invokeMethodAsync('OnHashChanged', window.location.hash);
    });
    
    // Store reference for cleanup
    window.__hashRouterHelper = dotNetHelper;
}

export function dispose() {
    window.__hashRouterHelper = null;
}

export function getCurrentHash() {
    return window.location.hash;
}

export function navigateToHash(hash) {
    window.location.hash = hash;
}
