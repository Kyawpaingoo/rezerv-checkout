# Screen recording script (≤ 7 minutes)

The brief asks for: **a OneTime payment, a Recurring payment that saves a card, a saved-card payment, and a
failed payment with retry**. This script covers those four in about 5 minutes and spends the rest on the
idempotency proof (25% of the grade). Scenario IDs (M-01…, A1-01…, B-08…) point to
[TEST_SCENARIOS.md](TEST_SCENARIOS.md).

Target: **6:30**, leaving 30 s of slack. Say the lines in your own words; they're a guide, not a teleprompter.

---

## Before you press record

**Do these the day before:**
- [ ] Run every scenario once end to end (rehearsal). Sandbox pages can be slow the first time.
- [ ] Fill in the Singapore success and declined card numbers in the table in TEST_SCENARIOS.md (section C, Setup step 6), and keep them on a note you can read without switching windows.
- [ ] Run the concurrency tests once so the Testcontainers images are pulled (the first run is slow):
  ```powershell
  dotnet test backend/backend.slnx --filter "FullyQualifiedName~ParallelRequestsWithOneKey" --logger "console;verbosity=normal"
  ```

**Right before recording (10 minutes):**
- [ ] Start the tunnel, put its URL in `.env`, then `docker compose up`.
  ```powershell
  ngrok http 5218
  ```
  ```powershell
  docker compose up
  ```
- [ ] **Clean data, so Aisha has no saved card yet.** Either use a customer who has none, or reset
  everything (this **deletes all local payments and cards**):
  ```powershell
  docker compose down -v
  ```
  ```powershell
  docker compose up
  ```
- [ ] Warm-up: open http://localhost:3000 and http://localhost:5218/swagger once (first Next.js render is slow).
- [ ] In `backend/Api/Api.http`, send `GET /health` and `GET /api/customers` to confirm the API is up. Set
  `@oneTimeKey` to a **new** UUID that you haven't used yet, for the replay demo at 5:00. Don't send the
  checkout requests yet, so no extra rows show in MySQL.
- [ ] Close notifications, hide bookmarks bar, zoom browser to 110–125%, terminal font ≥ 16 pt.
- [ ] Make sure no secret is on screen: don't open `.env` or `appsettings.Development.json`, and don't run
  `docker compose config` (it prints the secret). The tunnel URL itself is fine to show.

**Screen layout:**

| Window | Content |
|---|---|
| Browser tab 1 | http://localhost:3000/checkout |
| Browser tab 2 | http://localhost:5218/swagger |
| Terminal 1 (visible during payments) | Payment log, filtered (command below) |
| Terminal 2 | MySQL shell (command below), with the queries ready to paste |
| Terminal 3 | Repo root, for `dotnet test` |
| Editor tab 1 | `backend/Tests/Checkout/CheckoutApiTests.cs` open at `ParallelRequestsWithOneKey_CreateOneTransactionAndCallTheGatewayOnce` |
| Editor tab 2 | `backend/Api/Api.http` scrolled to the "Idempotency" section |

Terminal 1, payment log:
```powershell
docker compose logs -f --since 1m api | Select-String "2C2P|Transaction|Saved card|Idempotency"
```
Terminal 2, MySQL shell:
```powershell
docker compose exec mysql mysql -uroot -proot checkout
```
Queries to keep in the MySQL terminal:
```sql
SELECT invoice_no, customer_id, product_id, status, amount, payment_channel, masked_card_no, resp_desc, customer_card_id FROM `transaction` ORDER BY id DESC LIMIT 5;
SELECT id, customer_id, masked_card_no, created_at FROM customer_card;
```

---

## Timeline

### 0:00 – 0:30 Intro
**Show:** README top table (the three payment paths), then the checkout page.

> "This is the screen recording to demostrate a checkout app using the 2C2P v4.3 sandbox. I built this system using C# .NET 10 clean-architecture API, MySQL, Redis,
> and a Next.js front end, all from `docker compose up`. New payment methods go through 2C2P's hosted page and are
> confirmed by the backend notification. Saved cards go through the Direct API: Payment Token, Do Payment, then
> Payment Inquiry. I'll show the four payments, then how duplicate charges are prevented."

### 0:30 – 1:35 Scenario 1: OneTime payment (M-01)
**Do:** Aisha Tan + **Drop-in Class** → point at the summary → **Checkout** → hosted page → success card → result page.

> "The summary shows customer, product, payment type, price and currency. When the page loaded it generated an
> Idempotency-Key, a UUID that's sent with checkout. The button disables while the request is in flight."

> (Hosted page) "Because this is a OneTime product, the Payment Token request has no `paymentChannel`, so every
> method the merchant has enabled shows, and there's no save-card option."

> (Result page) "The result comes from our database, not the redirect URL. It's marked Succeeded only by the
> backend notification—"

**Show:** Terminal 1: `Transaction INV… marked Succeeded`.

> "—which the API verified with the merchant secret's HMAC signature and checked the amount and currency of,
> before a conditional update `WHERE status = 'Pending'`."

### 1:35 – 2:45 Scenario 2: Recurring payment that saves a card (M-02)
**Do:** Aisha Tan + **Monthly Membership** → note "Recurring" and no saved cards → **Checkout** → hosted page →
**tick save card** → success card → result.

> "Recurring sends `paymentChannel: CC` and `tokenize: true`, so the hosted page offers cards only, with the
> save-card option. I'll tick it."

**Show:** Terminal 1: `Saved card …XXXXXX… for customer 1`. Terminal 2: run the `customer_card` query.

