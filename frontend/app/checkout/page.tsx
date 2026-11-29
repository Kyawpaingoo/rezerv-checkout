import type { Metadata } from "next";
import { Suspense } from "react";
import { CheckoutLoader } from "@/components/checkout/checkout-loader";
import { PageHeading } from "@/components/page-heading";
import { Skeleton } from "@/components/ui/skeleton";

export const metadata: Metadata = { title: "Checkout" };

export default function CheckoutPage(props: PageProps<"/checkout">) {
  return (
    <>
      <PageHeading title="Checkout" description="Choose a customer and a product, then pay in SGD through 2C2P." />
      <Suspense fallback={<CheckoutSkeleton />}>
        <CheckoutLoader searchParams={props.searchParams} />
      </Suspense>
    </>
  );
}

function CheckoutSkeleton() {
  return (
    <div className="grid gap-6 lg:grid-cols-5" aria-busy="true" aria-label="Loading">
      <div className="flex flex-col gap-6 lg:col-span-3">
        <Skeleton className="h-36 w-full" />
        <Skeleton className="h-32 w-full" />
      </div>
      <Skeleton className="h-80 w-full lg:col-span-2" />
    </div>
  );
}
