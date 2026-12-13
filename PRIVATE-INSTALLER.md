# Slutlig privat installation

## Aktuellt läge (december 2026)

- **Portabelt installationspaket och datorbyte:** `New-SoftKeyPrivateInstaller.ps1` bygger nu ett fristående privat ZIP-paket med signerade programfiler, offentligt certifikat och valfri offline-runtime.
- **Automatiska uppdateringar:** Klara via signerade GitHub Releases (`SoftKey-DeliverUpdates`) med SHA-256-verifiering, vänteläge efter väckning och automatisk `BootTrigger`-återställning i [SoftKeyUpdateRecovery.cs](SoftKeyUpdateRecovery.cs).
- **Driftstatus och säkerhetskopia:** **Driftstatus** övervakar uppdatering, upplåsning, inloggningskopia, autoklick/UIAccess samt **Reservstart med mus (Kantstart)** automatiskt i bakgrunden. **Säkerhetskopia** stöder selektiv flytt av alla 5 delar inklusive krypterade lösenord/kontakter och återförsök per inloggningsinställning.
- **Krasch- och reservskydd:** [DesktopCrashRecovery.cs](DesktopCrashRecovery.cs) väntar över korta skrivbordsövergångar, [DesktopRecoveryWindow.cs](DesktopRecoveryWindow.cs) visar viloförlopp mot omstart och [EdgeLaunch.cs](EdgeLaunch.cs) har eget fel-/resiliensskydd med automatisk återuppväckning.

## Installationspaket och datorbyte

Bygg paketet med **New-SoftKeyPrivateInstaller.ps1** och ange en verifierad, signerad versionsfil från den ordinarie GitHub-leveransen genom **PackagePath**. Byggaren kopierar bara det offentliga certifikatet. Den färdiga ZIP-filen läggs under **obj\PrivateInstaller**. Testpaketet bevarar Windows skyddsläge. Valet **Final** genererar den tidigare godkända privata installationsstarten med **DisableSmartAppControl**.

Packa upp paketet från din betrodda privata kopia och dubbelklicka på **Installera SoftKey.cmd**. Windows ber om administratörsbehörighet. Installeraren validerar det signerade paketet, ordnar .NET 10 Desktop Runtime för x64, kontrollerar Defender och installerar signerade programfiler och en genväg. Med byggarens **RuntimeInstaller** kan du bifoga Microsofts signerade offlineinstallatör. Utan den kan installationen behöva nätverk. Startvalen för Windows-inloggning ställs in i SoftKeys vanliga Startup-dialog. En redan befintlig installation uppdateras via **Arkiv → Uppdatering**.

### Flytta en profil

Öppna **Arkiv → Säkerhetskopia** på den gamla datorn. Välj vilka delar som ska ingå och ange ett unikt lösenord på minst åtta tecken. Förvara det separat. SoftKey kan inte återställa det. Lösenord, e-post och telefonnummer är ett separat tillval. För att använda eller exportera sparade lösenord behöver du verifiera dig med Windows Hello.

Öppna filen i samma dialog på den nya datorn. Välj delarna och ange kopians lösenord. SoftKey kontrollerar kopian innan den tillämpar någon ändring. Äldre kopior (format 1 och 2) går fortfarande att läsa. Format 3 krypterar innehållet med AES-GCM och en nyckel från PBKDF2-SHA256 med 600 000 iterationer. Formatversion och valda kategorier är synliga och kontrolleras vid upplåsningen.

Den lokala ordlistan och dess vanliga reservkopia skyddas med Windows DPAPI för det aktuella användarkontot vid nästa lyckade sparning. Använd säkerhetskopian för datorbyte. Äldre versioner kan inte läsa den skyddade ordlistan eller format 3. Spara en separat kompatibel kopia före ett eventuellt versionsbyte tillbaka. Befintliga exporter och tidigare felkopior ändras inte.

## Läget den 17 november 2026

