# DualMouse Website (`dualmouse.com`)

Zero-dependency static site designed for **Cloudflare Workers Static Assets**. It makes **zero third-party requests** (no external fonts, CDNs, cookies, or trackers) to stay consistent with DualMouse's privacy guarantees.

## Layout

- `public/index.html` — English landing page (`/`)
- `public/zh-CN/index.html` — Simplified Chinese landing page (`/zh-CN/`)
- `public/404.html` — Custom 404 page
- `public/styles.css` — Shared styling and responsive layout
- `public/app.js` — Interactive two-mouse switcher preview
- `public/favicon.ico` & `public/icon.svg` — Site icons
- `public/_headers` — Security headers and cache control
- `public/_redirects` — Short redirects (`/download`, `/github`, `/zh`)
- `public/robots.txt` & `public/sitemap.xml` — Search indexing metadata
- `cloudflare.config.ts` — Workers Static Assets configuration (`cf` CLI)

## Local checks

From the repository root with Python 3.10+ and Node.js 24, run the following commands.

```powershell
python tests/check_public.py
node --check site/public/app.js
python -m http.server 8787 --bind 127.0.0.1 --directory site/public
```

Open http://127.0.0.1:8787/ and /zh-CN/. The Python server does not emulate
Cloudflare headers, redirects or the custom 404 response. Update the allowlist
in tests/check_public.py when intentionally adding public files.

## Deploy from a workstation

Run from site/ with Node.js 24 and Python 3.10+ available as python. Choose a reviewed, exact Cloudflare CLI version.
The static pages themselves do not require Node.js.

```powershell
$version = Read-Host "Reviewed cf version (X.Y.Z)"
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Expected X.Y.Z" }
npm install --no-save --package-lock=false "cf@$version"
if ($LASTEXITCODE) { throw "CLI installation failed" }
.\node_modules\.bin\cf.cmd auth login
if ($LASTEXITCODE) { throw "Login failed" }
npm run preview:deploy
if ($LASTEXITCODE) { throw "Dry run failed" }
```

Verify the account, asset list and Worker name before using `npm run deploy`.
Both the preview command and the deploy command validate the public file list,
release metadata, links and JavaScript before starting the CLI. Do not bypass these
checks with direct CLI deployment.
Only site/public is public. Never upload the repository root.
The CLI version is selected externally. Transitive dependencies are not locked.

## Optional GitHub deployment

1. Configure the production environment for main only. Add the environment secret
   CLOUDFLARE_API_TOKEN with Workers deployment permissions for the target account.
   Set environment variables CLOUDFLARE_ACCOUNT_ID and CF_VERSION (exact X.Y.Z).
2. After the first GitHub Release is available, set the repository variable
   DEPLOY_SITE to true. Run the Website workflow manually on main for the first deploy.
   Later pushes to main that change the public files, Worker config or workflow trigger it.
   Set DEPLOY_SITE to false to disable future deployments.
3. In Workers & Pages, select dualmouse-site and bind dualmouse.com as a custom domain.
   Check for existing DNS records first. Configure proxied www and a permanent redirect
   preserving paths and query strings. Enable HTTPS before redirecting users.
   The HSTS header covers subdomains for one year. Confirm HTTPS on all subdomains first.
4. Check /, /zh-CN/, /zh, /download, /github and a missing page. Verify response
   codes, Location, security headers, the language switch, keyboard controls and touch input.
   To roll back, disable the workflow, restore the previous Worker version and revert
   the affected site change before enabling deployments again.
