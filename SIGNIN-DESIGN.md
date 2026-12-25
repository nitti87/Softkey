# Gemensamt tangentbord och avskalad inloggningsvy

## Ändring den 17 november 2026

Användaren bekräftade att inloggningen fungerade och bad om en enklare vy utan titelrad och meny. Framtida gemensamma designändringar ska följa med till inloggningen. Ändringen är avgränsad till den befintliga vyuppdelningen och ett separat uppdateringskommando; tangentmotorn, Windows-startvägarna och den aktiva registreringens installationsplats byggs inte om.

### Visning

- Skrivbordet har titelrad, samtliga menyer, ordlista, ordförslag och fullständig DragKey. I **Tangentbord → Inställningar → Menyplacering** väljs om menyn ligger bredvid toppdockad DragKey eller på en egen rad ovanför. Menyn på den egna raden döljs och återställs tillsammans med titelraden via DragKey. Menyn bredvid DragKey ligger kvar när titelraden döljs. Windows-inloggningen använder sin egen avskalade vy.
- Inloggning och låsskärm använder `WindowStyle.None`, visas inte i aktivitetsfältet och har ingen meny, inklusive den tidigare Mus-menyn. Musinställningsdialogen kan inte öppnas i detta läge.
- Med dold titelrad ritar SoftKey hela fönsterytan och behåller tangentytans inre avstånd. Windows kan aktivera fönstret utan att måla över ytan med sin titelrad. Kanterna går att använda för att ändra storlek. Samma fönsterhantering gäller på skrivbordet, låsskärmen och PIN-skärmen.
- DragKey i inloggningen har fortsatt endast AutoClick. Autoklick startar på, utan upprepning. Pausknappen finns alltid kvar som en kompakt kvadratisk ikonknapp till vänster i den enhetliga topp-listen med en större ikon (26 DIP basstorlek, skalad till 80 % vid valet **Liten**) både i topp-listen och i den hopfällda kapseln.
- En enhetlig, 38 DIP hög **Varm Sten & Skiffer**-topplist (med centrerad 40×4 px flyttyta med aktiv vilo-/flyttmarkering, rundad skifferram och mjuk bottenskugga) ersätter menyn. Till höger samlas **PIN / ABC**-växlare, **Topp ↔ Botten**-kantflytt och fäll-ihop-symbol i en enda mjuk stenkapsel. Vila på flyttytan, flytta pekaren och vila igen för att släppa. Även vanlig musdragning stöds. Flytt återanvänder befintlig skärmbegränsning och flyttar bara SoftKeys eget fönster, utan att hålla eller skicka en Windows-musknapp. Viloklicksflytt kräver aktivt inmatningsskrivbord och AutoClick på.
- Fönstret kan storleksändras och har minimimått anpassade till den avskalade vyn utan statusrad längst ned, vilket gör fönstret lägre och mer kompakt. Tangentnamn, lösenord och inloggningstext visas eller sparas aldrig.
- Ctrl → Alt → Delete använder samma befintliga tangenter och SendSAS-väg. Inga nya knappar har lagts till.

### Var den gemensamma koden finns

`SoftKey.csproj`, `Logon/SoftKey.Logon.csproj` och `LockedDesktop/SoftKey.Locked.csproj` kompilerar samma rotfiler. De två senare länkar `../*.cs`, med egna startprogram. Tangenterna kommer från `KeyboardLayout.cs`, tangentrader och knappar från `KeyboardWindow.Layout.cs` och den gemensamma knappdesignen. `secureMode` väljer den begränsade inloggningsvyn.

Skrivbordet, inloggningsvyn och förhandsvisningen bygger samma tangentyta. Funktionsraden visas i grupperna F1–F4, F5–F8 och F9–F12. Navigeringstangenterna är ordnade i tre par. Tangenternas ordning och inmatning följer den befintliga layouten.

Den nya flyttytan och dess startspärrar finns i `KeyboardWindow.SignIn.cs`. Endast inloggningsläget bygger denna yta. `KeyboardWindow.Menu.cs` blockerar menyer och `KeyboardWindow.cs` väljer fönsterstil. `KeyboardWindow.DragKey.cs` och `KeyboardWindow.Autoclick.cs` använder den befintliga flyttmotorn för flyttytans viloklick.

Gör framtida ändringar av gemensamma tangenter, färger och layout i den delade koden. Lägg skrivbordsfunktioner bakom den befintliga lägesavgränsningen. Flytta inte personliga ord, profilmappar, tillägg eller körbara inställningar till inloggningsdelen.

### Gemensamma tangentavstånd och teckenstorlek

