# Connecting accounts

Nothing is connected until you do it. Each item below needs something only you can do. Open Settings by typing "settings" into ITACHI.

Commands below use `<ITACHI>` for the folder ITACHI is in. For an installed copy that is `%LOCALAPPDATA%\Programs\ITACHI`, with its programs in `app`; for a copy built from source it is the project folder, with its programs in `dist\app`.

## An online AI

Settings, AI. Choose a service, press "Get a key", paste the key and press Enter. ITACHI checks it and suggests a model. OpenAI and Anthropic charge your account by use, and ITACHI can't see the amount; set a limit on their site. Settings, AI also has a daily limit on the number of requests.

## Gemini, for the natural voice (about 2 minutes)

1. Go to https://aistudio.google.com/apikey and create a key in a project **without billing**. That is what keeps it free.
2. In Settings, AI (or on the Start page), paste it next to Gemini.

On the free plan Google may use what you say to improve its products. If you don't want that, leave the key out; ITACHI then uses the voice on this PC.

## Google: Gmail, Calendar, Drive, Sheets, YouTube (about 10 minutes, once)

Google requires your own app registration for this.

1. Open https://console.cloud.google.com, create a project called ITACHI. Do not add billing.
2. APIs and Services, Library: enable Gmail API, Google Calendar API, Google Drive API, Google Sheets API, YouTube Data API v3.
3. Google Auth Platform, Branding: fill in the app name and your email. Audience: External. Add yourself as a test user.
4. Clients, Create client, Desktop app. Copy the client ID and secret into Settings, Connections.
5. Press Sign in. Google warns that the app isn't verified; it is yours, so continue.

While the app stays in "Testing", Google ends the sign-in after 7 days. Choosing "In production" avoids that; for your own use it does not need Google's review, but the warning page stays.

| Account | ITACHI may | ITACHI can't |
|---|---|---|
| Gmail | read mail, recognise sponsorships and deadlines; write drafts if you turn that on | send, delete, or change mail |
| Calendar | read events and plan around them | change events |
| Drive | find files by name | read the contents |
| Sheets | keep one sponsorship sheet that it created; off until you turn it on | see your other sheets |
| YouTube | read your channel's public figures and uploads | upload, edit or comment |

## GitHub (1 minute)

https://github.com/settings/personal-access-tokens, new fine-grained token, public repositories read-only. Paste it in Settings. Shows issues and pull requests assigned to you.

## Your phone (about 15 minutes, once)

You need a free Cloudflare account and [Node.js](https://nodejs.org). In a terminal:

```powershell
cd <ITACHI>\cloud
npx wrangler login
npx wrangler d1 create itachi
```

Copy the `database_id` it prints into `<ITACHI>\cloud\wrangler.toml`, then:

```powershell
npx wrangler d1 execute itachi --remote --file schema.sql
npx wrangler deploy
```

Put the address it prints into Settings, Connections, Phone. ITACHI shows two values and a QR code:

```powershell
npx wrangler secret put PC_HASH
npx wrangler secret put PHONE_HASH
```

Scan the code with the phone's camera, then use "Add to Home screen". The code is the key, so don't show it on stream.

## Other AI assistants

| Service | Bringing earlier conversations in | While you chat |
|---|---|---|
| ChatGPT | Settings, Data controls, Export. Then `itachi-cli import <file>` | not possible |
| Claude | Settings, Privacy, Export. Same import | through MCP, see below |
| Gemini | Google Takeout, My Activity, Gemini Apps, JSON | not possible |
| Any of them | the ZeroTraceX browser extension's save button, one page at a time | no |

**MCP** lets Claude Desktop or Claude Code read your plan and memory and add tasks. Turn on "Let them use ITACHI" in Settings, Connections, then:

```powershell
claude mcp add itachi -- <ITACHI>\app\itachi-cli.exe mcp
```

**Browser extension (ZeroTraceX Browser Bridge):** in Chrome or Edge open `chrome://extensions`, turn on Developer mode, Load unpacked, choose `<ZeroTraceX>\extension`. The button saves the page you're on to `Downloads\ZeroTraceX`, only when you press it. The extension also connects to ZeroTraceX on this PC over `ws://127.0.0.1:8766/zt` so the assistant can read the current tab and click or fill for you — every action still asks you first, password fields are never touched, and nothing listens beyond your own PC. Without the extension, browser control falls back to Chrome/Edge started with `--remote-debugging-port=9222`.

## Not available

- **vidIQ**: no sign-in exists that ITACHI could use. Shown as "Not available".
- **YouTube Studio**: private analytics (revenue, retention) aren't read. Shown as "Limited".
- **Instagram, WhatsApp, Discord, Notion**: not built.
