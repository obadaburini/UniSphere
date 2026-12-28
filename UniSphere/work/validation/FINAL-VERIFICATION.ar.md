# تقرير تطوير واجهات UniSphere والتحقق

التاريخ: 6 نوفمبر 2026، بتوقيت عمّان.

## نطاق التنفيذ

تم تنفيذ الميزات الست داخل تطبيق ASP.NET Core MVC وRazor الحالي. لم تُضف Migration ولم يتغير مخطط قاعدة البيانات أو أدوار المستخدمين. استُخدم تصميم لوحة الإدارة المرفق مرجعًا للتوزيع والألوان، ثم استُبدلت الرسومات الثلاثية الأبعاد برسومات خطية مطابقة لرسومات الرئيسية، بناءً على تعديلك الأخير.

## بيئة الفحص

اختبارات المتصفح تشغّل Chrome على خادم ASP.NET Core حقيقي، بالـControllers وقوالب Razor والملفات الثابتة الفعلية، وليس صفحات HTML منفصلة. خادم الاختبار يستعمل قاعدة LocalDB مؤقتة وصور بلاغات مخزنة في الذاكرة. بيانات مبانيه مستوردة من قراءة بيانات الحرم الموجودة، وحسابات الاختبار والبلاغات معزولة. التوثيق بالهيدر موجود في مشروع الاختبارات فقط، ولا يضاف للتطبيق أو يغير صلاحياته.

الاختبار لا يدّعي أنه نفّذ عمليات إدارة على حسابات الجامعة الحقيقية. لا تُنشأ بلاغات اختبار في قاعدة بيانات التطبيق.

## 1. لوحة الإدارة

| الميزة | التنفيذ | اختبار المتصفح | مطابقة المطلوب | المتبقي |
|---|---|---|---|---|
| البانر والبطاقات والإدارة والإحصائيات | منفذة | نعم، عبر MVC الحقيقي في البيئة المعزولة | الصورة مرجع للتوزيع؛ الرسومات خطية حسب تعديلك | ليست مطابقة بكسل ببكسل، وشريط التنقل الحالي محفوظ |

قبل: ثلاث بطاقات بأيقونات صغيرة وقسم جاهزية يعرض تفعيل المباني.

بعد: بانر بصورة الجامعة الحالية وشارة وضع الإدارة، بطاقات أزرق/أخضر/بنفسجي، إدارة المسؤولين، أربعة مؤشرات، ورسم دائري وأعمدة من البيانات الفعلية. الرسومات مأخوذة من أسلوب الرئيسية، وليست صورًا واقعية أو صورًا مولدة.

حساب الأرقام: تُستخدم الوجهات الفعلية النشطة المجمعة بواسطة CampusDirectory. تُحسب الكليات بمفاتيحها الموحّدة دون تكرار بين المباني. تقسم المباني إلى أكاديمية، إدارية، ومرافق وخدمات؛ ومجموعها يساوي الإجمالي. النسب المعروضة تستعمل توزيع البواقي ليكون مجموعها 100%. مؤشر الطعام يعرض تصنيف Food باسم «مرافق الطعام»، لأن البيانات لا تحدد دائمًا كافتيريا مقابل مطعم. لا توجد أرقام مأخوذة من صورة المرجع.

## 2. نجاح إرسال بلاغ المفقودات

| الميزة | التنفيذ | اختبار المتصفح | مطابقة المطلوب | المتبقي |
|---|---|---|---|---|
| التحميل ثم الصح الأخضر ثم دخول الكارد | منفذة | نعم، مع POST حقيقي وحفظ SQL مؤقت | نعم | لم نرسل بلاغًا لقاعدة الجامعة الفعلية |

قبل: تعطيل الزر أثناء الإرسال، ثم انتقال عادي إلى التفاصيل.

بعد: يبدأ التحميل بعد اجتياز التحقق، ويُمنع الإرسال المكرر. لا يُرسم الصح إلا بعد نجاح SaveAsync الحقيقي. تنتقل الاستجابة المحسّنة لقائمة بلاغاتي مع معرّف مخزّن في TempData، وتدخل البطاقة بحركة Fade/Slide/Scale. تُستهلك العلامة مرة واحدة، وتتحقق القائمة من ملكية السجل قبل عرضها. النموذج العادي دون JavaScript يحتفظ بتحويله الأصلي للتفاصيل، ومراجعة بطاقة الجامعة تحتفظ بخطوتها الحالية.

