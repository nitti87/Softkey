using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

enum EmojiCategory
{
    All,
    Recent,
    Smileys,
    Hands,
    Hearts,
    Nature,
    Food,
    Everyday,
    Favorites
}

sealed record EmojiEntry(string Symbol, string Name, string Keywords, EmojiCategory Category);
sealed record EmojiCategoryInfo(EmojiCategory Category, string Icon, string Title);

static class EmojiCatalog
{
    public const string DefaultButtonEmoji = "😊";
    public const int MaxRecentEmojis = 24;
    public static readonly FontFamily EmojiFontFamily = new("Segoe UI Emoji, Segoe UI");

    public static readonly EmojiCategoryInfo[] Categories =
    {
        new(EmojiCategory.All, "🌐", "Alla emojis"),
        new(EmojiCategory.Favorites, "⭐", "Favoriter"),
        new(EmojiCategory.Recent, "🕒", "Senast använda"),
        new(EmojiCategory.Smileys, "😊", "Ansikten & känslor"),
        new(EmojiCategory.Hands, "👍", "Händer & människor"),
        new(EmojiCategory.Hearts, "❤️", "Hjärtan & symboler"),
        new(EmojiCategory.Nature, "🌿", "Djur & natur"),
        new(EmojiCategory.Food, "☕", "Mat & dryck"),
        new(EmojiCategory.Everyday, "🎉", "Aktiviteter, resor & föremål")
    };

