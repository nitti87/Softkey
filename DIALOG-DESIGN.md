# Gemensam dialogdesign

**Sparade lösenord** och **Sparade telefonnummer** är referenserna för alla dialogrutor som SoftKey bygger. Återanvänd de gemensamma komponenterna så att ramen, titelraden och hoverläget utvecklas tillsammans.

Dialogerna följer tangentbordets tema. Ljust har varma stenytor. Mörkt har grafitgrå ytor och ljus text. Båda använder vald accentfärg för markeringar. Använd färgerna från `SoftKeyPopupDesign` och `SoftKeyKeyDesign` även i egna fält, ikoner, listor och reglage. Laddningsindikatorer använder `SoftKeyPopupDesign.ProgressTemplate` för både bestämt och obestämt förlopp.

Hovring, klick och dragning ska ge samma återkoppling i båda lägena. Låt temat styra färg och skuggstyrka. Använd samma villkor och samma mått för markeringar i båda lägena. Återanvänd `SoftKeyPopupDesign.TitleHover`, `GripHover` och `EdgeHover` för flyttbara titelrader. Respektera Windows inställning för animationer via `SoftKeyHoverTransition.Duration`. När animationer är avstängda ska markeringen synas direkt.

Tematestet ska kontrollera samma tillstånd före, under och efter hovring i båda lägena. Kontrollera även att markeringen syns när temat växlar under pågående hovring. Testa både kontrollens opacitet och färgens alfavärde.

## Visa → Tema…

De tre flikarna delar förhandsvisning och knapprad. Osparade val följer med mellan flikarna. Verkställ sparar med dialogen öppen. OK sparar och stänger. Avbryt behåller senast verkställda val.

- **Utseende** visar ett svenskt exempeltangentbord med Shift aktivt. Välj Ljust, Mörkt eller Följ Windows och en av fem accentfärger. Följ Windows läser Windows färgläge för appar vid start och vid meddelanden om ändrade systeminställningar. Det senast sparade manuella läget används om Windows saknar läsbart värde.
- **Kontrast** visar två rader tangenter. Mjuk, Standard och Förstärkt ändrar tangenternas ytor och ramar.
- **Återkoppling** visar vila, hovring och klick. Diskret, Standard och Tydlig ändrar färgerna utan att påverka Autoklick eller tidtagningen. Animeringen körs bara när förhandsvisningen syns och Windows tillåter animationer. Annars visas alla tre lägen samtidigt.

Varje accentval har ett färgpar för ljust och mörkt läge. Den stora cirkeln visar primärfärgen för Enter och OK. Den lilla visar sekundärfärgen för flikmarkeringar, reglage och konturer. Hämta penslarna från `SoftKeyPopupDesign.PrimaryAccent` och `SecondaryAccent`. Använd `ThemeInk.SecondarySurface` för tonade ytor. Bara accentvalet behöver sparas.

Äldre profiler behåller sitt ljusa eller mörka läge med Skifferblå och Standard för båda nivåerna. Använd `ThemeInk` på penslar som ska följa accent, kontrast eller återkoppling. Behåll fasta betydelsebärande färger för varningar och status. Använd `SoftKeyTheme.Sample` med det preliminära valet för förhandsvisningar.

