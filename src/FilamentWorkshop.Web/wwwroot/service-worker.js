// Written by hand; there is no build step for it. It makes the instance installable and
// deliberately keeps nothing for later: without a connection to the instance there is nothing
// to read and nothing to write, so every request goes to the network as it is.

self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('activate', event => event.waitUntil(self.clients.claim()));

// A page that cannot be reached gets a short German note instead of the browser's own error,
// which an app opened from the home screen would otherwise show without any way back.
// Enhanced navigation that fails falls back to a full page load, so it ends up here as well.
self.addEventListener('fetch', event => {
    if (event.request.mode !== 'navigate') {
        return;
    }

    event.respondWith(fetch(event.request).catch(() => noConnection(event.request)));
});

function noConnection(request) {
    const url = new URL(request.url);
    const formWasSubmitted = request.method !== 'GET';
    const page = `<!DOCTYPE html>
<html lang="de">
<head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <meta name="theme-color" content="#212529">
    <title>Keine Verbindung</title>
    <style>
        body { font-family: system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; margin: 0; padding: 2rem 1rem; line-height: 1.5; color: #212529; }
        a { display: inline-block; margin-top: 1rem; padding: .5rem 1rem; border-radius: .375rem; background: #0d6efd; color: #fff; text-decoration: none; }
    </style>
</head>
<body>
    <h1>Keine Verbindung</h1>
    <p>Die Instanz ist gerade nicht erreichbar. Ohne Verbindung lässt sich nichts ansehen und nichts ändern.</p>
    ${formWasSubmitted ? '<p>Was du abgeschickt hast, ist nicht angekommen und nicht gespeichert.</p>' : ''}
    <a href="${escapeHtml(url.pathname + url.search)}">Noch einmal versuchen</a>
</body>
</html>`;
    return new Response(page, { status: 503, headers: { 'Content-Type': 'text/html; charset=utf-8' } });
}

function escapeHtml(text) {
    return text.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
}
