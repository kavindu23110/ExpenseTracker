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

In Development, uploads are read through the Claude Code CLI signed in on this machine (`Claude:UseCli` in `appsettings.json`), using your Claude plan's usage. This only works where Claude Code is installed and signed in, under the same Windows user as the API. Anywhere else, `UseCli` is ignored and uploads are read through the Claude API with `ANTHROPIC_API_KEY`, which is billed separately from a Claude plan. With neither, the app still runs, and bills are entered by hand.

The first organization can scan 30 bills a day (`Claude:DailyScans`), because one account pays for them all. The others follow their plan.

To use an API key in Development, set `Claude:UseCli` to `false` and run:

```
cd backend/ExpenseTracker.Api
dotnet user-secrets set "Claude:ApiKey" "<your key>"
```

## Host with Docker

Hosted the same way as DDoc: private, with no host ports, and reached only through Cloudflare WARP. `compose.yaml` runs the API and the frontend, using the SQL Server installed on this machine. The frontend has a fixed address on DDoc's Docker network, `ddoc-hosted_ddoc-hosted`, so DDoc's tunnel carries the traffic, and DDoc must have created that network first.

**Open it at http://172.30.0.50:3000 with WARP connected.** Devices are set up as in DDoc's `HOW-TO.txt`.

1. Create a SQL login named `expense_app` as `db_owner` of the `ExpenseTracker` database, and put its password in `.env` next to `compose.yaml` as `SQL_PASSWORD`. To let people register organizations, also run `ALTER SERVER ROLE dbcreator ADD MEMBER expense_app`. Put a Claude API key there as `ANTHROPIC_API_KEY` to read scanned bills. SQL Server must accept TCP connections on port 1433.
2. Run `docker compose up -d --build`.
3. Create the owner account straight away, because the first visitor becomes the owner.

To deploy code changes later, run `redeploy.cmd`.

### Bills by WhatsApp

Members send a photo or PDF to the WhatsApp Business number; the app reads it, saves it straight away and replies. Duplicates are refused, and numbers not linked under Members are ignored.

1. In Meta for Developers, create a Business app with the WhatsApp product and a phone number.
2. Under Settings, signed in as the owner, enter a verify token (any long random text you choose), the app secret, a permanent System User access token and the phone number ID. Values saved there are encrypted and replace any `WHATSAPP_*` values in `.env`.
3. Give the tunnel a public hostname with HTTPS. Limit it to the path `^/api/whatsapp/webhook(/[0-9]+)?$` and point it at `http://172.30.0.50:3000`, so nothing else in the app becomes public.
4. In the Meta app, set the callback URL to the address shown under Settings (`https://<hostname>/api/whatsapp/webhook`, with a number at the end for organizations registered later) with the same verify token, and subscribe to `messages`.
5. Under Members, the owner enters each member's WhatsApp number.

### Superset charts on the Statistics page

Apache Superset runs as a third container at **http://172.30.0.51:8088** (WARP needed), and its "Household spending" dashboard appears at the bottom of the Statistics page. The API signs in to Superset and gives each signed-in member a five-minute guest token for that one dashboard, so members never need a Superset account. Superset reads the first organization's database, so other organizations don't see it.

