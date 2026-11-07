# الأمان وكلمة المرور

أصبح قسم الملف الشخصي بطاقة مختصرة بدرع ومفتاح، ونافذة Bootstrap موجودة في المشروع لحقول الحالية والجديدة والتأكيد. لكل حقل زر إظهار/إخفاء. يستخدم الحفظ مؤشر الزر ونجاح `UniSphereFeedback` الموجودين، ويغلق النافذة بعد تأكيد الخادم فقط.

الملفات المعدلة: `Controllers/AccountController.cs`، `Views/Account/Profile.cshtml`، `wwwroot/css/profile.css`، `wwwroot/js/profile-password.js`، وملفا `Resources/SharedResource.resx` و`Resources/SharedResource.ar.resx`. ملفات الفحص: `password-modal-browser.cjs` و`run-password-modal.ps1` في هذا المجلد.

لا تغيير لقاعدة البيانات أو سياسات كلمات المرور أو منطق رفع الصورة/الاسم أو التسجيل أو OTP أو الاستعادة. يبقى التغيير منفصلًا عن نموذج الملف الشخصي، ويستخدم Identity وCSRF وصاحب الجلسة فقط وRefreshSignInAsync. لا تقبل العملية GET ولا تعيد كلمات المرور في HTML/JSON أو تضعها في العنوان. ترفض إعادة استخدام الكلمة الحالية، وتُمسح الحقول الحساسة بعد الفشل والإغلاق.

البناء ناجح. نجح 21 فحص Chrome على MVC وقاعدة مؤقتة: الفتح والتركيز، العين، Escape وإعادة التركيز، أربع حالات رفض (الحالية الخاطئة/الضعيفة/تأكيد مختلف/نفس الحالية)، CSRF ورفض GET، مؤشر الزر ومنع الإرسال المكرر، نجاح حقيقي وإغلاق النافذة، استمرار الجلسة وحفظ الاسم والصورة، العربية والإنجليزية والثيمان على الموبايل، رفض الكلمة القديمة وقبول الجديدة، وغياب استثناءات JavaScript غير المعالجة. لم تُغيّر كلمة مرور حساب حقيقي؛ الحساب وقاعدة الاختبار مؤقتان. تحذير ترخيص ImageSharp الموجود مسبقًا ما زال يظهر في Debug.

[البطاقة الفعلية](password-modal-screenshots/security-card-ar-dark.png) · [النافذة](password-modal-screenshots/password-modal-ar-dark.png) · [موبايل عربي](password-modal-screenshots/modal-ar-dark.png) · [موبايل إنجليزي فاتح](password-modal-screenshots/modal-en-light.png)
