import type { ReactNode } from "react";
import { formatMoney, paymentTypeLabel } from "@/lib/format";
import type { Customer, CustomerCard, Product } from "@/lib/types";
import { Alert } from "../ui/alert";
import { Button } from "../ui/button";
import { Panel } from "../ui/panel";

export type CheckoutStatus = "idle" | "submitting" | "redirecting";

export type CheckoutError = {
  title: string;
  detail: string;
};

type OrderSummaryProps = {
  customer: Customer | null;
  product: Product | null;
  savedCard: CustomerCard | null;
  status: CheckoutStatus;
  error: CheckoutError | null;
  onCheckout: () => void;
};

const buttonLabels: Record<CheckoutStatus, string> = {
  idle: "Checkout",
  submitting: "Processing…",
  redirecting: "Redirecting…",
};

export function OrderSummary({ customer, product, savedCard, status, error, onCheckout }: OrderSummaryProps) {
  const canCheckout = customer !== null && product !== null && status === "idle";

  return (
    <Panel title="Payment summary" className="lg:sticky lg:top-6">
      <dl className="flex flex-col gap-3 text-sm">
        <SummaryRow label="Customer">{customer?.fullName}</SummaryRow>
        <SummaryRow label="Product">{product?.name}</SummaryRow>
        <SummaryRow label="Payment type">{product && paymentTypeLabel(product.paymentType)}</SummaryRow>
        <SummaryRow label="Pay with">
          {savedCard ? <span className="font-mono tabular-nums">{savedCard.maskedCardNo}</span> : "New payment method"}
        </SummaryRow>
        <SummaryRow label="Currency">{product?.currency}</SummaryRow>
      </dl>

      <div className="mt-5 flex items-baseline justify-between border-t border-zinc-200 pt-4">
        <span className="text-sm font-medium text-zinc-700">Total</span>
        <span className="font-mono text-xl font-semibold tabular-nums text-zinc-900">
          {product ? formatMoney(product.price, product.currency) : "—"}
        </span>
      </div>

      <Button className="mt-5 w-full" onClick={onCheckout} disabled={!canCheckout}>
        {buttonLabels[status]}
      </Button>

      {error && (
        <div className="mt-4">
          <Alert title={error.title}>{error.detail}</Alert>
        </div>
      )}
    </Panel>
  );
}

function SummaryRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-zinc-500">{label}</dt>
      <dd className="text-right text-zinc-900">{children || <span className="text-zinc-400">—</span>}</dd>
    </div>
  );
}