Användaren har godkänt den senaste avskalade inloggningsvyn men därefter uttryckligen förtydligat att appen har långt kvar och att **ingen första version ska skapas nu**. Arbetet fortsätter som utveckling. Den framtida privata installeraren behöver fortfarande hantera båda appdelarna, versionshantering, personliga data och övergången från testregistreringarna. Det portabla installationspaketet har ännu inte byggts. Den fungerande installationen och testregistreringarna ska behållas under den fortsatta utvecklingen.

### Uppdateringar i en befintlig installation

[UPDATES.md](UPDATES.md) beskriver uppdateringsmenyn, lokal testinstallation, publicering av signerade GitHub-paket, verifiering och återställning. Den här sidan beskriver den första installationen av SoftKey och dess Windows-komponenter.

## Användarens krav

- Färdigställ appen före **26 november 2026**, då SofTypes provperiod löper ut enligt användarens uppgift den 14 november.
- Appen och installationspaketet är endast för användarens privata bruk, även vid flytt till en ny egen dator.
- När appen är färdig och det slutliga privata installationspaketet byggs ska paketets installationsstart automatiskt ange `-DisableSmartAppControl`.
- Installationen ska informera om att detta stänger av Smart App Control för hela datorn. Återaktivering beror på Windows-versionen och får inte utlovas som en enkel återställning.
- Behåll Microsoft Defender Antivirus och realtidsskydd. Behåll signering med det befintliga lokala certifikatet, kontroll av både EXE och DLL, kodintegritetskontroll och säker återställning av programfiler vid installationsfel.
- Ingen ny Microsoft-inskickning medan appen är under utveckling.

## Ny dator och nuvarande testdator

Användaren har den 14 november även uttryckligen godkänt avstängning av SAC nu på den nuvarande datorn för att kunna testa appen. Detta ersätter den tidigare begränsningen att endast förbereda stödet under utvecklingen. Antivirus och realtidsskydd ska fortsatt vara aktiva.

Det slutliga paketet ska sköta samtliga förberedelser även på en ny egen dator: kontroll av Windows-version och behörighet, SAC-inställningen, installation av nödvändigt offentligt certifikat för UIAccess, programmets beroenden, Program Files-installation, genvägar och standardinställningar (inklusive de rekommenderade Autoklick-värdena `800` ms, `25` px rörelsetolerans och avstängt rörelsefilter enligt [AUTOCLICK.md](AUTOCLICK.md)). Inga manuella terminalsteg ska behövas. Vid uppdatering ska personliga inställningar och ord bevaras.

Ctrl+Alt+Delete-stödet tillagt den 17 november kräver dessutom aktiv UAC och att Windows SoftwareSASGeneration tillåter hjälpmedelsappar från användarskrivbordet. På nuvarande dator är värdena redan EnableLUA=1 och SoftwareSASGeneration=3 och har bevarats. Slutpaketet måste hantera denna kontroll och nödvändig installation på en ny dator; en befintlig tillåtande konfiguration ska bevaras. Enbart kopiering av EXE/DLL bevisar inte att förutsättningarna finns. Alla tre tangentbordsdelar ska vara signerade UIAccess-program. Se [SECURE-ATTENTION.md](SECURE-ATTENTION.md).

Det nuvarande lokala byggskriptet kräver utvecklingsmiljön och ett befintligt certifikat med privat nyckel. Det är därför **inte** ett färdigt portabelt installationspaket. När slutpaketet byggs ska EXE och DLL redan vara signerade; den nya datorn ska endast få nödvändigt offentligt certifikat och ska varken behöva privat signeringsnyckel, SignTool eller utvecklings-SDK. Alla nödvändiga programberoenden ska ingå eller hanteras av paketet. Exportera inte den privata nyckeln.

## Förberett stöd

`Sign-SoftKey.ps1` och `Install-Local-UIAccess.ps1` accepterar `-DisableSmartAppControl`. Flaggan kan inte kombineras med `-SignOnly`. Utan flaggan bevaras det befintliga SAC-läget vid uppdatering och kontrolleras vid programstart; flaggan begär uttryckligen läge 0.

