# Wink dashboard

React 19 and Vite. The browser calls the Wink server directly with `fetch`.

```bash
npm ci
npm run dev      # http://127.0.0.1:8801, expects the server on http://127.0.0.1:8800
```

| Command | What it does |
|---|---|
| `npm run lint` | ESLint, and the translation check |
| `npm run typecheck` | TypeScript check of `src/shared` |
| `npm test` | Unit tests |
| `npm run build` | Production build in `dist` |
| `npm run sync-assets` | Copies the brand art from `assets/brand`. `dev` and `build` run it too |

## Pages

| Path | Page |
|---|---|
| `/login` | Sign in |
| `/dashboard/home` | Every camera, new cameras, latest events, storage |
| `/dashboard/live` | Live video, 1 to 16 cameras |
| `/dashboard/footage` | Recorded video of one camera and day: play, jump, save a clip, delete |
| `/dashboard/clips` | Saved clips |
| `/dashboard/events` | Motion, and cameras that went offline or came back |
| `/dashboard/cameras` | Cameras, search status, and sign-in for new cameras |
| `/dashboard/cameras/{id}` | One camera with live video |
| `/dashboard/ai` | AI services and AI programs (harnesses) |
| `/dashboard/settings` | Server settings, restart, and dashboard preferences |
| `/dashboard/server` | Version, health, storage, and addresses |
| `/dashboard/users`, `/credentials`, `/sessions` | People, access keys, and open sessions |
| `/dashboard/audit`, `/request-history`, `/api-explorer` | Security events, captured requests, and every API route |

Everyone who can sign in can use every page.

Footage links can carry `?camera=`, `&day=YYYY-MM-DD`, and `&at=` (a UTC time). Days follow the time zone of the browser,
so a day can have 23 or 25 hours. Keys: space or K plays, J and L move 10 seconds, P and N go to the previous and next
event.

## Code

- `src/shared` is TypeScript that the mobile app also uses: the API client, types, playback windows, local days, networks,
  and AI forms. It must not use browser APIs. Check the mobile app after a change.
- `src/components/ResourceView.jsx` is the list, form, and delete page that most pages configure.
- `src/hooks/useFootagePlayer.js` plays a day window by window and skips the gaps. `src/utils/timeline.js` has the math of
  the timeline.
- The AI forms come from `GET /api/v1/ai/catalog`. A field or option that has no translation shows the text of the server.
- `src/utils/settingsSections.js` lists the server settings and their order on the page.
- `src/i18n/locales` has one file per language. English is the source. A new key must be added to all 12 files, or
  `npm run lint` fails. The translations have not been reviewed by native speakers.
- `src/theme` has the color palettes, with a test for contrast. `wink` is the default.
