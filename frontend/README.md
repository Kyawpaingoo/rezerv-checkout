# Frontend

Next.js 16 (App Router, Cache Components) + React 19 + Tailwind 4.

## Run

```bash
cp .env.example .env     # NEXT_PUBLIC_API_BASE_URL defaults to http://localhost:5218
npm install
npm run dev              # http://localhost:3000
```

The backend API (`dotnet run --project backend/Api`) must be running.

## Pages

| Route | What it does |
|---|---|
| `/checkout` | Customer + product dropdowns, saved cards or a new payment method, payment summary, Checkout. Accepts `?customerId=&productId=` to preselect. |
| `/customers` | Seeded customers, each linking to checkout. |
| `/products` | Seeded products, each linking to checkout. |

## Data flow

- Customers and products are fetched in Server Components (inside `<Suspense>`), from `API_BASE_URL`
  (falls back to `NEXT_PUBLIC_API_BASE_URL`).
- Saved cards and `POST /api/checkout` are called from the browser using `NEXT_PUBLIC_API_BASE_URL`.
- The `Idempotency-Key` is a UUID created on the server for each checkout page load. Retrying the same
  selection reuses it. Changing the customer, product or payment method creates a new one.

## Layout

```
app/              routes, layout, error boundary
components/       feature components (tables, checkout form)
components/ui/    small presentational building blocks
lib/              API client, types, formatting
```
