# تقرير الأيقونات والفوتر والرجوع والتسجيل

## النتيجة

- السكوير: SVG لجلسة تضم طالبين ومقعد/طاولة، تركوازي على كحلي، بدل الشجرة. لا تغيير للصورة أو الاسم أو الموقع أو المسارات.
- العلوم المساندة: دورق مختبر مع رمز علمي صغير. الهندسة: فرجار هندسي مع ترس. يتم اختيار الرموز مركزيًا، وتظهر في عنوان البطاقة والخريطة والتفاصيل، مع بقاء قائمة كليات كل مبنى كما هي.
- الفوتر: ثلاثة أقسام صغيرة وروابط فعلية، حقوق النشر والعودة للأعلى. لا أسماء فريق داخل الفوتر.
- صفحة `/Home/About`: تستخدم **نفس** `ProjectTeam.Members` و`ProjectTeam.Supervisor`، بكل الأسماء والأرقام الأصلية. لم يتغير ملف بيانات الفريق.
- الرجوع: مكوّن Razor واحد للصفحات الداخلية، لا يظهر في الرئيسية أو Dashboard أو تدفق المصادقة. يستخدم سجلًا لصفحات GET الداخلية فقط، مع وجهة بديلة مناسبة للقسم. لا يستخدم `history.back()` ولا يعيد إرسال POST، ولا يختار تسجيل الدخول أو موقعًا خارجيًا. يوجد تحذير عند ترك نموذج POST عُدّل ولم يُحفظ، واستثناء للحفظ الناجح أو الانتقال الطبيعي لمراجعة البلاغ.
- التسجيل: SVG محلي خفيف يجمع الطالب وقبعة التخرج وبطاقة الحساب، داخل واجهة التسجيل الحالية. الصورة الافتراضية الموحدة باقية، والصور الشخصية الحقيقية تتقدم عليها. لم يُضف حقل صورة إلزامي عند التسجيل.

## ملفات هذه المهمة

| الغرض | الملفات |
|---|---|
| الربط المركزي والرموز | `Services/CampusMarkerIcons.cs`، `Services/CampusDirectory.cs`، `wwwroot/css/campus-icons.css`، `wwwroot/images/icons/campus-seating.svg`، `science-lab.svg`، `drafting-compass.svg` |
| عرض الرموز | `Views/Campus/Directory.cshtml`، `Views/Campus/Building.cshtml` |
| الفوتر وعن المشروع | `Views/Shared/_SiteFooter.cshtml`، `Controllers/HomeController.cs`، `Views/Home/About.cshtml` |
| المكونات المشتركة | `Views/Shared/_Layout.cshtml`، `Views/Shared/_BackLink.cshtml`، `wwwroot/css/site-chrome.css`، `wwwroot/js/site-navigation.js` |
| إزالة تكرار أزرار الرجوع | `Views/Maintenance/Create.cshtml`، `Views/Maintenance/Details.cshtml`، `Areas/Admin/Views/Maintenance/Details.cshtml`، `Areas/Admin/Views/LostAndFound/Setup.cshtml` |
| رسم التسجيل | `Views/Account/_SwitchLayout.cshtml`، `wwwroot/images/signup-illustration.svg` |
| أبعاد الصورة الافتراضية | `wwwroot/images/default-avatar.svg` |
| توافق التحذير مع الحفظ والتدفق الحالي | `wwwroot/js/profile-photo.js`، `wwwroot/js/report-success.js` |
| الترجمة | `Resources/SharedResource.resx`، `Resources/SharedResource.ar.resx` |
| الاختبارات المعزولة | `tests/UniSphere.LostAndFoundChecks/Program.cs`، `tests/UniSphere.CampusChecks/CampusMarkerIconChecks.cs`، `work/validation/site-improvements-browser.cjs`، `run-site-improvements.ps1` |

توجد تعديلات محلية من مهام الداشبورد والصورة الافتراضية السابقة أيضًا؛ القائمة أعلاه تخص هذه المهمة. لم يتم إجراء Commit أو Push.

