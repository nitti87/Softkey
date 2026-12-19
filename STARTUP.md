# Startup-inställningar

## Starthjälp när reservförsöken tar slut

Om SoftKey inte går att öppna efter en krasch, en automatisk start eller ett avslutat försök med Kantstart kan **SoftKey · Starthjälp** visas mitt på det upplåsta skrivbordet. Startprogrammet driver rutan och dess viloklick oberoende av tangentbordet. Flera samtidiga fel delar på en ruta. En normal stängning av SoftKey utlöser ingen starthjälp.

Flytta först pekaren utanför knapparna. Vila sedan på ditt val i minst 1,5 sekunder eller längre om din inställda vilotid är längre. Stapeln fylls mjukt mellan mätningarna om animeringar är aktiverade i Windows. Bara en ny mätning av pekaren kan slutföra viloklicket. Du kan också klicka direkt.

Om Kantstarts anrop till Windows fastnar väntar SoftKey högst 15 sekunder på det ordinarie försöket eller 30 sekunder på ett felsäkert försök. Efter ett kort meddelande visas Starthjälp om tangentbordet fortfarande saknas och skrivbordet är upplåst. Ett pågående anrop får ingen parallell automatisk start.

- **Försök starta SoftKey igen** försöker öppna det vanliga tangentbordet och därefter vid behov det felsäkra. Försöket får inte tvångsavsluta en levande process eller fylla på antalet automatiska omstarter. Om starten dröjer kan du fortfarande välja Windows skärmtangentbord. Rutan slutar vänta på försöket efter 50 sekunder.
- **Öppna Windows skärmtangentbord** ber Windows att öppna sitt eget tangentbord. Välj **Alternativ → Hovra över tangenter** i det om du behöver skriva utan klick. Starthjälpens viloklick fungerar endast i den egna rutan.
- **Starta om datorn** visar en varning om osparat arbete. **Avbryt** är standardvalet till vänster. Bekräfta med **Starta om datorn** till höger genom ett nytt viloklick eller ett vanligt klick. Knappen ligger högre än det första valet. Först efter bekräftelsen begär startprogrammet en omstart av Windows utan att tvinga program att stängas. Ingen tidsgräns kan bekräfta en omstart.

Rutan stängs när tangentbordet är redo, skrivbordet låses eller en installation påbörjas. En misslyckad åtgärd lämnar valen kvar. Vid en låsning i ett redan öppet SoftKey används först den separata frågan om att starta om bara SoftKey. Starthjälpen kräver ett fungerande startprogram, Windows och .NET. Den körs inte på inloggningsskärmen.

Kontrollerna i `StartupChecks --desktop-reserve obj/ReserveChecks` simulerar alla tre åtgärderna. De startar inte om Windows.

## Felsäkert läge och automatisk reservstart på skrivbordet

När SoftKey startar på skrivbordet väntar bevakaren på den första livsignalen. Den skickas när tangentbordet är ritat på den aktiva skärmen, en del av tangentytan är inom arbetsytan, det finns synliga aktiverade tangenter och timern för Autoklick är igång om Autoklick är valt. En laddningsruta räcker inte. Kontrollen skickar inga testtryckningar. Efter starten kan man fortfarande minimera eller gömma tangentbordet med DragKey. Vid en låsning i en levande process finns den befintliga reservdialogen kvar, med viloklick för att bekräfta omstart.

Den installerade skrivbordsversionen använder en extra SoftKey.Startup-process som bevakar kraschbevakaren. Den får starta om bevakaren högst två gånger om samma tangentbordsprocess lever, med en respektive två sekunders väntan. Bara den ordinarie bevakaren fattar beslut om kraschåterstart. Om tangentbordet avslutas normalt ska det förbli stängt.

När Kantstarts ordinarie försök tar slut, vid misslyckad automatisk skrivbordsstart eller vid uttömda kraschförsök försöker SoftKey starta med `--safe-mode`. Försöket kräver ett ledigt, upplåst skrivbord. Det delar instanslåset med den vanliga versionen. Inga parallella tangentbord startas när en äldre process fortfarande äger låset.

**Felsäkert läge** ger tangentbord, DragKey och Autoklick med 800 ms, 25 px, ingen upprepning och inget rörelsefilter. Inställningar, ordlista, sparade texter, ordinarie uppdateringskontroll och profilåterställning lämnas utanför. Ändringar sparas inte. Stäng reservtangentbordet och starta SoftKey som vanligt för att återgå till din profil. Felsäkert läge utlöser ingen ny kedja av automatiska omstarter.

