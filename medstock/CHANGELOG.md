# Changelog

## Unreleased

## 2026.12.2

- Maintenance: Entity Framework Core and test dependencies updated to their latest patch releases. No functional changes.

## 2026.12.1

- Daily schedules can have a **stop period**: X days on, then Y days off (e.g. a contraceptive pill, strips of 21 with
  a stop week). Choose **Rhythm › With a stop period** and the day of the first pill of the current strip; the form
  shows where the cycle stands before you save, the detail page shows the current day and the next stop period. No
  stock is used and no reminders are sent during the stop period. Included in export and import.

## 2026.12.0

- Install count: at startup and once a day a random install ID, the app name and the version, nothing else.
  Turn it off with the new `telemetry` option in the app configuration (see Privacy in the documentation).
  The aggregate counts are public on the [install statistics](https://ha-app-installs.joachim-carrein.workers.dev/#medstock) page.

## 2026.11.8

- Optional sensor per profile with the next intake moment (timestamp), for automations; names only when the per-medication sensors are on.

- Overview: "Still to take today" lists today's remaining intake moments (within the profile filter).

- Detail: **Undo** for the last purchase, intake or recount (also +1 from a notification), and a list of the latest changes with who made them.

## 2026.11.7

- Intake times: per medication one or more intake moments (time + amount); the units per day are their sum. Weekly
  patterns get one time. The "Help me calculate" helper is gone: the moments replace it.
- Every N days / every N weeks (e.g. an injection every two weeks), counted from a start date. Days remaining,
  prescription, trip planner, notifications and sensors all follow the rhythm.
- Recount and first stock without the "already taken today" tick box: count what you have now; MedStock subtracts
  the doses that still follow today (by their time) and shows what will be recorded before you save.
- New setting (Settings › For everyone): doses without a time count as taken from 20:00; change it if you prefer another time.
- Intake reminders (separate from the stock notifications): choose the profiles in Settings › My notifications; per
  medication an exception for yourself (always / never) on the detail screen. One notification per profile per intake
  time, with Taken (closes it on every device) and Later (30 min, 1 h, 2 h). Discreet notifications leave out the names.

**What happens to your existing medication:** nothing changes in the stock or the days remaining. Daily medication
gets one intake moment with its current amount, without a time; a weekly pattern stays as it is, without a time.
Until you add times, a recount treats today's doses as still to take before 20:00 and as taken after it (the same
as the tick box did by default). **Worth doing once:** open each medication, tap edit and fill in the intake times
(e.g. 08:00 1 and 20:00 1 instead of 2 per day). Medication you entered as a fraction to mean "every other day"
(0.5 per day) still counts down correctly; change it to 1 every 2 days if you want the intake days to be exact.

## 2026.11.6

- Overview: search box that filters the cards while you type (within the chosen profile), with ✕ to clear it.

## 2026.11.5

- Prescription and trip: Share and "To the text" buttons at the top of the list, so a long list needs no scrolling.

## 2026.11.4

- Detail: the "+ n boxes" and "− n pills" buttons have the same width; the scanner buttons (Photo, Live camera, Cancel) have the same height.

- Prescription: "All" shows every profile; the text for the doctor then has one block per person.
- New per medication: "Over the counter". It stays off the prescription and is listed apart, to buy yourself.

- Import: the upload size limit (about 2 MB) is now actually enforced; before, the server read up to 30 MB before refusing.

## 2026.11.3

- Dutch now comes in two variants: standard Dutch ("Recept") and Belgian Dutch ("Voorschrift"), chosen from the phone's language and region or in Settings › Language.

## 2026.11.2

- French UI. The language follows the browser or the choice in Settings › Language.
- Settings › Language lists every available language automatically.

## 2026.11.1

- Docs: dashboard example says where to paste it (a card, not the view YAML) and also comes as a whole view; examples use the same generic profile names everywhere (Husband, Wife).

## 2026.11.0

- Barcode field: ✕ only empties the field; tap Save to remove the code (a mis-tap loses nothing).
- Versions now follow the date like Home Assistant: YEAR.MONTH.N.

## 1.5.0

- Course with an end date (e.g. antibiotics): no use after the last day, "enough until the course ends" without countdown or notifications, "course ended" afterwards.
- Live camera: lamp and zoom when the phone supports them.
- Docs: dashboard example with the summary sensors.
- FUTURE_IDEAS.md: ideas parked for later.

## 1.4.2

- Barcode field: ✕ to clear the code in one tap.

## 1.4.1

- Scanning starts the live camera at once; when it shows no picture, the panel points to Photo.

## 1.4.0

- Trip planner: take along whole strips or bottles instead of "≈ n boxes". New optional field per medication: smallest amount to take along (e.g. a strip of 10).
- Scanning an unknown box offers "New medication with this barcode".
- Settings: checkboxes with a long label no longer shrink.

## 1.3.0

- Barcode: link the code on the box and open the medication by scanning it from the overview (photo or live camera; read on the phone). For European medicine boxes only the product number is kept.
- Import of a JSON export (adds profiles and medication, never overwrites). The export now includes the barcode.
- Trip planner (Prescription › Going away?): what to buy before leaving and what to take along.
- Discreet notifications (per user): without the medication name.
- Sensors also work without an MQTT broker (written as plain Home Assistant states).
- New option: a summary sensor per profile (lowest days remaining, counts; no medication names).
- "+" on the overview preselects the profile you are filtered on.

## 1.2.2

- No changes in the app: new release process and contribution guidelines for the repository.

## 1.2.1

- To-do list: medication that is already low when you choose the list is added at the next daily check (once per
  cycle), not only at its next notification step.
- Documentation rewritten: getting started with usage examples, colours and badges, sensors, privacy overview and
  troubleshooting.

## 1.2.0

- Picture search: second source DailyMed (US National Library of Medicine) with official packaging and label pictures.
  Packaging pictures are shown first.

## 1.1.0

- Search a picture by name on Wikimedia Commons (free pictures, no AI) and use it as the photo. This is the only
  external call MedStock makes, and only when you tap Search.
- Export all data (profiles, medication with current stock, settings) as a JSON file from Settings.

## 1.0.1

- Detail screen: edit, pause/resume and archive are now icon buttons next to the name.
- Titles no longer lose the bottom of letters such as g and y.
- To-do list: every alert puts the medication on the list when it is not open there yet (also after you checked it
  off while the stock is still low).

## 1.0.0

- Prebuilt, signed images for amd64 and aarch64: installing and updating takes seconds instead of a local build.
- "+1" button in every notification: books one package without opening the app.
- Optional sensors in Home Assistant (MQTT discovery) with the days remaining per medication. Off by default.
- Optional to-do list: medication that runs low is added to a Home Assistant to-do list of your choice.

## 0.1.3

- Security: own AppArmor profile. The app can only write to its data folder and /tmp. Security rating 8/8.

## 0.1.2

- Fix: the profile filter on the overview did nothing. Its form posted to the ingress root without a trailing
  slash, which Home Assistant answers with 404.

## 0.1.1

- Profile filter chips: one form per chip (more robust on iPhone).
- Clearer injection icon.

## 0.1.0

- First release: profiles, medications with per-day / weekly / as-needed usage,
  automatic days-remaining calculation, one-tap restock, recount, pause,
  archive, doctor (prescription) screen with share button, push notifications via Home Assistant
  (threshold, half, quarter and empty; once per step), photos (camera or gallery), English and Dutch.