    public static readonly EmojiEntry[] All =
    {
        // Ansikten & känslor
        new("😊", "Leende ansikte", "leende glad varm söt smiley happy smile blush", EmojiCategory.Smileys),
        new("😀", "Flinande ansikte", "flinande glad skratt grin happy", EmojiCategory.Smileys),
        new("😃", "Glatt ansikte med stora ögon", "glad leende skratt happy", EmojiCategory.Smileys),
        new("😄", "Leende ansikte med leende ögon", "jätteglad glad skratt", EmojiCategory.Smileys),
        new("😁", "Strålande ansikte", "brett leende tänder glad", EmojiCategory.Smileys),
        new("😆", "Skrattande ansikte", "skratt kul haha lol", EmojiCategory.Smileys),
        new("😅", "Leende med svettdroppe", "lättad nervös svettig skratt phew", EmojiCategory.Smileys),
        new("😂", "Glädjetårar", "skrattar gråter glädjetårar kul roligt lol haha", EmojiCategory.Smileys),
        new("🤣", "Gapskratt", "rullar skrattar jättekul rofl", EmojiCategory.Smileys),
        new("🥹", "Rörd till tårar", "rörd tacksam tår gullig", EmojiCategory.Smileys),
        new("☺️", "Varmt leende", "leende varm snäll", EmojiCategory.Smileys),
        new("😇", "Leende med gloria", "ängel oskyldig snäll", EmojiCategory.Smileys),
        new("🙂", "Lätt leende", "leende nöjd vänlig", EmojiCategory.Smileys),
        new("🙃", "Uppochnervänt ansikte", "skoj ironisk upp och ner", EmojiCategory.Smileys),
        new("😉", "Blinkande ansikte", "blinkar flört skämt wink", EmojiCategory.Smileys),
        new("😌", "Lättat ansikte", "lugn harmonisk nöjd avslappnad", EmojiCategory.Smileys),
        new("😍", "Hjärtögon", "förälskad kärlek älskar wow heart eyes", EmojiCategory.Smileys),
        new("🥰", "Leende med hjärtan", "kärlek kärleksfull varm älskar", EmojiCategory.Smileys),
        new("😘", "Slängkyss", "kyss puss kärlek hjärta kiss", EmojiCategory.Smileys),
        new("😗", "Kyssande ansikte", "puss kyss", EmojiCategory.Smileys),
        new("😋", "Njuter av god mat", "mums gott smaklig god", EmojiCategory.Smileys),
        new("😛", "Räcker ut tungan", "busig tunga skoj", EmojiCategory.Smileys),
        new("😜", "Blinkar och räcker ut tungan", "busig skoj galen", EmojiCategory.Smileys),
        new("🤪", "Tokigt ansikte", "galen tokig kul knasig", EmojiCategory.Smileys),
        new("🤨", "Höjt ögonbryn", "skeptisk tveksam frågande", EmojiCategory.Smileys),
        new("🧐", "Monokel", "granskar funderar noggrann detektiv", EmojiCategory.Smileys),
        new("🤓", "Nörd", "glasögon smart plugg läser", EmojiCategory.Smileys),
        new("😎", "Solglasögon", "cool solglasögon grym sommar", EmojiCategory.Smileys),
        new("🤩", "Stjärnögon", "imponerad wow stjärnor fantastisk", EmojiCategory.Smileys),
        new("🥳", "Festansikte", "kalas fest grattis firar party", EmojiCategory.Smileys),
        new("😏", "Småleende", "lurig flin", EmojiCategory.Smileys),
        new("😒", "Oimponerad", "trött sur missnöjd", EmojiCategory.Smileys),
        new("😞", "Besviken", "ledsen besviken nedstämd", EmojiCategory.Smileys),
        new("😔", "Eftertänksam", "nedstämd ledsen fundersam", EmojiCategory.Smileys),
        new("😟", "Orolig", "orolig bekymrad", EmojiCategory.Smileys),
        new("😕", "Förvirrad", "förvirrad osäker tveksam", EmojiCategory.Smileys),
        new("🙁", "Lätt rynkad panna", "ledsen besviken", EmojiCategory.Smileys),
        new("😣", "Kämpar på", "ansträngd jobbigt", EmojiCategory.Smileys),
        new("😖", "Förbryllad", "frustrerad irriterad", EmojiCategory.Smileys),
        new("😫", "Utmattad", "trött orkeslös uppgiven", EmojiCategory.Smileys),
        new("😩", "Trött och uppgiven", "trött suck", EmojiCategory.Smileys),
        new("🥺", "Bedjande ögon", "snälla valpögon ber", EmojiCategory.Smileys),
        new("😢", "Gråtande ansikte", "ledsen tår gråter cry sad", EmojiCategory.Smileys),
        new("😭", "Storgråter", "gråter väldigt ledsen snyft", EmojiCategory.Smileys),
        new("😤", "Frustande", "arg frustrerad stolt", EmojiCategory.Smileys),
        new("😠", "Arg", "arg sur irriterad angry", EmojiCategory.Smileys),
        new("😡", "Jättearg", "arg rasande röd", EmojiCategory.Smileys),
        new("🤯", "Exploderande huvud", "chockad häpen mindblown wow", EmojiCategory.Smileys),
        new("😳", "Rodnande ansikte", "generad skäms förvånad", EmojiCategory.Smileys),
        new("🥵", "Varmt ansikte", "varm svettig het feber", EmojiCategory.Smileys),
        new("🥶", "Fruset ansikte", "kallt fryser vinter is", EmojiCategory.Smileys),
        new("😱", "Skräckslagen", "rädd chockad skriker oj", EmojiCategory.Smileys),
        new("😨", "Rädd", "orolig skrämd", EmojiCategory.Smileys),
        new("😰", "Nervös med svett", "orolig stressad nervös", EmojiCategory.Smileys),
        new("😓", "Nedstämd med svett", "trött stressad jobbigt", EmojiCategory.Smileys),
        new("🤗", "Kramande ansikte", "kram glad varm hug", EmojiCategory.Smileys),
        new("🤔", "Tänkande ansikte", "tänker funderar fråga hm think", EmojiCategory.Smileys),
        new("🫡", "Honnör", "respekt japp ok uppfattat", EmojiCategory.Smileys),
        new("🤫", "Hysch", "tyst hemlighet sch", EmojiCategory.Smileys),
        new("🤭", "Fnissar bakom handen", "fniss oops hemligt", EmojiCategory.Smileys),
        new("🫢", "Förvånad bakom handen", "oj förskräckt", EmojiCategory.Smileys),
        new("🫣", "Kikar mellan fingrarna", "nyfiken blyg kikar", EmojiCategory.Smileys),
        new("🥱", "Gäspar", "trött gäsp sömnig", EmojiCategory.Smileys),
        new("😴", "Sovande ansikte", "sover trött godnatt zzz sleep", EmojiCategory.Smileys),
        new("🤒", "Febertermometer", "sjuk feber förkyld", EmojiCategory.Smileys),
        new("🤕", "Bandage", "skadad ont krya", EmojiCategory.Smileys),
        new("🤧", "Nysande ansikte", "förkyld nyser prosit", EmojiCategory.Smileys),
        new("🫠", "Smältande ansikte", "smälter varm generad", EmojiCategory.Smileys),
        new("😶", "Utan mun", "tyst mållös", EmojiCategory.Smileys),
        new("😐", "Neutralt ansikte", "neutral jaha ok", EmojiCategory.Smileys),
        new("🙄", "Himlade ögon", "suck jaha himlar", EmojiCategory.Smileys),
        new("😬", "Grimas", "oj pinsamt nervös", EmojiCategory.Smileys),
        new("🫶", "Hjärthänder", "kärlek tack händer hjärta", EmojiCategory.Smileys),
        new("👻", "Spöke", "spöke halloween bu", EmojiCategory.Smileys),
        new("🤖", "Robot", "robot teknik ai dator", EmojiCategory.Smileys),

        // Händer & människor
        new("👍", "Tumme upp", "tumme upp bra ok gilla godkänt thumbs up", EmojiCategory.Hands),
        new("👎", "Tumme ner", "tumme ner dåligt nej ogilla", EmojiCategory.Hands),
        new("👋", "Vinkande hand", "hej hejdå vinkar wave hello bye", EmojiCategory.Hands),
        new("🤚", "Lyft handrygg", "stopp hej hand", EmojiCategory.Hands),
        new("✋", "Lyft hand", "stopp femma hand", EmojiCategory.Hands),
        new("👌", "OK-tecken", "ok perfekt toppen", EmojiCategory.Hands),
        new("🤌", "Nypande fingrar", "perfekt utsökt", EmojiCategory.Hands),
        new("🤏", "Lite grann", "lite liten pytte", EmojiCategory.Hands),
        new("✌️", "Segertecken", "fred två peace victory", EmojiCategory.Hands),
        new("🤞", "Korsade fingrar", "håller tummarna tur hoppas", EmojiCategory.Hands),
        new("🫰", "Fingerknäpp med hjärta", "kärlek knäpp", EmojiCategory.Hands),
        new("🤟", "Älskar dig-tecken", "kärlek rock", EmojiCategory.Hands),
        new("🤘", "Rocktecken", "rock musik fest", EmojiCategory.Hands),
        new("🤙", "Ring mig", "ringa telefon surfa", EmojiCategory.Hands),
        new("👈", "Pekar vänster", "vänster pekfinger", EmojiCategory.Hands),
        new("👉", "Pekar höger", "höger pekfinger", EmojiCategory.Hands),
        new("👆", "Pekar upp", "upp pekfinger", EmojiCategory.Hands),
        new("👇", "Pekar ner", "ner pekfinger", EmojiCategory.Hands),
        new("☝️", "Ett finger upp", "tips ett obs", EmojiCategory.Hands),
        new("👏", "Applåder", "applåd bra gjort klappar clap", EmojiCategory.Hands),
        new("🙌", "Uppsträckta händer", "hurra firar halleluja", EmojiCategory.Hands),
        new("👐", "Öppna händer", "kram välkommen", EmojiCategory.Hands),
        new("🤲", "Kupade händer", "ber beröm", EmojiCategory.Hands),
        new("🤝", "Handslag", "överens avtal samarbete", EmojiCategory.Hands),
        new("🙏", "Knäppta händer", "tack snälla ber please thank you", EmojiCategory.Hands),
        new("✍️", "Skrivande hand", "skriver penna anteckning", EmojiCategory.Hands),
        new("💪", "Spänd muskel", "stark styrka kämpa gym", EmojiCategory.Hands),
        new("👀", "Ögon", "tittar ser kollar spanskt", EmojiCategory.Hands),
        new("👁️", "Öga", "ser tittar öga", EmojiCategory.Hands),
        new("🧠", "Hjärna", "tänka smart idé hjärna", EmojiCategory.Hands),
        new("🫂", "Kramas", "kram tröst vänskap", EmojiCategory.Hands),
        new("🙋", "Räcker upp handen", "hej fråga jag", EmojiCategory.Hands),
        new("🤷", "Rycker på axlarna", "vet inte kanske shrug", EmojiCategory.Hands),
        new("🤦", "Slår sig för pannan", "oj nej facepalm", EmojiCategory.Hands),
        new("🚶", "Går", "promenad gå", EmojiCategory.Hands),
        new("🏃", "Springer", "löpning springa träning", EmojiCategory.Hands),
        new("💃", "Dansar", "dans fest glad", EmojiCategory.Hands),
        new("🕺", "Dansande man", "dans fest disco", EmojiCategory.Hands),

        // Hjärtan & symboler
        new("❤️", "Rött hjärta", "hjärta kärlek älskar rött heart love", EmojiCategory.Hearts),
        new("🩷", "Rosa hjärta", "hjärta rosa kärlek", EmojiCategory.Hearts),
        new("🧡", "Orange hjärta", "hjärta orange värme", EmojiCategory.Hearts),
        new("💛", "Gult hjärta", "hjärta gult vänskap", EmojiCategory.Hearts),
        new("💚", "Grönt hjärta", "hjärta grönt", EmojiCategory.Hearts),
        new("🩵", "Ljusblått hjärta", "hjärta ljusblått", EmojiCategory.Hearts),
        new("💙", "Blått hjärta", "hjärta blått", EmojiCategory.Hearts),
        new("💜", "Lila hjärta", "hjärta lila", EmojiCategory.Hearts),
        new("🤍", "Vitt hjärta", "hjärta vitt rent", EmojiCategory.Hearts),
        new("🤎", "Brunt hjärta", "hjärta brunt", EmojiCategory.Hearts),
        new("🖤", "Svart hjärta", "hjärta svart", EmojiCategory.Hearts),
        new("💔", "Brustet hjärta", "ledsen hjärta krossad", EmojiCategory.Hearts),
        new("❤️‍🩹", "Läkande hjärta", "krya omtanke stöd", EmojiCategory.Hearts),
        new("💕", "Två hjärtan", "kärlek hjärtan", EmojiCategory.Hearts),
        new("💞", "Snurrande hjärtan", "kärlek hjärtan", EmojiCategory.Hearts),
        new("💓", "Slående hjärta", "hjärta puls kärlek", EmojiCategory.Hearts),
        new("💗", "Växande hjärta", "hjärta kärlek", EmojiCategory.Hearts),
        new("💖", "Gnistrande hjärta", "hjärta glittrar kärlek", EmojiCategory.Hearts),
        new("💘", "Hjärta med pil", "kärlek amor", EmojiCategory.Hearts),
        new("💝", "Hjärta med rosett", "present kärlek", EmojiCategory.Hearts),
        new("✨", "Gnistor", "stjärnor magi ny fint sparkles", EmojiCategory.Hearts),
        new("⭐", "Stjärna", "stjärna favorit topp", EmojiCategory.Hearts),
        new("🌟", "Lysande stjärna", "stjärna glänser bra", EmojiCategory.Hearts),
        new("💫", "Stjärnfall", "yrsel magi stjärna", EmojiCategory.Hearts),
        new("🔥", "Eld", "eld het grymt bra fire", EmojiCategory.Hearts),
        new("💯", "Hundra poäng", "100 perfekt bäst", EmojiCategory.Hearts),
        new("💥", "Smäll", "boom pang krasch", EmojiCategory.Hearts),
        new("💦", "Vattendroppar", "svett vatten", EmojiCategory.Hearts),
        new("💤", "Sömn", "zzz sover trött", EmojiCategory.Hearts),
        new("💬", "Pratbubbla", "meddelande chatt kommentar text", EmojiCategory.Hearts),
        new("💭", "Tankebubbla", "tanke dröm idé", EmojiCategory.Hearts),
        new("💡", "Glödlampa", "idé tips smart lösning", EmojiCategory.Hearts),
        new("✅", "Grön bock", "klar bock ok rätt check", EmojiCategory.Hearts),
        new("❌", "Rött kryss", "fel nej stäng avbryt", EmojiCategory.Hearts),
        new("❓", "Frågetecken", "fråga undrar", EmojiCategory.Hearts),
        new("❗", "Utropstecken", "viktigt obs varning", EmojiCategory.Hearts),
        new("⚠️", "Varning", "varning obs försiktig", EmojiCategory.Hearts),
        new("ℹ️", "Information", "info hjälp", EmojiCategory.Hearts),
        new("➕", "Plus", "plus lägg till mer", EmojiCategory.Hearts),
        new("➖", "Minus", "minus ta bort", EmojiCategory.Hearts),
        new("➡️", "Pil höger", "höger nästa pil", EmojiCategory.Hearts),
        new("⬅️", "Pil vänster", "vänster tillbaka pil", EmojiCategory.Hearts),
        new("⬆️", "Pil upp", "upp pil", EmojiCategory.Hearts),
        new("⬇️", "Pil ner", "ner pil", EmojiCategory.Hearts),
        new("🔔", "Klocka", "notis påminnelse ringklocka", EmojiCategory.Hearts),
        new("🎵", "Musiknot", "musik låt sång", EmojiCategory.Hearts),
        new("🎶", "Musiknoter", "musik melodi sång", EmojiCategory.Hearts),

        // Djur & natur
        new("☀️", "Sol", "sol soligt väder sommar varmt sun", EmojiCategory.Nature),
        new("🌤️", "Sol bakom litet moln", "halvklart väder", EmojiCategory.Nature),
        new("⛅", "Sol bakom moln", "molnigt väder", EmojiCategory.Nature),
        new("☁️", "Moln", "moln väder grått", EmojiCategory.Nature),
        new("🌧️", "Regnmoln", "regn väder", EmojiCategory.Nature),
        new("⛈️", "Åska och regn", "åska blixt oväder", EmojiCategory.Nature),
        new("⚡", "Blixt", "blixt snabb energi ström", EmojiCategory.Nature),
        new("❄️", "Snöflinga", "snö vinter kallt jul", EmojiCategory.Nature),
        new("☃️", "Snögubbe", "snö vinter jul", EmojiCategory.Nature),
        new("🌈", "Regnbåge", "regnbåge färger vackert", EmojiCategory.Nature),
        new("🌙", "Halvmåne", "måne natt kväll godnatt", EmojiCategory.Nature),
        new("🌍", "Jordglob", "världen jorden miljö", EmojiCategory.Nature),
        new("🌊", "Våg", "hav vatten strand", EmojiCategory.Nature),
        new("🌸", "Körsbärsblomma", "blomma vår rosa", EmojiCategory.Nature),
        new("🌹", "Ros", "blomma ros kärlek", EmojiCategory.Nature),
        new("🌻", "Solros", "blomma sol sommar", EmojiCategory.Nature),
        new("🌷", "Tulpan", "blomma vår", EmojiCategory.Nature),
        new("🌼", "Blomma", "blomma vår sommar", EmojiCategory.Nature),
        new("💐", "Blombukett", "bukett grattis tack blommor", EmojiCategory.Nature),
        new("🌿", "Örtkvist", "blad växt grön natur", EmojiCategory.Nature),
        new("🍀", "Fyrklöver", "tur klöver lycka", EmojiCategory.Nature),
        new("🍁", "Lönnlöv", "höst löv", EmojiCategory.Nature),
        new("🍂", "Fallna löv", "höst löv", EmojiCategory.Nature),
        new("🌲", "Barrträd", "gran skog natur", EmojiCategory.Nature),
        new("🌳", "Lövträd", "träd skog park", EmojiCategory.Nature),
        new("🐶", "Hund", "hund valp vovve djur dog", EmojiCategory.Nature),
        new("🐱", "Katt", "katt missa djur cat", EmojiCategory.Nature),
        new("🐭", "Mus", "mus djur", EmojiCategory.Nature),
        new("🐰", "Kanin", "kanin påsk söt", EmojiCategory.Nature),
        new("🦊", "Räv", "räv skog djur", EmojiCategory.Nature),
        new("🐻", "Björn", "björn nalle djur", EmojiCategory.Nature),
        new("🐼", "Panda", "panda björn djur", EmojiCategory.Nature),
        new("🐴", "Häst", "häst djur", EmojiCategory.Nature),
        new("🐮", "Ko", "ko djur", EmojiCategory.Nature),
        new("🐷", "Gris", "gris djur", EmojiCategory.Nature),
        new("🐸", "Groda", "groda djur", EmojiCategory.Nature),
        new("🐦", "Fågel", "fågel kvittrar", EmojiCategory.Nature),
        new("🦆", "And", "anka fågel", EmojiCategory.Nature),
        new("🦉", "Uggla", "uggla natt klok", EmojiCategory.Nature),
        new("🐝", "Bi", "bi honung sommar", EmojiCategory.Nature),
        new("🦋", "Fjäril", "fjäril sommar blomma", EmojiCategory.Nature),
        new("🐞", "Nyckelpiga", "nyckelpiga tur sommar", EmojiCategory.Nature),
        new("🐟", "Fisk", "fisk hav", EmojiCategory.Nature),
        new("🐾", "Tassavtryck", "tass hund katt djur", EmojiCategory.Nature),

        // Mat & dryck
        new("☕", "Kaffe", "kaffe fika varm dryck kopp coffee", EmojiCategory.Food),
        new("🍵", "Tekopp", "te grönt te varmt", EmojiCategory.Food),
        new("🧃", "Juicepaket", "juice dricka", EmojiCategory.Food),
        new("🥛", "Mjölkglas", "mjölk dryck", EmojiCategory.Food),
        new("🍺", "Öl", "öl dryck pub", EmojiCategory.Food),
        new("🍷", "Vinglas", "vin middag fest", EmojiCategory.Food),
        new("🥂", "Skål", "skål champagne fest fira", EmojiCategory.Food),
        new("🥐", "Croissant", "frukost bröd fika", EmojiCategory.Food),
        new("🥖", "Baguette", "bröd mat", EmojiCategory.Food),
        new("🥨", "Kringla", "bröd fika", EmojiCategory.Food),
        new("🧀", "Ost", "ost macka", EmojiCategory.Food),
        new("🍳", "Stekt ägg", "ägg frukost", EmojiCategory.Food),
        new("🥞", "Pannkakor", "pannkaka frukost", EmojiCategory.Food),
        new("🧇", "Våffla", "våffla fika", EmojiCategory.Food),
        new("🥓", "Bacon", "frukost", EmojiCategory.Food),
        new("🍔", "Hamburgare", "burgare mat lunch", EmojiCategory.Food),
        new("🍟", "Pommes frites", "pommes snabbmat", EmojiCategory.Food),
        new("🍕", "Pizza", "pizza middag mat", EmojiCategory.Food),
        new("🌭", "Varmkorv", "korv lunch", EmojiCategory.Food),
        new("🥪", "Smörgås", "macka lunch fika", EmojiCategory.Food),
        new("🌮", "Taco", "tacos fredag mat", EmojiCategory.Food),
        new("🍝", "Pasta", "spaghetti pasta middag", EmojiCategory.Food),
        new("🍜", "Nudlar", "ramen soppa lunch", EmojiCategory.Food),
        new("🍲", "Gryta", "soppa gryta varm mat", EmojiCategory.Food),
        new("🥗", "Sallad", "sallad grönsaker lunch", EmojiCategory.Food),
        new("🍣", "Sushi", "sushi mat", EmojiCategory.Food),
        new("🍎", "Rött äpple", "äpple frukt", EmojiCategory.Food),
        new("🍏", "Grönt äpple", "äpple frukt", EmojiCategory.Food),
        new("🍊", "Apelsin", "apelsin mandarin frukt", EmojiCategory.Food),
        new("🍋", "Citron", "citron sur", EmojiCategory.Food),
        new("🍌", "Banan", "banan frukt", EmojiCategory.Food),
        new("🍉", "Vattenmelon", "melon sommar frukt", EmojiCategory.Food),
        new("🍇", "Vindruvor", "druvor frukt", EmojiCategory.Food),
        new("🍓", "Jordgubbe", "jordgubbe bär sommar", EmojiCategory.Food),
        new("🫐", "Blåbär", "blåbär bär skog", EmojiCategory.Food),
        new("🍒", "Körsbär", "körsbär bär", EmojiCategory.Food),
        new("🥑", "Avokado", "avokado mat", EmojiCategory.Food),
        new("🥕", "Morot", "morot grönsak", EmojiCategory.Food),
        new("🍦", "Mjukglass", "glass sommar efterrätt", EmojiCategory.Food),
        new("🍰", "Tårtbit", "tårta fika kalas", EmojiCategory.Food),
        new("🎂", "Födelsedagstårta", "tårta födelsedag grattis kalas", EmojiCategory.Food),
        new("🧁", "Cupcake", "muffins fika kaka", EmojiCategory.Food),
        new("🍪", "Kaka", "kex kaka fika", EmojiCategory.Food),
        new("🍫", "Choklad", "choklad godis fika", EmojiCategory.Food),
        new("🍿", "Popcorn", "bio film snacks", EmojiCategory.Food),

        // Aktiviteter, resor & föremål
        new("🎉", "Konfettismällare", "fest firar grattis kalas nyår", EmojiCategory.Everyday),
        new("🎊", "Konfettiboll", "fest firar", EmojiCategory.Everyday),
        new("🎈", "Ballong", "kalas fest födelsedag", EmojiCategory.Everyday),
        new("🎁", "Present", "paket gåva jul födelsedag", EmojiCategory.Everyday),
        new("🎄", "Julgran", "jul vinter gran", EmojiCategory.Everyday),
        new("🏆", "Pokal", "vinst bäst pris guld", EmojiCategory.Everyday),
        new("🥇", "Guldmedalj", "första plats vinst", EmojiCategory.Everyday),
        new("⚽", "Fotboll", "fotboll sport match", EmojiCategory.Everyday),
        new("🏀", "Basketboll", "basket sport", EmojiCategory.Everyday),
        new("🎾", "Tennisboll", "tennis padel sport", EmojiCategory.Everyday),
        new("🎮", "Spelkontroll", "tv-spel spel gaming", EmojiCategory.Everyday),
        new("🎬", "Filmklappa", "film bio serie", EmojiCategory.Everyday),
        new("🎨", "Färgpalett", "måla konst rita", EmojiCategory.Everyday),
        new("📷", "Kamera", "foto bild ta kort", EmojiCategory.Everyday),
        new("📱", "Mobiltelefon", "telefon mobil samtal sms", EmojiCategory.Everyday),
        new("💻", "Bärbar dator", "dator jobb skriva", EmojiCategory.Everyday),
        new("⌨️", "Tangentbord", "tangentbord skriva", EmojiCategory.Everyday),
        new("📧", "E-post", "mejl brev mail", EmojiCategory.Everyday),
        new("📅", "Kalender", "datum möte boka", EmojiCategory.Everyday),
        new("⏰", "Väckarklocka", "tid larm morgon", EmojiCategory.Everyday),
        new("🕒", "Klocka", "tid klockan", EmojiCategory.Everyday),
        new("📝", "Anteckning", "skriva lista anteckna", EmojiCategory.Everyday),
        new("📚", "Böcker", "bok läsa skola studier", EmojiCategory.Everyday),
        new("🔑", "Nyckel", "nyckel lås kod", EmojiCategory.Everyday),
        new("🔒", "Hänglås", "lås säkerhet privat", EmojiCategory.Everyday),
        new("🏡", "Hus med trädgård", "hem hus villa", EmojiCategory.Everyday),
        new("🚗", "Bil", "bil kör resa trafik", EmojiCategory.Everyday),
        new("🚌", "Buss", "buss resa kollektivtrafik", EmojiCategory.Everyday),
        new("🚆", "Tåg", "tåg resa pendla", EmojiCategory.Everyday),
        new("🚲", "Cykel", "cykel cykla träning", EmojiCategory.Everyday),
        new("✈️", "Flygplan", "flyg resa semester", EmojiCategory.Everyday),
        new("🚀", "Raket", "raket snabbt start", EmojiCategory.Everyday),
        new("🧳", "Resväska", "semester resa packa", EmojiCategory.Everyday),
        new("🇸🇪", "Sverige", "svenska flagga sverige", EmojiCategory.Everyday),
        new("🇳🇴", "Norge", "norska flagga norge", EmojiCategory.Everyday),
        new("🇩🇰", "Danmark", "danska flagga danmark", EmojiCategory.Everyday),
        new("🇫🇮", "Finland", "finska flagga finland", EmojiCategory.Everyday),
        new("🇬🇧", "Storbritannien", "engelska flagga uk", EmojiCategory.Everyday),
        new("🇺🇸", "USA", "amerikanska flagga usa", EmojiCategory.Everyday),
        new("🇪🇺", "EU", "europa flagga eu", EmojiCategory.Everyday)
    };

