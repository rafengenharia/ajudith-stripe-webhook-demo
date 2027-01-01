# stripe-webhook-idempotency-demo

A small, runnable demo of the part of a Stripe integration that breaks after the first week:
the webhook handler. It shows four behaviours, with tests, in about 300 lines of C#:

1. **Signature verification before the payload is read.** The handler computes the HMAC over
   `timestamp.payload`, compares it in constant time, and rejects anything older than the tolerance
   window. Nothing is parsed before the signature passes.
2. **Deduplication by event id.** The same event delivered twice, including two deliveries arriving at
   the same time, produces one effect and two `200` responses.
3. **Out-of-order delivery.** Each subscription keeps the `created` timestamp of the last event applied
   to it. An older event that arrives late is acknowledged and recorded, but it does not overwrite newer
   state — so a retried `customer.subscription.deleted` cannot resurrect a subscription that was
   reactivated after it.
4. **Retry safety.** A failure inside the handler returns a non-2xx so Stripe retries, and the retry is
   safe because the effect is written under the same idempotency key.

This is a demo, not the product. It runs in **test mode only**, reads the webhook secret from an
environment variable, never touches a live key, and does not include the billing features of the paid
kit (subscription lifecycle, proration, dunning, catalog, read models). The pattern is the same one the
kit uses.

## Run it

```bash
export STRIPE_WEBHOOK_SECRET=whsec_test_demo_secret
dotnet run --project WebhookDemo.csproj --urls http://127.0.0.1:5199
```

Then post an event with a valid signature:

```bash
BODY='{"id":"evt_1","type":"customer.subscription.updated","created":1700000000,"data":{"object":{"id":"sub_1","status":"active"}}}'
TS=$(date +%s)
SIG=$(printf '%s.%s' "$TS" "$BODY" | openssl dgst -sha256 -hmac "$STRIPE_WEBHOOK_SECRET" -hex | sed 's/^.*= //')
curl -s -X POST http://127.0.0.1:5199/webhook/stripe \
  -H "Stripe-Signature: t=$TS,v1=$SIG" \
  -H 'Content-Type: application/json' \
  -d "$BODY"
```

Post the same body again: the response says `duplicate` and the state does not change.
Inspect the state at `GET /state/sub_1`.

## Tests

```bash
dotnet run --project WebhookDemo.Tests.csproj
```

The tests cover the signature window, a tampered payload, duplicate delivery, two concurrent duplicate
deliveries, an out-of-order event that must not overwrite newer state, and a handler failure that must
return a retryable status.

## What this is not

- Not a production template: the store is in memory, which is fine for a demo and wrong for a server.
- Not a substitute for the Stripe SDK: the signature check is written by hand here so the moving parts
  are visible.
- No live keys, no real customer data, no network calls.

## Layout

Everything that is code sits at the repository root on purpose: ten source files, no folder structure
to explain, and `dotnet build stripe-webhook-demo.slnx` builds the site and the tests together. Each
project lists its own files explicitly, so the two live side by side without stepping on each other.
The only paths outside the root are `AGENTS.md` and `.github/` (CI and the pull request template).

Licence: MIT.
