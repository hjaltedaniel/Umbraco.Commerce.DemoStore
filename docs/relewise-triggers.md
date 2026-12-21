# Relewise triggers in Umbraco Engage

The Blendid storefront accepts **Product Category Interest** through a shared webhook.
Relewise detects interest across the catalogue. Editors decide which categories, frequency
and recency qualify for each segment in Engage.

## Site setup

Use the [SQL Server Engage setup](../README.md#umbraco-engage-and-relewise) and configure the same
Relewise dataset as the storefront. Keep the catalogue GUIDs when deploying. The application creates
`dbo.RelewiseCategoryInterest` at startup. The database user needs permission to create it on first run.
Visitor history stays in the environment where it was collected.

Set a unique random `EngageTriggers__Secret` per environment through your secret store.
For a fresh local installation only, generate the key from the repository root with

```sh
cd src/Umbraco.Commerce.DemoStore.Web
openssl rand -hex 32 | python3 -c 'import json,sys; print(json.dumps({"EngageTriggers:Secret":sys.stdin.read().strip()}))' | dotnet user-secrets set
```

With a key already configured, copy it on macOS from the web project directory with

```sh
dotnet user-secrets list | sed -n 's/^EngageTriggers:Secret = //p' | tr -d '\n' | pbcopy
```

Restart the site after configuring the secret. Keep request bodies and secret headers out of logs.
The webhook is unavailable without a secret. The SQLite storefront runs without Engage.

## Configure one trigger in Relewise

1. Open the storefront dataset and create a **Product Category Interest** trigger.
2. Start with **1 category view within 1 day**, no category or product filters, no minimum product views
   if optional, and no login or email requirement. Allow temporary users. Use a short cooldown for testing.
3. Set the destination to `https://<public-store-host>/api/relewise/triggers` using the standard JSON POST.
   Relewise needs a reachable HTTPS address. For local testing, expose only this route through a temporary tunnel.
4. Add the custom setting `EngageSecret` with the site key in the webhook's `Settings` object.
   If your endpoint setup supports custom headers, `X-Engage-Secret` also works and takes precedence.
   Limit access to the trigger configuration to trusted operators.
5. Enable the trigger and trigger processing for the dataset. Use a real browsing session for the first check.
   Simulated deliveries with `IsFakeTrigger: true` are ignored unless you explicitly set
   `EngageTriggers__AllowTestDeliveries=true` before startup. A fake visitor or category still won't match.

## Verify the result

1. In **Engage → Personalization → Segments**, create a segment using
   **Relewise · Category Interest**. Select **Black Tea**, minimum **1**, within **30 days**.
   Save the parameter and segment. For a predictable demo, use a zero control group if available.
2. Visit the storefront in a browser with tracking allowed. Wait for Engage to record the visit,
   open Black Tea and view a product. Check that the Relewise user has the Engage visitor GUID as its temporary ID.
3. Check trigger execution history in Relewise. A successful POST returns HTTP 200 with
   `{"stored":1,"skipped":0}` for one new matching category. An ignored test or ambiguous user returns
   an `ignored` reason. Unknown visitors, unmatched categories and duplicate signals count as skipped.
   HTTP 401 means a missing or incorrect secret, 403 a different dataset, 400 an invalid or unsupported
   payload, and 404 a missing secret on the site or an unavailable route.
4. Open **Engage → Profiles → visitor → External data**. Look for Black Tea, the number of triggers,
   the latest view count and receipt times. New profiles may need an Engage reporting refresh.
5. Revisit the storefront in the same browser. Engage evaluates the parameter on pageviews.
   The existing profile sync sends active segment memberships to Relewise as
   `EngageSegment:<segment GUID>` classifications. Allow for the normal reporting delay in Engage.

## Matching and retention

The receiver authenticates the envelope and publishes an Umbraco notification. Only a known
Engage person with the current `Trigger.User.TemporaryId` or one unambiguous `TemporaryIds` entry
can receive interests. The final GUID in each `Trigger.Categories[].LastPath` must resolve to a
non-trashed Blendid category page. Each distinct matching leaf counts once per delivery.
The receiver stores the latest reported view count for each receipt and skips identical
dataset, visitor, configuration, category and view-count combinations within five minutes.
The envelope's `Id` identifies the configuration. Retries after that window can count again.

One selected category must individually meet the minimum. The lookback is 1–90 days from
receipt in UTC. Older rows are excluded from reads and removed on the next delivery to a known
visitor. No raw payloads, product lists or contact details are retained by the receiver.
Inbound signals do not directly change persona or journey scores.

## Repeat the local smoke test

Run the development site with `EngageTriggers__AllowTestDeliveries=true` only for this test.
From the web project with the Playwright dependency installed, substitute an existing test visitor's
Engage external GUID and the configured dataset ID. This adds one Black Tea interest on each run.

```sh
STORE_URL=https://localhost:44322 \
DATASET_ID='<dataset GUID>' VISITOR_ID='<visitor GUID>' \
CATEGORY_ID=76703479-93b1-44da-9acb-7dd263e64075 \
ENGAGE_SECRET="$(dotnet user-secrets list | sed -n 's/^EngageTriggers:Secret = //p')" \
node tests/relewise-trigger.mjs
```