**Tangentbord → Inställningar…** förhandsvisar de gemensamma tangentraderna. **Verkställ** och **OK** sparar horisontellt och vertikalt avstånd mellan 3 och 12 px samt teckenstorlek mellan 75 och 125 % i den personliga skrivbordsprofilen. Med **Använd även vid Windows-inloggning** ikryssad sparar den signerade inställningshjälparen även samma värden i `HKLM\SOFTWARE\SoftKey\KeyboardLayout` efter Windows godkännande. Dialogen kommer ihåg det sparade valet. Om rutan avmarkeras används den senast sparade inloggningslayouten. Låsskärmen och inloggningsvyn läser den skyddade posten när respektive vy blir aktiv. Teckenstorleken är en andel av den storlek som passar tangentbordets aktuella mått.

**Visa → Tema…** sparar färgläge, accentval, kontrast, återkoppling, tangentbordsstil (`Obsidian`, `Retro` eller `Klassisk` i bitarna `0x0600`), tangentprofil och 3D-djup (`0–100 %` i bitarna `0x3C000`, där standardvärdet `60 %` kodas som `0`) i ett validerat DWORD-värde `Theme` under `HKLM\SOFTWARE\SoftKey` i 64-bitarsvyn. Värdet är gemensamt för datorn. Inloggnings- och låsskärmsvyn använder samma färger, stil, tangentprofil och 3D-djup som skrivbordet, och `Update-SoftKey.ps1` bevarar samtliga fält vid gemensam uppdatering. Ett saknat eller ogiltigt värde ger ljust standardtema. **Verkställ** kan synka ett avvikande värde utan att skriva om skrivbordsprofilen. Windows kan kräva godkännande.

Under **Stil** kan användaren välja Standard, Mekanisk, Porslin eller Nordisk. **Finjustera** visar glans, skuggstyrka, hörnradie och skålning. Vid profilbyte används den nya profilens förval. **Återställ profil** återställer de fyra reglagen för vald profil. Båda valen bevarar 3D-djupet. Den separata PIN-vyn behåller sin egen form.

På det gemensamma tangentbordet bestämmer rutnätet klickytorna. Profilen Mekanisk räknar om tangentens ovansida vid varje ändring av 3D-djupet, även när två steg ger samma kantmarginal. Tangenter med tre tecken visar skifttecknet ovanför huvudtecknet och AltGr-tecknet i en egen kolumn. Vid små storlekar begränsas djupet för att ge texten plats. Kontrollera med `StartupChecks --theme` i både ljust och mörkt tema.

Bitarna 18–19 anger tangentprofilen. Bitarna 20–31 kodar fyra siffror i bas 7, från lägsta till högsta position i reglagens ordning. Noll innebär profilens förval och 1–6 motsvarar 0–100 % i steg om 20. Läs med logisk högerskiftning eftersom högsta biten kan vara satt. Äldre värden ger Standard utan justeringar. Skrivbordets inställningar och säkerhetskopian använder `Appearance.Finish`.

**Följ Windows** sparar även flaggan `FollowWindows` i `HKLM\SOFTWARE\SoftKey\Theme` (bit `0x0100`) och skapar undernyckeln `HKLM\SOFTWARE\SoftKey\LiveTheme` där endast `SYSTEM`, `Administratörer` och användarens eget konto får skriva de två `DWORD`-värdena `Dark` (`0`/`1`) och `Accent` (`0`–`4`, närmaste SoftKey-palett för Windows accentfärg). När Windows växlar färgläge eller accentfärg uppdaterar skrivbordsappen och bakgrundsbrokern (`LockedDesktopBroker`) båda värdena tyst utan UAC. Låsskärmsvyn läser `HKCU\...\AppsUseLightTheme` och `HKCU\Software\Microsoft\Windows\DWM\AccentColor` direkt (med `LiveTheme` som reserv), och inloggningsvyn som körs som `SYSTEM` läser de validerade `LiveTheme`-värdena. Temat följer också med när användaren aktiverar inloggningsvyn eller sparar en delad tangentbordslayout, och vid gemensam uppdatering initieras både `Theme` och `LiveTheme`.

Den äldre posten `KeyboardSpacing` används som reserv med 100 % teckenstorlek. Äldre värden under 3 px höjs till 3 px i respektive riktning. Saknas båda posterna används 4 px och 100 % vid inloggning. En äldre skrivbordsprofil utgår från den skyddade layout som redan gällde tills användaren sparar en egen layout. Den gemensamma uppdateraren för över äldre skrivbordsavstånd första gången en skyddad post behövs och hoppar över profiler med en egen sparad layout. Övriga inloggningsinställningar ligger kvar i den skyddade installationsmappen. Inloggningsvyn läser inga personliga profilfiler.

