import Link from "next/link";
import { getCustomers } from "@/lib/api";
import { Table, TableBody, TableHead, Td, Th } from "./ui/table";

export async function CustomerTable() {
  const customers = await getCustomers();

  return (
    <Table>
      <TableHead>
        <Th className="w-16">ID</Th>
        <Th>Name</Th>
        <Th>Email</Th>
        <Th className="text-right">
          <span className="sr-only">Actions</span>
        </Th>
      </TableHead>
      <TableBody>
        {customers.map((customer) => (
          <tr key={customer.id}>
            <Td className="font-mono text-zinc-500 tabular-nums">{customer.id}</Td>
            <Td className="font-medium">{customer.fullName}</Td>
            <Td className="text-zinc-600">{customer.email}</Td>
            <Td className="text-right">
              <Link
                href={`/checkout?customerId=${customer.id}`}
                className="text-sm font-medium text-zinc-900 underline-offset-4 hover:underline"
              >
                Check out
              </Link>
            </Td>
          </tr>
        ))}
      </TableBody>
    </Table>
  );
}
