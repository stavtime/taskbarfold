# TaskbarFold screenshots

The Russian and English landing pages use the same set of screenshots.

| Files | Where they appear | Size |
|---|---|---|
| `flyout.png`, `flyout-en.png` | Hero when JavaScript is off, English project README | 502 × 343 |
| `settings.png`, `settings-en.png` | Three-step setup guide | 1166 × 933 |

Capture from a demo configuration with neutral groups. The settings window
can show installed applications and must not expose a user's real profile.
Pin the language with `TaskbarFold.Core.Localization.Text.IsRussian` in a test build.
If an image changes size, update the width and height in both HTML files.

The interactive folder is built by `../assets/demo.js`. The link previews
`../assets/preview.png` and `../assets/preview-en.png` are 1200 × 630 browser
captures of the hero with the logo, title, Windows version and demo.