Skrivbordsappen mäter den renderade tangentytans bredd och höjd i enheter oberoende av skärmens pixeltäthet. Med samma inloggningsinställningar ikryssade sparar hjälparen även de två måtten i den skyddade posten `KeyboardAreaSize`. Den gemensamma uppdateraren för över den aktuella tangentytan första gången posten behövs. Låsskärmen och PIN-skärmen passar tangentytan till de måtten i sin avskalade ram. När skärmens arbetsyta är mindre skalas tangentytan proportionellt så långt minimimåtten tillåter. Navigeringstangenterna får samma radmått i båda vyerna. Efter en senare storleksändring på skrivbordet sparas de nya måtten för inloggning via samma kryssruta och **Verkställ** eller **OK**.

De sparade tangentavstånden gäller vid 100 %. Vid en annan teckenstorlek skalas mellanrummen med samma procent och avrundas inom 3–12 px. Förhandsvisningen visar både valt och anpassat värde när de skiljer sig. Indrag av knappens synliga yta och skugga använder del av det utrymmet där texten ryms med marginal. Klickytan täcker även indraget. Piltangenterna använder samma tydliga symboler i alla tre vyer och i förhandsvisningen.

Små tangentetiketter anpassas till skärmens pixlar. Vid trånga tangenter väljs en teckenstorlek som ryms före ritningen. DragKey väljer kompakt symbolgrafik efter det faktiska antalet skärmpixlar, även för AutoClick i inloggningsvyn och på låsskärmen.

### Placering på mindre skärmar

I **Startup → Startval** visas **Startvy vid inloggning** när **Visa SoftKey före inloggning** är aktiverat. **Alfabetisk vy** är standard. **PIN-kodsvy** öppnar siffertangentbordet på inloggnings- och låsskärmen. Det sparade valet gäller när vyn startar. På en arbetsyta där PIN-vyn skulle skymma inloggningsfältet börjar SoftKey hopfällt och öppnar PIN-vyn när användaren väljer **Visa**.

I mörkt tema får PIN-tangenterna en matt ovansida och en 4 DIP hög underkant via [DarkPinKeys.cs](DarkPinKeys.cs). Vid hovring syns accentfärgen medan tangenten ligger kvar på samma höjd. Vid tryck eller Autoklick sjunker ovansidan 3 DIP. Rörelsen tar 55 ms ned och 85 ms tillbaka och följer Windows inställning för animeringar. Klickytan, sifferstorleken och titelraden ligger fast. Ljust tema behåller sin ursprungliga glans och höjd. Testerna i [ThemeChecks.cs](tests/StartupChecks/ThemeChecks.cs) kontrollerar även byte mellan temana med PIN-vyn öppen.

Vid start och när skärmens arbetsyta eller skalning ändras försöker inloggningsvyn placera tangentbordet runt en reserverad mittzon. Storleken utgår från den sparade tangentytan. När den fullständiga layouten inte ryms med sina minimimått används en kompakt vy där samma topp-list rymmer **PIN**-växlare, en segmenterad **ABC | 123 · F1–F12**-växlare, Backsteg-knapp, Enter-knapp i primärfärgen (enbart på `123 · F1–F12`-sidan där tangentbordets Enter inte syns), kantflytt **Topp ↔ Botten** och fäll-ihop-symbol så att allt går att nå från båda sidorna.

Symbolen uppe till höger fäller ihop tangentbordet till en avrundad svävande kapsel i nedre högra hörnet med marginal ovanför Windows egna hörnikoner. Kapseln har ett eget draghandtag som fungerar med både musdragning och viloklick, en skifferblå **Visa**-knapp och en separat **Autoklick**-knapp som växlar tydligt mellan skifferblått på-läge (med toppmarkering) och neutralt pausläge. På en mycket liten arbetsyta börjar SoftKey hopfällt. Användaren kan välja inloggningsfältet och därefter öppna den kompakta vyn för att skriva. Mittzonen är en uppskattning av utrymmet Windows behöver. Kontroller på den riktiga Windows-inloggningen behövs för respektive skärmläge och inloggningsmetod.

### Autoklick vid Windows-inloggning

**Mus → Autoklick… → Verkställ** sparar **Tid före klick**, **Rörelsetolerans** och **Rörelsefilter** för skrivbordet, låsskärmen och inloggningsvyn. Den rekommenderade och förinställda SofType-inställningen är **`800` ms**, **`25` px** rörelsetolerans och **Rörelsefilter = Av**; se [AUTOCLICK.md](AUTOCLICK.md). Frågetecknet vid respektive inställning förklarar delningen när pekaren vilar över ikonen. Vid ändrade inloggningsvärden använder den installerade appen den signerade hjälparen och verifierar posten `HKLM\SOFTWARE\SoftKey\AutoclickTiming`. Den gemensamma uppdateraren för över befintliga skrivbordsvärden när posten saknas. Låsskärmen och inloggningsvyn använder de skyddade värdena när de startar och när de åter blir aktiva. Poster på 3 byte utan separat filterbyte använder **Av (`Off`)**. Om posten saknas eller är ogiltig används `logon-settings.json` med befintliga gränsvärden. Inloggningsvyn startar med Autoklick aktivt och utan upprepade klick.

