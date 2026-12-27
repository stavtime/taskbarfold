# TaskbarFold website

The [Russian](https://taskbarfold.duckapps.ru/) and [English](https://taskbarfold.duckapps.ru/en/) pages are static. Open `docs/index.html` or serve `docs/` locally. Both pages load their own fonts, styles, icons and JavaScript. The download links point to the public server. No build step is required.

## Updating the pages

From the repository root, create an archive of the public files.

```sh
tar -czf taskbarfold-site.tar.gz -C docs index.html en/index.html assets/site.css assets/site.js assets/demo.css assets/demo.js assets/logo.svg assets/city.png assets/preview.png assets/preview-en.png assets/fonts assets/apps assets/groups assets/ritm.png assets/mail.png screenshots/flyout.png screenshots/flyout-en.png screenshots/settings.png screenshots/settings-en.png
```

1. Review the archive and transfer it to staging on the server. Check its SHA-256 after transfer. Extract it under a fresh `/var/www/taskbarfold/releases/<site-revision>/` with directories readable and traversable by nginx and files readable by nginx.
2. Record the target of `/var/www/taskbarfold/current`. Create a temporary symlink to the new release beside it and switch with `mv -Tf`. Switching back to the recorded target rolls the site back.
3. Check both pages, the setup guide, the interactive groups, mobile navigation, donation link, usage notice, both downloads and `/latest.json` over HTTPS. A content-only update requires no nginx reload.

The [nginx configuration](taskbarfold.nginx) is installed as `/etc/nginx/sites-available/taskbarfold`. If a server change is needed, save the previous configuration and run `nginx -t` before reloading. Certbot renews the certificate using the webroot `/var/www/taskbarfold/acme`.

## Downloads and updates

Since [version 1.1.0](https://github.com/stavtime/taskbarfold/releases/tag/v1.1.0), both pages link to the EXE and ZIP on GitHub Releases. The MindSell statistics service polls public release asset counts every 15 minutes. Update the version labels, file names, sizes and [checksums](downloads.sha256) on each release. Archive checksums come from the published files.

The legacy files from [CI run 43744213191](https://github.com/stavtime/taskbarfold/actions/runs/43744213191) stay in `/var/www/taskbarfold/downloads/b4d7579/` to preserve links to 0.1.0.

The update feed is served separately from `/var/www/taskbarfold/feed/latest.json`. The initial file is the repository's `docs/latest.json`. Future page deployments must preserve the live feed. Set `DEPLOY_PATH` to the feed directory when configuring the existing [announcement workflow](../.github/workflows/publish-feed.yml).

## Artwork

The pixel city, Onest and Caveat are shared with the local Ritm landing project. The fonts include their OFL licenses. The [app icon credits](../docs/assets/apps/credits.md) travel with the demo. Taskbar group tiles were exported with `GroupIconRenderer.RenderGroupTilePng` at 96 pixels using the application's eight suggested colors. The header and favicon follow `RenderAppGlyph`.
