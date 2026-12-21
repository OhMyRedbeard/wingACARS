# Rebranding WingACARS

Everything an airline needs to change is in this folder. No code changes are needed.

1. Replace `logo.png` with your logo (square, transparent background, at least 128 x 128).
2. Edit `branding.json`:
   - `name` and `tagline`: the text next to the logo (the tagline is small capitals).
   - `colors` (dark theme) and `lightColors` (light theme): any value you leave out falls back to the built-in default.
3. Rebuild (`dotnet publish`, or push a release tag and let GitHub build it).

| Colour | Used for |
| --- | --- |
| background | the window |
| surface, border | cards, bids and panels |
| field | text boxes |
| text, mutedText | normal and secondary text |
| accent, onAccent | buttons, and the text on them |
| highlight | the current phase, links and small labels |
| logoBackground | a tile behind the logo (a dark tile in the light theme keeps a light logo visible; use `#00000000` for none) |
| good, warning, idle | status dots and checklist results (idle = not connected yet) |

Keep `text` readable on `background` and `surface`, and `onAccent` readable on `accent`.
The "Powered by WingACARS" line in the footer should stay, as should the FSUIPC credit.
