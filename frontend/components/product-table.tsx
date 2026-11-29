import Link from "next/link";
import { getProducts } from "@/lib/api";
import { formatMoney, paymentTypeLabel } from "@/lib/format";
import { Badge } from "./ui/badge";
import { Table, TableBody, TableHead, Td, Th } from "./ui/table";

export async function ProductTable() {
  const products = await getProducts();

  return (
    <Table>
      <TableHead>
        <Th>Product</Th>
        <Th>Type</Th>
        <Th className="text-right">Price</Th>
        <Th className="text-right">
          <span className="sr-only">Actions</span>
        </Th>
      </TableHead>
      <TableBody>
        {products.map((product) => (
          <tr key={product.id}>
            <Td>
              <p className="font-medium">{product.name}</p>
              <p className="mt-0.5 text-zinc-500">{product.description}</p>
            </Td>
            <Td>
              <Badge>{paymentTypeLabel(product.paymentType)}</Badge>
            </Td>
            <Td className="text-right font-mono tabular-nums">
              {formatMoney(product.price, product.currency)}
            </Td>
            <Td className="text-right">
              <Link
                href={`/checkout?productId=${product.id}`}
                className="text-sm font-medium text-zinc-900 underline-offset-4 hover:underline"
              >
                Buy
              </Link>
            </Td>
          </tr>
        ))}
      </TableBody>
    </Table>
  );
}
