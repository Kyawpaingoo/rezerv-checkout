import type {
  CheckoutRequest,
  CheckoutResponse,
  Customer,
  CustomerCard,
  ProblemDetails,
  Product,
} from "./types";

const browserApiUrl = process.env.NEXT_PUBLIC_API_BASE_URL || "http://localhost:5218";

// Server Components may need a different host than the browser (e.g. http://api:8080 inside Docker).
const serverApiUrl = process.env.API_BASE_URL || browserApiUrl;

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly title: string,
    public readonly detail: string | undefined,
  ) {
    super(detail ?? title);
    this.name = "ApiError";
  }
}

async function request<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, init);
  if (!response.ok) {
    throw await toApiError(response);
  }
  return (await response.json()) as T;
}

async function toApiError(response: Response): Promise<ApiError> {
  const problem = (await response.json().catch(() => ({}))) as ProblemDetails;
  return new ApiError(response.status, problem.title ?? response.statusText, problem.detail);
}

export function getCustomers(): Promise<Customer[]> {
  return request(`${serverApiUrl}/api/customers`);
}

export function getProducts(): Promise<Product[]> {
  return request(`${serverApiUrl}/api/products`);
}

export function getCustomerCards(customerId: number, signal?: AbortSignal): Promise<CustomerCard[]> {
  return request(`${browserApiUrl}/api/customers/${customerId}/cards`, { signal });
}

export function createCheckout(body: CheckoutRequest, idempotencyKey: string): Promise<CheckoutResponse> {
  return request(`${browserApiUrl}/api/checkout`, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "Idempotency-Key": idempotencyKey,
    },
    body: JSON.stringify(body),
  });
}
