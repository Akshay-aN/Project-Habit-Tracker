# Deploying (Vercel + Azure free tier)

| Part | Where | Free allowance |
|---|---|---|
| Web app (frontend) | **Vercel**, Hobby plan | Personal, non-commercial use |
| API (.NET) | **Azure App Service, Free (F1)** plan, Linux | 60 CPU minutes a day, 1 GB memory, 1 GB storage, HTTPS on `*.azurewebsites.net`; no end date |
| Database | **SQLite**: one file in the App Service's own storage (`/home/data/habittracker.db`) | Counts toward the 1 GB storage; no separate service |
| Local copy | **LocalDB** on your PC, refreshed from the live data by a one-way sync | — |

GitHub Actions builds, tests and deploys the API (`.github/workflows/deploy.yml`) whenever `main` changes.
Vercel builds the web app from the same branch. The browser only ever talks to the Vercel address:
`web/vercel.json` forwards `/api/*` to Azure, so sign-in cookies stay first-party and no CORS is needed.
(The Azure address also serves the web app, which is handy as a backup address.)

**What to expect on the free tier:** the API sleeps when nobody uses it, so the first request after a quiet
spell takes 10–30 seconds. There is no SLA and no automatic backup: the local sync (step 7) is your backup.
SQLite suits a small group (about 10 users): it's a single file, and it must stay on **one** instance (F1 has one).

Portal menus change from time to time; if a name below doesn't match exactly, look for the nearest one.

---

## 1. Azure account

1. Sign up at <https://azure.microsoft.com/free> (a card is needed to verify you; the free services below don't charge).
2. If the subscription is a **Free Trial**, upgrade it to **Pay-as-you-go** before the trial ends (30 days),
   or Azure disables everything in it. The F1 plan stays free after the upgrade.
   Portal → **Subscriptions** shows which one you have.
3. Optional but recommended: **Cost Management → Budgets** → a budget of 1 (in your currency) with an email alert.
4. Create a **Resource group**, e.g. `habit-tracker-rg`, in a region near you (e.g. *Central India*).

## 2. App Service (Free F1, Linux)

1. Portal → **App Services** → **Create** → **Web App**.
2. **Name:** e.g. `habit-tracker-<yourname>`.
3. **Publish:** Code. **Runtime stack:** **.NET 10 (LTS)**. **Operating system:** Linux.
4. **Pricing plan:** create a new Linux plan and pick **Free F1**.
5. Create it, then note the **Default domain** on its **Overview**.

## 3. App settings

Web App → **Settings → Environment variables** → **App settings** (add each, then **Apply**):

| Name | Value | Why |
|---|---|---|
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` | **Required.** Azure handles HTTPS in front of the app; without this, sign-in fails. |
| `Database__Provider` | `Sqlite` | Use the SQLite file instead of SQL Server. |
| `ConnectionStrings__Sqlite` | `Data Source=/home/data/habittracker.db` | `/home` survives restarts and deploys; `/home/data` is not served to the web. The folder is created on first start. |
| `Admin__Email` | your email | Creates your admin account on first start (double underscore). |
| `Admin__Password` | a strong password | At least 8 characters with a letter and a number. You can delete it after the first start. |

The **Connection strings** tab should be empty (remove `Default` if you added it for Azure SQL).

Then **Settings → Configuration → General settings:** **HTTPS Only** = On, and **SCM Basic Auth Publishing
Credentials** = On (the publish profile in step 4 needs it). Leave the startup command empty
(if the app doesn't start, set it to `dotnet HabitTracker.Api.dll`).

## 4. Connect GitHub

1. Web App → **Overview** → **Download publish profile**. It holds a deployment password: don't commit or share it.
2. GitHub → your repo → **Settings → Secrets and variables → Actions**:
   - **Secrets** → `AZURE_WEBAPP_PUBLISH_PROFILE` = the whole content of that file.
   - **Variables** → `AZURE_WEBAPP_NAME` = the Web App name, and `AZURE_WEBAPP_URL` = its address
     (starting with `https://`, no `/` at the end).
3. Delete the downloaded file.

## 5. Release the API

The workflow deploys whenever `main` changes: open a pull request from `develop` to `main`, check CI passes,
and merge. Watch **Actions → Deploy to Azure**: it builds, tests, deploys, then checks `/api/health` and sign-in.
The first start creates the database file and its tables. You can also run it by hand: **Run workflow**.

## 6. Vercel (web app)

1. <https://vercel.com> → **Add New → Project** → import the GitHub repo.
2. **Root Directory:** `web`. **Framework preset:** Vite (build `npm run build`, output `dist`).
3. **Settings → Git → Production Branch:** `main`.
4. `web/vercel.json` forwards `/api/*` to the Azure address. If you ever rename or recreate the Web App,
   change the address there.
5. Check: `https://<your-vercel-address>/api/health` shows `{"status":"ok"}`, then sign in with your admin account.

## 7. Local copy (LocalDB) and the one-way sync

Locally the API uses LocalDB (SQL Server) by default. To copy the live data into it each time you start the
API locally, set once (use the Vercel or the Azure address; the account must be an **admin** on the live app):

```
cd api/src/HabitTracker.Api
dotnet user-secrets set "Sync:From" "https://<your-vercel-or-azure-address>"
dotnet user-secrets set "Sync:Email" "<live admin email>"
dotnet user-secrets set "Sync:Password" "<live admin password>"
```

