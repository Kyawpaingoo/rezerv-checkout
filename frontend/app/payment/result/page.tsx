import type { Metadata } from "next";
import { Suspense } from "react";
import { PageHeading } from "@/components/page-heading";
import { PaymentResult } from "@/components/payment-result/payment-result";
import { Skeleton } from "@/components/ui/skeleton";

export const metadata: Metadata = { title: "Payment result" };

export default function PaymentResultPage(props: PageProps<"/payment/result">) {
  return (
    <div className="mx-auto max-w-xl">
      <PageHeading title="Payment result" description="The status comes from our records, not from the payment page." />
      <Suspense fallback={<Skeleton className="h-64 w-full" />}>
        <ResultForInvoice searchParams={props.searchParams} />
      </Suspense>
    </div>
  );
}

async function ResultForInvoice({ searchParams }: { searchParams: PageProps<"/payment/result">["searchParams"] }) {
  const { invoiceNo } = await searchParams;

  if (typeof invoiceNo !== "string" || invoiceNo === "") {
    return <p className="text-sm text-zinc-600">This link has no invoice number.</p>;
  }

  // key: a different invoice starts a fresh polling hook instead of reusing the old state.
  return <PaymentResult key={invoiceNo} invoiceNo={invoiceNo} />;
}
