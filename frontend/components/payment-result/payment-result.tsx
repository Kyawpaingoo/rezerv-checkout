"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { formatMoney } from "@/lib/format";
import type { Transaction } from "@/lib/types";
import { Alert } from "../ui/alert";
import { Button } from "../ui/button";
import { Panel } from "../ui/panel";
import { Skeleton } from "../ui/skeleton";
import { useTransactionStatus } from "./use-transaction-status";

export function PaymentResult({ invoiceNo }: { invoiceNo: string }) {
  const { state, checkAgain } = useTransactionStatus(invoiceNo);

  switch (state.kind) {
    case "loading":
      return <Skeleton className="h-64 w-full" />;
    case "not-found":
      return <PaymentNotFound />;
    case "error":
      return (
        <div className="flex flex-col items-start gap-4">
          <Alert title="Couldn't load the payment status">Check your connection, then try again.</Alert>
          <Button variant="secondary" onClick={checkAgain}>
            Try again
          </Button>
        </div>
      );
    case "loaded":
      return (
        <TransactionResult
          transaction={state.transaction}
          stillPendingAfterMaxPolls={state.stillPendingAfterMaxPolls}
          onCheckAgain={checkAgain}
        />
      );
  }
}

type TransactionResultProps = {
  transaction: Transaction;
  stillPendingAfterMaxPolls: boolean;
  onCheckAgain: () => void;
};

function TransactionResult({ transaction, stillPendingAfterMaxPolls, onCheckAgain }: TransactionResultProps) {
  const amount = formatMoney(transaction.amount, transaction.currency);

  if (transaction.status === "Succeeded") {
    return (
      <Panel>
        <StatusHeading tone="success" title="Payment succeeded" />
        <dl className="mt-5 flex flex-col gap-3 text-sm">
          <DetailRow label="Product">{transaction.productName}</DetailRow>
          <DetailRow label="Amount">
            <span className="font-mono tabular-nums">{amount}</span>
          </DetailRow>
          <DetailRow label="Invoice number">
            <span className="font-mono">{transaction.invoiceNo}</span>
          </DetailRow>
          <DetailRow label="Payment method">
            {transaction.paymentMethod}
          </DetailRow>
          <DetailRow label="Card or account">
            {transaction.maskedCardNo && <span className="font-mono tabular-nums">{transaction.maskedCardNo}</span>}
          </DetailRow>
        </dl>
        <Link href="/checkout" className="mt-6 inline-block text-sm font-medium text-zinc-900 underline-offset-4 hover:underline">
          Make another payment
        </Link>
      </Panel>
    );
  }

  if (transaction.status === "Failed") {
    const retryHref = `/checkout?customerId=${transaction.customerId}&productId=${transaction.productId}`;
    return (
      <Panel>
        <StatusHeading tone="failure" title="Payment failed" />
        <p className="mt-3 text-sm text-zinc-700">{transaction.failureReason || "The payment was not completed."}</p>
        <dl className="mt-5 flex flex-col gap-3 text-sm">
          <DetailRow label="Product">{transaction.productName}</DetailRow>
          <DetailRow label="Amount">
            <span className="font-mono tabular-nums">{amount}</span>
          </DetailRow>
          <DetailRow label="Invoice number">
            <span className="font-mono">{transaction.invoiceNo}</span>
          </DetailRow>
        </dl>
        <Link
          href={retryHref}
          className="mt-6 inline-flex h-10 items-center rounded-md bg-zinc-900 px-4 text-sm font-medium text-white hover:bg-zinc-800"
        >
          Go back
        </Link>
      </Panel>
    );
  }

  return (
    <Panel>
      <StatusHeading tone="pending" title="Processing payment" />
      <p className="mt-3 text-sm text-zinc-600">
        Waiting for confirmation from the payment provider. This page updates on its own.
      </p>
      <dl className="mt-5 flex flex-col gap-3 text-sm">
        <DetailRow label="Product">{transaction.productName}</DetailRow>
        <DetailRow label="Amount">
          <span className="font-mono tabular-nums">{amount}</span>
        </DetailRow>
        <DetailRow label="Invoice number">
          <span className="font-mono">{transaction.invoiceNo}</span>
        </DetailRow>
      </dl>
      {stillPendingAfterMaxPolls && (
        <div className="mt-6 flex flex-col items-start gap-3">
          <Alert title="This is taking longer than usual" tone="warning">
            Your payment may still be confirmed. Check again in a moment.
          </Alert>
          <Button variant="secondary" onClick={onCheckAgain}>
            Check again
          </Button>
        </div>
      )}
    </Panel>
  );
}

const toneStyles = {
  success: "bg-emerald-600",
  failure: "bg-red-600",
  pending: "animate-pulse bg-amber-500",
};

function StatusHeading({ tone, title }: { tone: keyof typeof toneStyles; title: string }) {
  return (
    <h2 className="flex items-center gap-2.5 text-lg font-semibold text-zinc-900" aria-live="polite">
      <span className={`size-2.5 rounded-full ${toneStyles[tone]}`} aria-hidden="true" />
      {title}
    </h2>
  );
}

function DetailRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex justify-between gap-4 border-b border-zinc-100 pb-3 last:border-b-0 last:pb-0">
      <dt className="text-zinc-500">{label}</dt>
      <dd className="text-right text-zinc-900">{children || <span className="text-zinc-400">—</span>}</dd>
    </div>
  );
}

function PaymentNotFound() {
  return (
    <Panel>
      <h2 className="text-lg font-semibold text-zinc-900">Payment not found</h2>
      <p className="mt-2 text-sm text-zinc-600">We couldn&apos;t find a payment for this link.</p>
      <Link href="/checkout" className="mt-6 inline-block text-sm font-medium text-zinc-900 underline-offset-4 hover:underline">
        Go to checkout
      </Link>
    </Panel>
  );
}