### Reservversioner och reparation

Det felsäkra tangentbordet har också en bevakare. Om det slutar svara får du välja mellan Windows skärmtangentbord och att stänga det låsta SoftKey och öppna Starthjälp. Om det kraschar får ett pågående reservförsök först tid att slutföras. Om inget tangentbord är redo går bevakaren vidare till Starthjälp utan att börja om med automatiska omstarter. Vid normal stängning visas ingen fråga.

Den signerade installationen med Startup och uppdateraren förbereder `DesktopReserve` i programmappen. Saknas en förteckning försöker installationsprogrammet först spara den befintliga versionen innan filerna byts. Det kräver en version som stöder reservstart. Efter installationen kontrolleras den nya kopian. Varje generation har fyra programfiler för skrivbordet och fyra för Startup. SoftKey kontrollerar signaturer och filinnehåll både före och efter provstarten av det felsäkra tangentbordet. En ominstallation med identiska filer behåller den tidigare avvikande versionen om den är hel.

Under **Driftstatus → Reservkopia av SoftKey** ser du om den aktuella kopian stämmer med installationen och om en äldre kopia finns. En saknad, inaktuell eller skadad kopia ger en varning. Äldre numrerade uppdateringskopior och personliga säkerhetskopior är separata.

- Om filerna är hela försöker SoftKey först med felsäkert läge i ordinarie mapp, därefter med föregående verifierade generation om den första processen inte längre körs.
- Om programfiler saknas eller avviker från motsvarande kopia försöker SoftKey i stället öppna den verifierade kopian av aktuell version. När tangentbordet bekräftat start kan Windows be om administratörsgodkännande för reparation. Nekad behörighet lämnar reservtangentbordet öppet.
- Reparation kontrollerar den skyddade sökvägen, installationslåset, uppdateringsjournalen, versionsmarkeringen, alla åtta filerna och signaturerna. Bara avvikande programfiler ersätts, en i taget. Ett avbrott kan kräva ett nytt försök. En tidigare generation får aldrig skriva tillbaka en äldre version. Separata inloggningsfiler och personliga data berörs inte.
- Om den aktuella kopian också är skadad prövas den föregående med samma kontroller. Den kan köras separat utan att skriva över den vanliga versionen. Alla kopior kräver att Windows och .NET Desktop Runtime fungerar.

Vid manuell felsökning på ett upplåst skrivbord kan den signerade startkomponenten köras med `--rescue-desktop` från den ordinarie installationen eller den verifierade aktuella reservmappen. Om alla startkomponenter är otillgängliga krävs extern hjälp med ominstallation. Inloggnings- och låsskärmstangentbordet har kvar sin egen återställning.

Riktade kontroller finns i `StartupChecks --desktop-reserve obj/ReserveChecks` och ingår även i `--desktop-recovery`. Filtesterna använder isolerade arbetsmappar och ersätter signaturkontrollen med en testfunktion. De provar inga skrivningar i Program Files eller verkliga UAC-dialoger.

## Arkiv → Återställning, 13 december 2026

När skrivbordstangentbordet är synligt kontrollerar SoftKey den senaste Windows-starten i bakgrunden. Händelse 41 från Kernel-Power eller 6008 från EventLog efter senaste startmarkören 12 från Kernel-General utlöser en kontroll. Det kan till exempel ha varit strömavbrott. Signalen säger inget säkert om orsaken. SoftKey läser inga kraschdumpar eller meddelandetexter.

Om Windows inte lämnar någon startinformation används en lokal markering av om föregående körning avslutades normalt och en uppskattad starttid utifrån datorns drifttid. Denna reservkontroll kan missa täta omstarter eller påverkas av klockändringar. En avbruten körning visas separat från en bekräftad oväntad Windows-omstart.

Vid en varning går det att fortsätta skriva. Öppna **Arkiv → Återställning** och granska statusen. SoftKey kontrollerar läsbarheten hos tidigare kopior och uppdaterar driftstatus för bland annat inloggning och Autoklick. Automatisk lagring av nya punkter pausas tills kontrollen har granskats. Stäng med **OK** för att behålla nuvarande profil eller välj en punkt, kontrollera urvalet och välj **Återställ valda**. Befintliga ord behålls och slås ihop med kopian. Windows-startval är från början avmarkerade. Ändringar av delade inloggningsinställningar kan kräva Windows godkännande.

