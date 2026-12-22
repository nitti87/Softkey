# Autoklick och SofType-känsla

## Fokus och DragKey, 15 december 2026

När skrivfönstret eller det aktiva fältet ändras under ett viloklick på en tangent startar väntetiden om. Högerklick och dubbelklick markeras med bärnstensgult. Dragknapparna markeras med vinrött och får en starkare bakgrund när musknappen hålls ned. Statuspunkten följer den valda funktionen. Den korta linjen under symbolen visar vilken knapp som är vald.

Aktivt Autoklick visas med en pil i en öppen cirkel. När Autoklick pausas visas två lika breda streck i en cirkel och övriga knappar blir grå. Fristående DragKey visar valt läge i titelraden. Vid dockning visas en streckad ram och statusraden namnger kanten. När DragKey släpps sparas positionen i bakgrunden.

Utvecklartestet `dotnet tests/StartupChecks/bin/Release/net10.0-windows/StartupChecks.dll --dock-duration 60` växlar mellan fyra kanter och fristående läge i en tillfällig profil. Det kontrollerar returpositionen och skriver ut minne samt antal Windows-, GDI- och USER-handtag. Tiden anges i sekunder upp till 86400. Kör på ett separat testskrivbord. Använd resultaten för att granska trender över tid.

## Rekommenderad inställning för HeadMouse

Den verifierade bästa inställningen i **Mus → Autoklick** (motsvarande användarens inställning i Origin Instruments SofType) är:

| Inställning | Flik | Rekommenderat värde | Beskrivning |
|---|---|---|---|
| **Aktivera autoklick** | Grundval | **På** | Aktiverar viloklick på skrivbordet och i SoftKey. |
| **Upprepa klick** | Grundval | **Av** | Skickar ett klick per vila så att du kan vila pekaren på platsen efter klicket. |
| **Tid före klick** (`DwellMs`) | Grundval | **`800` ms** | Samma fördröjning som `AutoClickDelay = 800` i SofType. |
| **Rörelsetolerans** (`JitterPx`) | Grundval | **`25` px** | Samma Jitter Box-radie (`±25 px`) som `ClickBoxSize = 25` i SofType. Kan finjusteras runt `20–30 px` efter dagsform. |
| **Aktivera rörelsefilter** (`MotionFilter`) | Rörelsefilter | **Av (`Off`)** | Låter Jitter Boxen arbeta fritt utan extra riktnings- eller hastighetsspärrar. |

Dessa värden (`800 ms`, `25 px`, rörelsefilter **Av**) är nu även SoftKeys inbyggda standardvärden i [Settings.cs](Settings.cs), [LogonSettings.cs](LogonSettings.cs), [StartupModels.cs](StartupModels.cs) och [Install-SoftKeyLogonTest.ps1](Install-SoftKeyLogonTest.ps1) vid nyinstallation på en ny dator.

## Hur klickmotorn fungerar

1. **60 Hz realtidsavläsning (`16 ms`, `DispatcherPriority.Input`):** [KeyboardWindow.cs](KeyboardWindow.cs) läser av pekaren 60 gånger per sekund utan blockerande UI Automation-anrop i externa program ([KeyboardWindow.Autoclick.cs](KeyboardWindow.Autoclick.cs)). Textrutor, flikar, menyer, webbsidor och knappar reagerar identiskt från första millisekunden.
2. **SofType-Jitter Box med `120 ms` inbromsningscentrering:** I [DwellTracker.cs](DwellTracker.cs) omges pekarspetsen av en ruta på `±Rörelsetolerans` (`±25 px`).
   - Medan pekaren styr eller glider flyttas rutan med pekarspetsen utan att förladda väntetid under själva förflyttningen.
   - Under de första `120 ms` när huvudet bromsar in mot ett mål centreras rutan mjukt där huvudet faktiskt landar (`settleTolerance = Rörelsetolerans / 2`), så att pekaren inte hamnar låst nära rutans kant.
   - Därefter gäller hela `±Rörelsetolerans` stabilt under resten av väntetiden så att naturlig andnings- och huvudrörelse inte avbryter klicket.
3. **Full vilospärr efter klick:** Efter ett viloklick (när **Upprepa klick** är av) hålls platsen spärrad i hela `±Rörelsetolerans`-rutan runt klickpunkten tills pekaren lämnar rutan. På SoftKeys egna knappar räcker det fortsatt med `4 px` förflyttning till en *annan* tangent för att skriva vidare utan fördröjning.
