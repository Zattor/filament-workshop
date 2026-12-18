# Web-Push in PWAs auf iOS und Android

Research zu Ticket [#4](https://github.com/Zattor/filament-workshop/issues/4). Stand der Recherche: 2026-12-18 (aktuell: iOS/iPadOS 27.3 mit Safari 27.3, Chrome für Android als Evergreen-Browser).

Kennzeichnung der Aussagen: **[belegt]** = in der verlinkten Primärquelle nachgelesen, **[abgeleitet]** = eigene Schlussfolgerung aus belegten Aussagen, **[unbestätigt]** = nicht an einer Primärquelle prüfbar gewesen.

## Kurzantwort

Web-Push funktioniert für eine selbst gehostete PWA auf beiden Plattformen ohne Konto bei Apple oder Google und ohne App-Store. Der Server braucht nur ein VAPID-Schlüsselpaar, einen Speicher für die Abonnements und ausgehendes HTTPS zu den Push-Diensten der Browserhersteller.

- **Android**: funktioniert in Chrome (und Chromium-Browsern, Firefox) auch ohne Installation, sobald der Nutzer die Benachrichtigung erlaubt hat.
- **iOS/iPadOS**: funktioniert ab 16.4, aber **nur**, wenn die App über „Zum Home-Bildschirm“ installiert wurde und die Erlaubnis dort per Fingertipp angefragt wird. Im normalen Safari-Tab gibt es kein Push.
- **Grenze**: Push ist „best effort“ und hängt an einer Erlaubnis, die der Nutzer verweigern oder das System entziehen kann. Ein Hinweis in der App (Zähler offener Anfragen) ist deshalb als Grundlage nötig; Push ist die Ergänzung. E-Mail ist die einzige Alternative, die ohne Installation und Erlaubnis jeden erreicht, kostet den Betreiber aber einen SMTP-Zugang.

## Voraussetzungen auf dem Gerät

### iOS und iPadOS

| Punkt | Befund | Quelle |
| --- | --- | --- |
| Mindestversion | iOS/iPadOS 16.4 | [belegt] [WebKit 16.4][wk-164], [Apple-Doku][apple-doc] |
| Installation | Nur Web-Apps auf dem Home-Bildschirm können die Erlaubnis anfragen. Im Safari-Tab ist die `Notification`-Schnittstelle nicht definiert. | [belegt] [WebKit 16.4][wk-164], [MDN-Kompatibilitätsdaten][bcd-notification] |
| Manifest | Für 16.4 bis 18.x: Manifest mit `display: standalone` oder `fullscreen`. Seit iOS 26 öffnet jede zum Home-Bildschirm hinzugefügte Website standardmäßig als Web-App, auch ohne Manifest; der Nutzer kann das beim Hinzufügen über „Als Web-App öffnen“ abschalten. | [belegt] [WebKit 16.4][wk-164], [Safari 26.0][wk-26] |
| Erlaubnis | Anfrage nur als direkte Reaktion auf eine Nutzeraktion (z. B. Tipp auf „Benachrichtigungen einschalten“). | [belegt] [WebKit 16.4][wk-164], [Apple-Doku][apple-doc] |
| Andere Browser | Chrome, Firefox usw. dürfen seit 16.4 „Zum Home-Bildschirm“ anbieten; die Web-App läuft danach unabhängig vom hinzufügenden Browser als Web-App des Systems. Push **innerhalb** dieser Browser (im Tab) gibt es nicht. | [belegt] [WebKit 16.4][wk-164], [MDN-Kompatibilitätsdaten][bcd-push] (`webview_ios`: nicht unterstützt) |
| Apple-Entwicklerkonto | Nicht nötig. | [belegt] [Apple-Doku][apple-doc] |
| Stille Pushes | Nicht erlaubt. Zeigt der Service Worker nach einem Push nicht sofort eine Benachrichtigung, entzieht Safari die Push-Erlaubnis bzw. das Abonnement. | [belegt] [Apple-Doku][apple-doc], [Declarative Web Push][wk-dwp] |
| Fokus, Mitteilungseinstellungen | Benachrichtigungen der Web-App erscheinen wie die nativer Apps (Sperrbildschirm, Mitteilungszentrale, Fokus). | [belegt] [WebKit 16.4][wk-164] |
| Neuere Versionen | Die Versionshinweise zu Safari 27.0 und der WWDC26-Beitrag von WebKit nennen keine Änderungen an Web-Push oder Home-Bildschirm-Web-Apps. | [belegt] [Safari 27 Release Notes][safari-27], [WebKit WWDC26][wk-wwdc26] |

**Declarative Web Push** (ab iOS/iPadOS 18.4): Die Push-Nachricht beschreibt die Benachrichtigung selbst als JSON (`"web_push": 8030`, `notification` mit `title` und `navigate`, optional `app_badge`); der Browser zeigt sie ohne Service-Worker-Code an. Das Format ist abwärtskompatibel: ältere Browser und andere Engines reichen dieselbe Nachricht an den `push`-Handler des Service Workers. Vorteil: Die Strafe für „stille Pushes“ greift hier nicht, und das Abonnement überlebt es, wenn iOS die Websitedaten samt Service Worker wegräumt. [belegt] [Declarative Web Push][wk-dwp]

### EU-Besonderheit auf iOS

- Apple hatte im Februar 2024 angekündigt, Home-Bildschirm-Web-Apps in der EU mit iOS 17.4 wegen des Digital Markets Act zu entfernen, und das am 1. März 2024 vor Veröffentlichung zurückgenommen; die Funktion blieb erhalten, weiterhin auf WebKit-Basis. Belegt ist das hier nur über Presseberichte, die Apples damalige Entwicklerseite zitieren ([MacRumors][mr-eu], [The Register][reg-eu]). **[unbestätigt an der Primärquelle]**: Apples Seite [„Update on apps distributed in the European Union“][apple-eu] enthält den Abschnitt heute nicht mehr.
- Apples aktuelle EU-Seiten ([DMA-Übersicht][apple-eu], [alternative Browser-Engines][apple-engines]) erwähnen Home-Bildschirm-Web-Apps gar nicht, also auch keine Einschränkung. [belegt]
- Folgerung: Es gibt keinen Hinweis auf eine heute geltende EU-Sonderregel für Web-Push. [abgeleitet] Offen bleibt, wie sich eine Web-App verhält, die in der EU von einem Browser mit eigener Engine zum Home-Bildschirm hinzugefügt wird. [unbestätigt] Ein Test auf einem echten iPhone in Deutschland klärt beides in Minuten und sollte vor der Umsetzung stehen.

### Android

| Punkt | Befund | Quelle |
| --- | --- | --- |
| Browser | Push-API in Chrome für Android (seit 42), Samsung Internet, Firefox für Android (seit 48). In Android-WebViews (In-App-Browser) nicht verfügbar. | [belegt] [MDN-Kompatibilitätsdaten][bcd-push] |
| Installation | Nicht nötig; ein Abonnement aus dem normalen Browser-Tab genügt. | [abgeleitet] aus [MDN-Kompatibilitätsdaten][bcd-push] (kein Installationshinweis, anders als bei iOS) und [web.dev FAQ][webdev-faq] |
| Browser geschlossen | Zustellung funktioniert trotzdem: Android weckt den Browser, der den Service Worker startet. | [belegt] [web.dev FAQ][webdev-faq] |
| Erlaubnis | `subscribe()` verlangt in Chrome `userVisibleOnly: true` und einen VAPID-Schlüssel (`applicationServerKey`); Firefox verlangt eine Nutzeraktion als Auslöser. Es empfiehlt sich überall derselbe Weg wie auf iOS: Schaltfläche, dann Anfrage. | [belegt] [MDN subscribe()][mdn-subscribe], [MDN-Kompatibilitätsdaten][bcd-push], [web.dev Abonnieren][webdev-subscribe] |
| Stille Pushes | Zeigt der `push`-Handler keine Benachrichtigung, blendet Chrome selbst „Diese Website wurde im Hintergrund aktualisiert“ ein. | [belegt] [web.dev Nachrichten verarbeiten][webdev-handle] |
| Automatischer Entzug | Chrome entzieht seit Oktober 2025 die Erlaubnis bei Websites mit sehr wenig Interaktion und vielen Benachrichtigungen. Installierte Web-Apps sind ausgenommen. | [belegt] [Chromium-Blog][chrome-revoke] |
| Google-Konto/Firebase-Projekt | Für den Betreiber nicht nötig. | [belegt] [web.dev FAQ][webdev-faq] |

Folgerung für Android: Installation ist für Push nicht Pflicht, schützt aber vor dem automatischen Entzug der Erlaubnis und ist deshalb auch hier zu empfehlen. [abgeleitet]

[unbestätigt]: Dass Chrome und Firefox auf Android für die Zustellung die Google-Play-Dienste (FCM) brauchen und Push auf Geräten ohne Google-Dienste ausfällt, ist plausibel (ein Mozilla-Bugzilla-Eintrag nennt es für Firefox), aber nicht an aktueller Herstellerdokumentation belegt.

## Was der Server braucht

1. **HTTPS mit gültigem Zertifikat.** Service Worker und Push-API gibt es nur im sicheren Kontext; die Ausnahme `http://localhost` gilt nur für die Entwicklung am eigenen Rechner. [belegt] [MDN Service Worker][mdn-sw], [MDN subscribe()][mdn-subscribe] Ein selbst signiertes Zertifikat verlangt in Chrome besondere Startparameter ([Chromium-FAQ][chromium-sw-faq]) und ist auf den Telefonen der Freunde nicht praktikabel; nötig ist also ein öffentlich vertrauenswürdiges Zertifikat (z. B. Let's Encrypt über einen Reverse Proxy). [abgeleitet]
2. **VAPID-Schlüsselpaar** (ECDSA P-256, RFC 8292). Einmal je Instanz erzeugen, privaten Schlüssel geheim und dauerhaft aufbewahren (Umgebungsvariable oder Volume). Der öffentliche Schlüssel geht an `PushManager.subscribe()`, der private signiert ein JWT je Anfrage (`aud` = Ursprung des Push-Dienstes, `exp` höchstens 24 Stunden, `sub` = `mailto:`-Adresse oder URL des Betreibers). [belegt] [web.dev Protokoll][webdev-protocol], [Apple-Doku][apple-doc] Apple weist Anfragen ab, deren Schlüssel nicht zu dem des Abonnements passt (`VapidPkHashMismatch`); ein Schlüsselwechsel macht also alle Abonnements ungültig. [belegt/abgeleitet] [Apple-Doku][apple-doc]
3. **Speicher für Abonnements**: je Konto und Gerät `endpoint`, `p256dh`, `auth`. Der Endpunkt ist eine geheime „Capability-URL“: Wer ihn kennt, kann Nachrichten schicken. [belegt] [MDN Push API][mdn-push]
4. **Versand**: verschlüsselter HTTP-POST (RFC 8291) an den gespeicherten Endpunkt mit den Kopfzeilen `TTL` (Pflicht), optional `Urgency` und `Topic`; Nutzlast höchstens 4 KB. Dafür gibt es in jeder gängigen Serversprache eine Web-Push-Bibliothek. [belegt] [web.dev Protokoll][webdev-protocol], [Apple-Doku][apple-doc]
5. **Push-Dienste der Hersteller**: Der Browser wählt den Dienst, der Server erfährt ihn aus dem Endpunkt. Apple: `https://*.push.apple.com` (APNs). [belegt] [Apple-Doku][apple-doc] Chrome: FCM (`fcm.googleapis.com`), Firefox: Mozilla Autopush (`updates.push.services.mozilla.com`) – Hostnamen aus dem Gedächtnis, [unbestätigt]; keine Hostnamen fest verdrahten. Der Container braucht nur **ausgehendes** HTTPS dorthin; die Push-Dienste rufen die Instanz nie auf. [abgeleitet] aus dem Protokollablauf in [web.dev Protokoll][webdev-protocol]
6. **Aufräumen**: Antwort `404` oder `410` heißt, das Abonnement ist erloschen und wird gelöscht; `429` heißt drosseln. [belegt] [web.dev Protokoll][webdev-protocol], [Apple-Doku][apple-doc]

Folgerung für den Betrieb: Push braucht keinen zusätzlichen Container und keinen Drittanbieter-Vertrag, nur zwei Konfigurationswerte (VAPID-Schlüssel, Kontaktadresse) und eine Tabelle. Die Instanz muss für Push nicht aus dem Internet erreichbar sein (etwa bei Betrieb hinter einem VPN), solange sie selbst ins Internet kommt und das Gerät Internet hat; der Tipp auf die Benachrichtigung öffnet die App dann aber nur, wenn die Instanz vom Gerät aus erreichbar ist. [abgeleitet]

## Einschränkungen

- **iOS verlangt die Installation.** Wer die App nur im Safari-Tab nutzt, bekommt nie Push. Die App muss das erkennen und zur Installation anleiten; eine automatische Installationsaufforderung gibt es auf iOS nicht. [abgeleitet] aus [WebKit 16.4][wk-164]
- **Die Erlaubnis ist freiwillig und widerruflich.** Abgelehnt, in den Systemeinstellungen abgeschaltet oder vom Browser entzogen: Der Server erfährt davon höchstens über einen fehlgeschlagenen Versand. Push kann deshalb nie der einzige Weg sein, auf dem eine Anfrage sichtbar wird. [abgeleitet]
- **Abonnement je Gerät und Browser.** Neues Telefon, neu installierte Web-App oder gelöschte Websitedaten heißen: neu abonnieren. Die App sollte beim Start prüfen, ob ihr Abonnement noch besteht. [abgeleitet] aus [MDN Push API][mdn-push]
- **Jeder Push muss sichtbar sein.** Reine Datenpushes (etwa nur zum Aktualisieren eines Zählers) sind auf beiden Plattformen nicht vorgesehen und führen auf iOS zum Verlust des Abonnements. [belegt] [Apple-Doku][apple-doc], [web.dev Nachrichten verarbeiten][webdev-handle]
- **Zustellung ohne Garantie.** Der Push-Dienst speichert Nachrichten für Offline-Geräte nur begrenzt (bei Apple höchstens 30 Tage, begrenzte Anzahl) und darf die `TTL` kürzen. [belegt] [Apple-Doku][apple-doc], [web.dev Protokoll][webdev-protocol] Für Filament-Anfragen ist das unkritisch.
- **Batterie- und Mengenregeln.** Firefox kontingentiert Pushes ohne sichtbare Benachrichtigung; Chrome nennt keine Grenze. [belegt] [MDN Push API][mdn-push] Bei wenigen Anfragen im Freundeskreis ohne Bedeutung.
- **Metadaten bei Dritten.** Der Inhalt ist Ende-zu-Ende verschlüsselt und für den Push-Dienst nicht lesbar; Apple, Google oder Mozilla sehen aber, dass und wann die Instanz ein Gerät anspricht. [belegt] [web.dev Protokoll][webdev-protocol]

## Alternativen und Ergänzungen

| Weg | Erreicht den Nutzer | Voraussetzung | Bewertung |
| --- | --- | --- | --- |
| **Hinweis in der App** (Zähler offener Anfragen, Liste „Anfragen an mich“) | erst beim Öffnen der App | keine; die App ist ohnehin online und lädt den Stand beim Start | Pflichtgrundlage: funktioniert auf jedem Gerät, ohne Erlaubnis und ohne Dritte. [abgeleitet] |
| **Web-Push** | sofort, auch bei geschlossener App | siehe oben; auf iOS Installation | sinnvolle Ergänzung zum Einschalten je Gerät. |
| **App-Badge** (`navigator.setAppBadge`) | Zahl am App-Symbol | iOS/iPadOS ab 16.4, nur installierte Web-App; setzbar im Vordergrund und im `push`-Handler, Anzeige richtet sich nach den Mitteilungseinstellungen. Chrome für Android unterstützt die API nicht; Android zeigt bei ungelesener Benachrichtigung selbst einen Punkt am Symbol. | kleine Zugabe zum Push, kein eigener Kanal: ohne Push wird das Badge nur aktualisiert, während die App offen ist. [belegt] [WebKit 16.4][wk-164], [MDN-Kompatibilitätsdaten][bcd-badge], [Chrome Badging][chrome-badge] |
| **E-Mail** | sofort, unabhängig von Gerät, Installation und Erlaubnis | Betreiber hinterlegt einen SMTP-Zugang; Konten brauchen eine E-Mail-Adresse | robusteste Benachrichtigung, aber zusätzliche Betriebslast und Zustellbarkeitsfragen (Spam-Ordner). Als optionale Funktion der Instanz denkbar. [abgeleitet] |
| Native App, SMS, Messenger-Bots | – | App-Store-Konto bzw. Drittanbieter | passt nicht zum selbst gehosteten, privaten Rahmen; nicht weiter verfolgt. |

## Folgerung für die Spezifikation

Vorschlag, kein Beschluss:

1. Der Hinweis in der App ist der verbindliche Weg; jede Anfrage ist dort sichtbar, egal ob Push ankommt.
2. Web-Push ist je Gerät einschaltbar über eine Schaltfläche in der App (Nutzeraktion), auf iOS mit vorgeschalteter Installationsanleitung. Nachrichten im deklarativen Format senden und zusätzlich einen `push`-Handler im Service Worker bereitstellen: ein Format für alle Browser.
3. VAPID-Schlüssel und Kontaktadresse sind Konfiguration der Instanz; ohne sie bleibt Push abgeschaltet und die App funktioniert trotzdem.
4. E-Mail hängt an der Entscheidung zu Konten und Anmeldung (gibt es dort ohnehin E-Mail-Adressen und SMTP, etwa für das Zurücksetzen des Passworts?).

## Nicht bestätigt

- Apples eigene Aussage zur Rücknahme der EU-Entfernung (März 2024) ist auf der heutigen Apple-Seite nicht mehr zu finden; belegt nur über Presse.
- Verhalten einer in der EU über einen Browser mit eigener Engine hinzugefügten Web-App.
- Abhängigkeit von Google-Play-Diensten für Push in Chrome/Firefox auf Android.
- Hostnamen der Push-Dienste von Google und Mozilla.
- Ob Safari 27.1 bis 27.3 etwas an Web-Push geändert haben (nur die Hinweise zu 27.0 wurden vollständig gelesen).
- Kein Gerätetest: Alle Aussagen stammen aus Dokumentation, nicht aus einem Versuch mit einem echten iPhone oder Android-Gerät.

## Quellen

- [WebKit: Web Push for Web Apps on iOS and iPadOS (16.4)][wk-164]
- [WebKit: Meet Declarative Web Push][wk-dwp]
- [WebKit: WebKit Features in Safari 26.0][wk-26]
- [WebKit: News from WWDC26][wk-wwdc26]
- [Apple: Sending web push notifications in web apps and browsers][apple-doc]
- [Apple: Safari 27 Release Notes][safari-27]
- [Apple: Update on apps distributed in the European Union][apple-eu]
- [Apple: Using alternative browser engines in the European Union][apple-engines]
- [MDN: Push API][mdn-push], [PushManager.subscribe()][mdn-subscribe], [Using Service Workers][mdn-sw]
- MDN browser-compat-data: [PushManager][bcd-push], [Notification][bcd-notification], [Navigator.setAppBadge][bcd-badge]
- [web.dev: The Web Push Protocol][webdev-protocol], [Subscribing a User][webdev-subscribe], [Push Events][webdev-handle], [Push Notifications FAQ][webdev-faq]
- [Chrome for Developers: Badging for app icons][chrome-badge]
- [Chromium-Blog: Automatic notification permission revocation (2025-10-10)][chrome-revoke]
- [Chromium: Service Worker FAQ][chromium-sw-faq]
- Sekundär (EU-Rücknahme 2024): [MacRumors][mr-eu], [The Register][reg-eu]

[wk-164]: https://webkit.org/blog/13878/web-push-for-web-apps-on-ios-and-ipados/
[wk-dwp]: https://webkit.org/blog/16535/meet-declarative-web-push/
[wk-26]: https://webkit.org/blog/17333/webkit-features-in-safari-26-0/
[wk-wwdc26]: https://webkit.org/blog/17967/news-from-wwdc26-webkit-in-safari-27-beta/
[apple-doc]: https://developer.apple.com/documentation/usernotifications/sending-web-push-notifications-in-web-apps-and-browsers
[safari-27]: https://developer.apple.com/documentation/safari-release-notes/safari-27-release-notes
[apple-eu]: https://developer.apple.com/support/dma-and-apps-in-the-eu/
[apple-engines]: https://developer.apple.com/support/alternative-browser-engines/
[mdn-push]: https://developer.mozilla.org/en-US/docs/Web/API/Push_API
[mdn-subscribe]: https://developer.mozilla.org/en-US/docs/Web/API/PushManager/subscribe
[mdn-sw]: https://developer.mozilla.org/en-US/docs/Web/API/Service_Worker_API/Using_Service_Workers
[bcd-push]: https://github.com/mdn/browser-compat-data/blob/main/api/PushManager.json
[bcd-notification]: https://github.com/mdn/browser-compat-data/blob/main/api/Notification.json
[bcd-badge]: https://github.com/mdn/browser-compat-data/blob/main/api/Navigator.json
[webdev-protocol]: https://web.dev/articles/push-notifications-web-push-protocol
[webdev-subscribe]: https://web.dev/articles/push-notifications-subscribing-a-user
[webdev-handle]: https://web.dev/articles/push-notifications-handling-messages
[webdev-faq]: https://web.dev/articles/push-notifications-faq
[chrome-badge]: https://developer.chrome.com/docs/capabilities/web-apis/badging-api
[chrome-revoke]: https://blog.google/chromium/automatic-notification-permission/
[chromium-sw-faq]: https://www.chromium.org/blink/serviceworker/service-worker-faq/
[mr-eu]: https://www.macrumors.com/2024/03/01/apple-walks-back-decision-to-disable-eu-web-apps/
[reg-eu]: https://www.theregister.com/2024/03/02/apple_reverses_pwa_decision/