Vid vanlig start och därefter var femte minut kontrolleras om profilen ändrats. SoftKey sparar högst fem verifierade återställningspunkter i `%LOCALAPPDATA%\SoftKey\Recovery`. Varje punkt skyddas med Windows DPAPI för aktuell användare. Innan en punkt får ersätta en äldre kopia läses den krypterade filen tillbaka och dekrypteras. En oläslig punkt hoppas över. Inga kopior skapas från inloggningstangentbordet, en skrivskyddad profil eller under en oavslutad profilåterställning.

Autoklick, tangentbord, DragKey och ordlista ingår. Startup och Kantstart tas med när de kan läsas. Sparade lösenord, telefonnummer och e-postposter undantas. Använd **Arkiv → Säkerhetskopia** för en separat lösenordsskyddad export inför datorbyte eller som skydd vid diskfel. Förvara den på ett annat lagringsmedium.

### Kontroll och återupptagning, 16 december 2026

Efter granskningen visas **Granskad** om inga andra varningar finns. Orsaken till kontrollen står kvar i dialogen. Om Windows startlogg saknas framgår det i statusen. Inloggningskopian får en grön markering först när kontrollen lyckats. Statusen uppdateras även när dialogen redan är öppen.

Om flera punkter har samma klockslag följer punktens nummer med till förhandsvisningen. Vid en avbruten återställning fortsätter du under **Arkiv → Säkerhetskopia → Återställ kopia** med samma kopia och samma urval. Om du valde en lokal punkt öppnar du den igen under **Arkiv → Återställning**. SoftKey behåller de tidigare punkterna så länge återställningen är ofullständig eller dess statusfil inte går att läsa.

Om både Windows-startval och Kantstart ska ändras väntar SoftKey på att Windows bekräftar startvalen. Avbryter du den bekräftelsen behålls tidigare Kantstart. Delar som redan återställts, exempelvis Autoklick, kan då vara sparade.

## Profilskydd vid avbrott, 13 december 2026

Om SoftKey vid start inte kan läsa en låst ordlista eller inställningsfil blir den delen skrivskyddad för resten av körningen. En äldre kopia kan användas tillfälligt. Om både huvudfil och reservkopia saknas kan en ny profil skapas som vanligt. Vid skadad JSON kan en läsbar reservkopia fortfarande användas för återställning.

Statusraden visar vilken del som är skrivskyddad. Starta om SoftKey när filen är tillgänglig igen. Om varningen kvarstår, behåll filerna och deras reservkopior för felsökning. SoftKey spärrar även export och återställning som omfattar en skrivskyddad del. Övriga delar kan användas separat.

Vid fortlöpande inmatning schemaläggs en bakgrundssparning av ordlistan tre sekunder efter det första osparade ordet. Senare ord förlänger inte väntetiden. Vid ett abrupt avbrott kan ändringar sedan senaste slutförda sparningen gå förlorade. Detta skydd gäller ordlistan. Texten i andra program sparas av respektive program.

## Start från skärmkant eller hörn

Aktivera **Starta från en skärmkant eller ett hörn** under **Arkiv → Startup… → Startval**. På fliken **Kantstart** väljer du en av huvudskärmens fyra kanter eller fyra hörn direkt i skärmbilden eller med placeringsknapparna. Den skifferblå markeringen visar aktiveringsytan. Förstoringsglaset visar en detalj av den valda kanten eller hörnet. Måtten under förstoringsglaset anges i bildpunkter och uppdateras direkt när du justerar **Aktiveringsyta**. På en smal skärm får **Provlyssna** en egen rad under ljudvalet. **Visa nedräkning** visar tiden vid vald plats på den riktiga skärmen utan att starta tangentbordet.

- **Aktiveringsyta** justerar storleken mellan 1 och 20 procent av arbetsytans kortsida. Använd reglaget eller knapparna − och +.
- **Tid före start** kan ställas in från 1 till 4 sekunder i steg om 0,25 sekunder. Standardtiden är 2 sekunder.
- **Tolerans för små rörelser** pausar nedräkningen om pekaren glider högst 9 pixlar utanför ytan. Kommer den tillbaka inom 0,3 sekunder fortsätter nedräkningen. Vid längre eller större förflyttningar avbryts den. Med toleransen avstängd avbryts nedräkningen direkt när pekaren lämnar ytan.
- **Visa nedräkning** visar markeringen och nedräkningen på huvudskärmen med de aktuella valen. Testet sparar ingenting och startar aldrig tangentbordet. Rutan försvinner automatiskt. **Avbryt test**, ändrade val och flikbyte avslutar också testet.
- **Ljud vid kantstart** spelar en kort signal när nedräkningen når noll. Signalen bekräftar startkommandot. Den hörs även om starten sedan misslyckas. En avbruten nedräkning, **Visa nedräkning** och andra sätt att starta SoftKey är tysta.
- **Provlyssna** spelar samma signal även när ljudet är avstängt. Knappen ändrar inga inställningar.

