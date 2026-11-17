# Campus photographs

Update 2026-11-17: `user-supplied/allied-sciences-building.jpeg` was copied unchanged from the user's attached `WhatsApp Image 2026-11-14 at 6.53.27 PM.jpeg`. The user assigned it to the existing Allied Sciences destination (`building-ta`, code `ت`). The shared building image resolver supplies it to directory cards and building details for students and administrators.

Update 2026-11-04 (security cleanup): removed the unreferenced `journalism-law-building.png` in favor of the active `user-supplied/law-media-building.png`. Removed the unused `../auth/campus-background.png` and `../auth/campus-clean-background.png`; the current authentication background uses `zarqa-university-gate.jpg` through `auth-background.css`. Earlier provenance entries below describe historical assets retained in Git history.

Update 2026-11-04: `user-supplied/student-affairs-building.png` is the unchanged photograph attached by the user for the new Deanship of Student Affairs Building (`zu-student-affairs`). The Arabic building sign identifies the destination. The shared image resolver uses this photograph for student and administrator views, with administrator uploads retaining priority. Directory thumbnails focus at center 48% to show the sign and entrance.

Update 2026-11-04: `user-supplied/zarki-theater.png` and `user-supplied/presidency-building.png` were copied unchanged from the two images attached in chat, in that order. They are assigned to the existing Zarki Theater (`zu-zarki-theater`) and University Presidency (`zu-presidency`) destinations through `CampusDirectory.BuildingImage`, shared by student and administrator views. Administrator uploads retain precedence. Directory thumbnails focus on the buildings at 60% and 65% vertically, respectively; the source images retain their full portrait dimensions. No database change is required.

Update 2026-10-26: `user-supplied/technical-college.webp` uses the user's replacement image `20ba316b-863f-4c1a-a9ff-061b0afb272d.png`, supplied in chat. The supplied replacement was already edited to remove cars and improve image quality. It replaces the earlier `image0.jpg` selection; no generated variant from that earlier photograph is used. Converted to WebP at quality 86 without resizing or cropping, preserving the Arabic college sign and main entrance. Displayed only for the existing Technical College (`ReferenceKey: zarqa-technical`, primary code `ز`) through `CampusDirectory.BuildingImage`; administrator uploads retain precedence. No database update or migration is required. Directory and administrator cards use the same cover crop as other buildings, positioned at center 12% to retain the college sign. Building details and administrator previews preserve the full portrait and its proportions.

Update 2026-10-21: The original files `sports-hall.jpg`, `health-center.jpg`, `law-media-building.png`, and `campus-square.jpg` were copied unchanged from the user's `Desktop/صور كليات` folder. They match the sports hall, health center, Law/Media, and Square photographs supplied in chat and are displayed on those directory and administrator cards. Administrator uploads still take precedence.

The sports hall's previous database `ImagePath` is cleared once by campus seeding so this supplied file becomes the displayed image. The one-time marker preserves later administrator uploads.

Update 2026-10-21: `user-supplied/al-quds-hall.jpeg` and `user-supplied/islamic-bank.jpeg` were copied unchanged from the user's `Desktop/صور كليات` folder. They replace the temporary hall reconstruction and show the user's original auditorium and bank photographs. No generated bank photograph is used by the site.

Update 2026-10-21: An alternate copy of the courtyard photograph was retrieved from [22 الإعلامي](https://22ale3lami.net/assets/2022-05/images/38346_1758562228.jpg). The user clarified that this scene belongs to the Square rather than the Khwarizmi building. The site's Square card now uses the original file supplied by the user; the alternate copy is not used by the site.

Update 2026-10-21: the user supplied six additional building photographs, copied unchanged from their screenshots. These replace the general-photo fallback on the corresponding cards (administrator uploads still take precedence):

| Asset | Matching card | Supplied screenshot |
| --- | --- | --- |
| `library-building.png` | University Library | `Screenshot 2026-10-21 123020.png` |
| `engineering-building.png` | Engineering / Arts and Design | `Screenshot 2026-10-21 122836.png` |
| `admissions-building.png` | Admissions, Registration and Finance | `Screenshot 2026-10-21 122525.png` |
| `journalism-law-building.png` | Journalism / Law | `Screenshot 2026-10-21 122448.png` |
| `dentistry-building.png` | Dentistry | `Screenshot 2026-10-21 122807.png` |
| `qasasbeh-building.png` | Muath Al Kasasbeh | `Screenshot 2026-10-21 122710.png` |

The supplied `122759.png` is a tiny blank fragment, so it is not used. The captured browser tooltip in the Journalism/Law photograph was removed on 2026-10-21 at the user's request; the building signage remains. The older provenance notes below describe the original assets.

Downloaded from official Zarqa University servers on 2026-09-25 for this requested university project redesign. Original image content is unchanged; cropping is presentation-only (`object-fit: cover`). These are university photographs, not generated assets. Copyright remains with the original owner; no open-content license is asserted.

| Local asset | Official source | Verified use |
| --- | --- | --- |
| `farouq-building.jpg` | [University photograph](https://www.zu.edu.jo/UploadFile/News/images/Img_4201238_18.jpg), [accompanying IT faculty article](https://www.zu.edu.jo/ar/NewsForm/NewsDetails.aspx?id=4118) | Farouq signage and IT faculty signage are visible. Used on the Farouq card. |
| `zarqa-campus-view.jpg` | [Official university campus image](https://www.zu.edu.jo/MainFile2021/ar/images/SliderImages/c1.jpg) | Courtyard, university signage, flags and campus buildings. Home hero and explicitly labelled general campus photographs on other Directory cards. |
| `zarqa-university-gate.jpg` | [University photograph](https://www.zu.edu.jo/UploadFile/News/images/102218412.jpg), [university news article](https://www.zu.edu.jo/ar/newsform/NewsDetails.aspx?id=5468) | Main gate with Zarqa University signage. Home university identity section. The article concerns Education accreditation, but this image is the university entrance, not the Education faculty building. |

At the time of the original download, specific exterior photographs for Khwarizmi, Kasasbeh, Engineering, Journalism/Law, Supporting Sciences, Dentistry and the existing Technical College were not confidently verified. The later user-supplied replacements are documented above; buildings still lacking a specific photograph use the general courtyard photograph and say “General campus photograph.” No external image hotlinks are used in application views.

Update 2026-11-02: user-supplied BookShop photograph copied unchanged from Screenshot 2026-11-02 142838.png to user-supplied/bookshop.png. Used by the shared student/admin building image resolver; administrator uploads retain priority. The user-supplied authentication illustration was copied unchanged from Screenshot 2026-11-02 142419.png to ../auth/campus-background.png; transparency is CSS-only.

Update 2026-11-09: User-supplied Khwarizmi building photograph copied unchanged from 898650971_1391261319508748_3188733493214035547_n.jpg to user-supplied/khwarizmi-building.jpg. Used by CampusDirectory.BuildingImage for student and administrator views; administrator uploads retain precedence.
