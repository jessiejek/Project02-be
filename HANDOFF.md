# HANDOFF (updated 1 Dec 2026, Manila time)

Same file in all three repos (`Project02-Desktop`, `Project02-be`, `Project02-fe`).

**Reading order:** this file → `Project02-Desktop/docs/handoff/00-START-HERE.md` → `Project02-Desktop/CLAUDE.md`. The older numbered docs are background only. **If anything disagrees, this file wins**; if this file and `git log` disagree, the code wins.

**No passwords, keys or connection strings may go in any repo or in this file** (rule I-5). All three code repos were **publicly readable** on GitHub on 1 Dec 2026.

**If something isn't covered here, say "not found" and ask the owner; don't guess.**

---

## 0. TL;DR (1 Dec 2026)

- The system is **LIVE** at Grace Medical Clinic (one doctor and a front desk). **The doctor works on the same Windows laptop** where this is developed.
- **Who did what:** Mac Claude → Windows Claude (until 25 Nov) → **Grok (25–29 Nov, v0.2.46–v0.2.52)** → **Windows Claude again from 1 Dec** (owner: Grok was too slow).
- **Production:**

  | Part | Live version | Published (Manila) |
  |---|---|---|
  | Desktop | **v0.2.52** (`bf3dcd6`) | 29 Nov, 2:00 AM |
  | Backend | **`fe6bf2d`** (deploy succeeded) | 29 Nov, 1:36 AM |
  | Web | **`d4c32e1`** on `main` (Vercel itself not checked) | pushed 29 Nov, 1:41 AM |

- **Nothing is waiting to ship.** Every remote branch is merged into `main`. No database migration since 24 Nov.
- **Local only (1 Dec):** branch `chore/docs-and-tests-2026-12-01` in each repo: this doc update and test fixes. **No app code.** It needs no release.
- **Ship rules:** only when the owner says **"ship"**, only **9:00 PM–12:00 midnight Manila**, **never 8:00 AM–9:00 PM**. Refuse at the wrong time (rule I-2).

---

## A. System map

| Repo (github.com/jessiejek/…) | Purpose | Stack | What deploys production |
|---|---|---|---|
| `Project02-be` | API + database | ASP.NET Core **.NET 10**, EF Core. **SQL Server** in production (myASP.NET host, USA, FTP upload). **SQLite** for local dev. | A **push to `main`**. GitHub Action `deploy-backend.yml` applies missing migrations to the live database first (it refuses DROPs unless run by hand with `allow_destructive_db`), then uploads the app over FTP. **The live server is down for a few seconds.** |
| `Project02-fe` | Website (admin, staff, doctor, patient portal) | **Next.js 16**, TypeScript, **Vercel** | A **push to `main`** (about 1 min). Any other pushed branch only gets a Vercel *Preview* at a separate address. |
| `Project02-Desktop` | Desktop app "Clinic Node" for clinic computers, offline-first | **.NET MAUI 10**: WinUI (Windows, unpackaged; **the only platform users run**) + Mac Catalyst (still built by the release, not used). Folder `ClinicNode/`. Each computer has its own **SQLite**, synced with the server. | A **pushed tag `vX.Y.Z`** → `release-desktop.yml` (about 20–25 min). **Windows computers update themselves silently.** |
| `Project02-releases` | Public update feed `latest.json` + the last 3 installers | static files | Written **only** by the desktop release workflow (force-push to its `main`). Never touch it by hand. Not cloned on the Windows PC. |

**Who uses what (owner, 25 Nov 2026)**
- The clinic is **Windows only**: the doctor and front desk use the **Clinic Node desktop app on Windows**.
- The doctor also wants to use an **iPad**: there is **NO iPad app**. On the iPad she uses the **WEBSITE in Safari**.
- **Mac is NOT a user platform.** The release workflow still builds a Mac version (D), but nobody uses it.
- **All dev/QA work happens on the owner's Windows laptop** (`D:\sidequest\…`). The owner's Mac ("MacBoy") is no longer part of the workflow; a Mac build result is **no longer a workflow step**.

**How they connect**
- The web and the desktop both call the backend REST API (JWT sign-in), plus SignalR live events.
- **The desktop compiles against the backend's source.** Its projects reference `Project02-be`, and the cloud build checks out backend **`main`**. If a desktop change ever needs backend code, ship the backend first. **v0.2.46 needs none.**
- **Desktop offline-first design:**
  - `AddOnlineFirst<IInterface, ApiImpl, LocalImpl>`: try the server, and fall back to local SQLite if it can't be reached.
  - `SyncService` pulls and pushes clinic data.
  - `SchemaRepair` adds missing local columns.
  - Clinic settings reach the desktop through the sync aggregate `clinic_setting`.
- **Printing** is done locally on each computer: the desktop prints from its synced SQLite, the web from the API. The form layout must match **byte for byte** between web `src/lib/print-forms-html.ts` and desktop `ClinicNode.Core/Printing/ClinicFormsHtml.cs` (golden tests).
- **Patient files** (lab results, documents) are stored **on the backend server's disk**, never in Git, Vercel or the desktop.
  - Folder: `App_Data/uploads/<patientId>/<bookingId>/<unixMillis>-<sanitizedName>`.
  - The original name, title, visit and uploader are in the database tables `patient_lab_results` / `patient_documents`.
  - The deploy (`deploy/publish.sh`) uploads files one by one and **never deletes or mirrors** that folder.
  - **There is no backup schedule yet.**

**Run locally** (Windows PC paths: `D:\sidequest\…`)