Spara med **Verkställ** eller **OK**. Ljudvalet ingår i **Startup och kantstart** vid säkerhetskopiering och återställning. Ljud är avstängt från början och för äldre kopior som saknar valet. Befintliga värden för plats, storlek, tid och rörelsetolerans behålls.

Vid noll visar rutan **SoftKey startar…**. Du kan flytta pekaren direkt. Rutan glider till mitten av huvudskärmens arbetsyta och växer till en laddningsruta på 480 ms. Om Windows har stängt av animeringar visas den direkt i mitten. Rutan tar inte fokus. Först när SoftKey har ritat sin motsvarande laddningsruta lämnar Kantstart över. De fyra startstegen styr sedan procenttalet. Vanlig programstart har kvar sin detaljerade vy.

Om startkommandot misslyckas eller det har gått 15 sekunder utan bekräftelse efter ett skickat kommando visar rutan **SoftKey försöker igen…** i orange. Kantstart gör upp till två automatiska reservförsök med SoftKeys befintliga startväg utan Utforskaren. Varje försök kontrollerar installationen, instanslåset och skrivbordet. Signalen spelas bara vid noll. När skrivbordet låses avbryts väntande försök. Om själva startanropet fortfarande är upptaget vid tidsgränsen visas **Starten dröjer**. Kantstart skickar då inget parallellt kommando.

Om en kontroll tar för lång tid inne i SoftKey kan programmet öppnas automatiskt med reservplanen. **Öppna SoftKey nu** fungerar fortfarande med klick och viloklick. Om tangentbordet inte kan skapas visas ett nytt försök i samma ruta. Vid felavslut tar den befintliga kraschbevakaren över med återstående försök. Kantstart öppnar aldrig Windows skärmtangentbord automatiskt och tvångsavslutar inte ett program som fortfarande körs.

När SoftKey är stängt startar nedräkningen när pekaren förs in i aktiveringsytan. Om pekaren redan är där när SoftKey stängs måste den först lämna ytan och föras tillbaka. Datorlåsning, ett inaktivt skrivbord eller en nedtryckt vänster musknapp avbryter nedräkningen.

Valet gäller den aktuella Windows-användaren och kan slås på eller av i **Startup** utan administratörsgodkännande när övriga startval är oförändrade. Den signerade startkomponenten kör separat från tangentbordet och validerar installationen inför start. Den skickar ingen artificiell musinmatning. Uppdateraren pausar startprocessen vid filbyte.

Den installerade skrivbordsappen kontrollerar Kantstart vid den återkommande driftkontrollen. Om Kantstart är aktiverad och processen har stannat försöker SoftKey starta den igen.

## Reservstart efter krasch på skrivbordet, 25 november 2026

Den installerade skrivbordsappen startar en liten bevakare i den befintliga signerade komponenten `SoftKey.Startup.exe`. Bevakaren väntar på den exakta skrivbordsprocessen i samma användarsession och använder Windows avslutskod för att skilja ett felavslut från en normal stängning. Det gäller även när SoftKey öppnas från en genväg. Bevakaren avslutas när programmet stängs normalt, inklusive när Windows låser datorn.

Vid ett felavslut kan den verifierade startvägen öppna SoftKey med den sparade profilen på det aktiva, upplåsta skrivbordet. Den befintliga instanskontrollen förhindrar dubbla tangentbord. Två snabba återstartsförsök är tillåtna. Efter en minuts drift är båda försöken tillgängliga igen.

Den signerade startkomponenten kan visa reservdialogen efter 45 sekunder på det aktiva, upplåsta skrivbordet om SoftKey ännu inte har skickat sin första livsignal. När tangentbordet har visats skickar gränssnittet en signal varje sekund. Därefter öppnas reservdialogen efter 30 sekunder utan svar. Låsning och strömsparläge nollställer väntetiden. Välj **Starta om** med klick eller genom att vila pekaren på knappen. Bevakaren kontrollerar att samma process fortfarande saknar svar innan den avslutar den. Om tangentbordet börjar svara igen stängs dialogen. Reservdialogen gäller skrivbordet.

