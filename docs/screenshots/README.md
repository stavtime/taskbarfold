# Screenshots

Files the site looks for. Both language pages (`docs/index.html` and
`docs/en/index.html`) read from this one folder. Shots that show interface text
come in two languages: the plain name is the Russian interface for the Russian
page, and the `-en` file is the English interface for the English page and the
project README. Shots without text are shared.

A missing file is not a broken image: the slot renders as a labelled
placeholder with the expected name and size, so the page stays presentable
until the shot is dropped in.

| File | Used in | Suggested size | What to capture |
|---|---|---|---|
| `flyout.png`, `flyout-en.png` | Hero | 1280 x 720 | The flyout open over a calm desktop |
| `taskbar-before.png` | "Why" section | 1200 x 200 | A crowded taskbar, many separate pinned icons |
| `taskbar-after.png` | "Why" section | 1200 x 200 | The same taskbar with four TaskbarFold groups |
| `search.png` | Features, large cell | 900 x 640 | Type-to-search filtering the flyout, digits visible |
| `settings.png`, `settings-en.png` | "How it works" | 1280 x 860 | The settings window with a group being edited |

Keep the two taskbar shots at the same width and crop, so the before and after
line up when they sit next to each other.

PNG, no window shadow baked in (the site adds its own frame), and take them at
100% scaling on a dark desktop if possible.

Capture from a demo configuration with neutral sample groups, never from a real
`%APPDATA%\TaskbarFold`: the settings window also lists installed applications.
Pin the language with `TaskbarFold.Core.Localization.Text.IsRussian` rather than
switching the Windows display language. Update the `width` and `height` on the
`<img>` tags when a shot changes size, so the page reserves the right space.