Vid slutlig installation byggs och signeras paketet först. Först när båda signaturerna är giltiga och SoftKey är stängt ändras SAC-inställningen med administratörsrättigheter. Den Microsoft-signerade `CiTool.exe` uppdaterar policyn. Installationen kontrollerar både registerläget och att SAC-policyn inte längre är verkställande innan programfilerna ersätts. Andra App Control-policyer ändras inte; deras kontroller kan fortfarande stoppa en installation.

SAC-åtgärden ligger i `SoftKey.Installation.ps1`. Filen ska finnas med när installationsstarten paketeras. Åtgärden journalför föregående läge, resultat och eventuella fel i `obj\UIAccessTest\private-install-security-result.json`. Vid ett fel görs ingen automatisk återaktivering, eftersom det inte fungerar på alla Windows-versioner. Programfilernas återställningsskydd är kvar.

`Sign-SoftKey.ps1 -Configuration Release -DisableSmartAppControl` är ett lokalt bygg-, signerings- och testflöde på utvecklingsdatorn. Det ska inte användas som installationsstart på en ny dator.

Den färdiga privata installationsstarten ska använda paketets egen plats för att hitta redan signerade programfiler och inkluderade resurser. Målkatalogen ska räknas fram från Windows Program Files-mapp. Hjälpmedelsregistrering, autostartuppgift och genvägar ska skapas med den faktiska målsökvägen på just den datorn. Paketets installationsrutin ska anropa det förberedda SAC-stödet med `-DisableSmartAppControl`; bygg- och signeringsverktyg ska inte köras på måldatorn.

En absolut sökväg som Windows sparar efter installationen är avsiktlig och nödvändig för startregistreringen. En inbyggd hänvisning till utvecklingsmappen `C:\sofType` eller utvecklarens användarprofil ska däremot inte finnas i slutpaketets installationsflöde. Se [INSTALLATION-PATHS.md](INSTALLATION-PATHS.md) för genomgången av befintliga skript. Det slutliga portabla installationspaketet har ännu inte byggts eller körts.

## Kontroll utan systemändring

SAC-funktionen stöder `-WhatIf`, som endast visar den avsedda åtgärden. Automatiska regressionstester simulerar registerskrivning och policyuppdatering så att testerna inte ändrar datorns skydd.

Den 14 november passerade 16 kontroller i `tests\PrivateInstaller.Tests.ps1`, inklusive simulerade fel och tidsgränser vid policyuppdatering samt kontroll att båda startskripten avvisar `-SignOnly -DisableSmartAppControl`. Resultat: `obj\UIAccessTest\private-installer-check-result.json`.

Den första faktiska policyuppdateringen ändrade SAC till av men CiTool-processen fastnade efter ändringen. Just den verktygsprocessen avbröts efter kontroll av dess identitet. Rutinen har därför nu en tidsgräns på 45 sekunder och fortsätter efter en sådan tidsgräns endast om en separat policykontroll verkligen bekräftar att SAC inte verkställs. En redan avstängd och verifierad SAC kräver ingen ny policyuppdatering. Även textvärdena `True` och `False` från CiTool hanteras korrekt.

SAC-avstängning och lokal testinstallation är nu faktiskt genomförda på användarens uttryckliga begäran. SAC-läget är `0`, SAC-policyerna är inte verkställande, antivirus och realtidsskydd är aktiva, båda installerade signaturerna är giltiga, Windows kodintegritetskontroller accepterar filerna och appstart är verifierad. Personliga ord och inställningar är oförändrade. Resultat: `obj\UIAccessTest\approved-private-install-result.json`. Den tidigare avbrutna körningen finns i `approved-private-install-initial-refresh-failure.json` och `private-install-security-initial-refresh-failure.json`. Detta är en lokal installation på utvecklingsdatorn, inte ett test av det ännu ej byggda portabla slutpaketet på en ny dator.

Microsofts dokumenterade administrationsmetod finns i [Application Control for Windows](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/appcontrol). Information om återaktivering finns i [Smart App Control FAQ](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions).