## التحقق المنفّذ

- البناء ناجح دون أخطاء. يظهر تحذير ترخيص ImageSharp الموجود مسبقًا في Debug.
- نجحت مجموعة Chrome المستهدفة على Controllers وRazor الفعلية، بقاعدة LocalDB مؤقتة وتخزين صور معزول: الفوتر المختصر، حفظ كل الأسماء والأرقام والمشرفة، الرموز الثلاثة في البطاقة والخريطة بالثيمين، مطابقة إحداثيات وصور المواقع وعلاقات الكليات للنسخة الأصلية، الرجوع المباشر ووجهته البديلة، منع الرجوع للخارج أو الدخول، إلغاء تحذير فقدان التعديلات، والتوافق مع الموبايل بالعربية والإنجليزية والثيمين.
- تم إنشاء حساب طالب تجريبي فعلًا، وتأكيد OTP عبر الصفحة الفعلية، ثم فحص الصورة الافتراضية ورفع صورة وحفظها وإظهارها في النافبار، ثم تسجيل الخروج والدخول والتأكد من استمرارها.
- إرسال البريد **معترض داخل مضيف الاختبار فقط**، ومولّد OTP الاختبار لا يدخل في مشروع التطبيق. لا حسابات أو بلاغات تجريبية في قاعدة التطبيق، ولا رسائل بريد حقيقية.
- مضيف الاختبار شغّل أيضًا 150 فحص تكامل قائمًا يشمل أمان رفع الصورة وتنظيفها وحفظ البلاغات. الأعداد متداخلة مع فحوصه الداخلية، ولا تمثل اختبارًا شاملًا لكل المشروع.
- لا استثناءات JavaScript غير معالجة في مجموعة Chrome؛ سجل أخطاء خادم الاختبار فارغ. كاشف impeccable أعاد قائمة ملاحظات فارغة للواجهات الجديدة.
- لم تتم إعادة اختبار جميع سيناريوهات الملاحة أو OCR أو جميع صلاحيات المشروع. اختبارات الخريطة هنا تخص العرض وثبات البيانات، وليست إعادة اختبار كاملًا لخوارزمية المسارات.
- لا تغيير لقاعدة البيانات أو Models التخزين أو منطق التسجيل/الدخول/OTP أو خوارزمية الملاحة. لا تشغيل دائم على المنفذ 7261.

## صور فعلية من Chrome

- [الفوتر الجديد](site-improvements-screenshots/footer-desktop.png)
- [الفوتر على الموبايل](site-improvements-screenshots/footer-mobile-dark.png)
- [عن المشروع — جميع بيانات الفريق](site-improvements-screenshots/about-desktop.png)
- [صفحة التسجيل](site-improvements-screenshots/signup-desktop.png)
- [التسجيل على الموبايل](site-improvements-screenshots/signup-mobile-ar-dark.png)
- [العلوم المساندة](site-improvements-screenshots/science-card-dark.png)
- [الهندسة](site-improvements-screenshots/engineering-card-dark.png)
- [السكوير — فاتح](site-improvements-screenshots/square-card-light.png)
- [السكوير — داكن](site-improvements-screenshots/square-card-dark.png)
- [الخريطة — داكن](site-improvements-screenshots/map-icons-dark.png)
- [الخريطة — فاتح](site-improvements-screenshots/map-icons-light.png)
- [زر الرجوع في الملف الشخصي](site-improvements-screenshots/profile-back.png)
- [الرجوع من نموذج الصيانة](site-improvements-screenshots/maintenance-back.png)
- [الحساب الجديد بصورته الافتراضية](site-improvements-screenshots/new-account-avatar.png)
- [الصورة المرفوعة](site-improvements-screenshots/uploaded-profile.png)

كل الصور من قاعدة الاختبار المؤقتة؛ قد تختلف أعدادها وأسماء مواقعها المترجمة عن جلسة المستخدم الحقيقية.