شملت الاختبارات فشل التحقق، غياب antiforgery، إثبات الحفظ قبل success، استهلاك العلامة مرة واحدة، حدثي submit ينتجان POST واحدًا، وفشل الشبكة دون إظهار نجاح.

## 3. حركة الرئيسية

| الميزة | التنفيذ | اختبار المتصفح | مطابقة المطلوب | المتبقي |
|---|---|---|---|---|
| عنوان كلمة بكلمة ثم الوصف ثم الأزرار | منفذة | نعم | نعم، مع ترتيب الكلمات الأصلي RTL/LTR | لا شيء مسجل في الحالات المفحوصة |

قبل: دخول عنوان كامل والوصف بحركة قصيرة.

بعد: تنقسم الكلمات بصريًا مع اسم كامل متاح لقارئ الشاشة. يظهر الوصف بعد انتهاء العنوان، ثم أزرار الخدمات الحالية دون إضافة أزرار مكررة. تتحرك صورة الجامعة بخفة. عند تعطيل JavaScript أو تفضيل تقليل الحركة، يبقى المحتوى ظاهرًا.

## 4. تمدد كاردات التفاصيل

| الميزة | التنفيذ | اختبار المتصفح | مطابقة المطلوب | المتبقي |
|---|---|---|---|---|
| كارد المبنى والمفقودات إلى نافذة والعودة | منفذة | نعم للنوعين | نعم، بتحويل هندسي من مستطيل المصدر | خريطة المبنى التفاعلية تظل في صفحة التفاصيل الكاملة |

قبل: فتح صفحة التفاصيل فقط.

بعد: يبقى رابط التفاصيل الأصلي صالحًا، وتضيف الواجهة نافذة dialog أصلية محمّلة من رابط التفاصيل الحقيقي بعد تحقق الخادم. يبدأ التحويل من أبعاد ومكان الكارد، ويعود إليه عند الإغلاق. Escape وإدارة التركيز ومنع تمرير الخلفية متاحة. أزرار الملاحة والتعديل والحذف لا تُلتقط كضغط على الكارد. عند فشل تحميل التفاصيل، يُفتح الرابط الأصلي. لا تُنقل سكربتات صفحة التفاصيل إلى النافذة؛ الخريطة التفاعلية الكاملة تبقى خلف رابط التفاصيل الكامل، وروابط بدء التنقل محفوظة.

## 5. حقيبة المسؤولين

| الميزة | التنفيذ | اختبار المتصفح | مطابقة المطلوب | المتبقي |
|---|---|---|---|---|
| حقيبة صغيرة تفتح ثم تكشف الحسابات | منفذة | نعم | نعم | عمليات تعديل حسابات الجامعة الفعلية غير منفذة أثناء الفحص |

قبل: قائمة حسابات تظهر فورًا.

بعد: عند دخول الصفحة، تُفتح حقيبة مرسومة بـCSS وتكشف المحتوى بتوسّع قصير، ثم تدخل بطاقات المسؤولين بالتتابع. الحسابات ونماذج الصلاحيات وantiforgery بقيت كما هي. لا تُخفى القائمة افتراضيًا إذا فشل JavaScript، وتظهر مباشرة في reduced-motion.

## 6. إطار الملف الشخصي

| الميزة | التنفيذ | اختبار المتصفح | مطابقة المطلوب | المتبقي |
|---|---|---|---|---|
| إطار متدرج وظل وحركة hover وحالة بلا صورة | منفذة | نعم | نعم ضمن نموذج الحساب الحالي | المشروع لا يحتوي أصلًا حقل صورة أو رفع صورة للملف الشخصي |

قبل: رمز مستخدم افتراضي بإطار بسيط.

بعد: إطار دائري بألوان UniSphere وظل ناعم وhover خفيف. تُعرض الأحرف الأولى من الاسم مع دعم Unicode، أو رمز افتراضي للاسم الفارغ. لم يُضف تخزين صورة أو حقل جديد، ولم تتغير بيانات المستخدم أو صلاحياته.

## الأدلة المرئية

اللقطات في `screenshots/`، منها:

- dashboard-ar-dark.png: لوحة الإدارة بالرسومات الخطية الأخيرة.
- home-ar-dark.png: الرئيسية بعد اكتمال التسلسل.
- campus-dialog.png وlost-found-dialog.png: نافذتا التفاصيل.
- administrators-ar-dark.png: المسؤولون بعد حركة الحقيبة.
- profile-ar-dark.png: إطار الأحرف الأولى.
- report-success-check.png وreport-new-card.png: الصح الأخضر والكارد المحفوظ.
- mobile-ar-dark.png وmobile-ar-light.png وmobile-en-dark.png وmobile-en-light.png: أدلة عرض الموبايل.

