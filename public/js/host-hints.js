// Host hints for the WebView2 build.
//
// The WebView2 host injects a shim into every document, but a page whose CSP
// forbids it would leave the UI without the hint that the Office pages exist.
// This file is a normal same-origin script (allowed by `script-src 'self'`), so
// the routing decision never depends on the injection path alone.
//
// In Electron `chrome.webview` is undefined, so this is a no-op there.
(function () {
  if (typeof window === 'undefined') return;
  if (!window.chrome || !window.chrome.webview) return;
  window.__filemeowOfficeRoot = '/office';
  window.__filemeowHost = 'webview2';
})();
