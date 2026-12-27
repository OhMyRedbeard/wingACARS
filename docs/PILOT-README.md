# WingACARS

Tracks your flight in MSFS or X-Plane and files the PIREP on your virtual airline's website.
Nothing to install: unzip and run `WingACARS.exe`.

## What you need

- Windows 10 or 11 (64-bit).
- **MSFS 2020 or 2024:** FSUIPC7 installed and running.
- **X-Plane 11 or 12:** XPUIPC installed in X-Plane.
- Your airline's website address and your **API key** (on your pilot profile page).

WingACARS does not include FSUIPC or XPUIPC. Install them from their own websites.

## Flying a flight

1. Run `WingACARS.exe`. Windows may warn that the app is unsigned: choose **More info**, then **Run anyway**.
2. Enter the website address and your API key. Tick **Remember** to stay signed in on this PC. Click **Connect**.
3. Pick your bid and the aircraft. Book flights on the website first; WingACARS only lists your existing bids. Booked one after signing in? Press **Fetch bids** (or **Refresh**).
4. Load a flight in your simulator, parked at the departure airport with fuel on board, then check the "Before you start" list. **Start flight** unlocks once everything is ready.
5. Fly. The window shows the phase of flight and your live numbers.
6. After landing, taxi in and shut the engines down. **Submit PIREP** lights up. Click it to file the flight.

Use **Cancel flight** to abandon a flight that you don't want recorded.

## If something goes wrong

- **The app closed or crashed mid-flight:** reopen it and click **Connect**. When asked, choose **Yes** to resume.
- **Website unreachable:** keep flying. Reports are kept and sent when the connection returns.
- **"Simulator not found":** make sure FSUIPC7 or XPUIPC is running and the sim has finished loading.
- **Still stuck:** open the settings menu (the gear) and choose **Save problem report**. Send the zip it makes to your airline's staff. It never contains your API key.

## If the sim crashes or a flight goes wrong

- **Hold flight** (under the live numbers) freezes the flight. Load a saved flight in the simulator, then press **Resume flight**. WingACARS finds where on your flight that save fits and takes the time, distance and fuel back to that point.
- If you stop more than 15 nm from your destination, or a touchdown looks like a crash, WingACARS asks whether the flight is over. Answer **No** to put it on hold.
- Flight marked Arrived by mistake? Press **This isn't the end** on the Arrived screen.
- Holds and rollbacks are noted on the PIREP so your staff can see what happened.

## Settings

The gear in the top right opens the settings menu: light or dark theme, the demo flight (to look around without a simulator), the log folder, and removing your saved API key.

## Updates

A button appears in the window when a newer version is available. It opens the download page; replace the old `WingACARS.exe` with the new one. Your settings are kept.

## Privacy

Your API key is stored encrypted for your Windows account only. WingACARS talks only to your airline's website, and to GitHub to check for updates.

## Removing it

Delete `WingACARS.exe`. To remove saved settings and logs too, delete the folder `%LOCALAPPDATA%\WingACARS`.

## Credits and licence

MIT licence, see `LICENSE`. Uses the FSUIPC Client DLL for .NET by Paul Henty. Other components are listed in `THIRD-PARTY-NOTICES.md`.
