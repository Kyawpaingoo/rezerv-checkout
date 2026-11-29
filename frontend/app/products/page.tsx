import type { Metadata } from "next";
import { Suspense } from "react";
import { PageHeading } from "@/components/page-heading";
import { ProductTable } from "@/components/product-table";
import { TableSkeleton } from "@/components/ui/skeleton";

export const metadata: Metadata = { title: "Products" };

export default function ProductsPage() {
  return (
    <>
      <PageHeading
        title="Products"
        description="One-time products accept any payment method. Recurring products are paid by card, and the card can be saved."
      />
      <Suspense fallback={<TableSkeleton rows={4} />}>
        <ProductTable />
      </Suspense>
    </>
  );
}
