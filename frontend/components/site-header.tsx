import Link from "next/link";
import { NavLinks } from "./nav-links";

export function SiteHeader() {
  return (
    <header className="border-b border-zinc-200 bg-white">
      <div className="mx-auto flex h-14 max-w-5xl items-center justify-between px-4 sm:px-6">
        <Link href="/checkout" className="text-sm font-semibold tracking-tight text-zinc-900">
          Rezerv <span className="font-normal text-zinc-500">Checkout</span>
        </Link>
        <NavLinks />
      </div>
    </header>
  );
}
