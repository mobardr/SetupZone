using System.Globalization;

namespace SetupZone.Services;

// Translate explanations, keeping product names, technical values and currency from the verified answer.
public static class ChatReplies
{
    public static ChatAnswer Localize(ChatAnswer answer, string language)
    {
        if (language == "en") return answer;
        string Say(string ar, string he) => language == "ar" ? ar : he;
        var message = answer.Message;
        var products = answer.Products.Select(p => p with
        {
            Reason = p.Highlight is string feature
                ? Say("ميزة تناسب طلبك", "תכונה שמתאימה לבקשה שלך") + " — \u2066" + feature + "\u2069"
                : Say("رمز المنتج", "מק״ט") + " — " + p.Sku
        }).ToArray();
        if (products.Length == 0)
        {
            if (message.Contains("specification"))
                message = Say("هذه المواصفة غير مذكورة في بيانات المنتج.", "הנתון הזה אינו מופיע במפרט המוצר.");
            else if (message.Contains("identify two"))
                message = Say("حدّد منتجين مختلفين بالاسم أو الرمز للمقارنة.", "יש לציין שני מוצרים שונים לפי שם או מק״ט להשוואה.");
            else
                message = Say("لم أجد منتجات تطابق جميع الشروط. جرّب تعديل الميزانية أو المواصفات.",
                    "לא מצאתי מוצרים שעומדים בכל התנאים. אפשר לשנות את התקציב או את הדרישות.");
        }
        else if (answer.Quantity.HasValue)
            message = Say("راجع الكمية والسعر قبل تأكيد الإضافة إلى السلة.", "יש לבדוק את הכמות והמחיר לפני אישור ההוספה לסל.");
        else if (answer.Comparison)
        {
            var a = products[0];
            var b = products[1];
            var cheaper = a.Price < b.Price ? a : b;
            var gap = Money(Math.Abs(a.Price - b.Price));
            message = a.Price == b.Price ? Say("السعر متساوٍ.", "המחיר זהה.") :
                Say($"{cheaper.Name} أقل سعرًا بفارق {gap}.", $"{cheaper.Name} זול יותר ב־{gap}.");
            var pick = products.SingleOrDefault(p => p.Id == answer.RecommendedId);
            var diff = answer.Rows!.FirstOrDefault(r => r.Label == "Refresh rate" && r.Left != r.Right && Known(r))
                ?? answer.Rows!.FirstOrDefault(r => r.Left != r.Right && Known(r));
            if (pick != null)
            {
                var other = pick == a ? b : a;
                var trait = pick.Specifications.Except(other.Specifications).FirstOrDefault();
                var reason = other.Stock == 0 ? Say("لأنه المتوفر حاليًا", "כי הוא היחיד שזמין כעת")
                    : diff?.Label == "Refresh rate" && answer.Message.Contains("smoother")
                    ? Say("لأن معدل التحديث الأعلى يساعد على سلاسة اللعب", "כי קצב הרענון הגבוה יותר עוזר לתנועה חלקה במשחקים")
                    : trait == null ? "" : Say($"ومن ميزاته {trait}", $"בין התכונות שלו {trait}");
                message += Say($" أنصح باختيار {pick.Name} {reason}.", $" כדאי לבחור ב־{pick.Name} {reason}.");
            }
            if (diff != null) message += $" {a.Name} — {diff.Left} / {b.Name} — {diff.Right}.";
            if (answer.Rows!.Any(r => !Known(r)))
                message += Say(" بعض المواصفات غير مذكورة.", " חלק מהנתונים לא צוינו.");
        }
        else if (message.Contains("in total"))
            message = Say("مجموع المنتجات معًا", "סה״כ לכל המוצרים יחד") + " — " + Money(products.Sum(p => p.Price));
        else if (products.Length == 1)
        {
            var p = products[0];
            var availability = p.Stock > 0 ? Say($"المتوفر {p.Stock}", $"במלאי {p.Stock}") :
                Say("نفد المخزون", "אזל מהמלאי");
            message = $"{p.Name} — {Money(p.Price)}. {availability}.";
        }
        else
            message = Say("هذه خيارات منفصلة ومتوفرة تناسب طلبك.", "אלו אפשרויות נפרדות במלאי שמתאימות לבקשה שלך.");
        if (answer.Message.Contains("previous purchases"))
            message += Say(" راعيت مشترياتك السابقة.", " התחשבתי ברכישות הקודמות שלך.");
        return answer with { Language = language, Message = message, Products = products };
    }

    private static bool Known(ComparisonRow row) => row.Left != "Not specified" && row.Right != "Not specified";
    private static string Money(decimal price) => "₪" + price.ToString("#,##0.##", CultureInfo.InvariantCulture);

    public static string Error(string language, int status, string message)
    {
        if (language == "en") return message;
        bool ar = language == "ar";
        if (status == 401) return ar ? "سجّل الدخول بحساب عميل للإضافة إلى السلة." : "יש להתחבר כלקוח להוספה לסל.";
        if (status == 429) return ar ? "أسئلة كثيرة. حاول بعد دقيقة." : "יותר מדי שאלות. נסו שוב בעוד דקה.";
        if (status >= 500) return ar ? "المساعد غير متاح مؤقتًا. يمكنك متابعة التسوق." : "העוזר אינו זמין כרגע. אפשר להמשיך בקניות.";
        if (message.Contains("price")) return ar ? "تغير المنتج أو السعر. اطلب عرضًا جديدًا." : "המוצר או המחיר השתנו. בקשו הצעה חדשה.";
        if (status == 409) return ar ? "الكمية غير متوفرة مع ما في سلتك. راجع المخزون." : "הכמות אינה זמינה יחד עם הפריטים בסל. בדקו את המלאי.";
        if (message.Contains("quantity")) return ar ? "أدخل عددًا صحيحًا موجبًا." : "יש לבחור כמות שלמה וחיובית.";
        if (message.Contains("ILS")) return ar ? "أدخل ميزانيتك بالشيكل." : "יש לציין תקציב בשקלים.";
        return ar ? "أعد صياغة الطلب باسم المنتج أو رمزه دون بيانات شخصية." : "נסחו שוב את הבקשה עם שם המוצר או מק״ט וללא פרטים אישיים.";
    }
}