التسجيلات القصيرة بصيغة GIF في `screenshots/recordings/`، مصدّرة من إطارات Chrome الملتقطة فعلًا. الحركة فيها تسجيل للحالات المفحوصة وليست فيديو توضيحيًا مولدًا.

## المطابقة البصرية مع المرجع

حُفظت صورة الجامعة والـNavbar والـFooter. ترتيب الخدمات وألوانها والبانر ولوحتا الإدارة والإحصائيات يتبع المرجع. نُقل الرسم الدائري إلى اليسار والأعمدة إلى اليمين. تختلف الأرقام لأنها محسوبة من البيانات. وتختلف رسومات الخدمات عمدًا بناءً على طلبك الأخير لتتبع رسومات بقية المشروع بدل الصور الثلاثية الأبعاد.

أثناء المقارنة ظهرت مشكلة تحميل خط الأيقونات الخارجي؛ عولجت باستضافة Bootstrap Icons 1.11.3 محليًا مع رخصة MIT نفسها. لم تُغيّر مكتبة الأيقونات أو أرقامها.

## القيود

- الفحص الآمن للحفظ والإدارة تم على نسخة MVC معزولة بقاعدة SQL مؤقتة، لا عبر تعديل بيانات الجامعة.
- لا توجد ميزة رفع صورة ملف شخصي في النموذج الأصلي؛ اختُبر إطار الحالة الافتراضية والأحرف الأولى.
- فاحص التصميم أشار إلى عنصر معاينة صورة مخفي بلا src في نموذج المفقودات. هذا عنصر موجود مسبقًا، يُملأ بعد اختيار الملف ولا يظهر كصورة مكسورة؛ لم نضف صورة وهمية لإسكات التحذير.
- البناء Debug ينجح مع تحذير ImageSharp الموجود عن رخصة Six Labors؛ لم تُعطل آلية التحقق من الرخصة.
- لم يُنفّذ commit أو push لهذه المهمة.

## نتائج التحقق النهائية

| الفحص | النتيجة |
|---|---|
| بناء التطبيق Debug | ناجح، مع تحذير رخصة ImageSharp المذكور أعلاه |
| اختبارات Razor | 545 فحصًا ناجحًا |
| فحوص الأيقونات والبيانات والإحصائيات | 196 فحصًا ناجحًا |
| فحوص حفظ البلاغ عبر MVC وSQL Server | 124 فحصًا ناجحًا، تشمل الفحوص الأساسية للصور والخادم |
| فحوص Chrome للميزات الست | 48 فحصًا ناجحًا |
| اختبار سكربت اختيار مباني الخريطة الحالي | ناجح؛ الإحداثيات وأحداث التوجيه محفوظة |
| فحص صياغة JavaScript والـdiff | ناجح |

شملت فحوص Chrome تحميل الأيقونات المحلية، حساب الإجماليات والنسب، تسلسل كلمات العنوان، اكتمال ظهور الوصف والأزرار، التحول الهندسي لنافذتي المبنى والمفقودات، تركيز لوحة المفاتيح وEscape واستعادة التمرير، فتح غطاء الحقيبة، الإطار الافتراضي، ظهور SVG الصح بعد الحفظ، دخول الكارد الجديد، منع الإرسال المكرر، عدم إظهار نجاح عند نقص البيانات أو فشل الشبكة، وعدم وجود تمرير أفقي على ست صفحات عند عرض 390 بكسل في اللغتين والثيمين، وتقليل الحركة، وبقاء عنوان الرئيسية ظاهرًا دون JavaScript. لم تُرصد استثناءات JavaScript غير معالجة.

التسجيلات:

- [كلمات الرئيسية](screenshots/recordings/home-entrance.gif)
- [تحول كارد المبنى](screenshots/recordings/campus-morph.gif)
- [تحول كارد المفقودات](screenshots/recordings/lost-found-morph.gif)
- [فتح حقيبة المسؤولين](screenshots/recordings/administrator-briefcase.gif)
- [نجاح البلاغ](screenshots/recordings/report-success.gif)

البيانات الإحصائية مؤشرات مختلفة وليست أربع مجموعات تُجمع معًا: الكليات كليات مميزة، ومرافق الطعام مجموعة فرعية من المرافق. مجموع التصنيفات الثلاث في الرسمين وحده يساوي إجمالي المباني.

## إعادة تشغيل الفحوص

