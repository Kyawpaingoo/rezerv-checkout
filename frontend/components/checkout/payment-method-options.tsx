import type { ReactNode } from "react";
import { formatDate } from "@/lib/format";
import type { CustomerCard } from "@/lib/types";
import { Alert } from "../ui/alert";
import { Skeleton } from "../ui/skeleton";

type PaymentMethodOptionsProps = {
  cards: CustomerCard[];
  selectedCardId: number | null;
  onSelect: (cardId: number | null) => void;
  isLoading: boolean;
  loadFailed: boolean;
  disabled: boolean;
};

export function PaymentMethodOptions({
  cards,
  selectedCardId,
  onSelect,
  isLoading,
  loadFailed,
  disabled,
}: PaymentMethodOptionsProps) {
  return (
    <fieldset className="flex flex-col gap-2" disabled={disabled}>
      <legend className="sr-only">Payment method</legend>

      {isLoading && <Skeleton className="h-14 w-full" />}

      {loadFailed && (
        <Alert title="Saved cards couldn't be loaded" tone="warning">
          You can still pay with a new payment method.
        </Alert>
      )}

      {cards.map((card) => (
        <OptionRow
          key={card.id}
          checked={selectedCardId === card.id}
          onChange={() => onSelect(card.id)}
          title={<span className="font-mono tabular-nums">{card.maskedCardNo}</span>}
          subtitle={`Saved card · added ${formatDate(card.createdAt)}`}
        />
      ))}

      <OptionRow
        checked={selectedCardId === null}
        onChange={() => onSelect(null)}
        title="Pay with a new payment method"
        subtitle="Continue on the 2C2P secure payment page"
      />
    </fieldset>
  );
}

type OptionRowProps = {
  checked: boolean;
  onChange: () => void;
  title: ReactNode;
  subtitle: string;
};

function OptionRow({ checked, onChange, title, subtitle }: OptionRowProps) {
  return (
    <label className="flex cursor-pointer items-start gap-3 rounded-md border border-zinc-200 px-4 py-3 transition-colors hover:border-zinc-300 has-checked:border-zinc-900 has-checked:bg-zinc-50 has-disabled:cursor-not-allowed">
      <input
        type="radio"
        name="paymentMethod"
        checked={checked}
        onChange={onChange}
        className="mt-0.5 accent-zinc-900"
      />
      <span className="flex flex-col">
        <span className="text-sm font-medium text-zinc-900">{title}</span>
        <span className="text-xs text-zinc-500">{subtitle}</span>
      </span>
    </label>
  );
}
