import { connection } from "next/server";
import { getCustomers, getProducts } from "@/lib/api";
import { CheckoutForm } from "./checkout-form";

type SearchParams = Record<string, string | string[] | undefined>;

export async function CheckoutLoader({ searchParams }: { searchParams: Promise<SearchParams> }) {
  await connection();
  const [customers, products, params] = await Promise.all([getCustomers(), getProducts(), searchParams]);

  return (
    <CheckoutForm
      customers={customers}
      products={products}
      initialCustomerId={findKnownId(params.customerId, customers)}
      initialProductId={findKnownId(params.productId, products)}
      initialIdempotencyKey={crypto.randomUUID()}
    />
  );
}

function findKnownId(value: string | string[] | undefined, items: { id: number }[]): number | null {
  const id = Number(value);
  return items.some((item) => item.id === id) ? id : null;
}