> "The notification carried a customerToken. We store the token and the masked number only; never the card
> number or CVV. There's a unique index on customer and token, so a repeated notification can't create a second card."

**Do:** Go back to checkout, pick Aisha again.

> "The card shows up straight away: the saved-card list is cached in Redis, and saving a card deletes that customer's cache key."

### 2:45 – 3:45 Scenario 3: Saved-card payment (M-03)
**Do:** Aisha Tan + **Drop-in Class** → select the saved card → **Checkout** → lands directly on the result page.

> "No hosted page this time. The backend requested a Payment Token with the customer token,
> `customerTokenOnly` and no 3DS, then called Do Payment, which is plain JSON, not a JWT."

**Show:** Terminal 1: `payment token created` → `Do Payment … answered 2000` → `Payment Inquiry … answered 0000` → `marked Succeeded`.

> "Do Payment's 2000 only means 'completed', not 'paid', so we always confirm with Payment Inquiry, verify its
> signature and amount like a notification, and only then mark it Succeeded. If Do Payment didn't answer at all,
> we'd never mark it Failed, because the card may have been charged. If the bank asks for 3-D Secure, we send the
> browser there and run the inquiry when it comes back."

**Show:** Terminal 2: both queries: new row has `customer_card_id` set; still **one** card.

### 3:45 – 5:00 Scenario 4: Failed payment and retry (M-04)
**Do:** Wei Jie Lim + **Personal Training Session** → **Checkout** → **declined card** → result page.

> "This is 2C2P's rejected test card. The notification came back with a failure code, so the row is Failed
> and the page shows 2C2P's reason."

**Do:** Click **Go back** → point at the preselected customer and product → **Checkout** → success card → Succeeded.

> "Go back keeps the same customer and product. The retry is a new page load, so it has a new Idempotency-Key and a
> new invoice. A failed key is never reused: replaying it just returns the failure."

**Show:** Terminal 2: the transaction query: one Failed and one Succeeded row for customer 2 with different invoice numbers.

> "If a customer cancels on the hosted page instead, 2C2P sends no notification; the result page runs a Payment
> Inquiry, which reports the cancel, and the row becomes Failed the same way."

### 5:00 – 6:15 Idempotency and concurrency proof (A1-01, B-04, B-07, B-14)
**Show:** Editor tab 1: `ParallelRequestsWithOneKey_CreateOneTransactionAndCallTheGatewayOnce`.

> "The most important part is that a double-click, refresh or retry never charges twice. This test fires 10
> parallel checkout requests with one key through the real API, real MySQL and real Redis in Testcontainers, with
> 2C2P faked. It asserts exactly one transaction row and one 2C2P call, and that a replay returns the same invoice
> and redirect URL. A second test runs the same burst with the Redis lock turned off, to prove the MySQL unique
> index alone still holds."

**Do (Terminal 3):** either show the output of a run you did just before recording, or run it live (about 30–60 s; trim in editing):
```powershell
dotnet test backend/backend.slnx --filter "FullyQualifiedName~ParallelRequestsWithOneKey" --logger "console;verbosity=normal"
```

> "Three layers: first, if a transaction already exists for the key we replay it. Second, a Redis lock per key,
> `SET NX PX`, released only by its owner with a compare-and-delete Lua script; a concurrent duplicate gets 409.
> Third, the unique index on `idempotency_key` if the lock expired or Redis is down."

**Do (Editor tab 2, `Api.http`):** against the running stack and the real sandbox:
1. Send the **OneTime checkout** request: note the `invoiceNo` and `redirectUrl`. Terminal 1 shows
   `2C2P payment token created for INV…`.
2. Send the **same key again** request: same `invoiceNo` and `redirectUrl`. Terminal 1 shows
   `Returning existing checkout …` and **no** second `payment token created`.
3. Send the **"success" notification signed with the wrong key**: 400.

> "Same key again: the same invoice and redirect URL, and the log shows we replayed it instead of calling 2C2P a
> second time. And a forged 'payment succeeded' notification that isn't signed with our merchant secret is
> rejected with 400, so nobody can mark a payment paid by posting to that URL."

**Show (optional, Terminal 2):** the transaction query: one row for that invoice.

### 6:15 – 6:30 Close
**Show:** Swagger, expand `POST /api/checkout` with the `Idempotency-Key` header.

> "Every endpoint is in Swagger with examples, including the Idempotency-Key header. The README covers setup,
> the locking and caching choices, assumptions, and what I'd do with more time. Thanks for watching."

---

## If something goes wrong while recording

| Problem | What to do |
|---|---|
| Result page stays on "Processing payment" | Notification didn't reach the API (tunnel URL changed?). The page runs Payment Inquiry on the 1st and every 5th poll (~15 s), so wait, or say "the notification is late, the inquiry fallback picks it up" — that's a feature. |
| Hosted page shows an error right after Checkout | Check the Payment Token log line and `TWOC2P_*` values; restart with `docker compose up` after fixing `.env`. |
| Saved card needs 3DS (`1001`) | Complete the bank page; you land on the result page and the inquiry confirms it. Mention it as the 3DS path. |
| Concurrency test run is slow | Show the output of a pre-recorded run instead and say so. |
| Over 7 minutes | Cut the Swagger close and shorten the intro; keep the four payments and the idempotency proof. |

## After recording
- [ ] Length ≤ 7:00.
- [ ] No merchant ID or secret visible in any frame.
- [ ] All four required payments visible: OneTime, Recurring with saved card, saved card, failed + retry.
- [ ] Upload and put the link in the README or the submission email.
