"use client";

import { useState } from "react";
import { ApiError, createCheckout } from "@/lib/api";
import type { Customer, Product } from "@/lib/types";
import { Panel } from "../ui/panel";
import { Select } from "../ui/select";
import { type CheckoutError, type CheckoutStatus, OrderSummary } from "./order-summary";
import { PaymentMethodOptions } from "./payment-method-options";
import { useCustomerCards } from "./use-customer-cards";

type CheckoutFormProps = {
  customers: Customer[];
  products: Product[];
  initialCustomerId: number | null;
  initialProductId: number | null;
  initialIdempotencyKey: string;
};

export function CheckoutForm({
  customers,
  products,
  initialCustomerId,
  initialProductId,
  initialIdempotencyKey,
}: CheckoutFormProps) {
  const [customerId, setCustomerId] = useState(initialCustomerId);
  const [productId, setProductId] = useState(initialProductId);
  const [cardId, setCardId] = useState<number | null>(null);
  const [idempotencyKey, setIdempotencyKey] = useState(initialIdempotencyKey);
  const [status, setStatus] = useState<CheckoutStatus>("idle");
  const [error, setError] = useState<CheckoutError | null>(null);
  const { cards, isLoading, loadFailed } = useCustomerCards(customerId);

  const customer = customers.find((item) => item.id === customerId) ?? null;
  const product = products.find((item) => item.id === productId) ?? null;
  const savedCard = cards.find((card) => card.id === cardId) ?? null;
  const isBusy = status !== "idle";

  // Retries of the same selection keep the key so the API replays the first attempt;
  // a different selection is a different purchase and needs its own key.
  function startNewAttempt() {
    setIdempotencyKey(crypto.randomUUID());
    setError(null);
  }

  function handleCustomerChange(value: string) {
    setCustomerId(toId(value));
    setCardId(null);
    startNewAttempt();
  }

  function handleProductChange(value: string) {
    setProductId(toId(value));
    startNewAttempt();
  }

  function handlePaymentMethodChange(selectedCardId: number | null) {
    setCardId(selectedCardId);
    startNewAttempt();
  }

  async function handleCheckout() {
    if (customer === null || product === null) {
      return;
    }

    setStatus("submitting");
    setError(null);

    try {
      const response = await createCheckout(
        { customerId: customer.id, productId: product.id, customerCardId: savedCard?.id ?? null },
        idempotencyKey,
      );
      setStatus("redirecting");
      window.location.assign(
        response.redirectUrl ?? `/payment/result?invoiceNo=${encodeURIComponent(response.invoiceNo)}`,
      );
    } catch (checkoutError) {
      setStatus("idle");
      setError(describeCheckoutError(checkoutError));
    }
  }

  return (
    <div className="grid gap-6 lg:grid-cols-5">
      <div className="flex flex-col gap-6 lg:col-span-3">
        <Panel title="Order">
          <div className="grid gap-4 sm:grid-cols-2">
            <Select
              id="customer"
              label="Customer"
              value={customerId ?? ""}
              onChange={(event) => handleCustomerChange(event.target.value)}
              disabled={isBusy}
            >
              <option value="" disabled>
                Select a customer
              </option>
              {customers.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.fullName}
                </option>
              ))}
            </Select>

            <Select
              id="product"
              label="Product"
              value={productId ?? ""}
              onChange={(event) => handleProductChange(event.target.value)}
              disabled={isBusy}
            >
              <option value="" disabled>
                Select a product
              </option>
              {products.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}
                </option>
              ))}
            </Select>
          </div>
        </Panel>

        <Panel title="Payment method">
          {customer === null ? (
            <p className="text-sm text-zinc-500">Select a customer to see their saved cards.</p>
          ) : (
            <PaymentMethodOptions
              cards={cards}
              selectedCardId={savedCard?.id ?? null}
              onSelect={handlePaymentMethodChange}
              isLoading={isLoading}
              loadFailed={loadFailed}
              disabled={isBusy}
            />
          )}
          {product && (
            <p className="mt-4 text-xs leading-relaxed text-zinc-500">{paymentHint(product, savedCard !== null)}</p>
          )}
        </Panel>
      </div>

      <div className="lg:col-span-2">
        <OrderSummary
          customer={customer}
          product={product}
          savedCard={savedCard}
          status={status}
          error={error}
          onCheckout={handleCheckout}
        />
      </div>
    </div>
  );
}

function toId(value: string): number | null {
  return value === "" ? null : Number(value);
}

function paymentHint(product: Product, usesSavedCard: boolean): string {
  if (usesSavedCard) {
    return "The saved card is charged directly. You won't see a payment page unless your bank asks for 3-D Secure.";
  }
  if (product.paymentType === "Recurring") {
    return "Recurring products are paid by card. Tick “save card” on the payment page to use it next time.";
  }
  return "You can choose any available payment method on the 2C2P payment page.";
}

function describeCheckoutError(error: unknown): CheckoutError {
  if (!(error instanceof ApiError)) {
    return {
      title: "Couldn't reach the server",
      detail: "Check your connection and press Checkout again. Retrying won't charge you twice.",
    };
  }
  if (error.status === 409) {
    return {
      title: "Checkout already in progress",
      detail: "This checkout is already being processed. Wait a moment, then press Checkout again.",
    };
  }
  return { title: error.title, detail: error.detail ?? "Please try again." };
}