On each local start (Development only) the API signs in to the live app, downloads every account and all
data (`GET /api/admin/export`), and **replaces** everything in LocalDB with it. The log says
`Sync: local data replaced with N users …`. If the live app can't be reached, it logs a warning and starts with
the local data unchanged.

- It is **one way**: changes you make locally are never sent up, and the next sync overwrites them.
- The same accounts and passwords work locally (password hashes are copied; sign-in sessions are not).
- To start once without syncing: `dotnet run -- --Sync:From=` (empty value).
- To stop syncing: `dotnet user-secrets remove "Sync:From"`.

If LocalDB doesn't start (`sqllocaldb start MSSQLLocalDB` fails), recreate the instance:
`sqllocaldb delete MSSQLLocalDB` then `sqllocaldb create MSSQLLocalDB -s` (this removes the instance's
databases, so only do it when it won't start anyway).

## 8. Reminders

The API sends reminders itself, but the free plan sleeps after about 20 quiet minutes. The workflow
**Wake for reminders** (`.github/workflows/reminders.yml`) visits it every 15 minutes. It needs only the
`AZURE_WEBAPP_URL` variable from step 4, and starts by itself once it is on `main`.

- GitHub can start scheduled runs late, so a reminder may arrive some minutes after its time. After 3 hours it is skipped.
- In a **private** repo these runs use up the free Actions minutes (about 3,000 a month; the free allowance is 2,000).
  Public repos are free.
- In a public repo, GitHub pauses schedules after 60 days without activity: **Actions → Wake for reminders → Enable**.
- The API now stays awake, so keep an eye on **App Service plan → CPU time** (60 minutes a day on F1).
- If you move to a new address, set `Push__Subject` to it (push services use it to contact the sender).
- Each person turns reminders on in **Settings → App notifications**, once per device. On an iPhone, add the app to the Home Screen first.

## 9. Password-reset emails

"Forgot password?" emails a link, so the API needs an email account to send from. Until it is set up, people are told
to ask the admin. Any SMTP provider works. With Gmail:

1. Use a Google account with **2-Step Verification** on, and create an **app password** for it at
   <https://myaccount.google.com/apppasswords>. This is not the account's normal password.
2. Web App → **Settings → Environment variables** → add these, then **Apply** (the app restarts):

| Name | Value |
|---|---|
| `App__Url` | The address people use, e.g. `https://<your-vercel-address>`. Links in the emails open it. |
| `Email__Host` | `smtp.gmail.com` |
| `Email__Port` | `587` (the default; `465` also works, `25` doesn't) |
| `Email__User` | The Gmail address |
| `Email__Password` | The app password |
| `Email__From` | `Habit Tracker <the Gmail address>` |

3. Check: sign-in page → **Forgot password?** → your email. Look in the spam folder too.

The link works once, for 1 hour. The page gives the same answer whether or not the address has an account.
Failed emails are in the **Log stream** as `Sending a password-reset email failed`.

## Moving off Azure SQL (if you created it earlier)

1. In step 3's settings, add `Database__Provider` and `ConnectionStrings__Sqlite`, and remove the `Default` connection string.
2. Deploy. The app starts with an empty SQLite database; your admin account is created again from `Admin__Email` / `Admin__Password`.
3. Once it works, delete the **SQL database** and the **SQL server** in the portal so nothing can ever charge.

## Troubleshooting

| Symptom | What to check |
|---|---|
| Deploy step fails with an auth error | SCM Basic Auth Publishing Credentials is On; the secret holds the whole, current publish profile. |
| "Sign-in check failed" in the workflow, or sign-in shows an error | `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` is set. |
| App doesn't start / 500 on every page | Web App → **Log stream**. Usually `Database__Provider` or `ConnectionStrings__Sqlite` is mistyped. |
| "created by an older version of the app, without migrations" | An old SQLite file is in the way: rename or delete it (Web App → **Advanced Tools (Kudu) → Bash**, `/home/data`). |
| Vercel shows `DNS_HOSTNAME_NOT_FOUND` on `/api` | The address in `web/vercel.json` doesn't match the Web App's Default domain. |
| "Admin:Email is set but Admin:Password is not" | Set both, or neither. |
| Site stops working late in the day | The F1 plan's 60 CPU minutes ran out; it resets daily. |
| Reminders don't arrive | Settings → App notifications → **Test**. If that works, check **Actions → Wake for reminders** is running. If not, turn notifications off and on, and check the device's own notification settings. On an office network, security software that inspects traffic (e.g. Zscaler) can stop Chrome receiving push: try another network, or ask IT to exclude `mtalk.google.com`. |
| No password-reset email | Spam folder first. Then the **Log stream**: an authentication error means `Email__User` or `Email__Password` (the app password) is wrong. One email per account every 2 minutes. |
| Local sync: "not an admin" or "Signing in … failed" | `Sync:Email` must be an admin account on the live app, with its live password. |

## Security notes

- Secrets live only in Azure app settings, the GitHub secret and your local user secrets, never in the repo.
- The database file is in `/home/data`, outside the folder the web server serves.
- `GET /api/admin/export` returns password hashes; it is admin-only, sent over HTTPS, never cached, and logged.
- The push key pair and device addresses are in the database file. Device addresses are never logged or exported.
- Turn SCM Basic Auth off again if you stop using the publish profile.