    public static string NormalizeSymbol(string symbol)
    {
        if (string.IsNullOrWhiteSpace(symbol)) return DefaultButtonEmoji;
        foreach (char c in symbol)
            if (char.IsControl(c)) return DefaultButtonEmoji;
        string trimmed = symbol.Trim();
        if (trimmed.Length == 0 || trimmed.Length > 16) return DefaultButtonEmoji;
        return trimmed;
    }

    public static string[] NormalizeRecent(string[] recent, int limit = MaxRecentEmojis)
    {
        if (recent == null || recent.Length == 0) return null;
        var unique = new List<string>(Math.Min(recent.Length, limit));
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string item in recent)
        {
            if (string.IsNullOrWhiteSpace(item)) continue;
            bool hasControl = false;
            foreach (char c in item)
            {
                if (char.IsControl(c)) { hasControl = true; break; }
            }
            if (hasControl) continue;
            string trimmed = item.Trim();
            if (trimmed.Length == 0 || trimmed.Length > 16 || !seen.Add(trimmed)) continue;
            unique.Add(trimmed);
            if (unique.Count == limit) break;
        }
        return unique.Count == 0 ? null : unique.ToArray();
    }

    public static string[] RecordRecent(string[] current, string symbol)
    {
        string normalized = NormalizeSymbol(symbol);
        var updated = new List<string>(MaxRecentEmojis) { normalized };
        if (current != null)
        {
            foreach (string item in current)
            {
                if (updated.Count >= MaxRecentEmojis) break;
                if (!string.IsNullOrWhiteSpace(item) && !string.Equals(item.Trim(), normalized, StringComparison.Ordinal))
                    updated.Add(item.Trim());
            }
        }
        return NormalizeRecent(updated.ToArray());
    }

    public static EmojiEntry FindOrFallback(string symbol)
    {
        string normalized = NormalizeSymbol(symbol);
        return All.FirstOrDefault(e => string.Equals(e.Symbol, normalized, StringComparison.Ordinal))
            ?? new EmojiEntry(normalized, "Vald emoji", "", EmojiCategory.Smileys);
    }

    public static string[] NormalizeFavorites(string[] symbols) => NormalizeRecent(symbols, All.Length);

    public static EmojiEntry[] Filter(EmojiCategory category, string query, IReadOnlyList<string> recent,
        IReadOnlyList<string> favorites = null)
    {
        if (category == EmojiCategory.Favorites) { category = EmojiCategory.Recent; recent = favorites; }
        string trimmed = (query ?? "").Trim();
        if (trimmed.Length > 0)
        {
            string[] terms = trimmed.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            IEnumerable<EmojiEntry> source = category == EmojiCategory.Recent
                ? RecentEntries(recent)
                : category == EmojiCategory.All
                    ? All
                    : All.Where(e => e.Category == category);

            return source
                .Select(entry => (Entry: entry, Rank: MatchRank(entry, terms)))
                .Where(item => item.Rank > 0)
                .OrderBy(item => item.Rank)
                .Select(item => item.Entry)
                .ToArray();
        }

        if (category == EmojiCategory.Recent) return RecentEntries(recent);
        if (category == EmojiCategory.All) return All;
        return All.Where(e => e.Category == category).ToArray();
    }

    static EmojiEntry[] RecentEntries(IReadOnlyList<string> recent)
    {
        if (recent == null || recent.Count == 0) return Array.Empty<EmojiEntry>();
        var result = new List<EmojiEntry>(recent.Count);
        foreach (string symbol in recent)
        {
            if (string.IsNullOrWhiteSpace(symbol)) continue;
            result.Add(FindOrFallback(symbol));
        }
        return result.ToArray();
    }

    static int MatchRank(EmojiEntry entry, string[] terms)
    {
        int best = 3;
        foreach (string term in terms)
        {
            if (string.Equals(entry.Symbol, term, StringComparison.Ordinal)) { best = Math.Min(best, 1); continue; }
            if (entry.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase)) { best = Math.Min(best, 1); continue; }
            if (entry.Keywords.Contains(term, StringComparison.CurrentCultureIgnoreCase)) { best = Math.Min(best, 2); continue; }
            return 0;
        }
        return best;
    }
}

