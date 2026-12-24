# Expense Tracker

Scan bills in English or Sinhala, file them, and compare what you paid with market prices and inflation.

| Part | Stack | Runs on |
| --- | --- | --- |
| `frontend/` | Next.js, React Query, Tailwind | http://localhost:3200 |
| `backend/` | ASP.NET Core 10, EF Core | http://localhost:5200 |
| Database | SQL Server, `ExpenseTracker` database | localhost |

## Run it

```
cd backend
dotnet run --project ExpenseTracker.Api --launch-profile http

cd frontend
npm install
npm run dev
```

In Development the API creates the database and seeds the price reference data. It starts with no bills.

## Read real bills

Uploads are read through the Claude Code CLI signed in on this machine (`Claude:UseCli` in `appsettings.json`), using your Claude plan's usage. This only works where Claude Code is installed and signed in, under the same Windows user as the API. If the CLI is not found, the app still runs and uploads show a clear message.

To use an API key instead, set `Claude:UseCli` to `false` and run:

```
cd backend/ExpenseTracker.Api
dotnet user-secrets set "Claude:ApiKey" "<your key>"
```

## Host with Docker

Hosted the same way as DDoc: private, with no host ports, and reached only through Cloudflare WARP. `compose.yaml` runs the API and the frontend, using the SQL Server installed on this machine. The frontend has a fixed address on DDoc's Docker network, `ddoc-hosted_ddoc-hosted`, so DDoc's tunnel carries the traffic, and DDoc must have created that network first.

**Open it at http://172.30.0.50:3000 with WARP connected.** Devices are set up as in DDoc's `HOW-TO.txt`.

1. Create a SQL login named `expense_app` with access to the `ExpenseTracker` database, and put its password in `.env` next to `compose.yaml` as `SQL_PASSWORD`. SQL Server must accept TCP connections on port 1433.
2. Run `docker compose up -d --build`.
3. Sign Claude Code in, once: `docker compose exec -it api claude`, then `/login`. To switch accounts later, run `claude-account.cmd`.
4. Create the owner account straight away, because the first visitor becomes the owner.

To deploy code changes later, run `redeploy.cmd`.

### Bills by WhatsApp

Household members send a photo or PDF to the WhatsApp Business number; the app reads it, saves it straight away and replies. Duplicates are refused, and numbers not linked under Household are ignored.

1. In Meta for Developers, create a Business app with the WhatsApp product and a phone number.
2. Under Settings, signed in as the owner, enter a verify token (any long random text you choose), the app secret, a permanent System User access token and the phone number ID. Values saved there are encrypted and replace any `WHATSAPP_*` values in `.env`.
3. Give the tunnel a public hostname with HTTPS. Limit it to the path `^/api/whatsapp/webhook$` and point it at `http://172.30.0.50:3000`, so nothing else in the app becomes public.
4. In the Meta app, set the callback URL to `https://<hostname>/api/whatsapp/webhook` with the same verify token, and subscribe to `messages`.
5. Under Household, the owner enters each member's WhatsApp number.

### Superset charts on the Statistics page

Apache Superset runs as a third container at **http://172.30.0.51:8088** (WARP needed), and its "Household spending" dashboard appears at the bottom of the Statistics page. The API signs in to Superset and gives each signed-in member a five-minute guest token for that one dashboard, so members never need a Superset account.

- Superset reads the database as `superset_reader`, a SQL login that can only `SELECT` from the views `dbo.ReportBillLines` (one row per item or charge, with the item's own category) and `dbo.ReportBills`. Those views come from the `ReportingViews` migration.
- Secrets live in `.env`: `SUPERSET_SECRET_KEY`, `SUPERSET_GUEST_TOKEN_SECRET`, `SUPERSET_ADMIN_PASSWORD` (sign in as `admin`), `SUPERSET_DB_PASSWORD` and `SUPERSET_DASHBOARD_ID`.
- Setting it up on a new machine: create the `superset_reader` login with `GRANT SELECT` on the two views, then run `superset/register_data.py` and `superset/starter_dashboard.py` inside the container with `docker compose exec`. Put the printed embed ID in `.env` as `SUPERSET_DASHBOARD_ID`, then run `docker compose up -d api`.
- To change the charts, edit the dashboard in Superset; the Statistics page shows the changes straight away. A different dashboard needs **Embed dashboard** switched on, with `http://172.30.0.50:3000` as the allowed domain, and its embed ID in `.env`.

Bills, including their images, live in the local `ExpenseTracker` database, so back that up. The Claude sign-in is kept in a Docker volume. If this PC is off or asleep, or Docker isn't running, nobody can reach the site.

## Household features

The first visit creates the owner account. Others join in one of three ways: the owner adds them under Household, they follow an emailed invitation (the link works once, for 7 days), or they choose Register on the sign-in page and wait for the owner to approve them. Invitations are sent from the email account the owner enters under Settings (its password is encrypted; Gmail needs an app password), and their link opens the address the owner was using when sending it. Everyone shares the same data. Under Household, the owner sets for each member whether they have no access, can view or can edit Expenses (with statistics, prices and who owes whom), Budgets (with recurring bills, goals and categories) and Shopping (with the pantry); the API checks this on every request (`AreaAccess`), and it also covers bills and reminders over WhatsApp. New members can edit everything. Under Settings, each member can choose their own colours, and the owner sets the household's name, logo and default colours. Tabs cover budgets, recurring bills, savings goals, your own price history, pantry and shopping list.

## Restart

Run `.
estart.ps1` or double-click `restart.cmd`. It rebuilds the API and restarts both servers, with logs in `.logs/`. It will not stop other programs using ports 5200 or 3200.

## End-to-end tests

Playwright tests in `frontend/e2e/` drive the real app in Chromium:

```
cd frontend
npx playwright install chromium   # once
npm run e2e                       # npm run e2e:report opens the last report
```

They start their own copy of the app (API on 5300, web on 3300) against a separate `ExpenseTracker_E2E` database that is dropped and recreated each run, so real bills are never touched and the servers on 5200/3200 can keep running. SQL Server and `sqlcmd` must be available. The tests create the owner account, enter bills by hand with item categories, edit and move them, and cover the pantry, budgets and custom charts. Scanning isn't covered because it calls Claude.

## Layout

- `ExpenseTracker.Domain`: bills, categorising and price rules. All business rules live here.
- `ExpenseTracker.Application`: services and ports.
- `ExpenseTracker.Infrastructure`: EF Core, seeds and the `ClaudeBillReaderAdapter`.
- `ExpenseTracker.Api`: HTTP endpoints only.

Categories live in one `Categories` table (built-in and household-added, with a flag for which fill the pantry). Bills, items, budgets, recurring bills, item rules, learned shops, charts and inflation rates link to it by `CategoryId`. Shops (`Shops`), item names (`Items`), members (`Users`) and market prices are linked by Id the same way, and a payment links to its recurring bill. `NameRegistry` maps names to Ids so the domain can keep working with names; new shop and item names get their row when they are first saved. Every table has an `Id` primary key.

Removing a member only marks the row (`Users.IsRemoved`), so the bills and payments they made keep their name.

Limits are in `appsettings.json` under `Bills`. Inflation, market prices and timelines are rows in the database and do not update themselves.