- Superset reads the database as `superset_reader`, a SQL login that can only `SELECT` from the views `dbo.ReportBillLines` (one row per item or charge, with the item's own category) and `dbo.ReportBills`. Those views come from the `ReportingViews` migration.
- Secrets live in `.env`: `SUPERSET_SECRET_KEY`, `SUPERSET_GUEST_TOKEN_SECRET`, `SUPERSET_ADMIN_PASSWORD` (sign in as `admin`), `SUPERSET_DB_PASSWORD` and `SUPERSET_DASHBOARD_ID`.
- Setting it up on a new machine: create the `superset_reader` login with `GRANT SELECT` on the two views, then run `superset/register_data.py` and `superset/starter_dashboard.py` inside the container with `docker compose exec`. Put the printed embed ID in `.env` as `SUPERSET_DASHBOARD_ID`, then run `docker compose up -d api`.
- To change the charts, edit the dashboard in Superset; the Statistics page shows the changes straight away. A different dashboard needs **Embed dashboard** switched on, with `http://172.30.0.50:3000` as the allowed domain, and its embed ID in `.env`.

Bills, including their images, live in the local `ExpenseTracker` database and, for organizations registered later, in databases named `ExpenseTracker_` and 12 letters and digits. Back them all up. If this PC is off or asleep, or Docker isn't running, nobody can reach the site.

## Organizations

One server holds many organizations, each a household or business with its own members, bills, settings and branding. Anyone can register one from the sign-in page and becomes its owner, up to the limit in `Organizations:Max` (25). The form checks the name against the existing ones while it is typed. People sign in with the organization's name, their own name and their password. The organization that was there first is called Home until its owner names it under Settings, and leaving the Organization box blank also means that one.

- Each organization has a database of its own, so no query can reach another's bills. The first one uses the `ExpenseTracker` database, which also lists them all in `directory.Organizations`.
- `CurrentOrganization` is set from the sign-in cookie on each request. Code outside a request, or before anyone is signed in, uses `OrganizationScopes`. Without an organization the database cannot be opened.
- At startup the app updates every organization's database. One that fails stays closed, with the reason in the log, and the others open.
- There are two sets of migrations: `Persistence/Migrations` for each organization (`--context AppDbContext`) and `Persistence/DirectoryMigrations` for the list (`--context DirectoryDbContext`).

## Organization features

Registered organizations can record bills the way a business does. The household (the first organization) has none of this, and the API refuses it there.

Every organization keeps who entered each bill, a history of changes, and a bin for deleted bills. The owner can set an amount above which bills need approval, and choose approvers and accountants under Members. Under Settings > Features & approval, the owner turns on:

| Feature | What it adds |
|---|---|
| Petty cash | Cash boxes with a holder, top-ups, advances, counts, handovers, vouchers and a report. Record a cash spend as a normal bill, "Paid from" the box; the balance always follows from the records |
| Supplier bills | Unpaid bills with due dates, part payments and credit notes, on the To pay page |
| Tax and suppliers, Projects, Notes and files, Account codes, Foreign currency | More details on each bill, with reports and a file for accounting software |
| Subscriptions | Services the organization pays for, with reminders and a bill at each renewal |
| Bank matching | Matches the lines of a bank statement (CSV) to payments; a person confirms each one. The file is not kept |
| Month closing | Locks a month. Its bills and cash can't change until the owner opens it again with a reason |

A feature works when the plan includes it, the owner turned it on, and the member has access (`OrganizationRecords`, `PlanLimits`).

## Plans and payment

Each organization has a plan, which decides its features, members and scans a day. A new one tries the highest plan for 30 days, and so do those registered before plans existed. After that it is on Free unless it pays. Features outside the plan stay readable and can be exported; nothing is deleted. `Claude:DailyScans` only limits the first organization, which has no plan.

- The owner of the first organization runs the app, and alone has the **App administration** page: plan names, prices, limits and features, bank details, slips to approve, and each organization's plan and use. Paid plans have no price at first and can't be bought until one is set.
- Organizations pay under Settings > Plan & payment, by bank transfer with a slip, or by card through [PayHere](https://www.payhere.lk). Card details never reach this app. Time is bought for a month or a year and does not renew by itself; the owner is reminded 7 days and 1 day before the end, and has 7 days more to pay.
- For cards, set `PayHere__MerchantId`, `PayHere__MerchantSecret`, `PayHere__Site` (this site's public address) and `PayHere__Sandbox=false` as environment variables of the API. PayHere has to reach `<site>/api/payments/payhere`, because only its signed message extends a plan. `compose.yaml` does not pass these on yet.
- In Development, `PayHere__Pretend=true` (with any merchant ID and secret) pays on a pretend page where no money moves.

## Members and features

The first visit creates the owner account of the first organization. Others join in one of three ways: the owner adds them under Members, they follow an emailed invitation (the link works once, for 7 days), or they choose Register on the sign-in page and wait for the owner to approve them. Invitations are sent from the email account the owner enters under Settings (its password is encrypted; Gmail needs an app password), and links open the site address entered there. Everyone in an organization shares the same data. Under Members, the owner sets for each member whether they have no access, can view or can edit Expenses (with statistics, prices and who owes whom), Budgets (with recurring bills, goals and categories) and Shopping (with the pantry); the API checks this on every request (`AreaAccess`), and it also covers bills and reminders over WhatsApp. The owner can also turn single features off for a member (`Feature`): scanning, deleting and exporting bills, bills by WhatsApp, statistics, prices, who owes whom, the to buy list, the pantry and reminders. New members can use everything. Under Settings, each member can change their own photo, name, WhatsApp number, email and password (which signs out their other devices), choose their own colours, and leave (their name stays on bills and payments). A member who forgets their password can have a link sent to the email in their profile; it works once, for an hour. The owner's email account must be set up for that. Under Settings, the owner sets the organization's name, logo and default colours. Tabs cover budgets, recurring bills, savings goals, your own price history, pantry and shopping list.

Names typed anywhere in the app start every word with a capital (`data-capitalise`, in `lib/capitalise.ts`). Names saved earlier stay as they are, and a shop typed with different capitals is filed under the saved one.

## Restart

Run `.\restart.ps1` or double-click `restart.cmd`. It rebuilds the API and restarts both servers, with logs in `.logs/`. It will not stop other programs using ports 5200 or 3200.

## End-to-end tests

Playwright tests in `frontend/e2e/` drive the real app in Chromium:

```
cd frontend
npx playwright install chromium   # once
npm run e2e                       # npm run e2e:report opens the last report
```

To run two sets side by side, give each its own `E2E_GROUP`, `E2E_API_PORT` and `E2E_WEB_PORT`. Next.js then adds the group's build folder to `tsconfig.json`; leave that out of commits.

They start their own copy of the app (API on 5300, web on 3300) against a separate `ExpenseTracker_E2E` database (and others whose names start with it) that is dropped and recreated each run, so real bills are never touched and the servers on 5200/3200 can keep running. SQL Server and `sqlcmd` must be available. The tests create the owner account, enter bills by hand with item categories, edit and move them, and cover the pantry, budgets, custom charts, members' profiles, that organizations never see each other's data, petty cash, supplier bills, bank matching, month closing, and plans with forged and repeated card messages. Scanning isn't covered because it calls Claude.

## Layout

- `ExpenseTracker.Domain`: bills, categorising and price rules. All business rules live here.
- `ExpenseTracker.Application`: services and ports.
- `ExpenseTracker.Infrastructure`: EF Core, seeds and the `ClaudeBillReaderAdapter`.
- `ExpenseTracker.Api`: HTTP endpoints only.

Categories live in one `Categories` table (built-in and added by members, with a flag for which fill the pantry). Bills, items, budgets, recurring bills, item rules, learned shops, charts and inflation rates link to it by `CategoryId`. Shops (`Shops`), item names (`Items`), members (`Users`) and market prices are linked by Id the same way, and a payment links to its recurring bill. `NameRegistry` maps names to Ids, separately for each organization, so the domain can keep working with names; new shop and item names get their row when they are first saved. Every table has an `Id` primary key.

Removing a member only marks the row (`Users.IsRemoved`), so the bills and payments they made keep their name.

Limits are in `appsettings.json` under `Bills`. Inflation, market prices and timelines are rows in the database and do not update themselves.