Menyikoner, dialogernas titelikoner och aktiva symboler i dialogrutor använder `SoftKeyPopupDesign.IconAccent`. Texten behåller sin egen pensel. Använd `ThemeInk.IconAccent` för anpassade ikonpenslar. I DragKey följer Autoklick accentfärgen. Högerklick och dubbelklick använder `DragKeySymbols.ClickInk` (#E49700 i ljust tema och #FFD04F i mörkt). Alla tre draglägen använder `DragKeySymbols.DragInk` (#AD1E47 respektive #DE4969). Behåll musens form. Färgförklaringen delar penslar med ikonerna. Avstängning och inaktiva knappar behåller sina särskilda färger. Förhandsvisningen behöver hela det preliminära `ThemeChoice` så att även osparade accentbyten syns. Tematestet med en angiven utdatakatalog skapar `ikonfarger.png` för visuell jämförelse.

Under bytet ersätts valen av en förloppsindikator på samma plats. Procentsiffran visar hur många av tre steg som är klara. Färgbytet ger 33 %, layouten 67 % och en lyckad sparning 100 %. Vid skrivfel återställs föregående färger och dialogen visar ett felmeddelande. Temat följer med i säkerhetskopians **Tangentbord och DragKey**. Felsäkert läge behåller ljusa färger.

Den installerade versionen jämför skrivbordets aktuella tema med Windows-inloggningens sparade tema. Om de skiljer sig eller inloggningen saknar ett värde kan användaren välja **Verkställ** direkt. Vid nekat godkännande behålls det sparade skrivbordstemat och användaren kan försöka igen även efter att dialogen stängts.

Installationsfönstret får det aktuella färgläget, accentvalet, kontrasten och återkopplingen via `--theme=` genom båda uppdateringsstegen. Äldre anrop med `--dark` eller utan flagga fungerar fortfarande och lämnar det sparade inloggningstemat orört. Öppna fönstret via `SoftKeyUpdateInstaller.CreateProgressWindow` så att temat är valt före första visningen.

Använd `SoftKeyTheme.Paint` för nya färgpar. Behåll färgbindningen när WPF kopierar en pensel och kontrollera `CanFreeze` på grafik som innehåller temafärger. Kontrollera båda lägena och återgången vid skrivfel med `dotnet run --project tests/StartupChecks -c Release -- --theme`.

## Startup, ordlista, säkerhetskopiering och återställning

För Startup gäller skisserna från 19 december 2026. **Startval** har neutrala ikoner, en räknare och två tangentbordsminiatyrer med tydliga konturer och fet text. Undvik skuggeffekter som rastrerar tecknen. **Kantstart** följer alternativ 1 i skifferblått. Skärm, förstoringsglas och mått använder samma aktiveringsyta från `EdgeLaunchSettings.Target`. Skärmramen ritas utanför arbetsytan så att även hörnmarkeringen har fri marginal. Förstoringsglaset följer markerad plats med Windows animationsinställning. Bilden ligger bakom fasta klickytor. Placera de åtta valen runt huvudskärmen så länge de ryms. Behåll knapparna för nedräkning och provlyssning åtskilda från reglagen.

De övriga skisserna från 15 december 2026 visar hur kontrollerna grupperas. Använd SoftKeys egna färger, typsnitt och knappar. Hämta antal och status från programmet och behåll skyddet för sparade uppgifter.

- **Swedish SoftKey Startup and Word List.png** visar de två startvyerna och ordlistans markerade rad. Hela kortet väljer startvy. Miniatyrens tangenter har inga egna klickytor. Stapla korten på smala skärmar. Visa redigering och borttagning på den markerade raden och vid hovring utan att flytta raderna under pekaren.
- **Paired Swedish backup and restore windows.png** visar innehållsvalen, lösenordsfälten och tidslinjen. Visa att lösenorden matchar först när båda fälten är ifyllda och lika. Efter en oväntad omstart ska orsaken till pausen och status för Autoklick och inloggning gå att läsa direkt. Ett klick på en tid öppnar granskning före bekräftelse. Windows reservverktyg visas när användaren fäller ut raden.

Välj varmvit och ljus sten för stora ytor och grafit för text och ikoner. Använd dämpad skifferblå sparsamt för aktiva val och huvudknappar. Behåll terrakotta för varningar och borttagning. Undvik stora blå bakgrundsfält.

## Tangentbordsinställningar

Följ skissen **Swedish keyboard settings duo.png**. Tangentbord, Ordförslag, Sekundära tecken och Menyplacering delar samma ram. Behåll flikarnas och sidfotens positioner vid flikbyte så att användaren kan vila kvar med HeadMouse. Anpassa ramen efter arbetsytan och låt varje flik rulla separat när höjden är begränsad.

På Menyplacering visas menyn tillsammans med en toppdockad DragKey. Behåll DragKeys symboler. Menyplacering och DragKeys flik Placering använder `PlacementKeyboard` med sex jämna rader utan tecken, blå Enter och en navigeringstangent per rad. Separera menyn och panelen i höjdled innan menyn breddas. Vid återgång ska menyn först krympa. Den detaljerade förhandsvisningen på Tangentbord visar fortfarande valda avstånd och teckenstorlek. Animera bara förhandsvisningen och följ Windows inställning för animationer. Vid snabba val börjar rörelsen där den förra slutade. Håll de båda valkorten stilla. Verkställ och OK tillämpar valet på skrivbordet.

## DragKey

Placering, Panel & knappar och Mellanrum delar en fast flikrad och sidfot. Låt även de dolda sidorna delta i mätningen så att användaren kan byta flik utan att behöva sikta om med HeadMouse. På smala skärmar ligger de fyra riktningsvalen under bilden. Fristående har en egen rad.

På Placering är illustrationen skild från klickytorna. Hovring visar en siluett. När användaren väljer en plats följer miniatyren tangentbordets kant och byter till två kolumner på sidorna. Respektera Windows animationsinställning och börja ett nytt byte där den föregående rörelsen befinner sig. Bara Verkställ och OK ändrar panelen på skrivbordet.

Följ skissen **Three-tab DragKey settings overview.png** för Panel & knappar och Mellanrum. Använd programmets faktiska knappar i båda förhandsvisningarna. Antalet ändras med användarens val.

- **Panel & knappar** har en valcirkel till vänster om storleksnamnet, ljusblå markering på valt kort och en centrerad miniatyr på båda korten. Visa färgförklaringen under panelen. Vid hovring eller klick visas knappens beskrivning på samma plats. Rita musen med markerad högerknapp eller markerat hjul direkt på de två raderna i ett gemensamt kort.
- **Mellanrum** visar en liggande panel med blå måttpilar under mellanrummen och mörka siffror därunder. Visa det faktiska knappavståndet och det extra gruppavståndet. Liten minskar det vanliga avståndet med upp till två pixlar. Behåll de sparade reglagevärdena vid storleksbyte. På smala skärmar får förvalens mått en egen rad.

## Färger och klickytor

- Använd `SoftKeyPopupDesign` för dialogens ytor, text och statusfärger. Låt `SuccessSurface`, `SuccessBorder` och `SuccessText` markera bekräftade resultat. Kombinera färg med en symbol eller text så att tillståndet går att läsa även utan färg.
- Använd `PracticeSurface` för testytan i Autoklick, HeadMouse-övningar och förhandsvisningar av tangentbord och DragKey. Redigerbara värden i Autoklick har blå text. Markera det valda fältet med blå bakgrund och kant. Behåll måtten vid val och fel så att pekaren ligger kvar över samma klickyta.
- Reglagens vita markör ligger till vänster på grå botten när funktionen är av och till höger på skifferblå botten när den är på. Behåll markörens storlek i båda lägena.
- I rullgardinsmenyer är minsta radhöjd 39 och minsta teckenstorlek 13 i WPF:s enheter. Håll menyraden ovanför tangentbordet separat så att en öppnad meny aldrig flyttar tangentbordet.
- Använd samma DragKey-symboler i panelen och förhandsvisningarna. Anpassa symbolernas kontrast till temat. Behåll mörka symboler på ljusa knappar vid inloggningen. Markera klick med bärnstensgult och drag med vinrött även när accentfärgen ändras. Behåll den korta linjen under valda knappar på skrivbordet och den lilla punkten för aktivt Autoklick vid inloggning. Rita avdelaren i befintligt mellanrum.
- DragKeys Porslin-ikoner har ljusa ytor och gråblå underkanter i båda temana. Behåll musens indelning och de två överlappande mössen för dubbelklick. Autoklick och den främre panelen i Avdocka följer accentfärgen. Pilarna har underkant nedåt oavsett riktning. Avstängning och markeringen för dold titelrad använder rött.
- DragKeys tangentbordsikon har fyra infällda tangenter överst, tre på andra raden och ett centrerat mellanslag. På de mindre ABC- och Visa-knapparna vid inloggning används den fristående enfärgade varianten. Beräkna pausstreckens bredd en gång i fysiska pixlar så att de förblir lika breda vid dockning och ändrad skärmskalning.

## Bygg dialogen uppifrån och ned

1. **Fönster och titelrad.** Sätt `Title` och anropa `SoftKeyPopupDesign.ConfigureWindow(this)`. Sätt sedan `Content` med `SoftKeyPopupDesign.Frame`. Ramen ger rundade hörn, tunn kant, mjuk skugga och en varm ljusgrå innehållsyta. Titelraden är dragbar och har en gemensam 16 px skifferblå kategoriikon via `SoftKeyPopupDesign.TitleIcon(...)` (matchande menyikonerna i **Arkiv**, **Tangentbord** och **Mus**), titeln till vänster (vid behov med antal-bricka) och stängknappen till höger. Titeltexten använder Segoe UI Semibold i storlek 12 via `SoftKeyPopupDesign.TitleFontSize`.
   Använd `SoftKeyButtonDesign.Close` på alla titelrader, även på tangentbordet och i emojirutan. Knappen har en synlig yta på 40 × 26 och en klickyta på 46 × 36 för HeadMouse. `CrossTemplate` centrerar ett vektorkryss på 12 × 12 med linjetjocklek 1,5. Alla mått är i WPF:s enhetsoberoende pixlar. Använd samma mall för att avbryta redigering och `SoftKeyButtonDesign.ClearSearch` i sökfält. Dessa kryss har samma synliga mått, med klickytan anpassad till raden.
2. **Innehåll.** Lägg sökning med tydlig rensa-knapp (`×`) ovanför resultaten när listan behöver det. Visa listposter, statusöversikter och inställningsval som ljusa, rundade kort med tunn kant och luft mellan raderna. Hela kortet är klickbart när det representerar ett val eller öppnar en undervy. Använd konsekvent semantisk färgsättning på statusbrickor och ikontiles: salviagrön (`#E7F1EB`/`#275A3F`) för OK/synk, varm terrakotta (`#FAECE6`/`#9F3024`) för varning/fel och varm sten (`#EBEAE5`/`#344652`) för neutral/av. Visa en huvudrad och en eventuell detaljrad, till exempel namn och telefonnummer (med tabulära siffror) eller maskerad prickrad för sparade lösenord utan att avslöja längd. Låt lång text radbrytas och gör långa listor bläddringsbara med stora **↑/↓**-knappar och intervalltext i sidfoten när listan inte ryms, så att bläddring fungerar bra med HeadMouse och Autoklick.
3. **Åtgärder.** Ge varje dialog en tydlig, enradig nedre knapprad från `SoftKeyPopupDesign.Sections`. Bygg knapparna med `SoftKeyButtonDesign.Action` (standardhöjd `34 px` för sidfotsknappar och bläddringskontroller; `40 px` i guidade HeadMouse-övningar som *Kalibrera HeadMouse*) och placera dem med `SoftKeyButtonDesign.Row` (eller med bläddringskontroller/status till vänster). Huvudåtgärden har skifferblå bakgrund och ljus text och ligger längst till höger. I en förslagsdialog där klick på ett kort fyller i och stänger är sidfotens stängknapp en neutral **Stäng**-knapp. I övriga dialoger stänger eller sparar **OK**. Vid stängning av appen eller borttagning bekräftar **OK** åtgärden och **Avbryt** är standardvalet.
4. **Verkställ.** **Verkställ** sparar och lämnar inställningsdialogen öppen. **OK** sparar och stänger efter ett lyckat sparande. Använd `SoftKeyButtonDesign.Apply` och håll knappen inaktiv tills en inställning har en ändring kvar att spara. Uppdatera läget vid redigering, återställning och sparande med `SoftKeyButtonDesign.SetApplyState`.

## Kort och interaktion

| När dialogen innehåller | Återanvänd | Referens |
| --- | --- | --- |
| En lista där användaren väljer ett sparat värde | `SavedSuggestionPickerDesign.Configure`, `SearchField`, `SecurityBanner`, `LoadingCard`, `ScrollCards` och `Card`. `Configure` sätter upp ramen, titelikon/antal-bricka, HeadMouse-bläddring och **Stäng**-knapp. | [PhoneNumberWindow.cs](PhoneNumberWindow.cs), [PasswordSuggestionWindow.cs](PasswordSuggestionWindow.cs) |
| Inställningar med kryssrutor | `SoftKeyCheckBox.SettingsRow` för hela krysskortet. | [StartupSettingsWindow.cs](StartupSettingsWindow.cs), [MouseSettingsWindow.cs](MouseSettingsWindow.cs) |
| Inställningskort med symbol | `SoftKeySettingsDesign.CheckOption` och `RadioOption` för gemensamma kort med en enkel symbol samt rubrik och förklaring. | [StartupSettingsWindow.cs](StartupSettingsWindow.cs), [DragKeySettingsWindow.cs](DragKeySettingsWindow.cs), [KeyboardSettingsWindow.cs](KeyboardSettingsWindow.cs) |
| Flikar | `SoftKeyTabDesign.Headers` för lika breda flikar, en blå markering för den aktiva fliken samt gemensamma hover- och fokuslägen. | [KeyboardSettingsWindow.cs](KeyboardSettingsWindow.cs), [TabbedWordListWindow.cs](TabbedWordListWindow.cs) |
| Sökning eller redigering i en lista | Ordlistans inmatningsfält och valbara rader. | [WordListWindow.cs](WordListWindow.cs) |
| Statusöversikt, tidslinje och automatisk bakgrundskontroll | Semantiska statusbrickor, kopplad stegtidslinje och uppdatering av tidsstämplar på plats utan att bygga om kort. | [SoftKeyDriftStatusWindow.cs](SoftKeyDriftStatusWindow.cs), [SoftKeyUpdateWindow.cs](SoftKeyUpdateWindow.cs), [ProfileBackupWindow.cs](ProfileBackupWindow.cs) |
| Guidad HeadMouse-övning | Stegindikator, träningsyta med jämna mått, försöksprickar och resultatjämförelse. | [HeadMouseCalibrationWindow.cs](HeadMouseCalibrationWindow.cs) |
| En fråga eller ett informationsmeddelande | Den gemensamma ramen och den nedre knappraden. | [RemoveWordConfirmationWindow.cs](RemoveWordConfirmationWindow.cs), [SoftKeyNoticeWindow.cs](SoftKeyNoticeWindow.cs) |

Använd kortens färger från `SoftKeyPopupDesign` och övergången från `SoftKeyHoverTransition`. Bakgrund och kant tonas mellan normal- och hoverläge på 150 ms när Windows animeringar är aktiva. Korten i förslagslistorna tonar även in en skugga, en skifferblå vänsterkant och etiketten **Fyll i ›** vid hover eller tangentbordsfokus. Låt övergången vända från sitt aktuella läge när pekaren lämnar ett kort mitt i toningen. Kortet ligger still så att klickytan förblir stabil för Autoklick; även bakgrundsuppdateringar (som 1-minuterskontrollen i *Driftstatus*) ska uppdatera tidsstämplar på plats utan att bygga om kort under pekaren. Fokus och valt läge ska gå att urskilja även utan pekaren över kontrollen.

Använd `SoftKeyTabDesign.ResizePage` när dialogens höjd ändras vid ett flikbyte. Övergången börjar vid aktuell höjd, följer Windows animationsinställning och håller dialogrutan inom arbetsytan med `SoftKeyPopupDesign.KeepResizeInWorkArea`.

## Placering av dialogrutor

Tilldela en ägare före `Show()` eller `ShowDialog()` när rutan öppnas från SoftKey. Den gemensamma placeringen centrerar dialogen inom arbetsytan på SoftKeys bildskärm, även för bekräftelser som öppnas från en annan dialog. En fristående dialog centreras på sin bildskärm. Anpassa bredd och höjd efter innehållet och den tillgängliga arbetsytan.

## Kontrollera en ändrad dialog

Granska titel, ram, normalläge, hover och tangentbordsfokus. Prova klick och Autoklick där det är relevant. Kontrollera Escape, stängknappen, standardvalet och att text och knappar ryms med lång text eller en lång lista. Testa sökning, bekräftelse och felmeddelanden där rutan har dem. Vid ändringar som också berör Autoklick-dialogen vid inloggning följer installationen den gemensamma uppdateringsvägen i [AGENTS.md](AGENTS.md).

## Verifiering av den tidigare dialogdesignen, 16 november 2026

44 dialog-/Startup-kontroller och 153 tillförlitlighetskontroller passerade. Dialogerna renderades och granskades i normalläge, vid arbete och fel, med sökning/redigering samt med ett mycket långt ord. Kontrollernas ordlista och inställningar är isolerade från användarens filer.

Förhandsvisningarna finns i `obj\UIAccessTest` som `dialog-autoclick.png`, `dialog-word-list.png`, `dialog-word-search.png`, `dialog-word-edit.png`, `dialog-close.png`, `dialog-remove-word.png`, `dialog-remove-long-word.png` och `dialog-notice.png`.

Den signerade uppdateringen är installerad i `C:\Program Files\SoftKey-UIAccess-Test`. Även den separata inloggningsdelen i `C:\Program Files\SoftKey-Logon-Test` har uppdaterats, så att Autoklick-rutan där följer samma design. Dess befintliga logon-settings.json och viloklicksläge bevarades bytevis respektive oförändrat. Den använde de redan signerade filerna från huvudpaketet, med ny signatur-, hash- och kodintegritetskontroll i den ordinarie inloggningsinstalleraren.

En överflödig återställningsskrivning av logon-settings.json nekades i den icke upphöjda startprocessen. En oberoende kontroll bekräftade att filen redan var bytevis identisk med originalet efter installationen; ingen återställning behövdes.

Installerade signaturer och filhashar är verifierade. Programstart och Startup-komponentens läs-/signaturkontroll passerade med antivirus och realtidsskydd aktiva och SAC kvar i läge 0. Personliga ord och inställningar är bevarade.

Resultat finns i `obj\UIAccessTest\all-dialog-design-validation.json`, `all-dialog-protection-check.json`, `all-dialog-checks.txt` och `all-dialog-reliability-checks.txt`.
