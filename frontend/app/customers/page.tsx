import type { Metadata } from "next";
import { Suspense } from "react";
import { CustomerTable } from "@/components/customer-table";
import { PageHeading } from "@/components/page-heading";
import { TableSkeleton } from "@/components/ui/skeleton";

export const metadata: Metadata = { title: "Customers" };

export default function CustomersPage() {
  return (
    <>
      <PageHeading title="Customers" description="Seeded customers. Start a checkout for one of them." />
      <Suspense fallback={<TableSkeleton rows={3} />}>
        <CustomerTable />
      </Suspense>
    </>
  );
}
