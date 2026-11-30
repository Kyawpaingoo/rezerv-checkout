# Rezerv Checkout: 2C2P sandbox (Singapore, SGD)

A small checkout app that takes SGD payments through the **2C2P Payment API v4.3 sandbox** in three ways:

| Scenario | How it's paid | What confirms it |
|---|---|---|
| OneTime product, new payment method | 2C2P **Redirect** (hosted page, every method the merchant has enabled) | Backend notification |
| Recurring product, new payment method | Hosted page, card only, with the "save card" option | Backend notification; the card is saved from its `customerToken` |
| Saved card (any product) | **Direct API**: Payment Token → **Do Payment** → **Payment Inquiry**, with no hosted page | Payment Inquiry |

Stack: .NET 10 Web API (clean architecture), EF Core 10 + MySQL 8, Redis, Next.js 16 / React 19 / Tailwind 4.

---

## 1. Run it

### Prerequisites
- Docker (Docker Desktop on Windows/macOS)
- 2C2P sandbox merchant ID and secret key
- An **HTTPS tunnel** to the API, so 2C2P can reach the backend notification URL:
  [ngrok](https://ngrok.com) or [cloudflared](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/) (Cloudflare Tunnel)
- For manual runs and the tests: .NET 10 SDK and Node.js 20+

### HTTPS tunnel for the API
2C2P sends the backend notification to a public `https://` URL, so `localhost` won't work. Start a tunnel to
the API's port 5218 in its own terminal, using either tool:
```bash
ngrok http 5218
# or
cloudflared tunnel --url http://localhost:5218
```
Copy the `https://…` URL it prints, add `/api/payments/2c2p/notification`, and put the result into
`TWOC2P_BACKEND_RETURN_URL` (docker compose) or `TwoC2P:BackendReturnUrl` (dotnet run). Free tunnels get a
new URL each time they start, so update the setting and restart the API after restarting the tunnel.

### Option A: `docker compose` (recommended)
```bash
cp .env.example .env            # then fill in the three TWOC2P_* values (see §2)
docker compose up
```
No `--build` needed: `api` and `web` have `pull_policy: build` in [docker-compose.yml](docker-compose.yml), so
every `docker compose up` rebuilds their images from the current code. Docker's layer cache keeps a rebuild
fast when nothing has changed. MySQL and Redis use the public `mysql:8.0` and `redis:7-alpine` images.

| What | URL |
|---|---|
| Frontend (checkout) | http://localhost:3000 |
| API | http://localhost:5218 (compose maps host 5218 → container 8080) |
| Swagger UI | http://localhost:5218/swagger |
| Health | http://localhost:5218/health |

MySQL is exposed on host port **3307** and Redis on **6379**. The schema and seed data (3 customers,
2 OneTime + 2 Recurring products) are applied automatically when the API starts, through EF Core migrations.

### Option B: manual
```bash
docker compose up -d mysql redis          # or your own MySQL 8 + Redis
cp backend/Api/appsettings.Development.example.json backend/Api/appsettings.Development.json
# fill in TwoC2P:MerchantId, SecretKey, BackendReturnUrl. Set ConnectionStrings:MySql to port 3307 if you use the compose MySQL.
dotnet run --project backend/Api          # http://localhost:5218, Swagger at /swagger

cd frontend
cp .env.example .env                      # NEXT_PUBLIC_API_BASE_URL=http://localhost:5218
npm install
npm run dev                               # http://localhost:3000
```
The API **refuses to start** until every `TwoC2P` option is set (options validation on start), so a
missing secret shows up at startup rather than on the first payment.

### Tests
```bash
dotnet test backend/backend.slnx          # Docker must be running (Testcontainers starts MySQL 8 + Redis)
cd frontend && npm run lint && npm run build
```
The required concurrency proof is in [backend/Tests/Checkout/CheckoutApiTests.cs](backend/Tests/Checkout/CheckoutApiTests.cs):
- `ParallelRequestsWithOneKey_CreateOneTransactionAndCallTheGatewayOnce`: 10 parallel `POST /api/checkout`
  with one `Idempotency-Key` against real MySQL and Redis (2C2P faked), asserting **exactly one transaction row
  and one 2C2P call**, and that a later replay returns the same `invoiceNo` and `redirectUrl`.
- `ParallelRequestsWithOneKey_WithoutTheRedisLock_UniqueIndexStillAllowsOnePayment`: the same test with
  the lock disabled (as when Redis is down), proving the MySQL unique index alone still allows one payment.

Run only the concurrency proof:
```bash
dotnet test backend/backend.slnx --filter "FullyQualifiedName~ParallelRequestsWithOneKey"
```

**Manual API checks:** [backend/Api/Api.http](backend/Api/Api.http) has a request for every endpoint, for
Visual Studio, Rider, or VS Code with the REST Client extension. It covers the three payment paths, replaying
an Idempotency-Key, the 400 validation errors, the transaction read and Payment Inquiry, and forged
notifications (wrong key, `alg: none`) that must be rejected. Swagger UI's **Try it out** works too.

---

## 2. Configure 2C2P credentials

Secrets are **never committed**. Put them in one of two places:
- **docker compose**: `.env` in the repo root (gitignored; template: [.env.example](.env.example)):
  `TWOC2P_MERCHANT_ID`, `TWOC2P_SECRET_KEY`, `TWOC2P_BACKEND_RETURN_URL`.
- **dotnet run**: `backend/Api/appsettings.Development.json` (gitignored; template:
  [appsettings.Development.example.json](backend/Api/appsettings.Development.example.json)). It is also
  excluded from the Docker image by `.dockerignore`.

| Setting | Value |
|---|---|
| `TwoC2P:BaseUrl` | `https://sandbox-pgw.2c2p.com/payment/4.3/`. It **must end with `/`**, or `HttpClient` drops the `4.3` segment. |
| `TwoC2P:MerchantId` / `SecretKey` | Sandbox credentials from 2C2P |
| `TwoC2P:BackendReturnUrl` | `https://<your-tunnel>/api/payments/2c2p/notification` (must be publicly reachable) |
| `TwoC2P:FrontendReturnUrl` | `http://localhost:3000/payment/return` (default) |

The JWT HMAC key is the secret key's characters as UTF-8 bytes, **not** hex-decoded. This was checked
against the sample token in 2C2P's JWT docs (`TwoC2PJwtTests.ReadAsync_AcceptsTheSampleTokenFromThe2C2PDocs`).

**Test cards:** use the **Singapore** set on 2C2P's *Test cards / accounts* page, including its declined card,
for the failure-and-retry path.

---

## 3. Project structure

```
backend/                              .NET 10 solution (backend.slnx)
  Api/                                ASP.NET Core Web API
    Controllers/                      Checkout, Customers, Products, Transactions, PaymentNotifications
    ErrorHandling/                    ApplicationExceptionHandler: exceptions → RFC 7807 problem details
    Program.cs                        DI wiring, Swagger (XML comments + examples), health checks
  Application/                        Use cases; depends only on Domain
    Abstractions/
      IRepository/                    ICustomerRepository, IProductRepository, ICustomerCardRepository,
                                      ITransactionRepository, TransactionInsertResult
      IServices/                      one interface per service (ICheckoutService, IPaymentResultRecorder, ...)
                                      + Infra-implemented ICacheService, IDistributedLock, IPaymentGateway
    Payments/                         provider-neutral payment types (PaymentGatewayDtos.cs) + their exceptions
    Checkout/                         CheckoutService, SavedCardPayment, InvoiceNumberGenerator, CheckoutDtos.cs
    Notifications/                    PaymentNotificationService (backend notification)
    PaymentResults/                   PaymentResultRecorder (the one place results are applied), PaymentInquiryService
    Customers/ Products/ CustomerCards/ Transactions/
                                      read services with cache-aside, each with its <Feature>Dtos.cs
    LookupCache.cs                    cache keys and TTLs
  Domain/                             No dependencies
    Entities/                         Customer, Product, Transaction, CustomerCard
    Enums/                            PaymentType, TransactionStatus
  Infra/                              Implements the Application interfaces
    Persistence/                      CheckoutDbContext, Configurations/ (mapping + seed), Migrations/,
                                      Repositories/, MySqlErrors (duplicate-key detection)
    Redis/                            RedisDistributedLock (SET NX PX + Lua release), RedisCacheService
    Payments/TwoC2P/                  TwoC2PPaymentGateway (typed HttpClient), TwoC2PJwt (sign/verify),
                                      TwoC2PModels, TwoC2POptions, TwoC2PResponseCodes, TwoC2PPaymentChannels
    HealthChecks/                     MySQL (Unhealthy when down), Redis (Degraded when down)
    DependencyInjection.cs            the one line that picks the active payment provider
  Tests/                              xUnit: unit tests with fakes + API/repository tests on Testcontainers
    Checkout/ Notifications/ Transactions/ Persistence/ Payments/TwoC2P/ Api/ ErrorHandling/
frontend/                             Next.js 16 App Router, React 19, Tailwind 4
  app/                                /checkout, /payment/return (route handler), /payment/result,
                                      /customers, /products, error.tsx
  components/
    checkout/                         checkout-loader (Idempotency-Key per page load), checkout-form,
                                      payment-method-options, order-summary, use-customer-cards
    payment-result/                   payment-result, use-transaction-status (polling + Inquiry)
    ui/                               presentational building blocks (button, select, table, panel, alert, ...)
  lib/                                api.ts (fetch + ApiError from problem details), types.ts, format.ts
```

Dependencies point inwards: `Domain ← Application ← Infra / Api`. 2C2P, MySQL and Redis sit behind
interfaces implemented in Infra. **The payment provider is behind `IPaymentGateway`**, which uses only
provider-neutral types. Adding a second provider means a new folder under `Infra/Payments/` plus the one
DI line in `Infra/DependencyInjection.cs`. Each transaction records its `payment_provider`.

### API
| Method | Path | Purpose |
|---|---|---|
| GET | `/api/customers` | Seeded customers |
| GET | `/api/products` | Seeded products |
| GET | `/api/customers/{id}/cards` | A customer's saved cards (masked) |
| POST | `/api/checkout` | Body `customerId`, `productId`, optional `customerCardId`; header **`Idempotency-Key`** (UUID). Returns `invoiceNo`, `status`, `redirectUrl` |
| POST | `/api/payments/2c2p/notification` | 2C2P `backendReturnUrl` |
| GET | `/api/transactions/{invoiceNo}` | Status and details for the result page (never cached) |
| POST | `/api/transactions/{invoiceNo}/inquiry` | Runs Payment Inquiry for a Pending payment, then returns the status |

Errors are RFC 7807 problem details:
- **400**: unknown customer or product, a card that isn't the customer's, a missing or non-UUID key, or a notification that fails verification.
- **409**: the same key is still in progress.
- **502**: 2C2P unreachable.
- **500**: anything else (generic body).

---

## 4. Payment flows

New payment methods go through 2C2P's **hosted page** and are confirmed by the **backend notification**.
Saved cards go through the **Direct API**: Payment Token, Do Payment, then Payment Inquiry. Both start
with the same Payment Token request, and in both a result is only ever applied to a Pending row.

```mermaid
sequenceDiagram
    participant B as Browser
    participant API as Checkout API
    participant DB as MySQL
    participant P as 2C2P

    B->>API: 1. POST /api/checkout + Idempotency-Key
    API->>DB: 2. insert transaction (Pending)
    API->>P: 3. Payment Token request
    P-->>API: 4. paymentToken (+ webPaymentUrl)
    alt New payment method: hosted page
        API-->>B: 5a. redirectUrl = webPaymentUrl
        B->>P: 6a. customer pays on the 2C2P hosted page
        P->>API: 7a. backend notification (signed JWT)
        API->>DB: 8a. verify, check amount + currency, update WHERE status = 'Pending'
        API-->>P: 9a. 200
        P->>B: 10a. back to /payment/result
    else Saved card: Direct API
        API->>P: 5b. Do Payment (customerToken)
        P-->>API: 6b. respCode (2000 is not success)
        API->>P: 7b. Payment Inquiry
        P-->>API: 8b. signed result
        API->>DB: 9b. verify, check amount + currency, update WHERE status = 'Pending'
        API-->>B: 10b. invoiceNo + status, then /payment/result
    end
    B->>API: 11. GET /api/transactions/{invoiceNo} (polls while Pending)
    API->>DB: 12. read status (never cached)
```

The two diagrams below show the same flows at class level.

### Payment Token parameters
Every request is a signed JWT (`{ "payload": "<JWT>" }`) carrying `merchantID`, `invoiceNo`, `description`,
`amount`, `currencyCode: "SGD"`, `frontendReturnUrl`, `backendReturnUrl`, plus:

| Scenario | Extra parameters |
|---|---|
| OneTime, new method | none (no `paymentChannel`, so every method shows) |
| Recurring, new method | `paymentChannel: ["CC"]`, `tokenize: true` |
| Saved card | `paymentChannel: ["CC"]`, `customerToken: ["<token>"]`, `customerTokenOnly: true`, `request3DS: "N"` |

The response JWT is verified (HS256 only, so `alg: none` is rejected). `0000` → store `paymentToken` and
return `webPaymentUrl`. Any other code → the transaction is marked **Failed** with `respCode`/`respDesc`.

### Hosted page (new payment method)

```mermaid
sequenceDiagram
    participant B as Browser (Next.js)
    participant API as Api controllers
    participant CS as CheckoutService
    participant L as RedisDistributedLock
    participant TR as TransactionRepository
    participant GW as TwoC2PPaymentGateway
    participant P as 2C2P
    participant NS as PaymentNotificationService
    participant R as PaymentResultRecorder

    B->>API: 1. POST /api/checkout + Idempotency-Key
    API->>CS: 2. CheckoutController → CheckoutAsync
    CS->>TR: 3. GetByIdempotencyKeyAsync (seen before? replay it)
    CS->>L: 4. AcquireAsync("checkout-lock:{key}")
    Note over CS,L: null = another request holds it → 409
    CS->>TR: 5. InsertAsync (status Pending, unique idempotency_key)
    CS->>GW: 6. CreatePaymentSessionAsync
    GW->>P: 7. Payment Token (signed JWT)
    P-->>GW: 8. paymentToken + webPaymentUrl
    CS->>TR: 9. SetPaymentSessionAsync (token + redirectUrl)
    CS-->>B: 10. invoiceNo + redirectUrl
    B->>P: 11. customer pays on the hosted page
    P->>NS: 12. POST /api/payments/2c2p/notification (via PaymentNotificationsController)
    NS->>GW: 13. ReadPaymentResultAsync (verify JWT)
    NS->>R: 14. RecordAsync (after GetByInvoiceNoAsync)
    R->>TR: 15. MarkSucceedIfPendingAsync / MarkFailedIfPendingAsync
    Note over R: amount + currency checked first. A Recurring card is saved once via CustomerCardRepository.InsertAsync
    NS-->>P: 16. 200
    P->>B: 17. return to /payment/return → 303 /payment/result
    loop every 3 s while Pending
        B->>API: 18. GET /api/transactions/{invoiceNo} (fresh from MySQL)
        Note over B,API: 1st and every 5th poll: POST .../inquiry → PaymentInquiryService → R
    end
```

1. Insert a **Pending** transaction (`invoiceNo`, idempotency key, amount copied from the product), then request the Payment Token.
2. The browser goes to `webPaymentUrl`; the customer pays there (3DS is handled by 2C2P).
3. 2C2P POSTs the **backend notification**. The handler runs these steps:
   1. Verify the JWT (reject with 400 on failure).
   2. Find the transaction by `invoiceNo`.
   3. Check amount **and** currency.
   4. Update the status with a conditional `UPDATE … WHERE status = 'Pending'`.
   5. Save any `customerToken` once (unique `(customer_id, customer_token)`).
   6. Return 200.

   Duplicate or parallel notifications change nothing. A verified notification for an unknown invoice also gets 200, so 2C2P stops retrying it.
4. 2C2P returns the browser to `/payment/return?invoiceNo=…`, a route handler that accepts GET or POST and sends a 303 to `/payment/result`.
5. The result page reads **our database**, polling every 3 s while Pending, then shows a "Check again" button.

**Inquiry fallback:** 2C2P doesn't always send a notification. In particular, it sends none when the customer
**cancels on the hosted page**. So while the result page polls, it calls
`POST /api/transactions/{invoiceNo}/inquiry` on the first poll and every 5th poll after that (about every 15 s).
The Inquiry answer is applied **exactly like a notification**: verified, amount and currency checked, and only
while Pending.
- A cancel (`0003` "Transaction is cancelled") becomes **Failed**, with that reason and **Go back**.
- "Pending" answers (`0001`/`2001`) and "no payment yet" answers (`2002` Transaction not found, `4071`, `4140`)
  leave the row Pending, so a customer who is still paying is never failed early.

### Saved card (Direct API)

```mermaid
sequenceDiagram
    participant B as Browser (Next.js)
    participant API as Api controllers
    participant CS as CheckoutService
    participant L as RedisDistributedLock
    participant TR as TransactionRepository
    participant SC as SavedCardPayment
    participant GW as TwoC2PPaymentGateway
    participant P as 2C2P
    participant IS as PaymentInquiryService
    participant R as PaymentResultRecorder

    B->>API: 1. POST /api/checkout (customerCardId) + Idempotency-Key
    API->>CS: 2. CheckoutController → CheckoutAsync
    CS->>TR: 3. GetByIdempotencyKeyAsync (seen before? replay it)
    Note over CS: CustomerCardRepository.GetForCustomerAsync: the card must be the customer's, else 400
    CS->>L: 4. AcquireAsync("checkout-lock:{key}")
    Note over CS,L: null = another request holds it → 409
    CS->>TR: 5. InsertAsync (status Pending, customer_card_id set)
    CS->>GW: 6. CreatePaymentSessionAsync (customerToken, customerTokenOnly, request3DS N)
    GW->>P: 7. Payment Token (signed JWT)
    P-->>GW: 8. paymentToken (no hosted page used)
    CS->>SC: 9. PayAsync
    SC->>GW: 10. PaySavedCardAsync
    GW->>P: 11. Do Payment (plain JSON, channel CC, customerToken)
    P-->>GW: 12. respCode (+ 3DS URL)
    alt 1001: bank wants 3-D Secure
        SC->>TR: 13a. SetPaymentSessionAsync (token + 3DS URL)
        SC-->>B: 14a. invoiceNo + redirectUrl = 3DS page
        B->>P: 15a. 3DS challenge, then back to /payment/result
        B->>API: 16a. POST /api/transactions/{invoiceNo}/inquiry
        API->>IS: 17a. TransactionService.InquireAsync → ConfirmAsync
    else anything else (2000 is not success) or no answer
        SC->>TR: 13b. SetPaymentSessionAsync (token, no redirect)
        SC->>IS: 14b. ConfirmAsync
    end
    Note over B,R: both branches continue at step 18
    IS->>GW: 18. InquireAsync
    GW->>P: 19. Payment Inquiry
    P-->>GW: 20. signed result
    IS->>R: 21. RecordAsync
    R->>TR: 22. MarkSucceedIfPendingAsync / MarkFailedIfPendingAsync
    Note over R: amount + currency checked first. 0001/2001 stay Pending
    CS-->>B: 23. invoiceNo + status, then /payment/result (no-3DS branch)
    loop every 3 s while Pending
        B->>API: 24. GET /api/transactions/{invoiceNo} (fresh from MySQL)
        Note over B,API: 1st and every 5th poll: POST .../inquiry → PaymentInquiryService → R
    end
```

1. Check that `customerCardId` belongs to the customer (a card owned by someone else gets the same 400 as a missing one).
2. Request a Payment Token with the saved-card parameters.
3. Call **Do Payment**: plain JSON, not JWT, with `paymentToken`, `payment.code.channelCode: "CC"` and `payment.data.customerToken`.
4. Act on the Do Payment answer:
   - `1001` → return the 3DS URL (`data`) as `redirectUrl`. When the browser comes back, the result page triggers Payment Inquiry.
   - Anything else, including `2000` → call **Payment Inquiry** right away. **`2000` alone never marks a payment Succeeded.**
   - No answer (timeout or 5xx) → **never** marked Failed, because the card may have been charged. Inquiry decides.
5. Handle the Inquiry result like a notification: verify the JWT, check amount and currency, and update only `WHERE status = 'Pending'`.
   - `0000` → Succeeded
   - `0001`/`2001` → stays Pending
   - anything else → Failed

All payment results (notification and Inquiry) go through one class, `PaymentResultRecorder`, so they follow the same rules.

---

## 5. Idempotency, locking and caching, and why

**Goal:** a double-click, refresh or retry on a slow network must never create two charges.

- **Idempotency-Key**: the frontend makes a UUID per checkout page load. It keeps that key when the same
  selection is retried, and makes a new one when the customer, product or payment method changes.
  `POST /api/checkout` requires the key: a missing key gets a 400, and so does a key that isn't a UUID.
- **Replay**: if a transaction already exists for the key, the original response is returned (same `invoiceNo`,
  `status`, `redirectUrl`) and **2C2P is not called again**. A row that is still Pending with no payment token
  yet means the first request is still talking to 2C2P, so the duplicate gets **409** and the frontend asks
  the customer to retry shortly.
- **Redis distributed lock** per key: `SET checkout-lock:{key} <owner> NX PX 120000`, released only by its
  owner through a compare-and-delete Lua script. A concurrent duplicate that can't get the lock gets **409**.
  The lock lives in Redis, not in memory, so it works with several API instances. The TTL (120 s) is longer
  than the slowest checkout (three 2C2P calls with a 30 s timeout each).
- **MySQL unique index on `idempotency_key`**: the final guard if the lock expired or Redis is down. The
  request that loses the insert replays the winner's row instead of calling 2C2P. If Redis is unreachable,
  checkout **continues without the lock**: the index still prevents a second transaction, and `/health`
  reports *Degraded* rather than taking payments down.
- **Nothing outside the lock decides payment state.** Every status change is a single conditional
  `UPDATE … WHERE status = 'Pending'`, so a notification, an Inquiry and a gateway failure racing each other
  can't overwrite a final status.
- **Caching (cache-aside in Redis):** customers and products (seed data, 1 h TTL) and each customer's
  saved-card list (5 min TTL). Saving a new card **deletes that customer's card-list key**. The short TTL only
  limits how long a stale list could survive if that delete fails, or if a reader that loaded the old list
  writes it back right after the delete. Redis errors are treated as cache misses.
- **Transaction status is never cached**: the result-page endpoints read MySQL every time and send
  `Cache-Control: no-store`.

---

## 6. Data model

Four tables, created by EF Core migrations ([backend/Infra/Persistence/Migrations](backend/Infra/Persistence/Migrations)):
`customer`, `product`, `transaction`, `customer_card`.

```
customer 1 ──< transaction >── 1 product
customer 1 ──< customer_card 1 ──< transaction   (customer_card_id is optional)
```

**`customer`** (3 seeded rows)

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | `INT` | no | PK, auto-increment |
| `first_name` | `VARCHAR(100)` | no | |
| `last_name` | `VARCHAR(100)` | no | |
| `email` | `VARCHAR(255)` | no | unique `ux_customer_email` |

**`product`** (4 seeded rows: 2 OneTime, 2 Recurring)

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | `INT` | no | PK, auto-increment |
| `name` | `VARCHAR(150)` | no | |
| `description` | `VARCHAR(500)` | no | |
| `price` | `DECIMAL(12,2)` | no | copied to `transaction.amount` at checkout |
| `currency` | `CHAR(3)` | no | `SGD` |
| `payment_type` | `ENUM('OneTime','Recurring')` | no | decides the Payment Token parameters |

**`transaction`**

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | `BIGINT` | no | PK, auto-increment |
| `customer_id` | `INT` | no | FK → `customer` |
| `product_id` | `INT` | no | FK → `product` |
| `customer_card_id` | `INT` | yes | FK → `customer_card`: the card charged, or the card this payment saved |
| `invoice_no` | `VARCHAR(50)` | no | unique `ux_transaction_invoice_no`; sent to 2C2P |
| `idempotency_key` | `VARCHAR(100)` | no | unique `ux_transaction_idempotency_key`: the final duplicate guard |
| `amount` | `DECIMAL(12,2)` | no | |
| `currency` | `CHAR(3)` | no | |
| `status` | `ENUM('Pending','Succeeded','Failed')` | no | changed only by `UPDATE … WHERE status = 'Pending'` |
| `payment_provider` | `VARCHAR(20)` | no | `IPaymentGateway.ProviderName`, e.g. `2C2P` |
| `payment_token` | `VARCHAR(255)` | yes | set once 2C2P has answered the Payment Token request |
| `redirect_url` | `VARCHAR(500)` | yes | hosted page or 3DS URL, returned on replay |
| `payment_channel` | `VARCHAR(30)` | yes | e.g. `CC`, from the payment result |
| `masked_card_no` | `VARCHAR(30)` | yes | e.g. `411111XXXXXX1111` |
| `provider_ref` | `VARCHAR(255)` | yes | 2C2P `tranRef` |
| `resp_code` | `VARCHAR(10)` | yes | 2C2P response code (or `MISMATCH`) |
| `resp_desc` | `VARCHAR(255)` | yes | 2C2P response description |
| `created_at` | `DATETIME(6)` | no | UTC |
| `paid_at` | `DATETIME(6)` | yes | UTC, set when Succeeded |

**`customer_card`**

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | `INT` | no | PK, auto-increment |
| `customer_id` | `INT` | no | FK → `customer` |
| `customer_token` | `VARCHAR(100)` | no | 2C2P token; unique with `customer_id` (`ux_customer_card_customer_token`) |
| `masked_card_no` | `VARCHAR(30)` | no | shown in the saved-card list |
| `created_at` | `DATETIME(6)` | no | UTC |

- All timestamps are UTC (an EF value converter makes sure values read back are marked UTC).
- Foreign keys use `RESTRICT`, so payment records are never deleted along with a customer, product or card.
- **No card numbers or CVV are stored.** Only 2C2P's masked `accountNo` (e.g. `411111XXXXXX1111`) and the `customerToken` are kept.
- Columns added beyond the brief's minimum:
  - `payment_token`: marks "2C2P has answered" for replays.
  - `redirect_url` (500): the replayed redirect, either the hosted page or 3DS.
  - `payment_provider`: which `IPaymentGateway` handled the payment.
  - `customer_card_id`: the card charged (saved-card payment) or the card this payment saved (Recurring, linked after Succeeded).
- Widened from the brief's minimum to match 2C2P's own field limits: `provider_ref` and `resp_desc` are 255 characters, and `payment_channel` is 30.

---

## 7. Assumptions and trade-offs

- **MySQL provider:** `Microting.EntityFrameworkCore.MySql` (MIT), a maintained fork of Pomelo. Pomelo has no
  EF Core 10 release; the fork keeps the same API (`UseMySql`).
- **Card saving:** a card is saved only from a **Succeeded** result that carries a `customerToken`, and only for a
  **new-card** payment. A saved-card payment never creates a card, even if the result echoes the token back.
  If the customer didn't tick "save card", the payment is recorded normally and no card is created.
- **OneTime** relies on not sending `tokenize`, so the hosted page offers no card saving.
- **Inquiry `0001`/`2001` stays Pending** rather than Failed (the brief says "otherwise Failed"). Failing the
  row would block the later real outcome from applying. "No payment for this invoice yet" (`2002`, `4071`,
  `4140`) is also treated as Pending, not Failed: the customer may still be on the hosted page, or right after
  Do Payment the card may already be charged.
- **Amount or currency mismatch** in a verified result → the transaction is marked Failed (`MISMATCH`) and an
  error is logged for follow-up. It is never marked Succeeded.
- **2C2P unreachable during Payment Token** → 502, and the row is marked Failed (nothing can have been charged
  without a token). A replay of that key therefore returns 200 with `status: Failed`, not a second 502; a new
  attempt uses a new key.
- **Same key, different body:** the original response is replayed. The frontend makes a new key whenever the
  selection changes, so this only happens with a hand-crafted request.
- **Abandoned hosted page stays Pending.** If the customer closes the 2C2P tab without paying, there is no
  notification and no return to the result page. Payment Inquiry would only answer "transaction not found"
  (`2002`), which correctly means Pending. No money has moved, and the next attempt uses a new
  Idempotency-Key, so this can't cause a double charge. If the customer *did* pay before closing the tab,
  the backend notification still arrives and marks the payment Succeeded.
- **A key whose first request crashed** after the insert but before 2C2P answered stays "in progress" (409)
  for good. No payment page was ever handed out, so no money can have moved; the customer's next attempt
  on a fresh page load uses a new key.
- **No authentication** (out of scope): anyone can pick any customer.

## 8. With more time

- **Each customer's transaction history list.** A `GET /api/customers/{id}/transactions` endpoint and a page
  listing that customer's payments with their status, amount and card. It reads MySQL directly, like the
  result page, because transaction status is never cached.
- **Refunds** through 2C2P's refund API. A refund would get its own record and status, and use the same
  rules as payments: an idempotency key per request, and conditional updates so a duplicate can't refund twice.
- **A second provider.** Implement `IPaymentGateway` in a new `Infra/Payments/<Provider>/` folder and switch
  the one DI line in `Infra/DependencyInjection.cs`. Application code doesn't change, and each transaction
  already records its `payment_provider`.
- **Expire abandoned payments.** Inquiry alone can't settle an abandoned hosted page, because it keeps
  answering "not found". The fix has two parts:
  1. Send `paymentExpiry` in the Payment Token request, so 2C2P stops accepting payment after a set time.
  2. Run a background job that marks Pending rows past that time as Failed ("Expired"). It runs Inquiry
     first, so a payment whose notification was lost still becomes Succeeded. With several API instances,
     it needs a lock or row claiming so each row is handled only once.

  This is safe only once the sandbox confirms that 2C2P really enforces `paymentExpiry`; the docs show the
  field but not its behaviour. Otherwise a late payment could be charged while the row is already Failed.
