# Kein Mailversand in der ersten Version

Ein Konto speichert eine E-Mail-Adresse und der Nutzer meldet sich mit ihr und einem Passwort an, aber die Instanz verschickt keine E-Mails. Die Adresse wird deshalb nicht bestätigt; Einladungen und das Zurücksetzen eines Passworts laufen über einmalige, befristete Links, die der Betreiber erzeugt und selbst weitergibt, etwa per Messenger. So muss der Betreiber einer privaten Instanz keinen Mailversand einrichten und zustellbar halten.

## Erwogene Alternativen

- **Anmeldung per Link in einer E-Mail**: verworfen, weil sie den Mailversand zur Voraussetzung für jede Anmeldung macht.
- **Passkeys**: zurückgestellt, weil der Verlust eines Geräts einen zweiten Weg braucht, der wieder Passwort oder Betreiber heißt.
- **E-Mail des Betreibers in der Konfiguration hinterlegen**: verworfen, weil ohne Mailversand trotzdem ein Link aus dem Protokoll des Containers nötig wäre.

## Folgen

- Das erste Konto entsteht aus einer Einladung, die die Instanz beim ersten Start ins Protokoll des Containers schreibt; wer sie einlöst, wird Betreiber.
- Rücksetzlink für den Betreiber und Übertragung der Betreiberrolle geschehen per Befehl im Container.
- Zurücksetzen per E-Mail und Passkeys sind als spätere Erweiterungen gedacht; die gespeicherte E-Mail-Adresse hält den Weg dorthin offen.