static class EmojiPickerPlacement
{
    public static Native.RECT PlaceBeside(Native.RECT keyboardBounds, Native.RECT workArea, int pickerWidth, int pickerHeight, int gapPx)
    {
        int workWidth = Math.Max(1, workArea.Right - workArea.Left);
        int workHeight = Math.Max(1, workArea.Bottom - workArea.Top);
        int width = Math.Min(Math.Max(1, pickerWidth), workWidth);
        int height = Math.Min(Math.Max(1, pickerHeight), workHeight);

        int spaceLeft = keyboardBounds.Left - workArea.Left - gapPx;
        int spaceRight = workArea.Right - keyboardBounds.Right - gapPx;
        int x = spaceRight >= spaceLeft
            ? keyboardBounds.Right + gapPx
            : keyboardBounds.Left - gapPx - width;
        x = Math.Clamp(x, workArea.Left, workArea.Right - width);

        int topMargin = keyboardBounds.Top - workArea.Top;
        int bottomMargin = workArea.Bottom - keyboardBounds.Bottom;
        int y = topMargin <= bottomMargin
            ? keyboardBounds.Top
            : keyboardBounds.Bottom - height;
        y = Math.Clamp(y, workArea.Top, workArea.Bottom - height);

        return new Native.RECT { Left = x, Top = y, Right = x + width, Bottom = y + height };
    }
}
