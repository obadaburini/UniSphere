# Portfolio documentation review — 21 October 2026 (before publication)

All 14 projects were reviewed locally. Five READMEs were created and nine updated. Existing custom documentation and screenshots were retained for Store, MessageMe, and HealthTrack; edits to those READMEs are limited to selecting representative galleries and clarifying review scope. Job Tracker's existing screenshot work was reused, while its remaining Vite template prose was replaced with source-based documentation.

No commits, pushes, dependency upgrades, or Git history rewrites were performed by this pass. Each public repository remains an independent local Git clone under the ignored artifacts/portfolio-repositories directory. The final check observed staged README/screenshots and earlier photo changes in the parent UniSphere repository; this pass did not run git add or change that staging state. The independent public clones have no staged changes. Everything remains local for owner review.

## Per-project results

“Run” means a real process/interface was exercised to the extent stated. It does not mean every feature or external integration passed. “Before” counts existing application screenshots, not logos/product assets or original PDFs. “Selected” counts images embedded in the final README. All documentation is complete for this review; runtime blockers are explicitly documented rather than repaired beyond scope.

| Repository | README | Actual run | Before | New / selected | Build | Documentation | Problems / blockers | Next action |
| --- | --- | --- | ---: | --- | --- | --- | --- | --- |
| UniSphere | Created | Yes: registration, directory, navigator on isolated LocalDB | 0 | 3 / 3 | Passed; 0 warnings/errors | Current modules, OTP, architecture, configuration, screenshots | Live SMTP, Azure storage/OCR and authenticated live workflows not verified; capture DB had no saved walking graph | Review README/gallery; configure and test external integrations separately |
| ArabicNumberGrammar | Created | Yes: form and two actual submitted results | 0 | 3 / 3 | Passed | Number range, user-supplied noun forms, composer and setup documented | Historical bin/obj files already tracked; full linguistic coverage not tested | Review wording; consider grammar tests and tracked-output cleanup in a separate change |
| job-tracker | Updated; useful screenshots retained | Partial: compiled frontend sign-in rendered | 8 | 0 / 4 | Client and server passed after Prisma generation | Replaced framework template; explained localStorage vs API boundary | No configured PostgreSQL/SMTP; account/email tests stop at missing DATABASE_URL/JWT_SECRET | Configure a dedicated test backend and verify account/email integration |
| HealthTrack | Updated narrowly | Partial: current login rendered; older authenticated demo captures reused | 14 | 0 / 5 | Build passed; 7 existing tests passed | Existing setup/security material preserved; representative gallery selected | Current review did not repeat the earlier full database/doctor/patient audit | Review selected gallery and configure local SQL before further authenticated tests |
| store_app | Updated narrowly | Yes: release web catalog rendered | 7 | 0 / 4 | Release web passed | Existing detailed README preserved; four existing captures selected | Native builds not checked; no checkout/backend by design | Review existing images; keep payment/order features out of claims |
| messegeme_app | Updated narrowly | Yes: existing explicit local demo rendered | 7 | 0 / 4 | Demo release web passed | Existing Firebase/demo instructions preserved; four captures selected | Live Firebase, deployed rules, and native targets not validated | Configure Firebase separately; demo images are labelled as demo |
| traviling_app | Updated from template | Yes: categories, trip list, trip details | 0 | 3 / 3 | Release web passed | Static catalog, filters/favorites and state limits documented | Remote photography needs internet; some photo-overlay text has low contrast | Review captures; accessibility improvements can be a separate UI task |
| invoice | Created | No: no Android target available | 0 | 0 / 0 | Debug APK passed | Java/XML prototype and non-persistent behavior documented | No configured AVD; 0 connected targets. AGP/SDK/Gradle compatibility warnings | Run APK on an emulator/device; capture login, menu, invoice form |
| HotelManagement | Created | Yes: interactive console flow through normal exit | 0 | 0 / 0 | Direct javac build passed on JDK 21 | Real workflow, run commands and observed calculations documented | Existing date/Scanner/output issues; NetBeans metadata requests Java 22; no terminal image captured | Optionally capture a synthetic terminal session; repair logic in a separate change |
| ekhtibar_app | Updated from template | Yes: seven-answer session and completion dialog | 0 | 3 / 3 | Release web passed | Seven local questions, progression, score, reset documented | Native targets not checked; state is not persistent | Review three real captures |
| tataboq_app | Updated from template | Yes: initial state and a matching pair through actual taps | 0 | 2 / 2 | Release web passed | Random redraw behavior documented accurately | No score/history/levels; native targets not checked | Review initial and success captures |
| naghamat_app | Updated from template | Yes: screen rendered and ringtone row clicked | 0 | 1 / 1 | Release web passed | Seven local MP3 buttons and shared player documented | Audible playback/device behavior not verified; no visible progress state | Listen on a real device/browser; one image represents the single-screen UI |
| betakati_app | Updated from template | Yes: web UI rendered; contact contents withheld | 0 | 0 / 0 | Release web passed | Static profile scope and privacy boundary documented | Embedded personal contact/profile data prevents a public screenshot in this pass | Prepare an approved public/synthetic profile, then capture the real screen |
| pharmacy | Created | No database execution; SQL*Plus availability checked | 0 | 1 diagram render / 1 | Not executable as supplied; Oracle DB not configured | Tables, relationships, files, SQL concepts, actual ER and defects documented | Invalid FK target, annotation syntax, query/schema mismatch and role assumptions | Review/correct SQL in a disposable Oracle training schema; never use published old passwords |

