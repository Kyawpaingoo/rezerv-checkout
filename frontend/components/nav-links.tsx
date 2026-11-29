"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";

const links = [
  { href: "/checkout", label: "Checkout" },
  { href: "/customers", label: "Customers" },
  { href: "/products", label: "Products" },
];

export function NavLinks() {
  const pathname = usePathname();

  return (
    <nav className="flex gap-1">
      {links.map((link) => {
        const isActive = pathname.startsWith(link.href);
        return (
          <Link
            key={link.href}
            href={link.href}
            aria-current={isActive ? "page" : undefined}
            className={`rounded-md px-3 py-1.5 text-sm transition-colors ${
              isActive ? "bg-zinc-100 font-medium text-zinc-900" : "text-zinc-600 hover:text-zinc-900"
            }`}
          >
            {link.label}
          </Link>
        );
      })}
    </nav>
  );
}
