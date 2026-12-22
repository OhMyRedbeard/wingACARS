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

## AI Use Disclaimer
**I am a flight simulation enthusiast and website designer *not a software developer***. While I have lots of ideas, I lack the experience and knowledge necessary to create a standalone piece of software. WingACARS code was written by Claude by Anthropic under my direct supervision and direction. I want to be transparent about the division of labor, so I'll provide a brief outline of how the project started and progresses through each step.

I initially asked Claude to create a basic proof of concept with a detailed description of what I wanted the software to do and what I did *not* want it to do. Claude than wrote the initial program. There have been multiple iterations of this software, most of which required multiple test flights across 4 different simulators. Each testing cycle concluded with me submitting session and flight logs to Claude, offering feedback, reporting bugs, and giving detailed guidance to next steps. Every version of the software was tested on both a live and local dev environment install of PHPVMS7 *by me*. No step concluded or was published without thorough testing _by an actual human_. If something was wrong, Claude was instructed to fix it. AI was never used for testing.

This is a _**free**_ project done in my spare time. Payment will _never_ be requested or required. Donations will _never_ be solicited. There will _never_ be a "free" and "premium" tier.

At its core, WingACARS aims to provide my virtual airline and others a free, flexible alternative to paid flight tracking options. As such, requesting even donations would be contrary to the spirit of what WingACARS was created to be.


## Licence

MIT, see `LICENSE`. Third-party components keep their own licences, listed in `THIRD-PARTY-NOTICES.md`.
