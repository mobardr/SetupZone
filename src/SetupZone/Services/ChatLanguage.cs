using System.Text.RegularExpressions;

namespace SetupZone.Services;

// Map shopping vocabulary locally. Unknown requirements stay in the query and cannot silently disappear.
public static class ChatLanguage
{
    public static string Detect(string text) => Regex.IsMatch(text, @"[\u0621-\u064a]") ? "ar"
        : Regex.IsMatch(text, @"[א-ת]") ? "he" : "en";

    // The same English constraint parser and database checks serve all three languages.
    private static readonly (string Pattern, string English)[] Phrases =
    [
        ("لوح(?:ة|ات) (?:ال)?مفاتيح|لوحه مفاتيح", "keyboard"),
        ("فأرة (?:ال)?حاسوب|فارة (?:ال)?حاسوب", "mouse"),
        ("سماعات (?:ال)?رأس|سماعات (?:ال)?راس|אוזניות ראש", "headset"),
        ("مكبرات (?:ال)?صوت", "speaker"),
        ("معدل (?:ال)?تحديث|تردد (?:ال)?شاشة|קצב (?:ה)?רענון|תדר רענון", "refresh rate"),
        ("زمن (?:ال)?استجاب[هة]|وقت (?:ال)?استجاب[هة]|זמן תגובה", "response time"),
        ("عمر (?:ال)?بطاري[هة]|חיי סוללה", "battery life"),
        ("(?:الغاء|إلغاء|عزل) (?:ال)?ضوضاء|סינון רעשים|ביטול רעשים", "noise cancellation"),
        ("لاسلكي[هة]?|لا سلكي[هة]?|אל[ -]?חוטי(?:ת|ים|ות)?", "wireless"),
        ("مقارن[ةه] بين|قارن (?:لي )?بين|השוו?ה בין|השוואה בין|מה ההבדל בין|ما الفرق بين", "compare"),
        ("من حيث|من ناحية|بالنسبة إلى|بالنسبة ل|מבחינת|מבחינה של|בהשוואה ל", "about"),
        ("السطوع|الاضاءة|السطوع الأقصى|בהירות", "brightness"),
        ("نسبة التباين|יחס ניגודיות", "contrast ratio"),
        ("زاوية الرؤية|זווית צפייה", "viewing angle"),
        ("(?:خاصية|ميزة|دعم|هل يدعم|هل تدعم|האם תומך|תמיכה)", "support"),
        ("(?:بناء على|حسب) مشترياتي(?: السابقة)?|לפי (?:ה)?רכישות (?:ה)?קודמות שלי|לפי הרכישות שלי", "based on my purchases"),
        ("(?:اضف|أضف) (?:منه|منها) (?:قطعتين|اثنتين|اثنين)|הוסף שתיים ממנו", "add two of it"),
        ("(?:لل?|إلى |الى |في )(?:ال)?سل[هة](?: التسوق| المشتريات)?|לעגל(?:ה|ת הקניות)|לסל(?: הקניות)?", "to cart"),
        ("השני|השנייה", "second"),
        ("الاثنين|كلا المنتجين|שני המוצרים|שניהם", "them"),
        ("ما هو سعر|ما هي تكلفة|מה המחיר של", "price"),
        ("هل (?:يوجد|هناك)|هل عندكم", ""),
        ("اعطني|أعطني|هل تستطيع|תן לי|הראה לי|אני צריך|אני צריכה", "find"),
        ("(?:ما )?(?:ال)?فرق بين|ما الاختلاف بين", "compare"),
        ("(?:ال)?منتج (?:ال)?أول|(?:ال)?خيار (?:ال)?أول|המוצר הראשון", "first"),
        ("(?:ال)?منتج (?:ال)?ثاني|(?:ال)?خيار (?:ال)?ثاني|המוצר השני", "second"),
        ("(?:في (?:ال)?مخزون|במלאי)", "in stock"),
        ("(?:كم )?(?:سعره|سعرها|ثمنها|ثمنه)|מה מחירו|מה מחירה|כמה (?:הוא|היא|זה) עולה", "price of it"),
        ("(?:هل )?(?:هو|هي) متوفر[هة]?|(?:האם )?(?:הוא|היא|זה) (?:זמין|זמינה|קיים|קיימת)", "is it available"),
        ("[اأ]يهما [أا]فضل|ما [اأ]فضلهما|מה עדיף|איזה מהם עדיף|איזה מהם טוב יותר|מי טוב יותר", "which is better"),
        ("(?:هل )?يوجد (?:شيء )?أرخص|(?:יש )?משהו זול יותר", "cheaper"),
        ("ب?[أا]قل من|تحت|دون|פחות מ|מתחת ל|מתחת|עד פחות מ", "under"),
        ("(?:ب)?أكثر من|اكثر من|מעל|יותר מ", "over"),
        ("على الأقل|على الاقل|לפחות", "at least"),
        ("(?:لا )?(?:يتجاوز|تتجاوز|يزيد عن)|بحد أقصى|حتى|לכל היותר|לא יותר מ", "up to"),
        ("(?:ب)?ميزاني(?:تي|ة|ه)(?: قدرها)?|בתקציב(?: של)?|התקציב שלי", "budget"),
        ("أقل سعر|الأقل سعرا|הכי זול|הכי זולה", "cheapest"),
        ("ماذا تقترح|بماذا تنصحني|تنصحني بها|شو بتنصحني|מה אתה ממליץ", "recommend"),
        ("(?:جهاز )?ماوسات|עכברי", "mouse"),
        ("מקלדות גיימינג|كيبوردات ألعاب", "gaming keyboard"),
        ("(?:أريد|اريد) إضافة", "add"),
        ("(?:ب)?سعر (?:بين|من)|בטווח(?: של)?|בין", "between"),
        ("(?:عرض|عليه|عليها) خصم|(?:في )?التخفيضات|במבצע|בהנחה", "discounted"),
        ("(?:من فضلك|لو سمحت|ابحث لي عن|أبحث عن|ابحث عن|أريد أن|اريد ان|هل يمكنك|מה עם|תוכל להמליץ|אני מחפש|אני מחפשת)", ""),
        ("(?:ماذا عن|מה לגבי)", "what about"),
        ("(?:ش[ي]?كل|شيقل|שקלים|שקל|ש[\"״]?ח)", "ils")
    ];

