# إصلاح أزرار الرجوع والفوتر — 2026-11-07

تم منع التكرار من Razor: تعلن الصفحة التي تملك زرًا أصليًا عن `ViewData["HasBackLink"] = true`، ويحترم كل من Layout العام وLayout الحساب هذه القيمة. لم يُستخدم CSS لإخفاء أزرار زائدة. بقيت أصناف الأزرار الأصلية ونصوصها وروابطها الاحتياطية، وأضيف لها سلوك التنقل الآمن عند الحاجة.

## الصفحات التي احتوت على تكرار والزر الذي بقي

| الصفحة / القالب | الزر الأصلي المحتفظ به | الزر الإضافي الذي مُنع |
| --- | --- | --- |
| LostAndFound/Details | Back to items | زر Layout العام |
| LostAndFound/OfficeLocation | Back to report | زر Layout العام |
| Admin/LostAndFound/Details | Back to reports | زر Layout العام |
| Admin/Campus/BuildingDetails | Back to Buildings | زر Layout العام |
| Admin/Campus/CreateBuilding وEditBuilding، عبر BuildingForm | Back to Buildings | زر Layout العام |
| Admin/CampusDirectory/Index | Back to Building | زر Layout العام |
| Home/Privacy | Back to home | زر Layout العام |
| Shared/Error | Back to home | زر Layout العام |
| Account/AccessDenied | Go Back | Back to home من Layout الحساب |
| Account/ForgotPassword | Back to Sign In | Back to home من Layout الحساب |
| Account/VerifyEmail | Back to Sign In | Back to home من Layout الحساب |
| Account/VerifyResetCode | Back to Sign In | Back to home من Layout الحساب |
| Account/AuthNotice | Back to Sign In | Back to home من Layout الحساب |

بقي الزر المشترك أعلى المحتوى في الصفحات التي ليس فيها زر أصلي، ومنها دليل الحرم، الملاحة، تفاصيل المبنى العامة، قوائم ونماذج الصيانة والمفقودات، الملف الشخصي، وصفحات الإدارة الأخرى. أُتيح أيضًا في Admin Dashboard مع رجوع احتياطي للرئيسية. تأكيد حذف عناصر الحرم يرجع احتياطيًا إلى إدارة المباني، وقوائم الإدارة لا توجّه المشرف المحدود إلى Dashboard الخاص بـ SuperAdmin.

## سلوك التنقل

- يُختار مرجع داخلي سبق تسجيل زيارته بطلب GET، مع الحفاظ على query string.
- الدخول المباشر أو من موقع خارجي يستعمل رابط القسم الأصلي؛ لا يستعمل سجلًا قديمًا لا علاقة له بالدخول الحالي.
- الروابط الخارجية وروابط الحساب الحساسة لا تصبح وجهة رجوع، ويُمسح السجل عند زيارة تدفق تسجيل الدخول.
- التنقل رابط GET أو `location.assign`، وليس `history.back`؛ لا يعيد إرسال POST.
- بقيت تحذيرات التعديلات غير المحفوظة كما هي.
- بقيت أزرار الإلغاء والإغلاق والعودة للأعلى كما هي.

## الفوتر

استُبدلت ألوان الفوتر الداكنة الثابتة بمتغيرات الثيم `--surface` و`--text` و`--text-muted` و`--border` و`--primary`. صار فاتحًا في Light وداكنًا في Dark دون تغيير التخطيط. كان ملف `_SiteFooter.cshtml` محذوفًا محليًا عند بدء المهمة؛ أُعيد نفس محتواه الموجود في HEAD لتمكين تعديل الفوتر المطلوب. لم تُستعد بقية الملفات المحذوفة.

## التحقق

- فحص المصدر لجميع صفحات Razor وأزرار الرجوع، بما فيها Layout وPartial Views.
- Chrome headless: 30 صفحة × العربية والإنجليزية × عرض 1440 و390 = 120 عرضًا. تحقق زر واحد لكل صفحة واتجاه السهم الصحيح.
- الصفحات: Campus Directory وMap وReference وBuilding؛ المفقودات: القائمة والإنشاء والتفاصيل وموقع المكتب؛ الصيانة: القائمة والإنشاء والتفاصيل والإشعارات؛ Profile؛ Admin Dashboard وCampus وCreateBuilding وEditBuilding وBuildingDetails وCampusDirectory وUsers وCreate User وLostAndFound وSetup وDetails وEdit وMaintenance وDetails؛ Privacy وAccessDenied وForgotPassword.
- 383 تحققًا في المتصفح نجحت، تشمل الرجوع الفعلي إلى GET سابق دون POST، وألوان الفوتر في اللغتين والمقاسين والثيمين.
- 13 اختبار سلوك مستقل نجحت: الدخول المباشر، المرجع الخارجي، تسجيل الدخول، استجابة POST، إعادة التحميل، السجل القديم، التخزين المعطل، وزر AccessDenied الأصلي.
- الصور ونتائج الصفحات في `back-navigation-screenshots/`؛ تمت مراجعة صور الفوتر بصريًا.
- صفحات OTP وAuthNotice وShared/Error روجعت من المصدر؛ لم تُعرض جميع حالات OTP والخطأ في المتصفح.
- كاشف الواجهة أعاد قائمة ملاحظات فارغة، و`git diff --check` نجح.

### حدود بيئة الاختبار

البناء المباشر للمجلد الحالي متعطل بسبب حذف سابق لملفات `ProfilePhotoService` و`MaintenanceReportSubmissionService` و`ChangePasswordViewModel`، إضافة إلى Partials أخرى مفقودة. أُجريت اختبارات المتصفح والبناء في نسخة مؤقتة من HEAD مع تطبيق التعديلات الحالية، واستعادة الملفات الناقصة داخل النسخة المؤقتة فقط، باستخدام قاعدة LocalDB مستقلة حُذفت بعد الاختبار. هذا لا يثبت قابلية تشغيل المجلد الحالي مع استمرار حذف تلك الملفات. لم تُستخدم بيانات التطبيق الفعلية.

لم يتم Commit أو Push.