| What | How | Notes |
|---|---|---|
| Backend | `dotnet run --project src/ClinicApp.Api --no-launch-profile` with env `ASPNETCORE_ENVIRONMENT=Development`, `Database__Provider=Sqlite`, `ConnectionStrings__DefaultConnection=Data Source=<temp file>.db`, `Jwt__Secret=<random 48 bytes, base64>`, `ASPNETCORE_URLS=http://localhost:5055` | Development seeds **fake** accounts `admin@ / staff@ / doctor@ / patient@clinic.test`. Their password is the constant `DevPassword` in `src/ClinicApp.Infrastructure/DevDataSeeder.cs`. Never type it for the owner; point him to the file. |
| Web | `npm install`, then `npm run dev` (env names in `.env.example`) | Needs **Node 20+**. The Windows PC's default is Node 16, but `%LOCALAPPDATA%\nvm\v22.12.0\node.exe` is there: run `next dev --webpack` and the tests with it. |
| Desktop dev build | `dotnet build ClinicNode/ClinicNode.App/ClinicNode.App.csproj -f net10.0-windows10.0.19041.0` | Mac target only on a Mac. Tests: `dotnet test ClinicNode/ClinicNode.Tests` and `dotnet test ClinicNode/ClinicNode.Api.Tests`. **Never `dotnet test ClinicNode.slnx` on Windows** (it tries the Mac target and errors). |
| **Desktop QA copy** (safe on the doctor's laptop) | Worktree `D:\sidequest\Project02-Desktop-qa`. Its `Platforms/Windows/Package.appxmanifest` Identity Name is changed to `ph.clinicnode.qa` (own data folder; **never commit that**). Copy changed files in from the main checkout **and touch their timestamps**, then publish: `dotnet publish ClinicNode/ClinicNode.App/ClinicNode.App.csproj -f net10.0-windows10.0.19041.0 -c Release -r win-x64 --self-contained true -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -p:ClinicWindowsOnly=true -p:ApplicationId=ph.clinicnode.qa -o C:\Users\Public\ClinicNodeQA\app-qa`. Run `C:\Users\Public\ClinicNodeQA\app-qa\ClinicNode.App.exe` with env `CLINIC_NODE_CLOUD_URL=http://localhost:5055`. | Talks only to the local fake-data backend. **The doctor's real app is `%LOCALAPPDATA%\Programs\Clinic Node\ClinicNode.App.exe`. Never stop or touch it.** When stopping a QA app, filter processes by the path `C:\Users\Public\ClinicNodeQA\`. |
| Sample data (QA server) | Fake patient **"Ana Santos"** has a visit on **2026-11-25** with 2 prescription lines, a lab request (CBC, Chest X-ray PA) and an issued medical certificate. That visit also has test uploads. | Only on the local SQLite QA database (Claude's temporary folder). It may not exist on another machine; recreate it through the app if needed. |

---

## B. Work done per repo

**How the sessions were told apart (inferred from git):**
- The Windows PC cloned the repos on 23 Nov (desktop and backend 09:10–09:16, web 24 Nov 19:45).
- Commits recorded as `commit:` in this clone's reflog = **Windows Claude session**.
- Everything that came from GitHub = **Mac Claude session**.

### Project02-Desktop

**Mac session (inferred from git), newest first**
- **24 Nov**, pulled here at 19:45:
  - Hand-over docs + `CLAUDE.md` (1606bdc).
  - Templates search-box detach (e3ce743).
  - Queue numbers carry on from the last number, with no reserved blocks (504e254).
  - Admin waiver gives no receipt number (15deedb).
  - Print work: "Include PTR in print", off by default (009207d, 303620a); A5 default (0d05d44); "Preparing the print…" (c0d9c2e); licence number (c01a63f); crisp form pictures (733213b); lab request on A5 with the clinic's tests (93139c0, 67dedc1); Admin > Settings > Printing (54b62fe, 31199ca).
  - Set-password wording (215f3b6).
- **23 Nov:** Windows crash hardening, "0.2.29/0.2.30" (ddef562, b308064, a96767b).
- **22–23 Nov:**
  - OTA updates: signed feed, one-click update, Updating page (1b9efe2 … 89385ed).
  - Release CI (fb61e38); Windows Setup.exe (975065a); Mac DMG (4357886).
  - Profiles (bad301c, f0b86ac, ddd4aae).
  - Speed: HTTP/2, shared connection pool (9454bd6, 3d7615b).
  - UI polish (3bf6622, df46d86, 69973d6).
  - Sign-in fix (f2d5012).
- Older: phases 1–4 (offline mode, sync, review items, patient merge). See `git log`.

**Windows session**

| Commit | Date | What | Why |
|---|---|---|---|
| 394cb0a | 23 Nov | Walk-in no longer goes blank after registering or picking a patient; bigger consult area | WinUI two-parents crash |
| 22908cf | 23 Nov | Chart visits sorted by date and time | owner |
| e17d154 | 24 Nov | Templates: no crash switching tab / All tabs / Cards | 0xC000027B |
| fa7d6f8 | 24 Nov | Doctor "Walk-In" in the menu; Cancel booking with reason radios (Patient left / changed mind / Duplicate / Others + 5+ characters) on Today, Appointments and the appointment page; faster "Mark all reviewed" | owner |
| 8250433 | 24 Nov | Admin > Settings > Payments: mark paid when the doctor completes | owner |
| 1266b28 | 24 Nov | Admin > Settings > Consultation: which parts are required (default Clinical notes; fee always) | doctor didn't want vitals required |
| ec1bcf3, a0822d1 | 24 Nov | START-HERE notes v0.2.44 / v0.2.45 (**a0822d1 = v0.2.45 = GitHub `main`**) | docs |
| 7665d5b | 25 Nov | Template editor opens in the app frame and closes however it was opened (`LeaveAsync`); opt-in QA `TemplatesLiveServerQaTests.cs` | "PopAsync is not supported" after Delete |
| 43c28cc | 25 Nov | Review round 1 fixes (editor never stuck, one redraw, QA cleanup) | code review |
| 93409be | 25 Nov | Review round 2: `StaffDialog` closes first, then answers; `LeaveAsync` un-sticks; one editor per double-tap | likely root cause of the overlay editor |
| 5a454cf | 25 Nov | First version of upload + Reprint + "Patient chart" button; `IApiClient.UploadAsync`, `IDoctorPatientsService.UploadFileAsync` | owner |
| e3b0478 | 25 Nov | `IPrintDocumentFactory.PrescriptionGroupAsync`: print one chosen prescription group | review: only the newest group printed |
| 4bf153a | 25 Nov | **Uploads tagged to ONE consultation**: `ChartFile.BookingId`; Lab Orders "Upload results" in the title bar + 75/25 split; chart visit "Results & files"; no uploads on dead visits; Reprint button in the left panel; "Patient chart" opens without the booking; review round 3 fixes | owner: "Nov 25 result stays in Nov 25" |
| dddf74a | 25 Nov | All pop-ups close first, then answer, and can't be dismissed while sending (`ModalClose.cs`) | owner: "I asked you to fix those" |
| c06a80b, 3c17dc2 … 895dceb, 01947a4 | 25 Nov | START-HERE + HANDOFF.md | docs |
| 5560dd1 | 25 Nov (Grok) | START-HERE rule 8: say the Manila time before every ship step; never ask "are you sure?" | owner |
| 2283986 | 25 Nov (Grok) | `PatientFileUpload.cs`: several files with no suggested title pre-fill **"Lab results <visit date>" / "Documents <visit date>"** (still editable; "(1 of 3)" per file). Same rule as the web. **Not compiled yet** (box is Linux): build-check on the Windows laptop (dev build + QA copy) | owner, J-1 finding |
| b6a74bc | 25 Nov (Grok) | Chart **New Prescription / Copy** into a visit that already has a prescription asks **"This visit already has a prescription. Replace it?"** (Cancel / Replace; Cancel = nothing saved), same as the web. **Not compiled yet** (App layer, box is Linux) | owner: fix all for tonight |
| b79fe4a | 25 Nov (Grok) | "Consultation saved" fee line: no typed amount = the **live total** (what Complete charged, ₱400 after switching to Follow-up), not the fee computed when the visit opened (₱500). Same as the web. **Not compiled yet** | owner |

**Local `main` = `5a454cf`** (4 commits ahead of GitHub `main` `a0822d1`; never pushed). **Handoff branch = local `main` + everything after**, pushed.

### Project02-be
- **Mac session (inferred from git):**
  - Self-registration closed by default (1e40297, `Registration__PatientSelfSignUp`).
  - Print settings table and endpoints (d555453, 7c94d5d, 91ecd0b).
  - Sync code-clash fix (c8d7537).
  - Set password (3031b19, a3ce92f); privacy-notice audit (81dfed3); auth rate-limit cap (4f608c6); profiles (79aa19b).
  - CI migrates the database before deploy (96e6949, 0c1e16a); gentler FTP (d29346b); forwarded headers (9f7813e); the doctor's own fee (f1c55b5); phase 4 review items and patient merge.
  - The **patient file upload endpoints** are older: `0706866`, **9 Sep 2026**, last changed 20 Nov.
- **Windows session:**
  - **6eee685:** auto-paid on complete (`ClinicSetting.AutoPaidOnComplete`, `PUT api/settings/auto-paid-on-complete`, `Billing/AutoPaidOnComplete.cs`, 4 tests).
  - **e4494a3:** `ClinicSetting.ConsultRequired` + `PUT api/settings/consult-required` (3 tests; **not enforced by the server**, the apps apply it).
  - A commit widening doctor check-in/cancel on the server (8b936f7) was **reset away**. The owner didn't want it.
- **25 Nov: no backend code change at all.** The handoff branch adds only `HANDOFF.md`.

### Project02-fe
- **Mac session (inferred from git):**
  - Web prints like the desktop (82c5719 and earlier).
  - Online registration closed (e1de8c1); Set password (19b52ca); privacy notice (df2f206).
  - Profiles (4b0bf3c, 20aaaa9); Sync review page (0fdcda1).
  - Consult shows all steps (2367b13); stale-form protection (3b97d98).
- **Windows session:**
  - **d50f752:** Payments tick box.
  - **bd0f449:** Consultation tab (= live web `main`).
  - **25 Nov, on the handoff branch:**
    - **`2e42d58`:** the desktop's upload / Reprint features on the website.
    - **`682d9e2`:** web code review fixes (8 findings).
    - **`4d033ac` (Grok, 25 Nov):** several files with no suggested title pre-fill "Lab results <visit date>" / "Documents <visit date>" (`lib/visit-upload.ts` `defaultUploadTitle`, same rule as the desktop); upload times shown in **Manila time** (`formatUploadedManila`, `timeZone: "Asia/Manila"`) in the Lab Orders "Uploaded results" panel and the chart's Results & files line (were raw UTC); 2 new tests.
    - **`05e9770` (Grok, 25 Nov):** fixed the 2 ESLint `react-hooks/set-state-in-effect` errors (`VisitFilesPanel.tsx`, chart Reprint check in `doctor/patients/[id]/page.tsx`): the state reset now runs right after the effect instead of inside it. No behavior change; eslint 0 errors on the touched files, `tsc` clean, same 13 old test failures.
    - **`1a83ebf` (Grok, 25 Nov) Sig line:** chart Print Preview, consultation View, Patient history and the patient's Prescriptions page show the printed form's text (`lib/rx-preview.ts`, using `print-forms-html.ts` `sigFreeText` + `rxDisplayName`): "Amoxicillin 250mg/5mL #1 bottle · Sig. PO Take 5 mL…" (was "Sig. <strength> <instructions>"). The patient's own print now includes the route. Printed form output unchanged.
    - **`cde95ec` (Grok) "Consultation saved" fee:** saved amount, else the form's amount at Complete, else the booking fee (`lib/clinical/saved-fee.ts`). Was the booking fee loaded at page open (₱500 vs ₱400). The View mode of older visits still uses the booking's fee from the server.
    - **`107bfdb` (Grok) prescription overwrite:** `PrescriptionForm` checks the visit (`GET /api/prescription-groups?bookingId=`) before Confirm & Save when it didn't load that visit's prescription itself; if one exists it closes the confirm pop-up and asks **"This visit already has a prescription. Replace it?"** (Cancel / Replace). Cancel = nothing saved; Replace = the pop-up closes, then saves. No question when the visit has none or when editing that prescription. **Not covered:** the consultation's silent autosave/flush (no pop-up there); it only replaces when another computer created the visit's prescription after the page opened.
    - **`185e7fe` (Grok) iPad print pop-ups:** `lib/print-window.ts` `printAfterLoading`: the print window opens IN the tap with "Preparing the print…", then the data loads and the print is written into that window (`printHtml` / `printForm` take it via `takeReservedPrintWindow`). Nothing to print = the window closes and the real message shows. Blocked = alert "The print window was blocked. Allow pop-ups for this site (iPad: Settings → Safari → turn off Block Pop-ups), then try again." Used by: chart Reprint lab request / certificate, Print Preview, appointment Print Rx / Labs, consultation Print Rx / Labs and Confirm & Print certificate, prescription form Print. The desktop app's hidden-frame print is unchanged.
    - **`e6093c2` (Grok):** the 2 old `set-state-in-effect` lint errors in `consultation2/[bookingId]/page.tsx`, no behavior change.
    - Plus `HANDOFF.md` commits.

---

### Grok session, 25–29 Nov 2026 (all shipped)

Work was tracked by "GAV" numbers in the commit messages. `git show <hash>` has the full reason for each.

| What | Backend | Web | Desktop | Shipped in |
|---|---|---|---|---|
| Upload title pre-filled; upload times in Manila time (web) | – | 4d033ac | 2283986 | v0.2.46 |
| Old bugs: Sig line, "Consultation saved" fee, "Replace it?" prescription question, iPad print windows | – | 1a83ebf, cde95ec, 107bfdb, 185e7fe | b6a74bc, b79fe4a | v0.2.46 |
| **GAV-2** Needs attention grouped by visit date (30 days) | – | c7d9587 | 6cc9794 | v0.2.46 |
| Doctor **Mark received** (cash, exact amount, no OR); the second save of a payment gets 409; offline payments audited on sync | 6267a4d, 8225d49, 2b39a80 | 7735765, 8c29d90 | 46ab544, a328346 | v0.2.46 |
| **GAV-4** Earlier-day patients, Move to today; 4b own "Earlier days" card; 4c lists fold; web "Take a picture" | ae1038e | f7e064e, a85835f, 030d5a5 | 3401f5a, f0d14f4, 985c474 | v0.2.47–v0.2.49 |
| **GAV-8** old queue-number blocks refused (410), so a day can't start at R-041 again | 67b8d70 | – | – | 26 Nov deploy |
| **GAV-10** Edit patient details (consult header + chart) | – | 2f71932 | afbf808 | v0.2.49 |
| **GAV-11** Wrong patient? moves ONE visit to a new or existing patient | ac9cc68 | 5ce23b8 | 3466914 | v0.2.49 |
| **GAV-12** Merge to existing patient (doctor + admin; admin Unmerge) | 8ff3974, 549d893 | 4369816 | aa7a6eb | v0.2.49 |
| **GAV-14** bigger A5 prescription, up to 6 medicines per page | – | b2a13aa | c36107b | v0.2.49 |
| Follow-ups due today: own reminder card, never queued | – | 2232e17 | 9b4011a | v0.2.50 |
| Medical certificate: Print as **Paragraph \| List**; List = Numbers or Bullets | – | 05bf41f | 0df7817 | v0.2.51 |
| Long prescription: header and footer on every page | – | f94a16b | a2e4943 | v0.2.52 |
| Medicines keep the order entered (lines stamped 1 ms apart, no column) | fe6bf2d | d4c32e1 | bf3dcd6 | v0.2.52 |

### Windows Claude, 1 Dec 2026 (local branch, not pushed)
- **Tests only:** print-form comparison ignores line endings; two sync sign-in tests use the current date (the fake server's 21 Nov date had passed the 7-day offline limit); the offline queue test follows the 24 Nov rule (day starts at R-001); four backend queue-clash tests follow the 21 Nov rule (a printed number is never renumbered, only flagged).
- **Docs:** this file and START-HERE.

---

## C. Database

**How it deploys**
- Only the backend has a real schema: EF Core migrations in `Project02-be/src/ClinicApp.Infrastructure/Migrations/`.
- A push to backend `main` applies the **missing** migrations to the live SQL Server **before** uploading the code. Because of that window, **migrations must be additive.**
- Local dev uses SQLite. Each desktop has its own SQLite `clinic-node.db`, kept in shape by `SchemaRepair`.
- **No database change is part of the next release.**

| Migration (Project02-be) | What | Production |
|---|---|---|
| `20261124143644_AddConsultRequired` | `clinic_settings.consult_required` (nullable text) | **Applied 24 Nov** (deploys 145/146) |
| `20261124120624_AddAutoPaidOnComplete` | `clinic_settings.auto_paid_on_complete` (bool, default false) | **Applied 24 Nov** |
| `20261124005004_AddPrintConfig` | `print_configs` table | Applied (inferred from git: on `main`, and CI applies all missing migrations) |
| `20261122081514_AddPatientMergedInto`, `20261122080550_AddSyncReviewItems` | patient merge, sync review items | Applied (inferred) |
| `20261121*`, `20261120*` and older | cloud sync, OR-number unique, queue lanes, ICD-10, templates, Rx as-needed … | Applied (inferred) |

- Rules: **additive only.** A DROP needs the owner's OK, a backup, and the manual workflow tick.
- The owner can only run plain `SELECT`/`DELETE` in the host's SQL Studio (no transactions, `IF`, `THROW` or `SET`).

---

## D. Desktop

**What users get in v0.2.46**
- **Consultation:**
  - **"Patient chart"** button right after "Patient history". It saves first, then opens the chart **without** the booking, so prescriptions are read-only there.
  - Step **4. Lab Orders**: **"Upload results"** in the title bar; tests on the left 75%, **"Uploaded results"** on the right 25%.
- **Patient chart:**
  - Each visit's Details has **"Results & files"** (that visit only), with Upload result / Upload document.
  - The **Reprint** button sits under "Print patient card" (left panel).
  - The Lab Results / Documents tabs show which visit each file belongs to.
- **Templates:** no stuck or full-screen editor; a double-tap opens one editor.
- **Every pop-up** closes before the screen behind reacts, and can't be dismissed while saving.

**Build and packaging**
- **Release workflow `release-desktop.yml`** (tag `v*`), all-or-nothing:
  1. **Job `windows`** (`windows-latest`): checks out desktop + backend `main`, MAUI workload, Inno Setup, publish win-x64 self-contained, installer saved as an artifact.
  2. **Job `mac`** (`needs: windows`, `macos-latest`, Xcode 26.0): builds Mac Catalyst, signs `latest.json` (`UPDATE_SIGNING_KEY`), and **only as its last step** force-pushes the feed + installers to `Project02-releases` (`RELEASES_TOKEN`).
  - So **if the Windows job fails, the Mac job never runs; if the Mac job fails, nothing is published.** No half release.
  - **This means a Mac build failure blocks Windows updates too**, even though nobody uses the Mac app (A). **Keep the workflow as it is for now.** A Windows-only release workflow is a later job and **needs the owner's OK** first.
  - Backend checkout uses `BE_READ_TOKEN`.
- `build-windows.yml` is a manual Windows compile check only. It publishes nothing.
- **There is no safe Mac compile check without publishing.** Starting the release workflow by hand publishes. The Mac build of the 25 Nov changes will first be tried during the release, and the all-or-nothing design covers that (if it fails: nothing ships; fix and tag again, or ask the owner about the Windows-only workflow).
- Local scripts: `packaging/windows` (Inno Setup), `packaging/mac` (DMG + signing identity), `packaging/release`. See `packaging/README.md`.
- **Updater:** `ClinicNode.Core/Update/UpdateChecker.cs` installs **only a higher version** (`latest > current`). A rollback must be a **new higher version**.
- Feed: `https://raw.githubusercontent.com/jessiejek/Project02-releases/main/latest.json`. It's cached for about 5 min, so check the releases repo commits instead.

**Desktop config names:**
- `CLINIC_NODE_CLOUD_URL` (server address)
- `CLINIC_NODE_DEMO`
- `CLINIC_NODE_DEV_LOG`
- `CLINIC_NODE_UPDATE_FEED`
- `CLINIC_NODE_TEST_DROP_RESPONSES` (debug builds only)
- `CLINIC_QA_SERVER` (opt-in live QA tests, localhost only)
- `CLINIC_SYNC_IT_*`
- `CLINIC_REALDB_DIR`, `CLINIC_COPY_DIR`

Release builds default to the live server address, with demo off.

**Logs:** `errors.log` and `print-errors.log` sit next to `clinic-node.db` (Windows: the app's data folder; Mac: `~/Library/ClinicNode/`).

---

## E. Releases

**Live:** see section 0. **Next release:** none planned. The next desktop tag is **v0.2.53**.

**Release history since 25 Nov (workflow start, Manila)**

| Version | When | Inside 11 PM–midnight? |
|---|---|---|
| v0.2.46 | 25 Nov, 10:12 PM | no |
| v0.2.47 | 25 Nov, 11:54 PM | yes |
| v0.2.48 | 26 Nov, 7:11 AM | no |
| v0.2.49 | 26 Nov, 9:12 PM | no |
| v0.2.50 | 27 Nov, 8:10 AM | no (clinic hours) |
| v0.2.51 | 27 Nov, 10:50 PM | no |
| v0.2.52 | 29 Nov, 1:41 AM | no |

Backend deploys: 25 Nov 10:12 PM and 11:46 PM, 26 Nov 9:04 PM, 29 Nov 1:36 AM. Rule I-2 was not changed; the docs record no exception for these.

**Held back on purpose**
- `SyncResultPage` ("Sync now" progress) still answers before it closes. Decide with the owner.
- The server does not enforce the app-only upload rules (no dead visits, 10 files, title).
- Mac A5 paper default; backups; faster hosting; a Windows-only release workflow (needs the owner's OK).

**Checklist (only after "ship", only 9:00 PM–12:00 midnight Manila; say the Manila time before each step)**
1. ☐ The owner has seen the change (QA copy or local web), or said ship anyway.
2. ☐ `git fetch` in every repo that ships; the branch must fast-forward onto GitHub `main`.
3. ☐ Build on Windows: `dotnet build ClinicNode/ClinicNode.App/ClinicNode.App.csproj -f net10.0-windows10.0.19041.0` → 0 errors.
4. ☐ Tests → **0 failures** (section F). Web: `npx tsc --noEmit -p .`
5. ☐ **Order: backend → web → desktop tag.** The desktop build compiles against backend `main`. Skip a repo with no code change (a backend push restarts the live server).
6. ☐ Desktop: `git tag vX.Y.Z`, then `git push origin main vX.Y.Z`. Never `--all` / `--tags`. Wait 20–25 min and confirm the new commit in `Project02-releases`.
7. ☐ Smoke test after hours, then update section 0, the history above and START-HERE section 2.

**Rollback**
- **Desktop:** `git revert`, then a **higher** tag (the updater only installs newer versions). The last 3 installers stay in `Project02-releases`.
- **Web:** Vercel → Deployments → Promote the previous one, or revert + push.
- **Backend:** revert on `main` + push, in the window. Migrations are additive.

**Kept on purpose (don't remove)**

| What | Why |
|---|---|
| `IPrintDocumentFactory.PrescriptionAsync(bookingId)` | default = newest group; the consult screen and Today use it |
| Default interface methods `DownloadFileAsync` / `UploadFileAsync` / `DownloadAsync` / `UploadAsync` | offline = "needs Online mode"; test doubles need no change |
| `DoctorPatientChartPage.OpenAsync(…, tab: "reprint")` | opens the Reprint view (not a tab) |
| `ConsultSteps` defaults | null `consult_required` = Clinical notes; the fee is always required |
| Patient self-registration code | closed by `Registration__PatientSelfSignUp=false`, not deleted |
| The unreachable queue-block code after the 410 in `SyncController` | one-line undo (GAV-8) |
| `TemplatesLiveServerQaTests.cs` | opt-in; localhost only |

---

## F. Current state

**Tests and builds on the Windows laptop, 1 Dec 2026 (with the test fixes on `chore/docs-and-tests-2026-12-01`)**

| What | Result |
|---|---|
| Windows app build (`bf3dcd6`) | 0 errors |
| `ClinicNode.Tests` | **545 pass, 0 fail**, 6 skipped |
| `ClinicNode.Api.Tests` | **151 pass, 0 fail** |
| Backend | **573 pass, 0 fail** |
| Web | `tsc` clean. Unit tests can't run here (Node 16); on 25 Nov Grok reported 13 old failures |
| Mac | built by every release; not checked separately |

**Not recorded anywhere:** a Windows click-through or a real-iPad check of v0.2.46–v0.2.52. Claude has not clicked through them.

**Open issues:** no backups (database or `App_Data/uploads`); public repos; one page causes ~9 server 403s per load (not identified); web can't print the PTR; two offline computers can issue the same queue number (kept and flagged by design); Mac print defaults to US Letter; no password-reset email or uptime monitor; slow US host.

### Notes written 25–26 Nov (history)

The table below is what Grok and Claude recorded at the time. Where it says "this release", "not pushed", "PENDING" or lists known failing tests, **it is history**: all of it has shipped, and the tests above are current.

| Area | State |
|---|---|
| Production (desktop v0.2.45, backend, web) | **Working, live.** |
| Desktop: upload in Lab Orders, 75/25, chart files per visit, Reprint | Built; **the owner saw it in the QA copy and said "perfect"**. |
| Desktop: review round 3 fixes, per-prescription print, 7 pop-up fixes, template fixes | Built, tests pass, **NOT clicked through on screen.** |
| Web `2e42d58` + `682d9e2` + `4d033ac` | **J-1 done 25 Nov on a LOCAL fake-data stack** (Linux box: backend Development + SQLite on :5055, web on :3000, web `main` on :3001 for comparison; never the live API or Preview). Passed: Lab Orders "Upload results" top right + 75/25; 1 then 3 files, pop-up can't close while sending; "Patient chart" opens in a new tab and the panel reloads on return; chart Results & files per visit; no Upload on a cancelled visit; Lab Results / Documents Visit column + Open; Reprint lists prescription / lab request / certificate; narrow window shows tests first. **Two fixes made** (`4d033ac`): pre-filled title for several files; Manila upload times (proof: API `2026-11-25T09:28:43Z` shows "Uploaded 2026-11-25 17:28", also in a UTC browser). Web unit tests (Node 24): 328 tests, 315 pass, **13 fail = exactly the same 13 as web `main`**; `tsc` clean. ESLint: 2 `react-hooks/set-state-in-effect` errors in `VisitFilesPanel.tsx` / chart `page.tsx` from `2e42d58`/`682d9e2` (not from `4d033ac`; Next build does not run ESLint). **Prescription 1 / 2 on the web could not be tested**: the server keeps ONE prescription group per visit (see open issues). |
| Desktop tests (Windows) | `ClinicNode.Tests`: 467 pass, **11 fail** (`GoldenParityTests`, CRLF line endings on Windows — old), 6 skipped. `ClinicNode.Api.Tests`: 132 pass, **1 fail** (`PaperQueueTests.Offline_with_no_reserved_number…`, stale since reserved queue blocks were removed — old). |
| Backend tests | 523 pass, 4 old queue-clash failures (old). |
| Web tests | 13 old consultation-UI failures (old). ESLint and unit tests can't run on the Windows PC (Node 16). |
| Mac build | **No longer a workflow step** (Mac is not a user platform; MacBoy is out of the workflow). Last result: 0 errors on MacBoy (Xcode 27.2) **before** `2283986`. The cloud release still builds Mac with **Xcode 26.0**, and a failure there publishes nothing (D). |
| Known open issues | ~9 server **403s per page load** on some page (not identified); Mac print defaults to US Letter; two offline computers can issue the same queue number (flagged); web can't print the PTR; **no backups** (database or `App_Data/uploads`); no password-reset email; no uptime monitor; slow US host (6–9 s per request seen). |
| **Fixed in this release (25 Nov, Grok), still to verify** | Found in J-1, old (also on `main` bd0f449); all four fixed on the handoff branches tonight:<br>1. **Sig line** (web `1a83ebf`): previews show "Sig. route + instructions" like the printed form. Desktop already showed name + strength, then the instructions (since 22 Nov); no change.<br>2. **"Consultation saved" fee** (web `cde95ec`, desktop `b79fe4a`): shows the amount charged (₱400), not the opening fee (₱500).<br>3. **Prescription overwrite** (web `107bfdb`, desktop `b6a74bc`): "This visit already has a prescription. Replace it?" before replacing. The server still keeps one prescription per visit (no backend change).<br>4. **iPad print pop-ups** (web `185e7fe`): the window opens in the tap; blocked = "Allow pop-ups" message.<br>**Verified on the box** (local fake-data stack, Chromium): 1, 2, 3 (Cancel keeps the old prescription, Replace saves; no question on a visit without one), 4 (window opens ~0.1 s after the tap with the API slowed by 4 s; blocked message). **Still to verify:** desktop `b6a74bc` + `b79fe4a` compile and click-through on Windows (QA copy, J-3); 4 on a real iPad in Safari (J-2). |
| **"Needs attention" by date (GAV-2, 25 Nov, owner approved the mockup)** | Web `c7d9587`, desktop `6cc9794`: doctor dashboard / Today page group Needs attention by visit date (Manila). "Today · Nov 25" first and open; older dates (last **30 days**) are "▸ Nov 24 · 2 items" headers that open / close; unpaid completed visits and blank charts not cleared on their day stay under that date; count next to the title; each row = patient, what to do, action button (unpaid: **View appointment** — the doctor side has no record-payment action; charts: Finish chart; follow-ups: View chart). Follow-ups stay **today only**. No backend change (web: `v_unpaid_completed_visits` + consultations + bookings; desktop Api: same endpoints). **Verified on the box** (local fake stack, Chromium, fake visits made on Nov 24 / 22 through the API): headers toggle, counts right, Finish chart opens `?mode=amend`. Desktop: Core / Api build, 6 new tests pass; **ClinicNode.App not compiled** (syntax check only) — compile + click-through on Windows (J-3). |
| **Doctor "Mark received" (25 Nov, owner: "BUILD THAT NOW … make sure Microsoft version will not crash")** | Backend `6267a4d`: new `POST /api/payments/booking/{bookingId}/doctor-received` (Doctor role, **own booking only**, Completed visit, payment Unpaid; fee reconcile + `PaymentStatusMachine`; Paid · Cash · exact amount · no OR · `ConfirmedByUserId` = doctor · audit "Paid (marked by doctor)" · AmountDue 0 · `PaymentUpdated` broadcast; optional `amount` must match, else 409). No migration. `docs/AUTHZ_MATRIX.md` updated. Web `7735765`, desktop `46ab544`: unpaid rows in Needs attention show "₱450 due" + **Mark received** → "Mark ₱450 received in cash?" Cancel / Mark received; the row disappears. **Release order is PENDING JESSIE'S DECISION — not decided.** This button only works once the backend with this endpoint is deployed, which conflicts with rule 23 ("don't merge or push backend `main` for this release"). Rule 23 stands until Jessie decides: either (a) deploy the backend first, then release web/desktop, or (b) keep rule 23 and ship web/desktop anyway — the button then answers "Mark received needs the updated clinic server. Record the payment at the front desk for now." and nothing breaks. Verified on the box: backend tests 528 pass / 4 old queue-clash; web button → confirm → Cancel keeps the row → confirm → row gone, survives reload, payment Paid Cash ₱450 no OR; refusal shown in the box ("already recorded"). Desktop: Core / Api build; ClinicNode.Tests (scratch) 11 pass; ClinicNode.Api.Tests 133 pass / 1 old (`PaperQueueTests`); **ClinicNode.App not compiled** — compile + click-through on Windows (J-3). Desktop Offline mode uses the local confirm (Cash, exact, synced as "confirm"; no local audit row). |
| **5-step code review of GAV-2 + Mark received (25 Nov, owner: "good 5 step code review")** | Fixes: backend `8225d49` — two Mark received requests at once (double tap / two devices) could both record Paid with two audit rows; now a transaction + conditional claim gives one 200 and 409 for the rest (tests: 3 concurrent requests → one Paid, one audit row; checked live on the box: 5 at once → 1×200, 4×409). Web `e79f297` — same-tick double click sent 2 requests (now a ref guard; checked: 3 clicks → 1 POST); older unpaid rows with ₱0 due no longer listed; old server / 403 now plain words instead of "Not Found"/"Forbidden"; missing JJQR markers added. Desktop `62c807f` — old server read "That could not be found." → now the same plain words as web. Follow-ups (both **RESOLVED / DECIDED** 25 Nov, owner): staff **Record payment** vs doctor Mark received — Jessie: "just trap the 2nd transaction" → fixed (row below); desktop Offline Mark received writes no local audit row — Jessie: OK "as long as it is synced" → verified + the cloud now audits it on sync (row below). Still open (Low): 404 vs 403 tells a doctor another doctor's booking id exists (Low, same as other endpoints); today's board rows can be dated up to ~60 s late at midnight (Low); **ClinicNode.App not compiled here** — compile + click-through on Windows (J-3) and iPad Safari (J-2). |
| **Follow-ups decided by Jessie (25 Nov): "just trap the 2nd transaction"; offline audit OK "as long as it is synced"** | **RESOLVED.** (1) Backend `2b39a80`: staff `POST /api/payments/{id}/confirm` uses the same claim-inside-a-transaction guard as Mark received (shared `ClaimUnpaidAsync`): whichever save lands second — staff vs doctor, or two desks — gets **409 `not_unpaid` "This visit is no longer unpaid (it was just recorded)."** and changes nothing. A payment already Paid is now refused the same way (before, Paid → Paid passed the state machine and **overwrote** it). Waived/Refunded answers, OR rules and normal staff behaviour unchanged. Web `8c29d90` + `e230be5`: the Record payment box closes, the sentence shows under Next step, the page reloads to Paid (QA on the fake stack: box open → doctor marks received → desk taps Record payment → that sentence, PAID, payment unchanged). Desktop `a328346`: the same sentence in the Record payment box (normal refusal, no OR field, no local fallback; the reserved OR is dropped as for an OR clash). (2) Verified: offline Mark received is queued as one payment `confirm` and the pushed snapshot has Paid · Cash · doctor · Mark received note (desktop test). The cloud did **not** write an audit row on sync before; backend `2b39a80` adds one on Unpaid → Paid: "Paid (marked by doctor, synced from desktop)" or "Paid (synced from desktop)" for any offline Record payment (once; a re-sent op adds nothing). Additive, no migration. Both fixes are backend changes, so they ship only with the backend deploy, which is still **pending Jessie's decision** (rule 23 stands until then); with the old server, web/desktop behave exactly as before. Tests: backend 536 pass / 4 old queue-clash; web unit 338 pass / 13 old; desktop Api 134 pass / 1 old (`PaperQueueTests`); scratch Core 11 pass / 1 skip. Notes: online staff Record payment itself still writes no audit row (unchanged, as before); a sync push that lands at the very moment of an online save is not covered by the claim (sync keeps its existing single-writer rule and flags overwrites for review). |
| **Pre-merge review (25 Nov ~10 PM, owner: "before we merge them all to main, can you code review before merging???")** | Reviewed the full diff that would land on `main`: desktop `a0822d1..ff3705b`, backend `e4494a3..6b7f327`, web `bd0f449..26c320a` (+ this doc commit). `main` has not moved; every branch fast-forwards. **Builds:** desktop Core/Data/Sync/Api (Release) and **ClinicNode.App (net10.0 library TFM, shared code without `#if WINDOWS`) compile with 0 errors against backend `main`** in the CI layout; App warnings unchanged vs `main` (40 = 40); no `#if` blocks added; `release-desktop.yml` unchanged; the version comes from the tag (`v0.2.46`), so the csproj's 0.2.7 needs no bump (a manual workflow_dispatch would build 0.2.7, as before). Web `tsc` clean, `next build` OK, eslint on changed files 0 errors (12 old warnings, all also on `main`). **Tests:** backend 536 pass / 4 old queue-clash; web unit 338 pass / 13 old; desktop **full ClinicNode.Tests 491: 485 pass / 6 skip / 0 fail** (Linux box; `PrintDefaultPreviewsTests.cs` left out — it needs MAUI image types the net10.0 build lacks); ClinicNode.Api.Tests 134 pass / 1 old (`PaperQueueTests`); scratch 11 pass / 1 skip. **Still to do by a person:** Windows click-through (J-3) and iPad print (J-2); a Mac Catalyst build failure blocks the Windows publish (Mac job `needs: windows`, publishes both). **Order if all three ship:** backend first (web/desktop Mark received and the 409 message need it; with the old server they say "needs the updated clinic server"), then web, then `git tag v0.2.46`. Ship window: 11:00 PM–12:00 midnight Manila (rule 2). |
| **Leftover patients — "Not finished on an earlier day" (GAV-4, 25 Nov ~11 PM, owner approved the pro mockup: "apply it also in web please")** | Branch **`feature/gav4-leftover-patients`** in all three repos (off the handoff branch; **not pushed**, bundles in `out-patches/`). A patient left Waiting / On hold / In consultation when the day ended used to vanish from every Today screen at midnight. Now, inside the queue card, under today's queue and above Needs attention: amber **"⚠ Not finished on an earlier day · N patients"**, one header per earlier date (Manila; **most recent open, older closed**, last **30 days**), the same columns as the queue plus a date chip, and per row **Continue** (solid teal), **Move to today** (outline), **Mark no-show** (red link, confirm first). Shown on: web doctor dashboard + Appointments → Today + staff `/staff/queue`; desktop doctor Today + Appointments → Today + staff Queue. **Default scope (owner can change):** a doctor sees their own leftovers; staff/admin see the clinic's (same as each role's today queue). Staff dashboard does not show it (staff Queue page only). Staff **Continue** opens the booking (staff don't consult); doctor Continue opens / starts the consultation. **Backend:** `GET /api/queue/leftovers` (CheckedIn / OnHold / InProgress, date before today, ≥ today−30, has a queue number; no schema change) and `PUT /api/queue/{id}/move-to-today` (**same booking row** — consultation, payment, files stay linked; status kept; new queue number for today from the normal sequencer; audit "Moved to today"; transaction + conditional claim → two moves at once give one 200 and **409** for the rest; 409 `already_booked_today` when the patient already has a live/pending/confirmed booking today). No-show reuses `PUT /api/queue/{id}/no-show`. Sync push: an old node copy can't move the booking back to its old date (appointment_date kept like queue_number). **Desktop:** `LeftoverGroups` / `ILeftoverQueueService` (online-first; offline lists from the local DB and no-show goes through the outbox; **Move to today needs the clinic server** and says so offline); the today-only check in Start consultation (Api + local) now also accepts the doctor's own leftover. No migration. **Verified on the box:** backend 542 pass / 4 old queue-clash (new `LeftoverQueueTests` + a SyncTests case); web `tsc`, `next build`, unit 344 pass / 13 old; desktop ClinicNode.Tests 488 pass / 6 skip, ClinicNode.Api.Tests 137 pass / 1 old (`PaperQueueTests`); ClinicNode.App net10.0 TFM compiles (0 errors). Local fake stack (Chromium, visits made on Nov 23 / 24 under faketime): section, groups, Move to today (toast "moved to today as R-007", row leaves, appears in today's queue), Mark no-show (modal closes first, toast), Continue → consultation; screenshots `clinic-qa/shots/gav4-*.png`. **Not verified:** Windows build of ClinicNode.App (the WinUI XAML compiler is a Windows exe — can't run on Linux) and Windows click-through (J-3); iPad Safari touch (J-2). **Ship order:** backend first (or together). Web and desktop hide the section on an old server (404) and Move to today says it needs the updated server. |
| **Earlier days layout (GAV-4b, 26 Nov ~7 AM, owner t78u "yesterday's queue should not cross over TODAY's" + t79u "UNDER NOVEMBER 25 → Queue → list, → Needs attention → list, APPLY TO BOTH")** | Branch **`feature/gav4-day-groups`** (web + desktop, off main = v0.2.47; backend unchanged). The amber block is gone from inside today's card. Today's card shows **today only**: today's queue + **"Needs attention · Today"** (flat list). Under it, a separate **"Earlier days"** card: one header per earlier date ("▾ Wed, Nov 25 · 2 in queue · 1 needs attention"; most recent open, older closed), and inside it **"Queue · N patients"** (that day's leftovers, same Continue / Move to today / Mark no-show) and, on the doctor Today page, **"Needs attention · N items"** (that day's unpaid / finish-chart items, same Mark received / Finish chart). Same card (Queue only) under today's list on Appointments → Today (moved OUT of the list section) and on the staff Queue. Hidden when no earlier day has anything. Rules: web `earlierDays()` in `leftover-queue.ts`, desktop `EarlierDays` in `LeftoverQueue.cs`. No schema/API change. |

---

## G. Key files

**Project02-Desktop** (`ClinicNode/…` unless shown)

| Path | Purpose |
|---|---|
| `HANDOFF.md`, `CLAUDE.md`, `docs/handoff/00-START-HERE.md` | handoff, rules, running state log |
| `ClinicNode.App/Views/Doctor/ConsultationPage.xaml(.cs)`, `.Ui.cs`, `.Gaps.cs`, `.Safety.cs` | consultation (steps, autosave, print; `SectionTitle` = step title bar; `OnOpenChart`, `_backFromChart`) |
| `ClinicNode.App/Views/Doctor/ConsultationPage.LabUploads.cs` | Lab Orders 75/25 + "Uploaded results" + upload |
| `ClinicNode.App/Views/Doctor/Extra/DoctorPatientChartPage.cs` | chart: visits, Results & files, Reprint view, `CanUploadTo`, `PrintLocalAsync` |
| `ClinicNode.App/Views/Doctor/Extra/PatientFileUpload.cs` | picker + multi-file upload to one visit |
| `ClinicNode.App/Views/Staff/StaffUi.cs` (`StaffDialog`), `Views/Staff/ModalClose.cs` | pop-ups: close first, then answer |
| `ClinicNode.App/Views/Doctor/Extra2/DoctorTemplateEditorPage.cs`, `DoctorTemplatesWorkspacePage.cs` | templates (`LeaveAsync`, `_opening`, `DetachSearch`) |
| `ClinicNode.App/Controls/UiTurn.cs`, `BusyButton.cs` | Windows-safe redraw; busy buttons |
| `ClinicNode.Api/Http/ApiClient.cs` | HTTP client (JWT refresh, `DownloadAsync`, `UploadAsync`) |
| `ClinicNode.Api/Services/ApiDoctorExtraAppointments.cs` | `ApiDoctorPatientsService` (chart, file up/download) |
| `ClinicNode.Core/DoctorExtra/DoctorPatientsService.cs` | chart records (`ChartFile.BookingId`) + local implementation |
| `ClinicNode.Core/Printing/ClinicFormsPrintDocumentFactory.cs`, `ClinicFormsHtml.cs` | printed forms (`PrescriptionGroupAsync`) |
| `ClinicNode.Core/Update/UpdateChecker.cs` | OTA: higher version only |
| `ClinicNode.App/MauiProgram.cs`, `ClinicNode.App/Doctor/DoctorExtraModule.cs` | DI (`AddOnlineFirst`) |
| `.github/workflows/release-desktop.yml` | tag → Windows then Mac → feed (all-or-nothing) |

**Project02-be**

| Path | Purpose |
|---|---|
| `src/ClinicApp.Api/Controllers/PatientFilesController.cs` | upload / list / download lab results and documents (`bookingId` required, patient access check) |
| `src/ClinicApp.Infrastructure/Files/LocalFileStorageService.cs`, `FileSignature.cs` | disk storage, safe names, type/signature check, 10 MB |
| `src/ClinicApp.Api/Program.cs` (`FileStorage:RootPath`, default `App_Data/uploads`) | storage location |
| `src/ClinicApp.Api/Controllers/SettingsController.cs`, `QueueController.cs`, `Billing/AutoPaidOnComplete.cs` | settings; auto-paid on Completed |
| `src/ClinicApp.Domain/Entities/Admin.cs` | `ClinicSetting` |
| `src/ClinicApp.Infrastructure/Migrations/`, `DevDataSeeder.cs`, `QueueSequencer.cs` | migrations, fake dev accounts, queue numbers |
| `.github/workflows/deploy-backend.yml`, `deploy/publish.sh`, `deploy/migrate-db.sh` | push `main` → migrate → FTP (never deletes uploads) |

**Project02-fe**

| Path | Purpose |
|---|---|
| `src/app/doctor/consultation2/[bookingId]/page.tsx` | web consultation (Lab Orders upload + 75/25, "Patient chart" link, `requiredSectionsFor`) |
| `src/app/doctor/patients/[id]/page.tsx` | web chart (Results & files per visit, Reprint view, Visit column + Open) |
| `src/components/doctor/VisitUploadModal.tsx`, `VisitFilesPanel.tsx` | upload pop-up (1–10 files, can't close while sending); uploads panel (reloads on tab return) |
| `src/lib/visit-upload.ts` (+ `.test.mjs`) | upload rules |
| `src/lib/consult-print.ts` | print by booking (`printMedicalCertificateForBooking`, `loadBookingReprintAvailability`) |
| `src/lib/data/patientFiles.ts` | upload / list / open patient files |
| `src/lib/print-forms-html.ts` | **source of truth** for printed forms |
| `src/app/admin/settings/page.tsx`, `src/lib/data/admin.ts` | Admin settings |

---

## H. Config and gotchas

**Environment variable names (never values)**
- **Backend:** `ConnectionStrings__DefaultConnection`, `Database__Provider`, `Jwt__Secret` / `Jwt__Issuer` / `Jwt__Audience`, `Email__*`, `ClientBaseUrl`, `Cors__AllowedOrigins`, `FileStorage__RootPath` / `FileStorage__PublicPathPrefix` / `FileStorage__MaxFileSizeBytes`, `RateLimiting__*`, `Registration__PatientSelfSignUp`, `ASPNETCORE_ENVIRONMENT`, `ASPNETCORE_URLS`.
  - CI secrets: `DB_PASS`, `FTP_HOST`, `FTP_USER`, `FTP_PASS`.
  - CI vars: `BACKEND_URL`, `FTP_PORT`, `FTP_REMOTE_DIR`.
- **Web:** `NEXT_PUBLIC_API_URL`, `NEXT_PUBLIC_AUTH_MODE`, `NEXT_PUBLIC_APP_VERSION`, `NEXT_PUBLIC_BUILD_TIME`, `NEXT_PUBLIC_SHOW_VERSION`, `NEXT_PUBLIC_LOCAL_NODE`, `NEXT_PUBLIC_ENABLE_SW_DEV`, `CLINIC_LOCAL_NODE`, `JWT_SECRET`, `DOTNET_JWT_SECRET`, `JWT_ISSUER`, `JWT_AUDIENCE`, `TZ`.
- **Desktop:** see D. CI secrets: `BE_READ_TOKEN`, `RELEASES_TOKEN`, `UPDATE_SIGNING_KEY`.
- **Ports:** the local QA backend uses `http://localhost:5055`.

**Gotchas that cost time**
1. **WinUI crashes:**
   - A control with two parents: detach before `Clear`/re-add.
   - Redrawing inside the handler of a control the redraw removes: use `UiTurn.Next(...)`.
   - Hard crashes (0xC000027B) skip `errors.log`. Diagnose with a *temporary* `AppDomain.FirstChanceException` logger in `Platforms/Windows/App.xaml.cs`, and **never commit it**.
2. **A pop-up that answers before it closes** makes Windows show pages as full-window overlays. Always close first, then answer.
3. **On Windows, `OnAppearing` fires again when any modal closes.** Don't redraw unconditionally there (it wipes typed text); see `_backFromChart`.
4. **Line endings:** sed/perl on Windows writes LF. Git normalizes on commit, which is fine. But `git apply` into the QA worktree **failed silently**: copy the files and **touch their timestamps**, or the build reuses stale DLLs. Some web files are CRLF, so use exact-text editing.
5. **Don't `dotnet test ClinicNode.slnx` on Windows.**
6. **The doctor uses the dev laptop during clinic hours.** No on-screen testing then. Never stop her app.
7. **`latest.json` is cached** for about 5 min.
8. **PowerShell 5.1:** no `&&`. Write commit messages to a file and use `git commit -F <file>` (UTF-8 **without BOM**).
9. **Deploy gap:** the database migrates before the code is uploaded, so migrations must be additive.
10. **Vercel:** any pushed branch gets a Preview build. A Preview **talks to the live API**: test with a TEST patient only.
11. **Node 16 on the Windows PC:** the web can only be type-checked (`npx tsc --noEmit -p .`). Unit tests: compile `visit-upload.ts` with `npx tsc … --types "" --skipLibCheck --noResolve`, then `node --test`.

---

## I. Decisions and rules to keep (ask the owner before changing any)

| # | Rule / decision | Why |
|---|---|---|
| 1 | Never tag, deploy, merge into `main` or push `main` without the owner saying "ship" / "release" / "push". | live clinic |
| 2 | **Ship only 9:00 PM–12:00 midnight Manila (window changed by the owner on 1 Dec 2026: was 11 PM; the clinic closes at 8 PM). NEVER 8:00 AM–9:00 PM.** "Ship" = pushing `main` in any repo, a `v*` tag, merging into `main`, or running a deploy/release workflow. **If the owner says "ship" outside the window: refuse, say the current Manila time and when the window opens, and hold firm even if he insists.** Say the Manila time before every ship step. Pushing a non-main branch by exact name is fine any time. | deploys restart the server; Windows updates silently mid-consult |
| 3 | Push exact refs only (`git push origin <branch>`, or `git push origin main v0.2.46` at ship time). Never `--all` / `--tags`. | avoid accidental deploys |
| 4 | Batch work into one release. | each release = 20–25 min + a silent update |
| 5 | **The owner types all passwords.** Never ask for, type, repeat, log or commit one. No real patient data in logs, commits or tests. | security, privacy law |
| 6 | Say where a UI control goes in one line, then build exactly that. | owner preference |
| 7 | Wrap new code in `//JJQR - AI (date) - why … //JJQR - END` (TSX: `{/* //JJQR … */}` … `{/* //JJQR - END */}`). | convention |
| 8 | Windows: never reuse a control with an old parent; redraw on the next UI turn; pop-ups close first, then answer. | WinUI crashes |
| 9 | Plain English, short bullets, proof (log, screenshot, test) before "done". | owner is not a programmer |
| 10 | Staff AND doctor both add walk-ins (doctor: menu "Walk-In"); the server rules were **not** widened. | owner |
| 11 | Cancel booking: reason radios; "Others" enables a text box (5+ characters). | owner |
| 12 | Auto-paid on complete: Admin switch, off by default; marks Cash, exact amount, no OR. | owner |
| 13 | Consultation required parts: Admin-configurable; default Clinical notes + fee; vitals not required; fee always required; a follow-up with no date = no follow-up. | doctor |
| 14 | **Every uploaded file belongs to exactly one consultation (visit).** Upload only inside that visit (chart) or in that consultation's Lab Orders step, never "to the latest visit". Not on Cancelled / NoShow / Expired / Rescheduled visits. | owner: "Nov 25 result stays in Nov 25" |
| 15 | Lab Orders: **"Upload results" in the step title bar (right); 75% tests / 25% uploads**; 1–10 files, PDF/JPG/PNG, 10 MB each. Same on desktop and web. | owner |
| 16 | **Reprint = a button in the chart's left panel** (desktop: under "Print patient card"), not a tab. Each prescription is printed on its own. | owner |
| 17 | "Patient chart" from the consult opens **without** the booking (web: new tab). | stops the consult's autosave overwriting chart edits |
| 18 | **Desktop and web stay feature-equal** for these doctor features. | owner: "whatever we did for desktop, make it in web" |
| 19 | Printed forms: web `print-forms-html.ts` is the source of truth; the desktop matches byte for byte. | golden tests |
| 20 | Migrations additive only; a DROP needs the owner + a backup + the manual tick. | live data |
| 21 | Never touch a database directly for QA; use the app or the local fake server. Repo test scripts must be opt-in and localhost-only. | live data |
| 22 | The QA copy (`ph.clinicnode.qa`) and its manifest change are **never committed**. | it would change the real app's identity |
| 23 | Don't push a repo's `main` when it has no code change for the release (a backend push restarts the live server). The 25 Nov "don't push backend main" rule was for v0.2.46 only and is over. | avoids a pointless restart |
| 24 | **Users: Windows (Clinic Node desktop app) + iPad (the WEBSITE in Safari). No iPad app. Mac is not a user platform.** Every web change must work in iPad Safari (portrait and landscape, touch, no hover). All dev/QA on the Windows laptop (`D:\sidequest\…`); no Mac build step. | owner, 25 Nov 2026 |
| 25 | **Needs attention groups by visit date**: today open, older dates collapsed, 30-day window, items stay until cleared. Web `src/lib/attention-groups.ts` and desktop `AttentionGroups.cs` keep the same rules. | owner, GAV-2 mockup, 25 Nov 2026 |
| 26 | **Leftover patients ("Not finished on an earlier day")**: earlier-day Waiting / On hold / In progress visits, 30-day window, most recent date open, older closed; Move to today keeps the same booking (new number, audit row, 409 on a race); doctor = own, staff = clinic (default, owner can change). Web `src/lib/leftover-queue.ts` and desktop `LeftoverQueue.cs` keep the same rules. | owner, GAV-4 pro mockup, 25 Nov 2026 |
| 27 | **A printed queue number is never renumbered.** A clash keeps both numbers and is flagged for the desk (21 Nov). Every day starts at R-001 / S-001; no reserved blocks (24 and 26 Nov). | owner |
| 28 | **Wrong patient?** = doctor (own visits) and admin only, online only, syncs first; completed and paid visits can be moved; no automatic slip reprint. | owner, 26 Nov |
| 29 | **Merge to existing patient** = doctor and admin, not the front desk; the existing record is kept; Unmerge is admin only and moves no visits back. | owner, 26 Nov |
| 30 | Follow-ups due today are **reminders only**: own card, never queued, not in Needs attention. | owner, 27 Nov |
| 31 | Medical certificate diagnosis: **Paragraph \| List**; List = Numbers (default) or Bullets. Print-time choice, no column. | owner, 27 Nov |
| 32 | Prescription: bigger print; header and footer on every page; medicines in the order the doctor entered them. | owner, 26–29 Nov |

---

## J. Next steps (priority order)

1. **Backups** of the live database and `App_Data/uploads`. Plan with the owner; he runs the tools (`accounts-tools`) and types every password.
2. **Decide on the public repos.** If they become private, first check that the release tokens (`BE_READ_TOKEN`, `RELEASES_TOKEN`) and Vercel still work. `Project02-releases` must stay public (the updater reads it).
3. **Click-through** of v0.2.46–v0.2.52 on Windows (QA copy, after clinic hours) and on a real iPad in Safari (test patient only; uploads can't be deleted; camera photos must arrive as JPG; AirPrint).
4. Commit / merge `chore/docs-and-tests-2026-12-01` when the owner says so. Docs and tests, plus app changes: the Windows freeze fix (desktop) and the medical certificate Recommendations list + text one line below the labels (desktop AND web), the Earlier days table (desktop), and page 2+ of every print plus web-prints-like-desktop (desktop AND web); ship web and desktop together, see START-HERE section 2: it goes out with the next release; click through it on Windows first.
5. Find the page causing ~9 server 403s per load; decide `SyncResultPage`; have the server enforce the upload rules; password-reset email; uptime monitor; faster hosting.

---

## K. Questions already asked and answered (don't re-ask)

Written 25 Nov for v0.2.46; answers about that release (branches, "ahead of main", "did 25 Nov need backend changes") are history.

| Question | Answer |
|---|---|
| Is `git push origin main v0.2.46` allowed, given "exact names only"? | **Yes.** It names exact refs. Only `--all` / `--tags` are banned. Pushing `main` then the tag separately is also fine. |
| "4 commits ahead": against what? | Desktop **local `main` (`5a454cf`) is 4 commits ahead of GitHub `main` (`a0822d1`)**. The handoff branch is local `main` + more (about 14 commits ahead of GitHub `main`). Check both before the fast-forward merge (E-2). |
| START-HERE section 2 said uploads go to "the latest visit" / "uncommitted". | **Fixed** in commit `01947a4`: section 2 now matches this file. Uploads belong to one visit. |
| What if the Mac release job fails? | **Nothing is published.** The Mac job runs after Windows and force-pushes the feed only as its last step. If Windows fails, the Mac job never runs. No safe Mac compile check exists without publishing; don't run the workflow by hand. |
| Did 25 Nov need backend changes? | **No.** The upload endpoints exist since 9 Sep 2026 (`0706866`). `bookingId` is required per file (that's what makes "one visit" work), with list-by-booking, type/size/signature checks, patient access checks and disk storage. The upload test ran against backend code identical to live `main`. |
| Where are uploaded files stored, and how are names handled? | On the backend host's disk, `App_Data/uploads/<patientId>/<bookingId>/<unixMillis>-<name>`. The name is reduced to `[A-Za-z0-9._-]` (others become `_`), with a timestamp prefix (never overwrites). The original name and title are in the database. Deploys never delete the folder. No backups yet. |
| Does the web need the template / pop-up fixes? | **No.** Those were Windows desktop crash fixes. Only the doctor features were copied to the web. |
| Can the web run on the Windows PC? | No (Node 16). Use the Vercel Preview (test patient) or a machine with Node 20+. |
| Can rollback install an older desktop version? | **No.** The updater only installs higher versions. Roll back by shipping v0.2.47 with the reverted code. |
| Was J-1 (web) done on the live Preview? | **No.** The owner said no: uploads can't be deleted (`PatientFilesController` has GET/POST only) and the live disk has no backup. J-1 ran on a local fake-data stack (F). |
| Sig-shows-strength and ₱500-vs-₱400: new? | **Old.** Both happen on web `main` bd0f449 too. **Fixed in this release** (owner, 25 Nov evening): web `1a83ebf`, `cde95ec`; desktop `b79fe4a`. See F. |
| Several files, empty title? / Upload times in UTC? | Fixed: desktop `2283986`, web `4d033ac` (title "Lab results <date>" / "Documents <date>"); web shows Manila time. Desktop already showed local time. |
| Mac build? | **No longer a workflow step**: Mac is not a user platform and MacBoy is out of the workflow (25 Nov). Last result 0 errors before `2283986`. The release still builds Mac; a failure there blocks the Windows update (D). |
| Who uses what? | Windows desktop app + the website in Safari on an iPad. No iPad app, no Mac users (A, I-24). |

---

## Starting a new AI session

> You are working on a LIVE clinic system. Read `HANDOFF.md`, then `Project02-Desktop/docs/handoff/00-START-HERE.md` and `Project02-Desktop/CLAUDE.md`. Check `git log` for anything newer than this file. Don't redo finished work and don't change section I without asking the owner. Never push `main`, push a tag or deploy unless the owner says "ship" and it is 9:00 PM–12:00 midnight Manila. The owner types all passwords. Never test on screen while the doctor uses the laptop. Reply first with 5 short bullets on what is live, what is waiting, the ship rules, what is not verified, and the next step.