    private const string Vocabulary = """
        monitor شاشة شاشه شاشات מסך מסכי מסכים
        keyboard كيبورد كيبوردات מקלדת מקלדות
        mouse فأرة فأره فارة فاره ماوس فئران עכבר עכברים
        headset سماعه سماعة سماعات אוזניה אוזניות
        audio صوتيات אודיו
        speaker مكبر רמקול רמקולים
        microphone ميكروفون مايك מיקרופון מיקרופונים
        chair كرسي كراسي כיסא כסא כיסאות כסאות
        gaming العاب ألعاب لعب جيمينج גיימינג משחקים משחק
        office مكتب مكتبي مكتبية عمل משרד משרדי משרדית עבודה
        programming برمجة برمجه مبرمجين תכנות מתכנתים
        accessories اكسسوارات إكسسوارات اكسسوار ملحقات مستلزمات אביזרים אביזרי ציוד
        setup تجهيزات اعداد إعداد סטאפ
        bundle حزمة تجميعة باقة חבילה
        together معا سويا ביחד יחד
        total إجمالي اجمالي כולל
        bluetooth بلوتوث בלוטות
        wired سلكية سلكي חוטית חוטי
        mechanical ميكانيكي ميكانيكية ميكانيكيه מכנית מכני
        curved منحنية منحني קעור מעוקל
        black أسود اسود سوداء שחור שחורה
        white أبيض ابيض بيضاء לבן לבנה
        light خفيف خفيفة קל קלה
        resolution دقة بدقة רזולוציה ברזולוציה
        hz هرتز הרץ
        inch بوصة بوصات انش إنش אינץ
        weight وزن משקל
        battery بطارية סוללה
        price سعر اسعار أسعار تكلفة מחיר מחירים עולה
        stock مخزون مخزونه مخزونها מלאי
        available متوفر متوفرة متوفره متاحة متاح متوفرين זמין זמינה זמינים זמינות קיים קיימת
        discounted مخفض مخفضة خصم خصومات تخفيضات عروض מבצע מבצעים הנחה הנחות
        cheapest الأرخص الارخص הזול הזולה
        cheaper أرخص ارخص זול זולה
        compare قارن مقارنة قارنه השווה השוה השוואה
        vs مقابل לעומת מול
        best أفضل افضل
        better עדיף
        and و וגם
        or او أو או
        between بين
        to إلى الى حتى עד
        with مع ذات ذو כולל
        without بدون بلا ללא בלי
        add أضف اضف ضيف أضيف اضيف הוסף תוסיף הוסיפי הוסיפו
        one واحدة واحد אחד אחת
        two اثنين اثنتين قطعتين نسختين حبتين שני שתי שניים שתיים
        three ثلاث ثلاثة שלושה שלוש
        four اربع أربع أربعة ארבע ארבעה
        five خمس خمسة חמש חמישה
        units قطع وحدات יחידות
        of من מתוך של
        first أول الأول الاول الأولى الاولى ראשון ראשונה
        second الثاني الثانية שניים ثاني שניה שנייה שני
        third الثالث الثالثة שלישי שלישית
        last الأخير الاخيرة אחרון אחרונה
        it هو هي إياها اياه منه منها هذا هذه אותו אותה הוא היא זה זאת ממנו ממנה
        both كلاهما كليهما بينهما الاثنين שניהם שתיהן ביניהם
        them بينهم هم אותם אותן
        details تفاصيل مواصفات مواصفاته مواصفاتها מפרט פרטים
        recommend اقترح رشح تنصحني بتنصحني توصيات أوصي ترشح تنصح תמליץ המלץ המלצות מומלץ
        find ابحث اعرض ارني أرني وريني بدي اريد أريد محتاج מצא תמצא הראה תראה רוצה מחפש מחפשת
        products منتجات أجهزة منتج מוצר מוצרים
        in في
        for ل لاجل لأجل עבור בשביל
        please لي هل يا ما اي أي كم ليش لماذا عن فقط ممكن فضلك عندك لديك לי האם מה כמה בבקשה רק יש אני את על יותר למה
        """;