من جذر المستودع، ابنِ مشروع الاختبارات إلى مجلد منفصل إذا كان التطبيق المفتوح يقفل ملفات bin. شغّل `UniSphere.CampusChecks` مع `--ui-render` و`--campus-marker-icons`، ومع `--campus-marker-export=<path>` لإخراج بيانات المباني قراءة فقط. وضع `--motion-browser` في `UniSphere.LostAndFoundChecks` يشغّل MVC فعليًا على عنوان loopback عشوائي بقاعدة LocalDB مؤقتة. ضع عنوانه في `UNISPHERE_MOTION_URL` ثم شغّل `UniSphere/work/validation/final-features-browser-checks.cjs`. بعد الاختبار استدعِ POST على `/__motion/stop` في خادم الاختبار فقط؛ ينتهي الخادم ويحذف قاعدة LocalDB الفريدة التي أنشأها. لا يوجد هذا المسار في تطبيق UniSphere العادي.

`--motion-gifs=<frames-directory>` يصدر GIF من إطارات الفحص باستخدام مكتبة الصور الموجودة بالمشروع، دون تثبيت مكتبات جديدة.

## ??????? ??????? ????????

???????? ??????? ???? ??? ??? ????????. ???? ???? ??????? ??????? ???? ????? ???? ???? ?????? ?????? ??? ???? ??????? ????? ?? ????? ??? ?????????. ??????? ??????? ??????? ?????? ?? ??? ?????? ??? ???? ????? ?? ???? ???.

