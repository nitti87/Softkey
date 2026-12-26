# SoftKeys uppdateringsfunktion

## Planera certifikatbytet

Driftstatus kontrollerar giltighetstiden för det fastställda signeringscertifikatet i installationen. En varning visas från 180 dagar före slutdatum, även om den senaste uppdateringen lyckades. Kontrollen ändrar inga betrodda certifikat.

Förbered en övergångsversion medan den gamla nyckeln fortfarande är giltig. Kontrollera det nya offentliga certifikatet separat. Samordna verifieringen i StartupTrust, SoftKeyUpdateArchive, installation, leverans och återställning. Testa både en uppdatering från föregående version och en återställning på en isolerad dator. En övergångsversion behöver godta båda uttryckligen valda certifikaten och distribueras med den befintliga signaturen innan signeringen byts. Avveckla den gamla nyckeln efter verifierad övergång. Stöd för två certifikat kräver ett separat versionsbyte.

## Uppdatera från SoftKey

SoftKey läser Windows anslutningsstatus varannan sekund samt precis före varje versionssökning och pakethämtning. När Windows saknar internetåtkomst visas en diskret överstruken nätverksikon längst ner till höger i tangentbordets statusrad (med verktygstipset **Ingen internetanslutning**) samt i uppdateringsdialogen om den är öppen. En pågående versionssökning eller pakethämtning avbryts direkt och nya sökningar pausas. Ikonen försvinner och sökningen återupptas automatiskt när Windows rapporterar internetåtkomst igen.

1. När den installerade skrivbordsappen startar, när skrivbordet blir aktivt igen eller när datorn vaknar ur strömsparläge kontrollerar SoftKey versionsinformationen på offentliga GitHub Releases efter cirka två sekunder (med ett snabbt återförsök efter 10 sekunder om nätverket fortfarande kopplar upp efter väckning). SoftKey gör även en bakgrundskontroll när menyn **Arkiv** öppnas om mer än 15 sekunder gått sedan senaste kontrollen. Därefter kontrollerar appen varannan minut med `ETag` (`HTTP 304` utan kvotförbrukning) och har dessutom en kvotfri reservkälla (`softkey-feed/latest-preview.json`) samt tyst automatisk omprövning i uppdateringsdialogen om nätverket eller GitHubs API tillfälligt inte svarar. Kontrollen använder varken konto eller token.
2. En blå statuspunkt visas bredvid **Arkiv** när en nyare version finns. Märkningen **Ny** visas också vid **Uppdatering…** inne i menyn, även om den redan är öppen. Öppna **Arkiv → Uppdatering…** för att se versionssteg, publiceringsdatum, paketstorlek, signaturstatus och kategoriserade versionsanteckningar. Om ingen version visas kan du välja **Sök efter uppdateringar** i dialogen.
3. Välj **Installera uppdateringen** när du vill fortsätta. Först då börjar hämtningen av ZIP-paketet. Förloppsrutan visar paketnamn och hämtad storlek, följt av signaturkontrollen.
4. Godkänn installationen när Windows frågar. SoftKey sparar skrivbordsinställningarna och stänger tangentbordet så att programfilerna kan bytas. Förloppsrutan ligger kvar och visar aktuell fil och antal filer. Installationsprogrammet verifierar den nya versionen och öppnar SoftKey igen.

## Lokal testinstallation

