# Plan 399: play DMC in the browser, on a server you host (#406)

## Goal and done line

Play in a browser, on a computer or phone, from your own server (Core 2). Done when every box in #406 is ticked. Terminal play does not change.

**Tried first** (Claude Code 2.1.354, .NET 10, a local stand-in for the Claude API, no usage spent):

- One `claude -p --resume` per message sends the same requests as one process kept running, 0.2 s slower, and leaves nothing running.
- `kill -INT` ends a reply at once; the next message resumes the session.
- `claude auth login` works without a terminal: it prints a link and reads the code from standard input.
- .NET starts a program as another Linux account (`ProcessStartInfo.UserName`); `claude` and `dmc install` run as one, an older one over a newer too.
- A web project using `Dmc.Cli` builds and runs.

Unverified: the image, the compose file, and a real sign-in there.

## Changes

**`src/Dmc.Web`** (new; ASP.NET Core 10, not AOT; `Dmc.Cli.csproj:49` opens its internals to it):

- **Playing.** Each message starts `claude -p --resume` in the player's DMC folder, as their Linux account, with their model and effort and a fixed set of variables; the text goes through standard input. It gets the folder's allow rules (`kit/settings.json:21-28`), which an untrusted folder ignores, and `WebSearch` (`kit/dm-rules.md:84`); anything else that would ask is refused. If the session is gone (logs go after 30 days, `campaign-files.md:210`), a new one resumes from the files (Core 1).
- **The page's data.** The reply, and what DMC is doing, stream as server-sent events. Map and party change when the reply ends, as ruled (`RedrawCommand.cs:8-11`), from `live-data.js` (`MapRedraw.cs:37`) and `PartyPage.Data` (`PartyPage.cs:82`).
- **Buttons type for the player**: start, resume, switch, save, a fresh start after a break (`dm-rules.md:205`), "Roll it for me" (`:127`). The roll card reads the dice notation; typing totals always works.
- **Folders.** A new account gets a Linux account, a home and the image's `dmc install --path`, which makes or refreshes the folder and puts `dmc` in that home, as on any computer (`InstallCommand.cs:62-84`). Imports, exports and uploads also run as the player. The server, root in its container, only reads there, and refuses links.
- **Accounts.** ASP.NET Core Identity. The first visit makes the owner, with a one-time code from the log; the owner adds, resets and turns off the others. Every request checks that the account is still on, and every change checks its `Origin`.

**`src/Dmc.Web/ClientApp`** (new): React, TypeScript, Vite; the screen #406 lists. The map is `dmc`'s SVG, recoloured in CSS.

