# Deploying to Azure (free tier)

The app runs as **one Azure App Service** (the API serves the web app, so both share one address and HTTPS)
with an **Azure SQL Database** on the free offer. GitHub Actions builds, tests and deploys it
(`.github/workflows/deploy.yml`) whenever `main` changes.

| Part | Azure service | Free allowance |
|---|---|---|
| App + API | App Service, **Free (F1)** plan, Linux | 60 CPU minutes a day, 1 GB memory, 1 GB storage, HTTPS on `*.azurewebsites.net` |
| Database | Azure SQL Database, **free offer** | Per database each month: 100,000 vCore seconds and 32 GB storage; no end date |

**What to expect on the free tier:** the app sleeps when nobody uses it, so the first visit after a quiet
spell takes 10–30 seconds. The database pauses when idle and takes up to a minute to wake (the API retries
meanwhile). There is no SLA. A custom domain with HTTPS needs a paid App Service plan.

Portal menus change from time to time; if a name below doesn't match exactly, look for the nearest one.

---

## 1. Azure account

1. Sign up at <https://azure.microsoft.com/free> (a card is needed to verify you; the free services below don't charge).
   - The free SQL offer doesn't work with **Azure for Students** subscriptions.
   - Some people report App Service can't be created on a **Free Trial** subscription; if that happens, upgrade it to **Pay-as-you-go**. Free plans still cost nothing.
2. In the portal, create a **Resource group**, e.g. `habit-tracker-rg`, in a region near you (e.g. *Central India*). Put everything below in it, in the same region.

## 2. Database (Azure SQL, free offer)

1. Portal → **Azure SQL** → **Create** → **SQL databases: Single database**. Look for the **"Apply offer"** banner for the free offer and apply it.
2. **Database name:** `habittracker`.
3. **Server:** create new.
   - Server name: something unique, e.g. `habittracker-sql-<yourname>`.
   - Authentication: **Use SQL authentication**. Choose an admin login and a strong password, and keep them somewhere safe (a password manager). Don't put them in the repo.
4. **When the free limit is reached:** choose **Auto-pause the database until next month**, so it never charges.
5. **Networking:** connectivity **Public endpoint**; set **Allow Azure services and resources to access this server** to **Yes** (that's how App Service reaches it). Add your own IP only if you want to connect from your PC.
6. Create it. Then open the database → **Connection strings** → copy the **ADO.NET (SQL authentication)** one and put your password in place of `{your_password}`. You'll paste it in step 4.

## 3. App Service (Free F1, Linux)

1. Portal → **App Services** → **Create** → **Web App**.
2. **Name:** e.g. `habit-tracker-<yourname>`. Your address will be shown on the next screens (it may include a random part).
3. **Publish:** Code. **Runtime stack:** **.NET 10 (LTS)**. **Operating system:** Linux. Same region as the database.
   - If .NET 10 isn't in the list, stop and tell me: we can deploy it self-contained instead.
4. **Pricing plan:** create a new Linux plan and pick **Free F1**.
5. Create it, then open the app's **Overview** and note its **Default domain** (e.g. `https://habit-tracker-yourname.azurewebsites.net`).

## 4. App settings

Open the Web App → **Settings → Environment variables**.

**App settings** (add each, then **Apply**):

| Name | Value | Why |
|---|---|---|
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` | **Required.** Azure handles HTTPS in front of the app; without this, sign-in fails (the cookies need HTTPS). |
| `Admin__Email` | your email | Creates your admin account on first start (double underscore). |
| `Admin__Password` | a strong password | At least 8 characters with a letter and a number. You can delete this setting after the first successful start. |

**Connection strings** tab:

| Name | Value | Type |
|---|---|---|
| `Default` | the ADO.NET connection string from step 2 | **SQLAzure** |

Then:

- **Settings → Configuration → General settings:** **HTTPS Only** = On. Leave the startup command empty
  (if the app doesn't start, set it to `dotnet HabitTracker.Api.dll`).
- **SCM Basic Auth Publishing Credentials** = On (same page). The publish profile in step 5 needs it.

## 5. Connect GitHub

1. Web App → **Overview** → **Download publish profile**. It's a file with a deployment password: don't commit it or share it.
2. GitHub → your repo → **Settings → Secrets and variables → Actions**:
   - **Secrets** tab → New secret `AZURE_WEBAPP_PUBLISH_PROFILE` = the whole content of that file.
   - **Variables** tab → `AZURE_WEBAPP_NAME` = the Web App name (step 3), and `AZURE_WEBAPP_URL` = its address from step 3, starting with `https://` and with no `/` at the end.
3. Delete the downloaded publish profile file.

## 6. Release

The workflow deploys whenever `main` changes. To release what's on `develop`:

1. GitHub → **Pull requests** → **New** → base `main`, compare `develop` → create, check that CI passes, then merge.
2. Watch **Actions → Deploy to Azure**. It builds, tests, deploys, then waits for `/api/health` and checks that sign-in works.
   The first start creates the database tables, so it can take a few minutes.

You can also run it by hand: **Actions → Deploy to Azure → Run workflow**.

## 7. Check it

1. Open your address. Sign in with `Admin__Email` / `Admin__Password`; the **Admin** tab should appear.
2. Register a second account in a private window to see it as a normal user.
3. Optional: remove the `Admin__Password` app setting now that your account exists.

## Troubleshooting

| Symptom | What to check |
|---|---|
| Deploy step fails with an auth error | SCM Basic Auth Publishing Credentials is On; the secret holds the whole, current publish profile (download it again after changing settings). |
| "Sign-in check failed" in the workflow, or sign-in shows an error | `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` is set. |
| App doesn't start / 500 on every page | Web App → **Log stream**. Usually the connection string (name `Default`, type SQLAzure, password filled in) or the database firewall (Allow Azure services). |
| "Admin:Email is set but Admin:Password is not" | Set both, or neither. |
| Site stops working late in the day | The F1 plan's 60 CPU minutes ran out; it resets daily. |
| Database "paused" | The free monthly allowance ran out; it resumes on the 1st. The Azure SQL **Free amount remaining** metric shows usage. |

## Security notes

- Secrets live only in Azure app settings and the GitHub secret, never in the repo.
- "Allow Azure services" lets any Azure service try to connect to the database server (they still need the password). For tighter control, add only the Web App's **outbound IP addresses** (Web App → Networking) as firewall rules instead.
- Turn SCM Basic Auth off again if you stop using the publish profile.
