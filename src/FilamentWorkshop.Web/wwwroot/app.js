// Registers the service worker that makes the instance installable on the home screen.
if ('serviceWorker' in navigator) {
    navigator.serviceWorker.register('/service-worker.js');
}