**`docker/`** (new): `Dockerfile` (Node builds the page; adds `curl` and PostgreSQL 19's client) and `compose.yaml`: `web`, `db` (`postgres:19-trixie`, no published port) and a one-shot `setup` that makes the database password.

**Claude Code** is not in the image. The first start installs the version we tested, with Anthropic's installer, and its own updates are off. The page passes the sign-in code to it and never stores or logs it.

Also: `dmc.sln`, `Directory.Packages.props`, `.gitignore`, `.dockerignore`, `package-lock.json`, `DmcRunner.cs:81`, `tests.yml`, `release.yml`.

## Data storage

| Where | Holds | If lost |
|---|---|---|
| Volume `data`: `players/<id>`, a home each | The DMC folder (campaigns, modules, rules, exports, as files), Claude sign-in and session logs | Restore, sign in |
| `data`: `claude-code` | Claude Code itself | Installed again |
| Volume `db` | Accounts and their Linux ids, settings, conversations, messages, cookie keys; the password file beside them | Restore; without a backup, import the campaigns from the old homes (in the guide) |
| Folder `./backups` | Backups | Copy them to another machine |

- Homes are closed to other players (0700), and backups and the password file to all (root, 0600). Linux accounts vanish with the container, so every start makes them again from the database; an id is never reused, and a first run refuses if homes exist.
- A reply is saved as it arrives, so a crash keeps what was shown.
- **Backup**, refused unless the app is stopped: `docker compose run --rm web backup` writes one file with the database and every home, without sign-ins. `restore FILE` replaces what the file holds. This also moves the app to a new server, or to a new PostgreSQL major: back up, remove volume `db`, replace `compose.yaml`, restore.

## Publishing

One tag and version for `dmc` and the app, in `release.yml`:

- **`image`** (new, after `build`, x64 and ARM64): builds from that run's `dmc`, starts the compose file, plays an exchange with the stand-in API. App changes join the dry run's paths (`:31`). On a tag it saves the tested image as `image-<rid>`, outside `dmc-*` (`:352`).
- **`publish`** also waits for `image`, keeps your approval (`:339`), gains `packages: write` and pushes those images as `ghcr.io/abaskett3/dmc-web:X.Y.Z` before it publishes; once the release is out, a re-run skips this. `compose.yaml` is the ninth file (`:418`), with the image's digest in a comment. The last step always runs and points `latest` at the newest release.

## Updating

`docker compose pull`, then `docker compose up -d`. The old container lets a reply finish (`stop_grace_period`). The new one, and every start:

1. if a migration waits, dumps the database to `backups` (or stops), then migrates;
2. makes the Linux accounts and runs `dmc install` for each; a failure blocks that player only;
3. installs the tested Claude Code; if that fails, keeps the old one.

**Going back** is `DMC_WEB_VERSION=X.Y.Z` in `.env` until you remove it. Migrations may add only tables, columns that are optional or have a default, and plain indexes; a test checks. A campaign migrated since needs its own backup. The owner's page says when a release is newer (`ReleaseSource.cs:38`) and when `compose.yaml` must be replaced.

## Simpler ways considered

- **SQLite:** you chose PostgreSQL.
- **One Linux account for all:** `Bash(dmc *)` takes any path, so one player's DMC could read another's campaign.

## Cost and migration

0 bytes: no kit file changes. No campaign file changes, so no migration. `dmc install` and `dmc update` gain no step.

## Tests and documents

- `tests/Dmc.Web.Tests` (new): one player asking for another's data at every address, streaming, Stop, restart, backup and restore, migrations, the page in Chromium. A Linux-only CI step runs them with `docker run postgres:19-trixie`; they skip locally (`TestEnv.Need`). `tests.yml:86` runs `Dmc.Tests` alone.
- `image` also tests export to terminal play and back, updating from the last release and going back; before the first release, the image replaces itself with its data kept.
- One real session, with your OK.
- New `.docs/web-app.md`. Changed: `README.md`, `user-guide.md`, `product-overview.md`, `architecture.md`, `development.md`, `releases.md`, `dmc-reference.md`, `decisions.md`, `roadmap.md`, `.docs/README.md`, `constitution.md`.

## Decisions taken

- The image is trusted through GitHub's registry and that digest; our signing key covers `dmc` only.
- No self-update button: it would need control of Docker.
- Plain HTTP at home; the guide shows HTTPS and access from outside.

## Decisions for the maintainer

1. **Build it in four pull requests?** *Recommended: yes*, each with its documents: (a) sign in and play; (b) map, party, sheets, roll card, phone; (c) campaigns, modules, rules; (d) publishing, updating, backup. Nothing is published before (d).
2. **Will you read [Anthropic's terms](https://code.claude.com/docs/en/legal-and-compliance) before (d)?** *Recommended: yes; publish publicly if they fit.* "Running Claude Code in your products" needs their Commercial Terms, sign-in must be "Anthropic's own flow" (ours passes a code on), and names are restricted. A public image cannot be made private again (GitHub's docs disagree on how a first one starts, so that is checked first); a private one needs a GitHub token on each server.
3. **Say in constitution Development 3 that the web app is optional and needs only Docker?** *Recommended: yes* (6.1.0).
