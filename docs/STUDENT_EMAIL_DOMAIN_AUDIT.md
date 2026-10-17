# Student email domain correction - 2026-10-11

New accounts and all generated student verification/reset recipients now use `<StudentID>@zu.edu.jo`. Stored identities were not rewritten. Both domains remain accepted by parsing, duplicate detection and recovery lookup. No changes were made in this pass to SendGrid settings, FromAddress, provider architecture, Identity tokens, staff behavior or schema. No migration was needed.

## Occurrence review

| Files | Decision |
| --- | --- |
| UniSphere/Services/StudentEmail.cs | Changed FromStudentId to @zu.edu.jo. Retained BOTH escaped domains in Pattern; Number still accepts both. Existing canonical Error text retained. |
| UniSphere/Controllers/AccountController.cs | Canonical creation still uses FromStudentId for Email/UserName. Changed the second duplicate check and recovery fallback to @edu.zu.jo so both formats are checked. |
| UniSphere/Views/Account/Register.cshtml; _StudentIdInput.cshtml | Changed displayed fixed suffix to @zu.edu.jo, including Forgot Password and Resend. |
| UniSphere/Services/Email/StudentAuthEmailService.cs | Reviewed: no hardcoded domain. Already derives Number(user.Email) then FromStudentId; inherits canonical recipient correction for new and legacy identities. No service edit needed. |
| tests/UniSphere.CampusChecks/EmailAuthChecks.cs | Canonical account/recipient and SDK fixture expectations updated. Legacy stored-email fixture changed to @edu.zu.jo. Added actual legacy Forgot Password assertion: lookup works, recipient canonical, stored email unchanged. |
| tests/UniSphere.CampusChecks/RegistrationAuditChecks.cs | Updated new Email/UserName/login expectations; canonical duplicate test retained and legacy duplicate fixture changed to @edu.zu.jo. |
| tests/UniSphere.CampusChecks/PlatformAuditChecks.cs | Explicit 202301895 generation and parsing tests for both domains; invalid-domain checks added. Retained legacy parsing and full-email-as-ID rejection cases. |
| tests/UniSphere.CampusChecks/Program.cs; UiRenderChecks.cs; platform-browser-checks.cjs | Updated canonical registration and visible suffix expectations. |
| docs/EMAIL_AUTH_SETUP.md | Corrected current generation/delivery instructions and legacy-domain explanation. |
| docs/PLATFORM_TEN_TASK_AUDIT.md; TARGETED_POLISH_AUDIT.md | Retained historical results; added visible superseding notice. Old-domain references here are historical, not current instructions. |
| UniSphere/Services/LostAndFound/UniversityCardContact.cs | Already generates @zu.edu.jo; unchanged. |
| UniSphere/Resources/SharedResource.resx; SharedResource.ar.resx | Existing English/Arabic university-address error/help text already says @zu.edu.jo; unchanged. Other auth help is domain-neutral. |
| tests/UniSphere.LostAndFoundChecks/Program.cs; ProviderChecks.cs | Existing canonical address, Teams, parser, invalid-domain and contact fixtures already correct; unchanged. |
| VALIDATION_REPORT.md | Existing canonical Lost & Found validation description correct; unchanged. |
| UniSphere/wwwroot/images/campus/SOURCES.md; docs/LostAndFoundRefinementReview.md; CampusRefinementReview.md | www.zu.edu.jo occurrences are official website source links, not student email creation. Unchanged. |

## Files changed in this pass

Production: StudentEmail.cs, AccountController.cs, Register.cshtml, _StudentIdInput.cshtml.
Tests: EmailAuthChecks.cs, RegistrationAuditChecks.cs, PlatformAuditChecks.cs, Program.cs, UiRenderChecks.cs, platform-browser-checks.cjs.
Documentation: EMAIL_AUTH_SETUP.md; superseding notices in PLATFORM_TEN_TASK_AUDIT.md and TARGETED_POLISH_AUDIT.md; this new audit.
No production JS/CSS changes, dependency changes, deleted files or migrations.

## Validation

- Identity/email suite: 81 checks passed with real Identity and EF in the retained LocalDB rollback fixture; all sends intercepted, no real emails sent.
- Existing registration suite passed: canonical Email/UserName, duplicate canonical account, duplicate legacy account, new and legacy login, and SQL filters. All fixtures rolled back.
- Platform backend audit: 27 checks passed, including exact requested 202301895 examples and invalid domains.
- Razor UI: 266 checks passed, both languages and all recovery layouts.
- Browser matrix: 358 checks passed across English/Arabic, light/dark and desktop/mobile, including canonical suffixes on registration and recovery forms.
- Build succeeded with 0 warnings and 0 errors.
- git diff --check passed; only ordinary LF/CRLF notices were emitted.
- No application database records were migrated or renamed. No database was dropped.

