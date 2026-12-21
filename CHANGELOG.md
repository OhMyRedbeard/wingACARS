# Changelog

## 0.5.0
- Settings menu (the gear in the header): light theme, demo flight, open the log folder, forget the saved API key, about.
- A light theme, remembered between runs. Airlines can set its colours in `branding.json` (`lightColors`).
- The demo flight switch and the log folder link moved into the settings menu, so the sign-in screen is simpler.

## 0.4.5
- Clear sign-in errors: a rejected API key, a mistyped or unreachable website, a site that is not phpVMS, a missing key or address, each with what to do next. A missing https:// is added for you.
- When the website refuses a flight (aircraft not allowed, and so on), its own reason is shown.

## 0.4.4
- Live map fix: every position report now carries its creation time, its phase of flight, separate sea-level and above-ground altitude, and the distance flown. Before, the site had nothing to tell the newest position from the first, so the live map's marker stayed at the departure airport.

## 0.4.3
- The app now waits for a flight to be loaded in the simulator. In a menu or loading screen it shows "No flight loaded", keeps Start locked, and while tracking it pauses instead of using the menu's default position.

## 0.4.2
- A "Fetch bids" button and a Refresh link on the flight screen: book a flight after signing in, press the button, and carry on without restarting the app.

## 0.4.1
- Smoother flight tracks when the simulator runs faster than real time: a position is also sent once the aircraft has moved a nautical mile, not only every 10 seconds.

## 0.4.0
- New window: sign in, choose flight, live tracking and arrival summary, in your airline's colours.
- A "Before you start" checklist shows whether the sim is connected, you are parked, fuel is loaded and you are at the departure airport. Start only unlocks when it passes.
- Sim and server status dots in the header, live readouts, and a review screen before Submit PIREP.
- Branding lives in one folder (`src/Acars/Branding`): other airlines change the name, logo and colours and rebuild.

## 0.3.1
- Landing rate now forgets earlier touch-and-goes and go-arounds: only the hardest contact of the final landing counts.
- If the app is closed mid-flight for under 10 minutes, that time is credited as flight time on resume.
- The aircraft list shows only the types allowed for the selected bid.
- The update check is silent while the repository is private; retry delay is capped at 60 seconds.
- Automated replay tests built from real logged flights (MSFS 2020/2024, X-Plane 11/12).

## 0.3.0
- Named WingACARS and versioned; PIREPs now record the app version as their source.
- Position reports are time-ordered (fixes scrambled maps).
- Retry with backoff when the server is down, check before filing twice, resume check after a crash.
- Departure-airport check, encrypted API key storage, session logs, local `http://` allowed for .test hosts.
- Licensed under MIT.
- Each download includes a pilot-facing README; GitHub release notes come from this changelog.
- Update notice when a newer GitHub release exists (set `AppInfo.Repo` first).
