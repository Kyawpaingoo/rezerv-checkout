import type { PaymentType } from "./types";

const locale = "en-SG";

export function formatMoney(amount: number, currency: string): string {
  return new Intl.NumberFormat(locale, { style: "currency", currency, currencyDisplay: "code" }).format(amount);
}

export function formatDate(isoDate: string): string {
  return new Intl.DateTimeFormat(locale, { day: "numeric", month: "short", year: "numeric" }).format(
    new Date(isoDate),
  );
}

export function paymentTypeLabel(paymentType: PaymentType): string {
  return paymentType === "OneTime" ? "One-time" : "Recurring";
}