De riktade proven kontrollerade både normala och avvikande avslut hos en testprocess, kontroll av processidentitet och gränsen för återstarter. Simulerade Windows-låsningar stängde appen normalt i båda vägarna. Det installerade tangentbordet startade och hade en egen körande bevakare i samma session. Ett framprovocerat felavslut i användarens aktiva tangentbord ingick inte i installationstestet. Se [UIACCESS.md](UIACCESS.md) för verifieringen.

## Start efter omstart

När **Visa SoftKey före inloggning** är aktiverat registrerar installationen SoftKey även i välkomstskärmens Windows-profil (`HKEY_USERS\.DEFAULT`). Det gör valet tillgängligt innan den vanliga användarprofilen har lästs in. Äldre installationer kompletteras under uppdatering och avaktivering tar bort endast SoftKeys egen post. Se [Microsofts dokumentation för hjälpmedelsregistrering](https://learn.microsoft.com/en-us/windows/win32/winauto/ease-of-access---assistive-technology-registration).

Skrivbordets startuppgift väntar på det upplåsta, aktiva skrivbordet. Den lämnar sedan den verifierade programstarten till Utforskaren så att tangentbordet kan fortsätta köra när uppgiften avslutas. Vid en avbruten start försöker den igen. Om försöken tar slut rapporterar den fel till Schemaläggaren, som kan starta om uppgiften. [Microsofts beskrivning av programstart via Utforskaren](https://devblogs.microsoft.com/oldnewthing/20131118-00/?p=2643)

Startuppgiften får en beredskapssignal när tangentbordet har ritats och visas på det aktiva, upplåsta skrivbordet. Signalen gäller för den körande instansen och upphör när den stängs. Ett pågående startförsök kan upprepas om signalen uteblir. En senare manuell stängning utlöser ingen ny start.

På låsskärmen väntar ett redan öppet tangentbord kvar om Windows tillfälligt inte kan rapportera låsläget. Inmatningen är pausad tills låsläget åter är bekräftat. Före PIN-rutan loggas att tangentbordet är klart när det har ritats och visas på den aktiva, skyddade skärmen.

## Tillbaka till skrivbordet från Ctrl+Alt+Delete

När inloggningstangentbordet visas på Windows säkerhetsskärm i en upplåst session rapporterar det en tidpunkt för den sessionen i sin skyddade Windows-registrering. Startprogrammet kan öppna SoftKey efter både **Avbryt** och **Aktivitetshanteraren** när den upplåsta sessionens skrivbord åter är aktivt. En ny rapport räcker även när skrivbordet hinner växla tillbaka mellan två kontroller. Tidigare rapporter förbrukas vid en lyckad återstart och får ingen effekt efter en bekräftad låsning. Starten använder samma signaturkontroll och instanslås som vanlig autostart. Vid låsning styr kryssrutan för upplåsning vad som händer efteråt. [Microsofts dokumentation om Windows skrivbord](https://learn.microsoft.com/en-us/windows/win32/winstation/desktops)

## Skrivbordsstart efter upplåsning, 19 november 2026

**Starta SoftKey när du låser upp datorn** och **Starta SoftKey när du loggar in** väljs var för sig. Windows-uppgiften innehåller de starttillfällen som är aktiverade för användaren. Uppgiften väntar på det aktiva, upplåsta skrivbordet.

Skrivbordsversionen avslutas när Windows meddelar att datorn har låsts. Den sparar inställningarna och stänger DragKey och öppna dialoger utan bekräftelse. En kontroll var 200 ms upptäcker också bekräftad låsning om ett meddelande missas. Om start vid upplåsning är vald öppnar Windows en ny instans när datorn låses upp. [Microsofts dokumentation för låsmeddelandet](https://learn.microsoft.com/en-us/windows/win32/termserv/wm-wtssession-change)

Uppdateringen läser starttillfällena från den redan installerade uppgiften. Båda skrivbordsvalen visas som aktiverade när uppgiften har både inloggning och upplåsning. Upplåsningen använder Windows användarspecifika sessionsutlösare. [Microsofts dokumentation för sessionsutlösare](https://learn.microsoft.com/en-us/windows/win32/taskschd/taskschedulerschema-sessionstatechangetrigger-triggergroup-element)

## Oberoende widgetsstart, 17 november 2026

Inloggningsvalet hanterar nu även en separat användaruppgift `SoftKey-LoginBroker-<SID>`. Den startar `SoftKey.Startup.exe --login-broker` omedelbart och vid användarens Windows-inloggning, oberoende av automatisk skrivbordsstart. Uppgiften har normal processprioritet, noll fördröjning, obegränsad körtid och inga batteri-/nätkrav. Den faktiska låsskärmsdelen kör fortfarande med High-prioritet och får bara skicka inmatning på ett aktivt, låst Default-skrivbord. SYSTEM-delen på Winlogon behålls separat.

Befintlig aktiverad hjälpmedelsregistrering känns igen som aktiverad även om uppgiften ännu saknas, så uppdateringen kan migrera den utan att stänga av inloggningen. Skapande, borttagning och omedelbar start ingår i verkställningens verifiering och återställning vid fel. Fristående skrivbordsuppgiften och dess prioritet ändras inte av detta inloggningsval. Se aktuell provstatus i [LOGON.md](LOGON.md).

## Inloggningens autoklick, 16 november 2026

Inloggningsdelen startar nu alltid med eget autoklick på, även om en gammal `StartPaused:true` ligger kvar i ett konfigurationsunderlag. DragKey visar enbart autoklickknappen i detta läge. Vid aktivering av inloggningsvalet förbereder startkomponenten också återställningsuppgifter för SofType om det finns installerat och låter SoftKey vara dess secure-desktop-accommodation. Avaktivering återställer tidigare värde. Den aktiva separata inloggningsinstallationen är uppdaterad med `-DwellMode TakeOver -PreserveSettings`; flaggan bevarar numeriska inställningar och migrerar endast det gamla pausade läget. De tidigare historiska avsnittens SofTypeDwell-läge har därmed ersatts på användarens uttryckliga begäran.

## Snabbare skrivbordsstart och hög prioritet, 16 november 2026

Automatisk start använder nu en användarspecifik Windows-uppgift `SoftKey-Autostart-<SID>` med LogonTrigger, fördröjning `PT0S` och prioritet 1 (High). Den körs med användarens interaktiva token, utan sparat lösenord och utan administrativ körnivå. Batteridrift, inaktivitet och nätanslutning blockerar inte starten. Startkomponenten väntar vid behov på en säkert upplåst, aktiv Default-desktop; den begär inte omstart av programmet när användaren senare stänger det.

När även inloggningsfunktionen är aktiv kan dess redan startade användarbroker begära skrivbordsstart vid första upplåsta aktiva skrivbordet. Kontrollen sker var 250 ms. SYSTEM-delen startar aldrig den personliga appen. Brokern läser uppgiftens fasta startkomponent, kontrollerar användare, startvillkor, skyddad installationsplats och båda signaturerna. Startvägarna samordnas med ett gemensamt startlås och appens befintliga instanslås. Ett lyckat överlämnande upprepas inte vid senare låsningar i samma brokersession.

Vanliga appen och de två tangentbordsdelarna begär processprioritet High vid start. Windows realtidsprioritet används inte eftersom den kan störa mus- och tangentbordsinmatning. Hög prioritet styr CPU-tilldelning; Windows garanterar fortfarande inte att SoftKey blir det första synliga programmet.

Det gamla egna Run-kommandot identifieras och ersätts när startinställningar verkställs eller appen uppdateras. Uppgiften skapas först; sedan tas bara det matchande gamla Run-värdet bort. Vid fel återställs tidigare uppgifts-XML, Run-värde och eventuella inloggningsändringar. Andra autostartprogram påverkas inte. Uppdatering bevarar befintligt av/på-val; installationsflaggan `-EnableAutomaticStartup` aktiverar valet uttryckligen. Användaren har begärt denna aktivering för det aktuella provet.

59 Startup-/dialogkontroller omfattar även migrering, felåterställning, nollfördröjning, prioritet, rätt användare och överlämnandets låsgränser. Tre ytterligare kontroller mot den riktiga installationen verifierar att användaren läser den normaliserade Windows-uppgiften och kan begära start genom brokerns överlämningsväg. Windows skriver om triggerns SID till kontonamn och utelämnar standardvärden; verifieringen accepterar dessa likvärdiga former utan att acceptera administrativ körnivå, fördröjning eller främmande åtgärder.

Uppdateringen är signerad och installerad både i appmappen och den aktiva separata inloggningsmappen. Det tidigare inloggningsvalet bevarades och automatisk skrivbordsstart aktiverades enligt användarens begäran. Alla tolv installerade EXE/DLL har giltiga signaturer, matchande paket-hashar och accepterad kodintegritet. Ett verkligt startprov genom Windows uppgift bekräftade synligt tangentbord, processprioritet High och en enda instans vid samtidiga startbegäranden. Antivirus och realtidsskydd var aktiva och SAC förblev 0. Personliga ord och inloggningsinställningar är bytevis oförändrade; den körande appen har sparat om sin personliga settings.json under startproven. Installationskoden ändrar inte den filen. Se `obj\UIAccessTest\fast-start-validation.json`.

153 tillförlitlighetskontroller, 19 inloggningsinstallationskontroller och 16 privata installationskontroller passerade också. Den aktiva inloggningsdelen uppdaterades med `Install-SoftKeyLogonTest.ps1 -UsePreparedPackage -PreserveSettings -DwellMode SofTypeDwell`; flaggan bevarar dess befintliga konfigurationsfil exakt och avvisar samtidigt byte av viloklicksläge. Tiden från verklig Windows-inloggning till synligt tangentbord måste provas vid nästa inloggning. Ingen låsning, PIN-inmatning eller utloggning har automatiserats.

## Finjusterad dialog, 16 november 2026

Dialogen har förenklats efter användarens återkoppling: vit sammanhållen inställningsyta, två rymliga rader med tydliga kryssrutor, en diskret avdelare och en samlad nedre yta för status och knappar. Den extra grupprubriken och ramarna runt varje alternativ är borttagna. Höjden är nu cirka 270 bildpunkter vid 100 procent, jämfört med cirka 318 tidigare. Förloppsindikatorns utrymme är reserverat så att den inte flyttar knapparna när arbetet börjar. Avstängda knappar tonas ned under arbetet.

Funktionerna är oförändrade. De 39 Startup-kontrollerna och 153 tillförlitlighetskontrollerna passerade. Normalläge, arbete och felmeddelande renderades och granskades. Den nya versionen är signerad, installerad och startverifierad med antivirus och realtidsskydd aktiva samt SAC kvar i läge 0. Samtliga åtta installerade EXE/DLL har giltiga signaturer och godkänd kodintegritet. Personliga inställningar och ord är bytevis oförändrade. Verifiering: `obj\UIAccessTest\startup-design-validation.json`.

## Tillgängligt i appen

`Arkiv → Startup…` öppnar en dialogruta i SoftKeys befintliga stil med tre oberoende val:

- **Visa SoftKey före inloggning** registrerar SoftKeys tangentbord för lås- och inloggningsskärmen.
- **Starta SoftKey när du loggar in** öppnar skrivbordsversionen efter inloggning.
- **Starta SoftKey när du låser upp datorn** öppnar skrivbordsversionen på nytt efter upplåsning.

Kryssrutorna läser verklig Windows-konfiguration när rutan öppnas. De sparas inte som separata, potentiellt inaktuella booleska värden i personliga settings.json.

**OK** genomför och verifierar ändringarna och stänger sedan rutan. **Verkställ** gör samma arbete och lämnar rutan öppen. **Avbryt** eller stängning utan verkställning ändrar ingenting.
Under arbetet visas en förloppsindikator och aktuell åtgärd. Kryssrutor och knappar spärras, och dialogen kan inte stängas innan arbetet är klart. Vid fel visas ett meddelande och dialogen hålls öppen. Tidigare registerinställningar återställs vid delvis misslyckade ändringar.

Dialogen fungerar med SoftKeys vanliga viloklick. Öppning släpper SoftKeys egna modifierartangenter, och tangentbordet skickar inga bokstavstangenter medan Startup-rutan är öppen. Startup finns inte i inloggningsdelens begränsade menyer.

## Installation och komponenter

`Sign-SoftKey.ps1` inkluderar nu Startup-komponenterna som standard. `Install-Local-UIAccess.ps1 -IncludeStartup` bygger och signerar app, inloggningsdel, låsskärmsdel och startinställningsdel; både EXE och DLL kontrolleras för samtliga komponenter.

Den 16 november installerades uppdateringen som Debug i `C:\Program Files\SoftKey-UIAccess-Test`. Samtliga åtta installerade EXE/DLL fick giltig signatur med det befintliga lokala certifikatet och accepterad Windows-kodintegritet. Programstart verifierades med antivirus och realtidsskydd aktiva samt oförändrat SAC-läge 0.

Den redan fungerande inloggningsinstallationen i `C:\Program Files\SoftKey-Logon-Test` används fortsatt om den finns. Dess programfiler ersätts inte av denna uppdatering. På en ny installation finns nödvändiga inloggningsfiler i appens eget paket. Aktuellt viloklicksläge och befintlig logon-settings.json bevaras när funktionerna ändras. Det slutliga portabla paketets övriga beroenden och offentliga certifikat hanteras enligt PRIVATE-INSTALLER.md; Startup-inställningarna behöver inga utvecklingsverktyg eller privat signeringsnyckel.

## Hur ändringen genomförs

`StartupClient` startar den redan installerade och signerade `SoftKey.Startup.exe` med Windows administratörsgodkännande när inställningarna behöver ändras. Samma Windows-konto behöver inte nödvändigtvis stå för godkännandet: hjälpprogrammet identifierar den riktiga SoftKey-processens användare och ändrar den användarens registergren.

En unik lokal named pipe tillåter dialogens användare och administratörer. Båda sidor kontrollerar den anslutna processens ID. Hjälpprogrammet verifierar att beställningen kommer från rätt signerade SoftKey-program i den skyddade installationsmappen. Meddelandena innehåller endast startvalen, begränsade numeriska tangentbordsinställningar och status. Inga ord eller inloggningsuppgifter överförs.

Hjälpprogrammet accepterar inga godtyckliga program- eller utmatningssökvägar. Det använder de fasta komponentnamnen i den skyddade appinstallationen eller den befintliga privata inloggningsinstallationen. Authenticode verifieras med Windows WinVerifyTrust och certifikatets befintliga tumavtryck. Kontrollen behöver inte nätåtkomst.

Inloggningsvalet använder `SoftKey_Logon_v1` och bevarar andra hjälpmedels poster. Avregistrering återställer SofTypes tidigare secure-desktop-accommodation om det hänvisade till SoftKey och sparade återställningsuppgifter finns.
Automatisk skrivbordsstart använder den egna Windows-startuppgiften enligt avsnittet ovan. Det äldre Run-värdet känns igen enbart för migrering. Inloggningsläget och automatisk skrivbordsstart kan användas oberoende av varandra.

Ett globalt lås serialiserar egna ändringar. Konfigurationslistor ändras med bara vår listpost, så att återställning bevarar andra hjälpmedels eventuella samtidiga tillägg. Vid fel återställs också hela vår tidigare hjälpmedelsregistrering och egna startvärden. Vid en ofullständig återställning visas ett uttryckligt fel.

## Verifiering

- 39 nya kontroller passerade för de fyra kombinationerna av startval, bevarande av andra program, avvisad felaktig konfiguration, återställning efter fel, protokoll, laddningsvisning, stängningsspärr, OK, Verkställ och felmeddelanden.
- 153 befintliga tillförlitlighetskontroller och 16 privata installationskontroller passerade.
- Dialogen renderades och granskades i normalt läge, under arbete och med ett felmeddelande. Bilder finns i `obj\UIAccessTest\startup-dialog.png`, `startup-progress.png` och `startup-error.png`.
- Den installerade startkomponentens läs- och signaturkontroll `--verify-installation` avslutades med kod 0. Den ändrar inga inställningar.
- Installationsrapporten finns i `UIAccess-install-result.json`; testresultat i `obj\UIAccessTest\startup-checks.txt` och `startup-reliability-checks.txt`.

Konfigurations- och dialogtesterna simulerar systemändringarna utan att slå av den fungerande inloggningsfunktionen. Faktisk automatisk start vid en ny Windows-inloggning återstår att prova efter användarens val i dialogen.

## Källor

- [Microsoft: Run- och RunOnce-nycklar](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys)
- [Microsoft: logon trigger](https://learn.microsoft.com/en-us/windows/win32/taskschd/logontrigger)
- [Microsoft: prioritet för startuppgifter](https://learn.microsoft.com/en-us/windows/win32/taskschd/tasksettings-priority)
- [Microsoft: processprioritet och varning för realtime](https://learn.microsoft.com/en-us/windows/win32/procthread/scheduling-priorities)
- [Microsoft: named pipe med åtkomstkontroll](https://learn.microsoft.com/en-us/dotnet/api/system.io.pipes.namedpipeserverstreamacl.create)
- [Microsoft: registrering av hjälpmedel](https://learn.microsoft.com/en-us/windows/win32/winauto/ease-of-access---assistive-technology-registration)