## Totals

- Repositories processed: **14**.
- READMEs created: **5** (UniSphere, ArabicNumberGrammar, invoice, HotelManagement, pharmacy).
- READMEs updated: **9**, including three narrowly edited existing custom READMEs.
- Existing application screenshots before review: **36**; original screenshot files were retained.
- Existing screenshots selected and reused: **17**.
- New real application screenshots retained: **15**.
- New image rendered directly from the original pharmacy ER PDF: **1**, counted separately from application screenshots.
- Images selected in final README galleries: **33** (17 reused + 15 new captures + 1 ER render).
- Projects with an actual UI/process exercised: **12**, with partial-service scope called out in the table.
- Projects without runtime/database execution: **2** (invoice: no Android target; pharmacy: no configured Oracle training database and source SQL defects).
- Manual capture needs: **invoice** on an Android target; **betakati_app** after preparing an approved public profile. A **HotelManagement** terminal image is optional; real execution observations are already documented.

New captures are in each repository's docs/screenshots folder. No UI was invented for console/database projects. No screenshots were created by rendering mock account data into a replacement interface. MessageMe uses its existing, visibly labelled product demo mode; existing Job Tracker/HealthTrack images retain their earlier synthetic-demo provenance.

## Validation and change boundaries

Every README image path and local link resolves. Selected images were visually inspected for relevance and private information. git diff --check passed for all 14 repositories. Generated Flutter registrants and tracked .NET build output changed during validation were restored to the repository versions, including Windows line endings. Two small ignore files exclude new local build output for ArabicNumberGrammar and HotelManagement; existing tracked outputs were not removed from history or staged for deletion.

UniSphere's pre-existing directory/photo changes were preserved: CampusDirectory.cs, Directory.cshtml, campus/SOURCES.md, and six building photographs. They are separate from this documentation work. The only application-source change introduced in the public clones is the explicitly authorized pharmacy credential sanitation; other changes are documentation, real captures, and the two ignore files. No dependency lockfile changes remain.

UniSphere's solution built with **zero warnings and zero errors**. **494 CampusChecks** and **181 CampusPathChecks** passed using their explicit --isolated-localdb modes, which create uniquely named disposable LocalDB databases. The original default-mode check invocation was rejected by automatic approval review because it could fall back to configured data and mutate it. Source inspection established the safe isolated mode, which was then approved and used. No approval is needed to use the completed results; no shared application database was used by those checks. The LostAndFoundChecks executable was built but not run in this review.

HealthTrack's build and seven existing tests passed. ArabicNumberGrammar built and returned two actual form results. Job Tracker client/server builds passed after generating the ignored Prisma client; its account/email tests were attempted without service configuration and stopped at environment validation, so they are not reported as passing. All seven Flutter projects produced successful web release builds, with MessageMe using its explicit demo flag. Invoice produced a debug APK. HotelManagement compiled and was exercised interactively through check-in, employee tasks, restaurant ordering, product add/list, and exit.

The capture-only UniSphere database used a separate LocalDB name and existing application migrations. It was not the user's normal application database. Temporary capture servers were stopped after review. Build products, helper scripts, and validation JSON stay under ignored artifacts; they are not application deliverables.

## Security and privacy findings

Literal Oracle training-account passwords were found in pharmacy/1 PROJECT TABLE.txt. With the owner's explicit approval, the current local SQL source was sanitized: SQL*Plus ACCEPT uses hidden input; verification/echo are disabled; CONNECT requests a password interactively. No old password values are reproduced here. Old literals no longer match the current pharmacy text files. The actual ER PDF, additional PDF text, and Visio XML did not match those known old credentials; text matching cannot rule out every possible secret in image-only content. Only the inspected ER diagram was rendered into the gallery.

If the old published Oracle credentials remain in use, rotate them in the relevant database. Git history is unchanged, so sanitation of the working copy does not purge older commits. The README documents this limitation.

Betakati embeds personal profile/contact content. It was not copied into documentation, logs, or screenshots and was not changed without authorization. Live credentials and service configuration were not invented to bypass missing integrations. Review existing private configuration and historical data separately before public distribution.

A signature scan reviewed **743 source/document/config text files** and found no high-confidence private-key, GitHub-token, AWS-access-key, Google-API-key, or Slack-token signatures. This is a limited signature check, not a guarantee that every secret is absent. All selected screenshots were also visually reviewed.

## Local review copies

The exact checkout inventory is retained in the owner's local review copy and is intentionally excluded from this public document. Each clone remains independent and excluded from the UniSphere repository.

Review this report and the READMEs before choosing any commits or publication. This pass has not sent changes to GitHub.
