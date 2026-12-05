# MedStock – Home Assistant app

[![Add repository to Home Assistant](https://my.home-assistant.io/badges/supervisor_add_addon_repository.svg)](https://my.home-assistant.io/redirect/supervisor_add_addon_repository/?repository_url=https%3A%2F%2Fgithub.com%2Fjoachimcarrein%2FMedStock)
[![Active installs](https://img.shields.io/endpoint?url=https%3A%2F%2Fha-app-installs.joachim-carrein.workers.dev%2Fbadge%2Fmedstock%2Factive)](https://ha-app-installs.joachim-carrein.workers.dev/#medstock)
[![Total installs](https://img.shields.io/endpoint?url=https%3A%2F%2Fha-app-installs.joachim-carrein.workers.dev%2Fbadge%2Fmedstock%2Finstalls)](https://ha-app-installs.joachim-carrein.workers.dev/#medstock)

MedStock is a Home Assistant app (add-on) that tracks the medication stock of a household
and tells you **how many days you have left**, without logging every single intake.

- Stock goes down by itself, based on the usage you configure: intake moments per day (e.g. 08:00 and 20:00), a
  weekly pattern (e.g. one injection every Saturday), every N days or weeks, or "as needed".
- Restocking is one tap: "+1 box", "+2". A mis-tap is undone with one tap.
- Optional intake reminders at the intake time, with "Taken" and "Later" buttons; per user and per medication.
- One list (profile) per person; everybody logged in to Home Assistant sees and edits everything.
- Push notifications through the Home Assistant Companion app when something runs low (optionally discreet, without the medication name).
- A doctor screen that tells you what to ask for, and how many boxes, to cover the next 90 days.
- A trip planner: what to buy before you leave and what to take along.
- Scan the barcode on a box to open the right medication (read on the phone, no lookup online).
- Works inside the Home Assistant sidebar and Companion app via ingress, no extra ports. Everything runs locally; the
  only outside connections are the picture search (Wikimedia Commons or DailyMed), only when you tap it, and an
  install count with a random install ID that you can turn off (see [Privacy](#privacy--install-statistics)). Data is part of your
  Home Assistant backups and can be exported and imported as JSON.

The UI is available in English, Dutch and French.

## Privacy / install statistics

Everything you enter stays in your Home Assistant. To know how many installs each version has, MedStock sends one
small message at startup and once a day to `https://ha-app-installs.joachim-carrein.workers.dev/ping`, containing only:

- a random install ID, generated on first start and stored in the app's `/data` folder; it is random and not derived
  from anything about you or your system;
- the app name (`medstock`);
- the app version.

No medication, profile, user, Home Assistant or network details are sent, and the counting service does not store
IP addresses.
If the message fails, the app carries on as usual. The counting service is open source:
[HA-App-Installs-Cloudflare-Worker](https://github.com/joachimcarrein/HA-App-Installs-Cloudflare-Worker), so anyone
can read exactly what it stores. The resulting counts (aggregate numbers only, no install IDs) are public on the
[MedStock install statistics](https://ha-app-installs.joachim-carrein.workers.dev/#medstock) page.

To turn it off: **Settings › Apps › MedStock › Configuration**, switch off **Anonymous install count** (`telemetry`),
save and restart the app. Nothing is sent from then on and no ID file is created.

<p>
  <img src="docs/screenshots/overview.png" alt="Overview: still to take today and medication sorted by urgency" width="260">
  <img src="docs/screenshots/detail.png" alt="Detail: restock, recount with what will be recorded" width="260">
  <img src="docs/screenshots/schedule.png" alt="Usage: intake moments with a time and an amount" width="260">
  <img src="docs/screenshots/prescription.png" alt="Prescription: what to ask the doctor" width="260">
</p>

<sub>Screenshots use fictional demo data (`--demo`).</sub>

Optional extras (off by default, in **Settings**):

- a **"+1 box" button** in every notification;
- **sensors** in Home Assistant with the days remaining per medication, and a summary per profile without medication names (MQTT discovery when the Mosquitto broker app is installed, plain states otherwise);
- a **to-do list** entry when something runs low.

## Installation

1. Click the badge above, or go to **Settings › Apps › App store › ⋮ › Repositories** and add
   `https://github.com/joachimcarrein/MedStock`.
2. Install **MedStock** (a prebuilt image for amd64 or aarch64 is downloaded).
3. Start it and enable **Show in sidebar**.

See [DOCS.md](medstock/DOCS.md) for the full documentation.

## Development

Requires the .NET 10 SDK.

```sh
dotnet test medstock/src/MedStock.sln
ASPNETCORE_ENVIRONMENT=Development dotnet run --project medstock/src/MedStock.Web
```

In development the app uses a fake Home Assistant client, a local SQLite database under
`%LOCALAPPDATA%\MedStock\dev` (or `$MEDSTOCK_DATA_DIR`) and the user `dev`.
Add `--demo` to seed fictional demo data.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Security problems: see [SECURITY.md](SECURITY.md).

## License

MIT
