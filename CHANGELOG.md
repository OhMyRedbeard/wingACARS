# Changelog

## 0.2.0
- Named WingACARS and versioned; PIREPs now record the app version as their source.
- Position reports are time-ordered (fixes scrambled maps).
- Retry with backoff when the server is down, check before filing twice, resume check after a crash.
- Departure-airport check, encrypted API key storage, session logs, local `http://` allowed for .test hosts.
- Licensed under MIT.
- Update notice when a newer GitHub release exists (set `AppInfo.Repo` first).