Utvecklingsdatorn behöver en signerad version med uppdateringsmenyn för att prova flödet. Stäng SoftKey via **Arkiv → Avsluta**, öppna **Windows PowerShell** som administratör och kör följande från valfri mapp.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "C:\sofType\Softkey\Update-SoftKey.ps1" -Configuration Release -SignToolPath "C:\sofType\obj\Tools\WindowsSDKBuildTools\10.0.28000.2957\x64\signtool.exe"
```

Det här lokala kommandot bygger, signerar och installerar skrivbordsappen och den aktiva separata inloggningskopian tillsammans. SoftKey öppnas efter en lyckad installation. Därefter använder du **Arkiv → Uppdatering**. Kraven för det framtida installationspaketet till en ny dator finns i [PRIVATE-INSTALLER.md](PRIVATE-INSTALLER.md).

## Bygg och publicera en uppdatering

Kör utvecklingsskripten från Git-utcheckningen. Paketering och publicering använder Git Credential Manager för `nitti87`, eller `SOFTKEY_GITHUB_ACTIONS_TOKEN` respektive `SOFTKEY_GITHUB_CONTENTS_TOKEN` när de redan har angetts i miljön. Signering använder byggdatorns befintliga certifikat och privata nyckel.

| Steg | Skript och resultat |
|---|---|
| Bygg paketet | `New-SoftKeyUpdatePackage.ps1` tar `-RunId` från en lyckad körning av **Build and test SoftKey** efter en push till `main` och `-SignToolPath` till Microsoft-signerad SignTool. Skriptet bygger den testade committen. Körningens byggnummer blir en del av filnamnet `obj\Updates\SoftKey-update-<byggnummer>.zip`. |
| Förbered releasen | `Publish-SoftKeyUpdatePackage.ps1 -PackagePath <zip>` verifierar paketet, skapar eller återanvänder ett utkast för samma commit och paketdigest och provhämtar filen. Ange `-ReleaseNotes` när utkastet skapas för att fylla texten i uppdateringsdialogen. |
| Publicera | Med `-PublishPreview` blir utkastet en publik förhandsversion efter verifierad provhämtning. Taggen är `softkey-preview-<byggnummer>` och ZIP-filen måste ha samma byggnummer. Den publicerade versionen finns på [SoftKey Releases](https://github.com/nitti87/Softkey/releases). |
| Kontrollera hämtningen | `Get-SoftKeyUpdatePackage.ps1 -InstalledBuildNumber <byggnummer>` gör en uttrycklig provhämtning av en nyare publicerad version utan inloggning. Verifierade paket sparas i `obj\Updates\Received`. |

Kör `Start-SoftKeyDelivery.ps1 -Configure -SignToolPath <signtool.exe>` en gång från en betrodd kopia i **Windows PowerShell 5.1 som administratör** på byggdatorn. Konfigurationen installerar en kopia av leveransskripten och den verifierade Microsoft-signerade SignTool under `%ProgramFiles%\SoftKey-Delivery`. Mappen är begränsad till administratörer och SYSTEM. Konfigurationen ersätter den tidigare `SoftKey-DeliverUpdates`-uppgiften och behåller start vid inloggning, väckning och varannan minut.

GitHub Actions bygger SoftKey en gång och delar bygget mellan fyra parallella testjobb. De testar tema och design, DragKey och Autoklick, ordlista och emoji samt stabilitet, återställning och installation. Om ett jobb misslyckas fortsätter de andra. Den tillfälliga artefakten `SoftKey-checks-<försök>` innehåller även testprogrammen och sparas i sju dagar. Kör om hela arbetsflödet om den har löpt ut.

När alla fyra testjobb har godkänts hämtar slutjobbet `build-and-test` samma bygge och samlar de 16 programfilerna. Bara en push till `main` ger en `SoftKey-unsigned` för lokal signering. En manuell körning kontrollerar filerna utan att lämna över dem till signering.

Den lokala uppgiften bekräftar körning och commit, kontrollerar artefaktens SHA-256, signerar de verifierade programfilerna med det lokala certifikatet och publicerar paketet. Publiceringen markeras som klar när den publika paketfilens signatur och det publika reservflödets byggnummer har verifierats via direkt hämtning. Kontrollerna använder inga anonyma GitHub API-anrop. Om reservflödet fortfarande visar en äldre version försöker uppgiften läsa om det vid nästa körning. Uppgiften startar PowerShell dolt via den skyddade kopian av `Start-SoftKeyDelivery.js`.

Kontot för uppgiften behöver kunna läsa byggartefakter, publicera releaser och använda signeringsnyckeln. Uppgiften kan läsa den sparade GitHub-inloggningen för `nitti87` direkt från Windows Autentiseringshanteraren. Om den inloggningen inte är direkt tillgänglig kan `Start-SoftKeyDelivery.ps1 -PrepareCredential -CredentialPath <fil>` köras i en vanlig PowerShell-session där Git Credential Manager är inloggad. Filen är krypterad för det Windows-kontot. Ange samma `-CredentialPath <fil>` när du kör `-Configure` som administratör med samma konto. `-GitHubToken` kan också ta emot ett `SecureString` vid konfigureringen.

Statusfilen finns i `%ProgramFiles%\SoftKey-Delivery\status.json`. Kör `Start-ScheduledTask -TaskName SoftKey-DeliverUpdates` i samma administratörssession för ett nytt försök.

Om byggdatorns GitHub-inloggning har återkallats kan samma Windows-användare förnya den med `git credential-manager github login --username nitti87 --browser --force`. För manuell kopiering till en odelad OneDrive-mapp finns `Publish-SoftKeyUpdatePackage.ps1 -PackagePath <zip> -ToOneDrive`. Skriptet sparar den verifierade ZIP-filen i `SoftKey\Updates` och återanvänder en identisk fil vid omkörning. Skrivbordsappen söker efter publicerade uppdateringar på GitHub.

## Verifiering och återställning

- Versionskontrollen väljer den högsta publicerade förhandsversionen med rätt tagg och ZIP-fil. SoftKey jämför byggnumret med det högsta av versionsnumret i programmet och det skyddade `installed-update-build.txt`.
- Hämtningen jämför storlek och SHA-256 med GitHubs uppgifter. Arkivets signerade manifest måste matcha SoftKeys betrodda certifikat, den valda committen och byggnumret. Manifestet räknar upp de 16 filerna för skrivbord, autostart, låsskärm och Windows-inloggning, med storlek och SHA-256 för varje fil. Kontrollerade paket sparas i `%LOCALAPPDATA%\SoftKey\Updates`.
- Installationssteget kopierar paketet till en skyddad mapp och verifierar det igen. Det kontrollerar EXE- och DLL-signaturer, byter programfilerna i den ordinarie installationen och uppdaterar även den separata inloggningskopian om den är aktiv. Därefter kontrolleras de installerade filerna och programstarten. Defender och realtidsskydd ska vara aktiva och Smart App Control behåller sitt aktuella läge.
- Före filbytet sparar uppdateraren en komplett kopia av de berörda programfilerna och registrerar en tillfällig Windows-uppgift för återställning. Det nya byggnumret sparas först när en låsskärmsprocess som pausades under uppdateringen har startat igen och skickat sin livsignal. En oavslutad uppdatering återställs vid nästa Windows-start, inklusive den separata inloggningskopian och det gamla byggnumret. Efter ett hanterat fel visas om Windows behöver startas om för att fortsätta återställningen. Personliga ord, inställningar och sparade förslag ligger utanför filbytet.
- **Arkiv → Uppdatering** använder återställningsjournalen från och med den första uppdatering som körs med den nya uppdateraren. Den lokala signerade installationen kan användas för att lägga in den nya uppdateraren på utvecklingsdatorn.
- När SoftKey är registrerat för Windows-inloggningen förbereder den inbyggda uppdateraren även ett separat, verifierat inloggningstangentbord med den föregående versionens programfiler och Autoklick-inställningar. Windows får den tillfälliga startsökvägen innan programfilerna byts. Vid en lyckad uppdatering eller en fullständig återställning växlar uppdateraren tillbaka till den ordinarie sökvägen. Äldre återställningsjournaler går fortfarande att läsa. Skyddet används när den installerade uppdateraren innehåller stödet för reservkopian.
- Efter en verifierad installation behåller uppdateraren säkerhetskopian av programfilerna den just ersatte och rensar äldre slutförda lokala säkerhetskopior. Mappar utan versionsmarkering kan vara underlag för återställning och sparas. När den verifierade skrivbordsversionen startar rensar den även äldre nedladdade ZIP-paket ur uppdateringscachen. Uppdateraren med städstödet måste vara installerad för att kunna rensa säkerhetskopiorna vid nästa uppdatering.

## Felsökning

| Vad du ser | Vad du kontrollerar |
|---|---|
| Ingen statuspunkt vid **Arkiv** | Kontrollera anslutningen och att GitHub har en publicerad förhandsversion med högre byggnummer och rätt ZIP-fil. Du kan även söka direkt via **Arkiv → Uppdatering…**. |
| **Installera uppdateringen** är inaktiv | Öppna den installerade skrivbordsappen. En lokal förhandsvisning kan visa versionsinformationen. |
| Hämtningen eller verifieringen misslyckas | Försök igen från dialogen. Kontrollera på byggdatorn att rätt signerat paket ligger på rätt release. |
| Windows avbryter installationen | Starta om uppdateringen från skrivbordsappen och godkänn Windows dialog när den visas. |
| Lokal testinstallation får **Access is denied** eller SignTool hittar inget certifikat | Kör den lokala installationsraden i Windows PowerShell som administratör. Kontrollera vid fortsatta signeringsfel byggdatorns certifikat och åtkomst till nyckeln enligt [SIGNING-DIAGNOSIS.md](SIGNING-DIAGNOSIS.md). Resultaten finns i `UIAccess-install-result.json` och `obj\UIAccessTest\paired-update-result.json`. |

## Kod och teststatus

| Del | Kod |
|---|---|
| Schemalagd sökning, ikon och menyval | [KeyboardWindow.Updates.cs](KeyboardWindow.Updates.cs), [KeyboardWindow.Menu.cs](KeyboardWindow.Menu.cs) |
| Versionsdialog, anteckningsformat, förlopp och omstart | [SoftKeyUpdateWindow.cs](SoftKeyUpdateWindow.cs), [SoftKeyReleaseNotes.cs](SoftKeyReleaseNotes.cs), [SoftKeyUpdateProgressView.cs](SoftKeyUpdateProgressView.cs), [SoftKeyUpdates.cs](SoftKeyUpdates.cs) |
| Signaturkontroll och inbyggd installation i C# | [SoftKeyUpdateArchive.cs](SoftKeyUpdateArchive.cs), [SoftKeyUpdateInstaller.cs](SoftKeyUpdateInstaller.cs) |
| Paketering och publicering på byggdatorn | [SoftKey.UpdateDistribution.ps1](SoftKey.UpdateDistribution.ps1), [SoftKey.UpdatePackage.ps1](SoftKey.UpdatePackage.ps1), [Start-SoftKeyDelivery.ps1](Start-SoftKeyDelivery.ps1) |

[UpdatePackage.Tests.ps1](tests/UpdatePackage.Tests.ps1) provar att sökningen bara läser versionsinformationen, att en uttrycklig hämtning rapporterar filförlopp och att ändrade eller obehörigt signerade paket avvisas. UI-proven kontrollerar också att bakgrundssökningen återupptas på ett aktivt skrivbord, försöker igen vid anslutningsfel och visar en ny version även när Arkiv redan är öppet. Användaren har bekräftat att temauppdateringen installerades via GitHub. Ett praktiskt prov med HeadMouse på den riktiga Windows-inloggningsskärmen återstår att verifiera.
