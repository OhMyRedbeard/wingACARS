# WingACARS

[![AI Assisted](https://www.aihonestybadge.com/badges/ai-assisted-small.svg)](https://www.aihonestybadge.com)

A small Windows client that tracks a flight in MSFS or X-Plane and files the PIREP on a phpVMS 7 site.
It uses only the stock phpVMS 7 API, so no site modules are needed.

## Pilots

Needs Windows 10 or 11 and a simulator link:

- **MSFS 2020 / 2024:** FSUIPC7 running.
- **X-Plane 11 / 12:** XPUIPC installed in X-Plane.

1. Unzip and run `WingACARS.exe`. Windows may warn about an unsigned app. Choose "More info", then "Run anyway".
2. Enter your site URL and the API key from your pilot profile, then Connect.
3. Pick a bid and aircraft, and start while parked at the departure airport with fuel loaded.
4. After shutting down at the arrival gate, press Submit PIREP.

Your key is stored encrypted for your Windows account only. Logs are in `%LOCALAPPDATA%\WingACARS\logs`; send the newest one when reporting a problem.

## Developers

    dotnet run --project src/Acars

Run the tests with `dotnet test tests/Acars.Tests` (they replay real logged flights).

Tick "Demo flight" to try it without a simulator or server. Test against a copy of your site first.

One-time setup: `setup-repo.bat owner/name` connects the folder to an empty GitHub repository and pushes the code.

To release: run `release.bat x.y.z`. If `CHANGELOG.md` has no `## x.y.z` section it drafts one from your commit messages (edit the file first if you want your own wording). It test-builds, bumps the version,
commits, tags and pushes; GitHub builds and publishes the download. The pilot guide shipped in each zip is `docs/PILOT-README.md`. `release.bat -Undo x.y.z` removes a bad release.

## Branding

Name, logo and colours are in `src/Acars/Branding` (see its README). Change them and rebuild; no code changes needed.

## Licence

MIT, see `LICENSE`. Third-party components keep their own licences, listed in `THIRD-PARTY-NOTICES.md`.