**Anpassat** sparar också rörelsegränsen, mätperioden och gränserna för rörelse åt samma håll. Provklicket använder de värden som visas i dialogen. Skrivbordsprofilen minns den senast sparade finjusteringen när ett förval används.

### Dragkeys storlek vid Windows-inloggning

**Mus → Dragkey… → Verkställ** delar storleksvalet mellan skrivbordet, låsskärmen och PIN-skärmen. **Normal** ger ordinarie storlek vid inloggningen. **Liten** skalar AutoClick-ikonen och dess panel till 80 % på båda axlarna, även när panelen är dockad. Den signerade hjälparen sparar enbart storleksvalet i `HKLM\SOFTWARE\SoftKey\SmallDragKeyIcons`. Den gemensamma uppdateraren hämtar det befintliga skrivbordsvalet första gången posten behövs. Vid ändrat storleksval anpassas inloggningsramen runt tangentytan så att de matchade tangentmåtten och flyttytan behålls.

### En gemensam lokal uppdatering

Kör `Update-SoftKey.ps1` på utvecklingsdatorn med SoftKey stängt. Detta är utvecklingsdatorns uppdateringsväg, inte det framtida installationspaketet för en ny dator.

1. Befintligt inloggningsval och registrerad installationsplats läses. Okända platser och motstridiga Windows-val stoppar före installation.
2. `Sign-SoftKey.ps1` bygger, signerar och installerar alla komponenter via `Install-Local-UIAccess.ps1`, och verifierar programstart och skydd. Båda EXE/DLL signeras som tidigare. Varken autostartval eller SAC ändras genom ett nytt val.
3. Om inloggningen redan använder huvudmappen är den delen också uppdaterad. Om inloggningen är av lämnas den av.
4. Om den aktiva inloggningen använder `SoftKey-Logon-Test` sparas dess kända filer och inställningar i en skyddad `.paired-update-<GUID>`-mapp. Befintlig avregistreringsrutin pausar de egna delarna. `Install-SoftKeyLogonTest.ps1 -UseInstalledPackage -PreserveSettings` installerar exakt de nyss signerade filerna från huvudinstallationen, utan en andra byggning eller signering, och återstartar den befintliga brokern.
5. Filernas hashvärden jämförs mellan installationerna. Inloggningsinställningarna ska vara bytevis bevarade. Rapporten blir `obj/UIAccessTest/paired-update-result.json`.

`-UseInstalledPackage` är ett nytt alternativ i den befintliga inloggningsinstallationen. Det accepterar bara huvudinstallationens skyddade plats, rätt installationsrapport och de verifierade signaturerna/hashvärdena. Det kan inte kombineras med `-UsePreparedPackage`. De gamla installationsvägarna finns kvar.

Om uppdateringen av den separata inloggningsdelen misslyckas efter säkerhetskopieringen gör uppdateraren ett kontrollerat återställningsförsök av filerna, registreringen och widgetsbrokern. Backupens signaturer och samtliga hashvärden kontrolleras före filåterställning. SYSTEM-processer tvångsavslutas inte. Säkerhetskopian behålls som återställningsunderlag. Om även återställningen misslyckas redovisas det separat och backupens plats finns i rapporten.

Uppdateringen är inte en enda transaktion över båda installationsmapparna: huvudappen kan vara ny medan den tidigare inloggningsdelen återställts. Då rapporteras misslyckad gemensam uppdatering, aldrig färdig installation. Åtgärda det redovisade felet och kör om med SoftKey stängt. Undvik separata skrivbordsuppdateringar för gemensamma layoutändringar; annars fortsätter den separata aktiva inloggningskopian använda tidigare kod.

### Kontroller och återstående användarprov

`tests/StartupChecks` kontrollerar titelrad/menyer, alla delade tangenter, spärrade inställningar, verklig flytt av ett testfönster utan inmatning/fokusbyte, paus och inaktivt skrivbord. Den renderar `signin-simple-keyboard.png`. Befintliga SAS-, sessions- och DragKey-prov fortsätter användas. `tests/PairedUpdate.Tests.ps1` provar lyckad samordning, avstängd/integrerad inloggning, fel före avregistrering och återställning efter avregistrering/installation/verifiering samt misslyckad återställning, med simulerade steg.

Inga PIN-koder, lösenord, faktiska Ctrl+Alt+Delete-anrop eller Windows-låsningar automatiseras. Efter den ändrade vyn behöver användaren prova flyttytan och fortsatt inloggning med HeadMouse. Aktuellt installations- och provresultat dokumenteras överst i UIACCESS.md och LOGON.md.