## Complete relevant search snapshot

Searched source, tests and documentation, including hidden files; excluded generated bin/obj, Git internals and node_modules. Both literal and regex-escaped domains were searched. The audit's own repeated domain descriptions are excluded from this snapshot to avoid recursive reporting.

```text
.\VALIDATION_REPORT.md:33:Uploader is derived from authenticated account email; eight- and nine-digit numeric local parts at @zu.edu.jo are supported. Domain matching is exact after trimming and lowercasing. Reviewed card-owner number retains exactly nine numeric digits. Tests cover OCR corrections, stolen/replayed review tokens, report ownership, antiforgery, tampered uploader/owner/status values, admin role restrictions, and existing card/general report workflows.
.\docs\CampusRefinementReview.md:67:- The [university event listing](https://www.zu.edu.jo/en/EventsForm/EventsDetails.aspx?id=86) uses “Al-Quds Hall”; this existing official wording is used in English.
.\docs\CampusRefinementReview.md:68:- The [university graduation news](https://www.zu.edu.jo/EN/NewsForm/NewsDetails.aspx?id=2493) uses “Zarki Plidium Theater”; that wording is reused instead of inventing a new spelling.
.\docs\CampusRefinementReview.md:69:- The [university health-center announcement](https://www.zu.edu.jo/EN/AnnouncesForm/AnnouncesDetails.aspx?id=573) and [medical services page](https://www.zu.edu.jo/en/portals/Students/MedicalServices.aspx?page=4) support the Health Center name and service.
.\tests\UniSphere.LostAndFoundChecks\ProviderChecks.cs:22:        check(UniversityCardContact.Email("202301366") == "202301366@zu.edu.jo", "Admin email uses the exact valid owner number");
.\tests\UniSphere.LostAndFoundChecks\ProviderChecks.cs:23:        check(UniversityCardContact.TeamsUrl("202301366") == "https://teams.microsoft.com/l/chat/0/0?users=202301366%40zu.edu.jo", "Teams HTTPS chat link encodes the university account");
.\tests\UniSphere.LostAndFoundChecks\ProviderChecks.cs:25:        check(UniversityCardContact.TeamsUrl("202301366", draft) == "https://teams.microsoft.com/l/chat/0/0?users=202301366%40zu.edu.jo&message=" + Uri.EscapeDataString(draft), "Teams message safely encodes Arabic, newlines and query delimiters");
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:76:        var student = (await users.FindByEmailAsync(id + "@zu.edu.jo"))!;
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:78:        Check(sender.Messages.Count == 1 && sender.Messages[0].Recipient == id + "@zu.edu.jo" && !sender.Messages[0].Html.Contains(password), "Verification email targets generated university mailbox without password");
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:102:        Check(sender.Messages[^1].Recipient == id + "@zu.edu.jo" && !sender.Messages[^1].Html.Contains(password), "Reset email targets university mailbox and never includes a password");
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:129:        var failureUser = (await users.FindByEmailAsync(failureId + "@zu.edu.jo"))!;
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:155:        var legacy = new ApplicationUser { UserName = legacyId + "@edu.zu.jo", Email = legacyId + "@edu.zu.jo", FullName = "Rollback legacy Student" };
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:158:        Check(sender.Messages[^1].Recipient == legacyId + "@zu.edu.jo" && !await signIn.CanSignInAsync(legacy), "Legacy Student retains identity but verifies through canonical university mailbox");
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:165:            && sender.Messages[^1].Recipient == legacyId + "@zu.edu.jo" && legacy.Email == legacyId + "@edu.zu.jo",
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:192:        check(await sender.SendAsync("123@zu.edu.jo", "Verification", "<p>Test</p>", "Test"), "Real SendGrid adapter accepts HTTP 202");
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:194:        check(handler.Endpoint == "https://api.sendgrid.com/v3/mail/send" && payload.RootElement.GetProperty("personalizations")[0].GetProperty("to")[0].GetProperty("email").GetString() == "123@zu.edu.jo", "SDK uses SendGrid mail endpoint and correct recipient");
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:199:            check(!await sender.SendAsync("123@zu.edu.jo", "Test", "Test", "Test"), "SendGrid " + (int)status + " returns safe failure");
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:202:        check(!await sender.SendAsync("123@zu.edu.jo", "Test", "Test", "Test"), "Network failure handled without exception disclosure");
.\tests\UniSphere.CampusChecks\EmailAuthChecks.cs:204:        check(!await sender.SendAsync("123@zu.edu.jo", "Test", "Test", "Test") && handler.Calls == calls && logs.Messages.Any(m => m.Contains("not configured")), "Missing config logs warning and never pretends delivery succeeded");
.\docs\TARGETED_POLISH_AUDIT.md:1:> Historical audit: the canonical student domain was corrected to `@zu.edu.jo` on 2026-10-11. Earlier domain references below describe the implementation at that time; see `STUDENT_EMAIL_DOMAIN_AUDIT.md`.
.\docs\TARGETED_POLISH_AUDIT.md:11:| C. Student ID / @edu.zu.jo | PASS | PASS | Retained existing numeric/server validation, generation and duplicate checks; polished the existing non-editable suffix inside its LTR input group for both app directions. | PASS: browser validates numeric input and attached, equal-height suffix; backend audit plus real Identity registration/new and legacy login. |
.\tests\UniSphere.LostAndFoundChecks\Program.cs:96:    db.Users.AddRange(new ApplicationUser { Id = "reporter", Email = "202301183@zu.edu.jo", FullName = "Uploader name", UserName = "reporter", NormalizedUserName = "REPORTER" },
.\tests\UniSphere.LostAndFoundChecks\Program.cs:97:        new ApplicationUser { Id = "other", Email = "202399999@zu.edu.jo", UserName = "other", NormalizedUserName = "OTHER" });
.\tests\UniSphere.LostAndFoundChecks\Program.cs:149:                && uploader.Contains("Student university email") && uploader.Contains("202301183@zu.edu.jo"), "Labeled uploader account details appear for " + (item.IsUniversityCard ? "cards" : "ordinary items"));
.\tests\UniSphere.LostAndFoundChecks\Program.cs:157:                Check(html.Contains("https://teams.microsoft.com/l/chat/0/0?users=202212345%40zu.edu.jo")
.\tests\UniSphere.LostAndFoundChecks\Program.cs:168:        await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, "12345678@zu.edu.jo"));
.\tests\UniSphere.LostAndFoundChecks\Program.cs:170:        Check(updated.Contains("12345678@zu.edu.jo") && updated.Contains(">12345678</span>") && !updated.Contains("202301183"), "Uploader number follows the current account email, including eight-digit numbers");
.\tests\UniSphere.LostAndFoundChecks\Program.cs:175:        await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, "invalid@zu.edu.jo"));
.\tests\UniSphere.LostAndFoundChecks\Program.cs:182:        Check(!studentDetails.Contains("Uploader name") && !studentDetails.Contains("invalid@zu.edu.jo") && !studentDetails.Contains("submitted-by-heading"), "Uploader identity remains absent from student Details");
.\tests\UniSphere.LostAndFoundChecks\Program.cs:251:            && review.Contains("202301183") && review.Contains("Uploader name") && review.Contains("202301183@zu.edu.jo"), "Redirect preserves OCR, report data, and account-derived uploader identity");
.\tests\UniSphere.LostAndFoundChecks\Program.cs:320:            Check(adminReview.Contains("202301183@zu.edu.jo") && adminReview.Contains("Uploader name"), "Admin review retains the original uploader identity");
.\tests\UniSphere.LostAndFoundChecks\Program.cs:341:    foreach (var email in new[] { "12345678@zu.edu.jo", "202301183@zu.edu.jo", " 12345678@ZU.EDU.JO " })
.\tests\UniSphere.LostAndFoundChecks\Program.cs:343:    foreach (var email in new[] { "student@gmail.com", "abc@zu.edu.jo", "123abc@zu.edu.jo", "12345678@gmail.com", "123@zu.edu.jo.evil", "١٢٣@zu.edu.jo" })
.\tests\UniSphere.LostAndFoundChecks\Program.cs:345:    Check(StudentEmail.Number("12345678@zu.edu.jo") == "12345678", "Student number extracted");
.\tests\UniSphere.LostAndFoundChecks\Program.cs:465:    await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, "12345678@zu.edu.jo"));
.\tests\UniSphere.LostAndFoundChecks\Program.cs:472:    await db.Users.Where(x => x.Id == "reporter").ExecuteUpdateAsync(x => x.SetProperty(u => u.Email, "202301183@zu.edu.jo"));
.\tests\UniSphere.LostAndFoundChecks\Program.cs:580:    foreach (var invalidNumber in new[] { "12345678", "1234567890", "abcdefghi", "202212345@zu.edu.jo" })
.\tests\UniSphere.LostAndFoundChecks\Program.cs:719:    Check(adminHtml.Contains("202212345@zu.edu.jo") && adminHtml.Contains("https://teams.microsoft.com/l/chat/0/0?users=202212345%40zu.edu.jo"), "Admin sees owner email and encoded Teams action");
.\tests\UniSphere.LostAndFoundChecks\Program.cs:732:    Check(!(await Html($"/LostAndFound/Details/{card.Id}")).Contains("202212345@zu.edu.jo"), "Generated university email is absent from student details");
.\docs\PLATFORM_TEN_TASK_AUDIT.md:1:> Historical audit: the canonical student domain was corrected to `@zu.edu.jo` on 2026-10-11. Earlier domain references below describe the implementation at that time; see `STUDENT_EMAIL_DOMAIN_AUDIT.md`.
.\docs\PLATFORM_TEN_TASK_AUDIT.md:12:| 4: Student ID registration | PARTIAL | FIXED | Numeric ID validated on server; fixed suffix generates `<ID>@edu.zu.jo`; rejects duplicate new and legacy accounts. Existing legacy email login and Lost & Found ID extraction retained. | PASS: invalid input, real Identity creation/Student role, duplicates, and new/legacy login in rollback fixtures. |
.\docs\EMAIL_AUTH_SETUP.md:11:Numeric Student ID remains server-validated ASCII digits, 1–64 characters. New registration generates `<StudentID>@zu.edu.jo`; users cannot edit the suffix or submit personal emails. Existing duplicate checks cover both new and legacy `@edu.zu.jo` identities. Recovery can find a legacy Student by the same ID, but **all student email delivery goes to `<ID>@zu.edu.jo`**. Confirming a legacy account leaves its stored email and login username intact; students continue signing in with their existing username.
.\tests\UniSphere.CampusChecks\platform-browser-checks.cjs:55:     check(await evaluate(`document.getElementById('StudentId').value='202301183';document.getElementById('StudentId').checkValidity() && document.getElementById('student-email-suffix').textContent==='@zu.edu.jo' && !document.querySelector('input[name="Email"]')`),'Digits accepted; suffix fixed and no editable email');
.\docs\LostAndFoundRefinementReview.md:66:- [Official university English usage](https://www.zu.edu.jo/en/NewsForm/NewsDetails.aspx?id=5873)
.\tests\UniSphere.CampusChecks\PlatformAuditChecks.cs:19:        Check(StudentEmail.FromStudentId("202301895") == "202301895@zu.edu.jo", "Task 4: server-generated university email");
.\tests\UniSphere.CampusChecks\PlatformAuditChecks.cs:20:        Check(StudentEmail.Number("202301895@zu.edu.jo") == "202301895", "Canonical student email parses numeric ID");
.\tests\UniSphere.CampusChecks\PlatformAuditChecks.cs:21:        Check(StudentEmail.Number("202301895@edu.zu.jo") == "202301895", "Legacy student email still parses numeric ID");
.\tests\UniSphere.CampusChecks\PlatformAuditChecks.cs:22:        foreach (var email in new[] { "202301895@gmail.com", "202301895@zu.edu.jo.evil", "202301895@edu.zu.jo.evil", "202301895@student.edu", "abc@zu.edu.jo" })
.\tests\UniSphere.CampusChecks\PlatformAuditChecks.cs:24:        foreach (var input in new[] { "", "abc", "2023x", "2023@edu.zu.jo", "١٢٣", "123\n", " 123", new string('1', 65) })
.\tests\UniSphere.CampusChecks\PlatformAuditChecks.cs:34:        Check(StudentEmail.Number("202301183@edu.zu.jo") == "202301183" && StudentEmail.Number("202301183@zu.edu.jo") == "202301183", "Task 4: new and legacy account emails supported in Lost & Found");
.\tests\UniSphere.CampusChecks\Program.cs:155:        var email = "12345678@zu.edu.jo";
.\UniSphere\Controllers\AccountController.cs:53:            await _userManager.FindByEmailAsync(model.StudentId + "@edu.zu.jo") != null)
.\UniSphere\Controllers\AccountController.cs:256:        var user = await _userManager.FindByEmailAsync(StudentEmail.FromStudentId(id)!) ?? await _userManager.FindByEmailAsync(id + "@edu.zu.jo");
.\tests\UniSphere.CampusChecks\RegistrationAuditChecks.cs:39:        var user = await users.FindByEmailAsync(id + "@zu.edu.jo");
.\tests\UniSphere.CampusChecks\RegistrationAuditChecks.cs:40:        Check(user != null && user.UserName == id + "@zu.edu.jo" && await users.IsInRoleAsync(user, "Student"), "Task 4: generated email and Student-only role persisted");
.\tests\UniSphere.CampusChecks\RegistrationAuditChecks.cs:44:        var legacy = new ApplicationUser { UserName = legacyId + "@edu.zu.jo", Email = legacyId + "@edu.zu.jo", FullName = "Rollback-only legacy fixture" };
.\tests\UniSphere.CampusChecks\RegistrationAuditChecks.cs:48:        Check(!user!.EmailConfirmed && await Controller().Login(new() { Email = id + "@zu.edu.jo", Password = password }, "/") is ViewResult, "Unconfirmed student cannot sign in");
.\tests\UniSphere.CampusChecks\RegistrationAuditChecks.cs:50:        Check(await Controller().Login(new() { Email = id + "@zu.edu.jo", Password = password }, "/") is LocalRedirectResult, "Task 4: login with generated university email succeeds");
.\tests\UniSphere.CampusChecks\UiRenderChecks.cs:174:                else Check(auth.Contains("name=\"StudentId\"") && !auth.Contains("name=\"Email\"") && decodedAuth.Contains("@zu.edu.jo"), culture + " Task 4 ID field and fixed suffix");
.\UniSphere\Resources\SharedResource.ar.resx:590:  <data name="Use your numeric student number followed by @zu.edu.jo." xml:space="preserve"><value>استخدم رقمك الجامعي المكوّن من أرقام متبوعًا بـ @zu.edu.jo.</value></data>
.\UniSphere\Resources\SharedResource.resx:590:  <data name="Use your numeric student number followed by @zu.edu.jo." xml:space="preserve"><value>Use your numeric student number followed by @zu.edu.jo.</value></data>
.\UniSphere\Services\StudentEmail.cs:5:    public const string Pattern = @"[0-9]+@(?:zu\.edu\.jo|edu\.zu\.jo)";
.\UniSphere\Services\StudentEmail.cs:6:    public static string? FromStudentId(string? id) => id is { Length: > 0 and <= 64 } && Regex.IsMatch(id, @"\A[0-9]+\z") ? id + "@zu.edu.jo" : null;
.\UniSphere\Services\StudentEmail.cs:7:    public const string Error = "Use your numeric student number followed by @zu.edu.jo.";
.\UniSphere\wwwroot\images\campus\SOURCES.md:7:| `farouq-building.jpg` | [University photograph](https://www.zu.edu.jo/UploadFile/News/images/Img_4201238_18.jpg), [accompanying IT faculty article](https://www.zu.edu.jo/ar/NewsForm/NewsDetails.aspx?id=4118) | Farouq signage and IT faculty signage are visible. Used on the Farouq card. |
.\UniSphere\wwwroot\images\campus\SOURCES.md:8:| `zarqa-campus-view.jpg` | [Official university campus image](https://www.zu.edu.jo/MainFile2021/ar/images/SliderImages/c1.jpg) | Courtyard, university signage, flags and campus buildings. Home hero and explicitly labelled general campus photographs on other Directory cards. |
.\UniSphere\wwwroot\images\campus\SOURCES.md:9:| `zarqa-university-gate.jpg` | [University photograph](https://www.zu.edu.jo/UploadFile/News/images/102218412.jpg), [university news article](https://www.zu.edu.jo/ar/newsform/NewsDetails.aspx?id=5468) | Main gate with Zarqa University signage. Home university identity section. The article concerns Education accreditation, but this image is the university entrance, not the Education faculty building. |
.\UniSphere\Views\Account\_StudentIdInput.cshtml:6:        <span id="student-email-suffix" class="input-group-text">@@zu.edu.jo</span>
.\UniSphere\Services\LostAndFound\UniversityCardContact.cs:9:        && Regex.IsMatch(studentNumber, @"\A[0-9]{9}\z") ? studentNumber + "@zu.edu.jo" : null;
.\UniSphere\Views\Account\Register.cshtml:27:                        <div class="input-group student-email-control" dir="ltr"><input asp-for="StudentId" class="form-control" inputmode="numeric" pattern="[0-9]+" maxlength="64" autocomplete="username" aria-describedby="student-email-suffix student-id-help" /><span id="student-email-suffix" class="input-group-text">@@zu.edu.jo</span></div><small id="student-id-help" class="text-secondary">@T["Enter your Student ID. Your university email is generated automatically."]</small>
```
