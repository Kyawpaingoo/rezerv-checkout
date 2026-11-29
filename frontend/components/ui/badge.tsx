import type { ReactNode } from "react";

export function Badge({ children }: { children: ReactNode }) {
  return (
    <span className="inline-flex items-center rounded border border-zinc-300 px-1.5 py-0.5 text-xs font-medium text-zinc-600">
      {children}
    </span>
  );
}
