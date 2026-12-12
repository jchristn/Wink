# Wink dashboard

React 19 and Vite. The browser calls the Wink server directly with `fetch`.

```bash
npm ci
npm run dev      # http://127.0.0.1:8801, expects the server on http://127.0.0.1:8800
```

## Pages

| Path | Page | Who sees it |
|---|---|---|
| `/login` | Sign in | Everyone |
| `/dashboard/home` | Setup steps, numbers, latest events | Everyone |
| `/dashboard/live` | Live video, 1 to 16 cameras | Camera read |
| `/dashboard/events` | Motion and connection events | Event read |
| `/dashboard/recordings` | Play, save, protect, and delete recordings | Recording read |
| `/dashboard/cameras` | Add, test, and change cameras | Camera read |
| `/dashboard/users` | People | User read |
| `/dashboard/credentials` | Access keys | Credential read |
| `/dashboard/roles` | Roles and their permissions | Role read |
| `/dashboard/assignments` | Who has which role | Assignment read |
| `/dashboard/sessions` | Open sessions | Session read |
| `/dashboard/tenants` | Tenants | System administrators |
| `/dashboard/audit` | Security events | Audit read |
| `/dashboard/request-history` | Captured API requests | RequestHistory read |
| `/dashboard/api-explorer` | Try every route | Everyone |
| `/dashboard/settings` | Server settings, restart, and dashboard preferences | Everyone. Server settings need a system administrator |
| `/dashboard/server` | Version and health | Everyone |

The server checks every request. The dashboard only hides what would be refused.

## Code

- `src/shared` is TypeScript that the mobile app also uses: the API client, types, and permission rules. It must not use
  browser APIs.
- `src/components/ResourceView.jsx` is the list, form, and delete page that most pages configure.
- `src/i18n/locales` has one file per language. English is the source. A new key must be added to all 12 files, or
  `npm run lint` fails. The translations have not been reviewed by native speakers.
- `src/theme` has the color palettes, with a test for contrast.