- `UniSphere/Areas/Admin/Controllers/DashboardController.cs`
- `UniSphere/Areas/Admin/Views/Dashboard/Index.cshtml`
- `UniSphere/Areas/Admin/Views/Users/Index.cshtml`
- `UniSphere/Controllers/LostAndFoundController.cs`
- `UniSphere/Resources/SharedResource.ar.resx`
- `UniSphere/Resources/SharedResource.resx`
- `UniSphere/Services/CampusDirectory.cs`
- `UniSphere/Services/CampusMarkerIcons.cs`
- `UniSphere/Services/UiLocalization.cs`
- `UniSphere/ViewModels/Admin/AdminDashboardViewModel.cs`
- `UniSphere/Views/Account/Profile.cshtml`
- `UniSphere/Views/Campus/Building.cshtml`
- `UniSphere/Views/Campus/Directory.cshtml`
- `UniSphere/Views/LostAndFound/Form.cshtml`
- `UniSphere/Views/LostAndFound/Index.cshtml`
- `UniSphere/Views/LostAndFound/Review.cshtml`
- `UniSphere/Views/Shared/_Layout.cshtml`
- `UniSphere/wwwroot/css/home.css`
- `UniSphere/wwwroot/css/navigator.css`
- `UniSphere/wwwroot/css/profile.css`
- `UniSphere/wwwroot/js/campus-finder.js`
- `UniSphere/wwwroot/js/home-motion.js`
- `tests/UniSphere.CampusChecks/CampusMarkerIconChecks.cs`
- `tests/UniSphere.CampusChecks/Program.cs`
- `tests/UniSphere.CampusChecks/UiRenderChecks.cs`
- `tests/UniSphere.CampusChecks/campus-marker-icons.test.cjs`
- `tests/UniSphere.LostAndFoundChecks/Program.cs`
- `Views/Shared/_DashboardServiceArt.cshtml`
- `work/validation/FINAL-VERIFICATION.ar.md`
- `work/validation/campus-marker-preview.cjs`
- `work/validation/feature-translations.json`
- `work/validation/final-features-browser-checks.cjs`
- `work/validation/screenshots/administrators-ar-dark.png`
- `work/validation/screenshots/campus-dialog.png`
- `work/validation/screenshots/dashboard-ar-dark.png`
- `work/validation/screenshots/frames/administrator-briefcase/000.png`
- `work/validation/screenshots/frames/administrator-briefcase/001.png`
- `work/validation/screenshots/frames/administrator-briefcase/002.png`
- `work/validation/screenshots/frames/administrator-briefcase/003.png`
- `work/validation/screenshots/frames/administrator-briefcase/004.png`
- `work/validation/screenshots/frames/administrator-briefcase/005.png`
- `work/validation/screenshots/frames/administrator-briefcase/006.png`
- `work/validation/screenshots/frames/administrator-briefcase/007.png`
- `work/validation/screenshots/frames/administrator-briefcase/008.png`
- `work/validation/screenshots/frames/administrator-briefcase/009.png`
- `work/validation/screenshots/frames/administrator-briefcase/010.png`
- `work/validation/screenshots/frames/administrator-briefcase/011.png`
- `work/validation/screenshots/frames/administrator-briefcase/012.png`
- `work/validation/screenshots/frames/administrator-briefcase/013.png`
- `work/validation/screenshots/frames/administrator-briefcase/014.png`
- `work/validation/screenshots/frames/administrator-briefcase/015.png`
- `work/validation/screenshots/frames/administrator-briefcase/016.png`
- `work/validation/screenshots/frames/administrator-briefcase/017.png`
- `work/validation/screenshots/frames/administrator-briefcase/018.png`
- `work/validation/screenshots/frames/administrator-briefcase/019.png`
- `work/validation/screenshots/frames/administrator-briefcase/020.png`
- `work/validation/screenshots/frames/administrator-briefcase/021.png`
- `work/validation/screenshots/frames/administrator-briefcase/022.png`
- `work/validation/screenshots/frames/administrator-briefcase/023.png`
- `work/validation/screenshots/frames/administrator-briefcase/024.png`
- `work/validation/screenshots/frames/administrator-briefcase/025.png`
- `work/validation/screenshots/frames/administrator-briefcase/timings.json`
- `work/validation/screenshots/frames/campus-morph/00.png`
- `work/validation/screenshots/frames/campus-morph/01.png`
- `work/validation/screenshots/frames/campus-morph/02.png`
- `work/validation/screenshots/frames/campus-morph/03.png`
- `work/validation/screenshots/frames/campus-morph/04.png`
- `work/validation/screenshots/frames/campus-morph/05.png`
- `work/validation/screenshots/frames/campus-morph/timings.json`
- `work/validation/screenshots/frames/home-entrance/00.png`
- `work/validation/screenshots/frames/home-entrance/01.png`
- `work/validation/screenshots/frames/home-entrance/02.png`
- `work/validation/screenshots/frames/home-entrance/03.png`
- `work/validation/screenshots/frames/home-entrance/04.png`
- `work/validation/screenshots/frames/home-entrance/05.png`
- `work/validation/screenshots/frames/home-entrance/06.png`
- `work/validation/screenshots/frames/home-entrance/07.png`
- `work/validation/screenshots/frames/home-entrance/08.png`
- `work/validation/screenshots/frames/home-entrance/09.png`
- `work/validation/screenshots/frames/home-entrance/timings.json`
- `work/validation/screenshots/frames/lost-found-morph/00.png`
- `work/validation/screenshots/frames/lost-found-morph/01.png`
- `work/validation/screenshots/frames/lost-found-morph/02.png`
- `work/validation/screenshots/frames/lost-found-morph/03.png`
- `work/validation/screenshots/frames/lost-found-morph/04.png`
- `work/validation/screenshots/frames/lost-found-morph/05.png`
- `work/validation/screenshots/frames/lost-found-morph/timings.json`
- `work/validation/screenshots/frames/report-success/00.png`
- `work/validation/screenshots/frames/report-success/01.png`
- `work/validation/screenshots/frames/report-success/02.png`
- `work/validation/screenshots/home-ar-dark.png`
- `work/validation/screenshots/lost-found-dialog.png`
- `work/validation/screenshots/mobile-ar-dark.png`
- `work/validation/screenshots/mobile-ar-light.png`
- `work/validation/screenshots/mobile-en-dark.png`
- `work/validation/screenshots/mobile-en-light.png`
- `work/validation/screenshots/profile-ar-dark.png`
- `work/validation/screenshots/recordings/administrator-briefcase.gif`
- `work/validation/screenshots/recordings/campus-morph.gif`
- `work/validation/screenshots/recordings/home-entrance.gif`
- `work/validation/screenshots/recordings/lost-found-morph.gif`
- `work/validation/screenshots/recordings/report-success.gif`
- `work/validation/screenshots/report-new-card.png`
- `work/validation/screenshots/report-success-check.png`
- `wwwroot/css/dashboard.css`
- `wwwroot/css/feature-motion.css`
- `wwwroot/js/admin-briefcase.js`
- `wwwroot/js/card-morph.js`
- `wwwroot/js/dashboard-motion.js`
- `wwwroot/js/report-success.js`
- `wwwroot/lib/bootstrap-icons/1.11.3/LICENSE`
- `wwwroot/lib/bootstrap-icons/1.11.3/bootstrap-icons.css`
- `wwwroot/lib/bootstrap-icons/1.11.3/fonts/bootstrap-icons.woff`
- `wwwroot/lib/bootstrap-icons/1.11.3/fonts/bootstrap-icons.woff2`
