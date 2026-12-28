# Lost & Found and Admin refinement — 26 September 2026

This continues the existing uncommitted implementation. The latest request supersedes the earlier requirement to crop uploaded cards: **document detection and perspective correction are camera-only**. No commits, pushes, database migrations, or changes to the running application's database were made.

## Result

- **Card uploads:** validate extension, MIME and raster signature; decode and normalize the complete image to JPEG; show a full-image preview with Use Photo / Choose Another. No boundary detection, worker, crop, or perspective transform runs for uploads. Visible background and missing edges do not block selection. The existing server validation and OCR still decide whether a submitted image is a readable university card.
- **Card camera:** a local OpenCV worker detects convex four-corner card candidates at up to 640px, throttled to one analysis every 400ms. Corner indicators follow the detected coordinates with interpolation and CSS transitions, accounting for the displayed video's cover scaling. Exposure, sharpness, corner motion and consecutive stable frames gate one automatic capture. Manual capture remains available. A four-point perspective transform produces the card preview before acceptance. Retake restarts detection; preview, close, cancel, backgrounding and navigation stop camera tracks. Permission and HTTPS failures offer image/device-camera fallbacks.
- **Normal items:** uploads retain their normal flow; camera captures manually without a card overlay, document worker, auto-capture or crop.
- **Formats:** JPEG, PNG and WebP are actually decoded and emitted as JPEG with matching MIME/extension. Limits remain 5 MB, 12,000px per side and 60 MP, with output bounded to 2400px without upscaling. Server normalization removes metadata and flattens transparency on white. Browser-decodable HEIC/HEIF is converted; otherwise the user gets clear JPEG/PNG conversion guidance. There is no server HEIF decoder. A phone-converted JPEG with a stale HEIC filename is supported.
- **OCR/privacy:** the existing OCR service receives normalized image bytes. Name, nine-digit student number and major remain primary; Faculty is optional on create and edit. Authorization, ownership, antiforgery, protected card storage, delivery behavior and card-first Admin ordering are preserved.
- **Teams:** the Admin-only link targets the actual owner's university email and includes an escaped `message` draft in the current website language. Missing names use a neutral greeting; invalid numbers produce no contact link. The same message is always visible with Copy Message. Clipboard failure selects the text for manual copying. Nothing is automatically sent.
- **Admin design:** a scoped stylesheet inherits the existing theme palette. The dashboard uses existing model counts, compact summary cards, Lost & Found actions, campus availability and the existing optional transportation section. Detail pages use two columns on desktop and one on mobile, bounded images, grouped facts and contact/actions. Shared Admin forms, tables, cards and navigation have consistent spacing, borders and controls. Student/public pages do not load Admin CSS.
- **Shared foundation:** existing Bootstrap and responsive rules remain in use. Permanent mobile-first instructions are in `.github/copilot-instructions.md`. The shared resource translates كلية الزرقاء التقنية المتوسطة as “Zarqa Technical Intermediate College,” preserving Arabic.

## Files

Modified application files:

- `.github/copilot-instructions.md`
- `UniSphere/UniSphere.csproj`
- `UniSphere/Services/LostAndFound/{UniversityCardReader,LostAndFoundImageStorage}.cs`
- `UniSphere/Areas/Admin/Controllers/LostAndFoundController.cs`
- `UniSphere/Areas/Admin/Views/Dashboard/Index.cshtml`
- `UniSphere/Areas/Admin/Views/LostAndFound/{Index,Details,Setup}.cshtml`
- `UniSphere/Views/LostAndFound/Form.cshtml`, `UniSphere/Views/Shared/_Layout.cshtml`
- `UniSphere/Resources/SharedResource{,.ar}.resx`, `UniSphere/wwwroot/css/lost-and-found.css`

New application files:

- `UniSphere/Services/LostAndFound/UniversityCardContact.cs`
- `UniSphere/Views/LostAndFound/_CameraCapture.cshtml`
- `UniSphere/wwwroot/css/{admin,responsive,lost-found-camera}.css`
- `UniSphere/wwwroot/js/{admin-card-contact,lost-found-camera,card-readiness,card-processor,card-processor-worker}.js`
- `UniSphere/wwwroot/lib/opencv/{opencv.js,LICENSE,SOURCES.md}`

