// BlazorHashRouter JavaScript interop module
// Handles hashchange events and browser navigation interception

let callbacks = [];
let lastHash = '';
let initialized = false;

/**
 * Initialize hash router event listeners.
 * This is called once when the first HashRouter component mounts.
 */
function initializeListeners() {
    if (initialized) return;
    initialized = true;
    lastHash = window.location.hash;

    const notify = () => {
        const hash = window.location.hash;
        if (hash !== lastHash) {
            lastHash = hash;
            callbacks.forEach(cb => {
                if (cb) {
                    try {
                        cb.invokeMethodAsync('OnHashChanged', hash);
                    } catch (e) {
                        console.warn('HashRouter: Failed to invoke callback', e);
                    }
                }
            });
        }
    };

    // Listen for hashchange (direct hash navigation)
    window.addEventListener('hashchange', notify);

    // Listen for popstate (browser back/forward)
    window.addEventListener('popstate', notify);

    // Intercept pushState to detect programmatic hash changes
    const originalPushState = history.pushState;
    history.pushState = function() {
        originalPushState.apply(this, arguments);
        setTimeout(notify, 0);
    };

    // Intercept replaceState to detect programmatic hash changes
    const originalReplaceState = history.replaceState;
    history.replaceState = function() {
        originalReplaceState.apply(this, arguments);
        setTimeout(notify, 0);
    };
}

/**
 * Register a .NET callback to receive hash change notifications.
 * @param {object} dotNetRef - The .NET object reference to callback
 * @returns {number} The callback index for later unregistration
 */
export function register(dotNetRef) {
    initializeListeners();
    const index = callbacks.length;
    callbacks.push(dotNetRef);
    return index;
}

/**
 * Unregister a .NET callback by index.
 * @param {number} index - The callback index returned from register()
 */
export function unregister(index) {
    if (index >= 0 && index < callbacks.length) {
        callbacks[index] = null;
    }
}

/**
 * Get the current hash value.
 * @returns {string} The current window.location.hash
 */
export function getCurrentHash() {
    return window.location.hash;
}

/**
 * Navigate to a hash path.
 * @param {string} hash - The hash to navigate to (e.g., "#/counter")
 */
export function navigateToHash(hash) {
    window.location.hash = hash;
}