    private static readonly Dictionary<string, string> Words = Vocabulary.Split('\n')
        .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        .SelectMany(row => row.Skip(1).Select(word => (word, value: row[0])))
        .DistinctBy(pair => pair.word).ToDictionary(pair => pair.word, pair => pair.value);

    public static string Normalize(string input)
    {
        if (Detect(input) == "en") return input;
        var text = Regex.Replace(input, @"[\u064b-\u065f\u0640\u0591-\u05c7]", "");
        text = Regex.Replace(text, "[٠-٩۰-۹]", m => char.GetNumericValue(m.Value[0]).ToString());
        text = Regex.Replace(text, @"[،؛؟׳']", " ").Replace('٫', '.').Replace('٬', ',');
        text = Regex.Replace(text, @"([א-תء-ي])[- ]?(?=[\da-zA-Z])", "$1 ");
        text = Regex.Replace(text, @"(?<=[\da-zA-Z])(?=[א-תء-ي])", " ");
        text = Regex.Replace(text, @"\s+", " ");
        foreach (var (pattern, english) in Phrases)
            text = Regex.Replace(text, @"(?<![א-תء-ي])(?:" + pattern + @")(?![א-תء-ي])", " " + english + " ");
        text = Regex.Replace(text, @"[א-תء-ي]+", m =>
        {
            var word = m.Value;
            if (Words.TryGetValue(word, out var value)) return value;
            foreach (var prefix in new[] { "وال", "لل", "ال", "بال", "וה", "ו", "و", "ל", "ב", "ה", "ل", "ب" })
                if (word.StartsWith(prefix, StringComparison.Ordinal) && Words.TryGetValue(word[prefix.Length..], out value))
                    return (prefix.StartsWith('و') || prefix.StartsWith('ו') ? "and " : "") + value;
            return word switch { "ו" => "and", "ב" or "מ" or "ה" or "ب" => "", _ => word };
        });
        text = Regex.Replace(text, @"\s+", " ").Trim();
        text = Regex.Replace(text, @"\bbetween (\d+) (?:and|to) (\d+)\b", "$1 to $2");
        text = Regex.Replace(text, @"\b(?:budget|price) (under|over|up to|between)\b", "$1");
        text = Regex.Replace(text, @"\bcompare both\b", "compare them");
        return Regex.Replace(Regex.Replace(text, @"\bplease\b", ""), @"\s+", " ").Trim();
    }
}