Regression fixtures and browser runners were updated under `tests/UniSphere.LostAndFoundChecks` and `tests/UniSphere.CampusChecks`. New checks include photo decoding, real worker perspective processing, readiness and the camera/Admin browser matrix. Previous Campus Navigator changes remain intact; see `NavigatorReferenceReview.md`.

## Validation and limits

Final verification:

| Check | Result |
| --- | --- |
| Main .NET 8 project build | 0 errors, 0 warnings |
| Lost & Found HTTP/provider/format/privacy regression suite | 328 passed |
| Razor rendering, language switching and resources | 167 passed |
| Public/student responsive matrix | 688 passed |
| Camera, upload, Admin and clipboard browser matrix | 444 passed |
| Existing Campus regression suite | 212 passed |
| Existing Campus routing/authorization suite | 93 passed |
| OpenCV detection/perspective checks | 9 passed |
| Readiness quality/stability checks | 8 passed |

The browser matrix covers 390px, 768px and 1440px, English/Arabic and light/dark; the public matrix also covers 1024px. The camera additionally passed an 844×390 landscape check. It verifies absence/entry/locking, single auto-capture, manual capture, retake, acceptance, stream cleanup, permission/HTTPS feedback, full-image upload dimensions/background pixels without creating a worker, normal item isolation, and Teams draft/copy behavior. Admin dashboard, detail, form and populated table fixtures are included. Browser fixtures use the actual compiled Razor views, project scripts and styles, and synthetic camera frames. They do not use real student card photos. Server checks use uniquely named disposable LocalDB databases; Azure OCR responses are mocked.

The main project is built into `artifacts/refinement-build` because the user's running application locks its normal binaries. Restart the application normally to load updated compiled views/backend code; the existing process was not stopped.

Real phones still need HTTPS testing for camera selection, focus, glare, low-contrast backgrounds, portrait/landscape rotation, performance and HEIC picker behavior. Geometric detection is not identity verification; OCR validates card fields. Actual tenant login, recipient resolution and draft insertion in Teams were not exercised. Microsoft documents the draft parameter, but an existing chat/client may behave differently; the copy fallback is always present.

## Dependency and protocol references

- [Microsoft Teams chat draft parameters](https://learn.microsoft.com/en-us/microsoftteams/platform/concepts/build-and-test/deep-link-workflow#deep-link-to-start-a-new-chat)
- [OpenCV perspective transformations](https://docs.opencv.org/4.13.0/dd/d52/tutorial_js_geometric_transformations.html); local Apache-2.0 license and download hash are in `wwwroot/lib/opencv`.
- [ImageSharp 3.1.12 package and license information](https://www.nuget.org/packages/SixLabors.ImageSharp/3.1.12)
- [Official university English usage](https://www.zu.edu.jo/en/NewsForm/NewsDetails.aspx?id=5873)

## ImageSharp upload hardening — 8 October 2026

Campus and Lost & Found uploads are limited to JPEG, PNG and WebP signatures, with TIFF and BigTIFF signatures rejected before ImageSharp is called. A metadata-skipping identification pass applies the existing 5 MB, 12,000-pixel-per-side and 60-megapixel limits before full decode. Only JPEG, PNG and WebP decoders are registered for this flow. EXIF remains available for orientation correction; ICC profile conversion and `IccProfile.Entries` access are not used, and the profile is discarded before image transforms/encoding.

This is application-level risk reduction, not a replacement for a fixed ImageSharp dependency. In 3.1.12, the ICC payload may still be encountered while ImageSharp extracts metadata during full decode, before the application can discard it; therefore the malformed-ICC allocation advisory is not claimed as fully mitigated. The TIFF-specific BigTIFF parsing, TIFF histogram-equalization and TIFF CCITT encoder paths are excluded by signature rejection, decoder restriction, and the absence of TIFF encoding or histogram equalization in this upload path. NuGet continues to report the package-level advisories for 3.1.12; see [GHSA-gwg2-r3hj-4w44](https://github.com/advisories/GHSA-gwg2-r3hj-4w44), [GHSA-j3p4-wp97-rph4](https://github.com/advisories/GHSA-j3p4-wp97-rph4), [GHSA-j9gm-c75j-xc9q](https://github.com/advisories/GHSA-j9gm-c75j-xc9q), [GHSA-jjfr-hcj7-qf5w](https://github.com/advisories/GHSA-jjfr-hcj7-qf5w), and [GHSA-wmxv-xphr-5c9g](https://github.com/advisories/GHSA-wmxv-xphr-5c9g).
