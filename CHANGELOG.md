# Changelog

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
